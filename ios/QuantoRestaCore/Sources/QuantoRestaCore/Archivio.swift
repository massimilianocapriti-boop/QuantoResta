import Foundation

/// Una riga di "Da controllare": una spesa che il PC ha rifiutato, oppure un SMS non riconosciuto.
/// Non si cancella mai da sola.
public struct Voce: Codable, Equatable, Identifiable, Sendable {
    public var id: String
    /// La spesa rifiutata dal PC.
    public var movimento: Movimento?
    /// Il testo dell'SMS non riconosciuto.
    public var testo: String?
    public var errore: String
    /// Millisecondi UTC.
    public var quando: Int64

    public init(id: String, movimento: Movimento?, testo: String?, errore: String, quando: Int64) {
        self.id = id
        self.movimento = movimento
        self.testo = testo
        self.errore = errore
        self.quando = quando
    }
}

/// Le spese del telefono che il PC non ha ancora confermato, "Da controllare", l'ultimo riepilogo
/// e il contatore delle richieste. Tutto in un file JSON, riscritto in modo atomico a ogni cambio;
/// la protezione dei dati di iOS si imposta nell'app.
public actor Archivio {
    public static let messaggioSMS = "SMS non riconosciuto"
    /// Il PC salva le spese con il suo orologio e accetta il telefono fino a 5 minuti di differenza:
    /// una modifica a una spesa già partita aggiunge questo margine, così vale più del salvataggio del PC.
    static let marginePC: Int64 = 300_001
    static let chiaviSMSAlMassimo = 1000

    struct Elemento: Codable, Sendable {
        var movimento: Movimento
        /// Mandata al PC almeno una volta.
        var partita: Bool
        /// Il `modificato` della versione partita per ultima: la conferma del PC vale solo per quella.
        var modificatoPartito: Int64?
    }

    struct Contenuto: Codable, Sendable {
        var versione: Int
        var dispositivo: String
        var contatore: Int
        var coda: [Elemento]
        var voci: [Voce]
        var riepilogo: Riepilogo?
        /// Le impronte degli SMS già letti, per non segnarli due volte.
        var chiaviSMS: [String]
        /// Il riepilogo è arrivato da un PC con il codice: senza la verifica nel portachiavi non si mostra.
        var riepilogoProtetto: Bool?

        static func nuovo() -> Contenuto {
            Contenuto(versione: 1, dispositivo: UUID().uuidString, contatore: 0, coda: [], voci: [],
                      riepilogo: nil, chiaviSMS: [], riepilogoProtetto: nil)
        }
    }

    /// L'identificativo di questo telefono per il PC; resta uguale finché resta il file.
    public nonisolated let dispositivo: String
    private let file: URL
    private let fuso: TimeZone
    private let adesso: @Sendable () -> Date
    private var c: Contenuto
    /// Il file c'è ma non si è potuto leggere (per esempio prima del primo sblocco del telefono):
    /// non si riscrive finché non torna leggibile; intanto le novità restano qui e poi si uniscono.
    private var nonLetto: Bool

    enum Lettura { case letto(Contenuto), assente, illeggibile }

    public init(file: URL, fuso: TimeZone = .current, adesso: @escaping @Sendable () -> Date = { Date() }) {
        let lettura = Archivio.apri(file)
        var contenuto = Contenuto.nuovo()
        if case .letto(let x) = lettura { contenuto = x }
        self.file = file
        self.fuso = fuso
        self.adesso = adesso
        self.c = contenuto
        self.dispositivo = contenuto.dispositivo
        if case .illeggibile = lettura { nonLetto = true } else { nonLetto = false }
        if case .assente = lettura { Archivio.scrivi(contenuto, su: file) }
    }

    // MARK: la coda

    /// Una spesa nuova segnata sul telefono (o la stessa, se l'id c'è già).
    public func aggiungi(_ m: Movimento) {
        riprova()
        if let i = indice(m.id) {
            c.coda[i].movimento = m
        } else {
            c.coda.append(Elemento(movimento: m, partita: false, modificatoPartito: nil))
        }
        salva()
    }

    /// Cambia una spesa non ancora confermata; falso se non è (più) in coda.
    @discardableResult
    public func modifica(_ m: Movimento) -> Bool {
        riprova()
        guard let i = indice(m.id) else { return false }
        var nuovo = m
        nuovo.modificato = modificatoNuovo(c.coda[i], proposto: m.modificato)
        c.coda[i].movimento = nuovo
        salva()
        return true
    }

    /// Toglie una spesa non confermata. Se era già partita resta in coda come `eliminato`,
    /// così anche il PC la toglie. Falso se non è (più) in coda: è già sul PC.
    @discardableResult
    public func elimina(id: String) -> Bool {
        riprova()
        guard let i = indice(id) else { return false }
        if c.coda[i].partita {
            c.coda[i].movimento.modificato = modificatoNuovo(c.coda[i], proposto: 0)
            c.coda[i].movimento.eliminato = true
        } else {
            c.coda.remove(at: i)
        }
        salva()
        return true
    }

    /// Le spese da mandare al PC, anche quelle eliminate dopo la partenza.
    public func coda() -> [Movimento] {
        riprova()
        return c.coda.map { $0.movimento }
    }

    /// Da chiamare subito prima di mandare la richiesta con queste spese.
    public func segnaPartite(ids: [String]) {
        riprova()
        let insieme = Set(ids)
        for i in c.coda.indices where insieme.contains(c.coda[i].movimento.id) {
            c.coda[i].partita = true
            c.coda[i].modificatoPartito = c.coda[i].movimento.modificato
        }
        salva()
    }

    /// In un colpo solo: le spese da mandare, il contatore della richiesta (salvato prima di mandarla)
    /// e le spese segnate come partite. Niente può cambiare la coda in mezzo.
    public func preparaInvio() -> (coda: [Movimento], contatore: Int) {
        riprova()
        c.contatore += 1
        for i in c.coda.indices {
            c.coda[i].partita = true
            c.coda[i].modificatoPartito = c.coda[i].movimento.modificato
        }
        salva()
        return (c.coda.map { $0.movimento }, c.contatore)
    }

    /// Il PC le ha ricevute: escono dalla coda, tranne quelle cambiate dopo la partenza.
    public func conferma(ids: [String]) {
        riprova()
        let insieme = Set(ids)
        c.coda.removeAll { insieme.contains($0.movimento.id) && $0.modificatoPartito == $0.movimento.modificato }
        salva()
    }

    /// Il PC le ha rifiutate: vanno in "Da controllare" e non ripartono (tranne quelle cambiate dopo la partenza).
    public func rifiuta(_ rifiuti: [Rifiuto]) {
        riprova()
        for r in rifiuti {
            guard let i = indice(r.id) else { continue }
            // Cambiata dopo la partenza: il rifiuto era per la versione vecchia, quella nuova riparte.
            guard c.coda[i].modificatoPartito == c.coda[i].movimento.modificato else { continue }
            let m = c.coda.remove(at: i).movimento
            c.voci.append(Voce(id: UUID().uuidString, movimento: m, testo: nil, errore: r.errore, quando: ora()))
        }
        salva()
    }

    // MARK: SMS

    /// Legge un SMS e lo mette in coda o in "Da controllare"; un SMS già visto non cambia niente.
    public func aggiungiSMS(testo: String, ricevuto: Date) -> EsitoSMS {
        riprova()
        let chiave = LettoreSMS.chiave(testo)
        if c.chiaviSMS.contains(chiave) { return .giaVisto }
        let esito = LettoreSMS.leggi(testo, ricevuto: ricevuto, fuso: fuso, dispositivo: dispositivo, id: UUID().uuidString)
        c.chiaviSMS.append(chiave)
        if c.chiaviSMS.count > Archivio.chiaviSMSAlMassimo {
            c.chiaviSMS.removeFirst(c.chiaviSMS.count - Archivio.chiaviSMSAlMassimo)
        }
        switch esito {
        case .spesa(let m):
            c.coda.append(Elemento(movimento: m, partita: false, modificatoPartito: nil))
        case .daControllare(let t):
            c.voci.append(Voce(id: UUID().uuidString, movimento: nil, testo: t, errore: Archivio.messaggioSMS, quando: ora()))
        case .giaVisto:
            break
        }
        salva()
        return esito
    }

    // MARK: riepilogo, "Da controllare" e contatore

    /// La verifica del codice non si salva qui (va nel portachiavi): resta solo il segno che c'era.
    public func salvaRiepilogo(_ r: Riepilogo) {
        riprova()
        var senzaCodice = r
        senzaCodice.codice = nil
        c.riepilogo = senzaCodice
        c.riepilogoProtetto = r.codice != nil
        salva()
    }

    public func riepilogo() -> Riepilogo? {
        riprova()
        return c.riepilogo
    }

    /// Vero se le cifre del riepilogo vanno mostrate solo dopo il codice.
    public func riepilogoProtetto() -> Bool {
        riprova()
        return c.riepilogoProtetto ?? false
    }

    /// Toglie le cifre del PC dal telefono (Scollega, o la verifica del codice è sparita);
    /// le spese del telefono restano in coda.
    public func dimenticaRiepilogo() {
        riprova()
        c.riepilogo = nil
        c.riepilogoProtetto = nil
        salva()
    }

    public func daControllare() -> [Voce] {
        riprova()
        return c.voci
    }

    /// L'utente toglie una riga di "Da controllare" (da solo il programma non lo fa mai).
    public func togliVoce(id: String) {
        riprova()
        c.voci.removeAll { $0.id == id }
        salva()
    }

    /// Il contatore della prossima richiesta: cresce sempre, anche dopo aver riaperto l'app.
    public func prossimoContatore() -> Int {
        riprova()
        c.contatore += 1
        salva()
        return c.contatore
    }

    // MARK: file

    private func indice(_ id: String) -> Int? { c.coda.firstIndex { $0.movimento.id == id } }

    private func ora() -> Int64 { LettoreSMS.millisecondi(adesso()) }

    private func modificatoNuovo(_ e: Elemento, proposto: Int64) -> Int64 {
        let base = max(ora(), e.movimento.modificato + 1, proposto)
        return e.partita ? base + Archivio.marginePC : base
    }

    private func salva() {
        guard !nonLetto else { return }
        Archivio.scrivi(c, su: file)
    }

    /// Se il file non si leggeva, riprova: appena si legge, unisce le novità tenute in memoria.
    private func riprova() {
        guard nonLetto else { return }
        switch Archivio.apri(file) {
        case .letto(let dalFile):
            c = Archivio.unisci(dalFile, c)
            nonLetto = false
            salva()
        case .assente:
            nonLetto = false
            salva()
        case .illeggibile:
            break
        }
    }

    /// Il contenuto del file. Un file che c'è ma non si apre non si tocca; uno che si apre ma non si
    /// capisce (rovinato) si mette da parte come ".rotto" e si riparte da capo.
    static func apri(_ file: URL) -> Lettura {
        guard FileManager.default.fileExists(atPath: file.path) else { return .assente }
        guard let dati = try? Data(contentsOf: file) else { return .illeggibile }
        if let c = try? JSONDecoder().decode(Contenuto.self, from: dati) { return .letto(c) }
        let rotto = URL(fileURLWithPath: file.path + ".rotto")
        try? FileManager.default.removeItem(at: rotto)
        try? FileManager.default.moveItem(at: file, to: rotto)
        return .assente
    }

    /// Il contenuto del file più quello che si è aggiunto mentre il file non si leggeva.
    static func unisci(_ f: Contenuto, _ m: Contenuto) -> Contenuto {
        var u = f
        let ids = Set(u.coda.map { $0.movimento.id })
        u.coda += m.coda.filter { !ids.contains($0.movimento.id) }
        let voci = Set(u.voci.map { $0.id })
        u.voci += m.voci.filter { !voci.contains($0.id) }
        for k in m.chiaviSMS where !u.chiaviSMS.contains(k) { u.chiaviSMS.append(k) }
        if u.chiaviSMS.count > chiaviSMSAlMassimo { u.chiaviSMS.removeFirst(u.chiaviSMS.count - chiaviSMSAlMassimo) }
        u.contatore = max(u.contatore, m.contatore)
        if m.riepilogo != nil {
            u.riepilogo = m.riepilogo
            u.riepilogoProtetto = m.riepilogoProtetto
        }
        return u
    }

    static func scrivi(_ c: Contenuto, su file: URL) {
        guard let dati = try? JSONEncoder().encode(c) else { return }
        try? FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try? dati.write(to: file, options: .atomic)
    }
}
