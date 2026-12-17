import Foundation
import SwiftUI
import QuantoRestaCore

extension Archivio {
    /// L'archivio dell'app, in Application Support. Si legge anche a telefono bloccato dopo il primo
    /// sblocco, così l'automazione degli SMS funziona sempre.
    static let principale: Archivio = {
        let gestore = FileManager.default
        let cartella = gestore.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("QuantoResta", isDirectory: true)
        try? gestore.createDirectory(at: cartella, withIntermediateDirectories: true,
                                     attributes: [.protectionKey: FileProtectionType.completeUntilFirstUserAuthentication])
        return Archivio(file: cartella.appendingPathComponent("archivio.json"))
    }()
}

/// Una riga della scheda Spese.
struct RigaSpesa: Identifiable {
    let movimento: Movimento
    /// Ancora solo sul telefono: si può cambiare o eliminare.
    let sulTelefono: Bool
    var id: String { movimento.id }
}

/// Quello che le schermate mostrano: l'ultimo riepilogo del PC, la stima con le spese del telefono,
/// "Da controllare" e lo stato del collegamento.
@MainActor
final class Negozio: ObservableObject {
    enum Stato: Equatable {
        case maiCollegato
        case collegato
        /// Un messaggio da mostrare, per esempio quando il PC rifiuta il telefono.
        case avviso(String)
    }

    @Published private(set) var riepilogo: Riepilogo?
    @Published private(set) var stima: Stima?
    @Published private(set) var coda: [Movimento] = []
    @Published private(set) var voci: [Voce] = []
    @Published var stato: Stato = .maiCollegato
    /// Il PC collegato (dal portachiavi), oppure nil.
    @Published private(set) var collegamento: DatiCollegamento?
    /// L'ultima volta che il PC ha risposto.
    @Published private(set) var ultimoContatto: Date?

    let archivio: Archivio
    let adesso: () -> Date
    let blocco: Blocco
    private(set) lazy var sincronizzazione = Sincronizzazione(negozio: self)

    static let chiaveUltimoContatto = "ultimoContattoPC"
    static let giaSulPC = "Questa spesa è già sul PC: cambiala dal programma sul PC."

    /// `conPortachiavi` è falso solo per le foto di prova: niente PC, niente rete.
    init(archivio: Archivio, conPortachiavi: Bool = true, adesso: @escaping () -> Date = { Date() }, blocco: Blocco? = nil) {
        self.archivio = archivio
        self.adesso = adesso
        self.blocco = blocco ?? Blocco(conPortachiavi: conPortachiavi)
        if conPortachiavi {
            collegamento = Portachiavi.leggi()
            let t = UserDefaults.standard.double(forKey: Negozio.chiaveUltimoContatto)
            ultimoContatto = t > 0 ? Date(timeIntervalSince1970: t) : nil
            stato = collegamento == nil ? .maiCollegato : .collegato
        }
    }

    // MARK: il PC

    func sincronizza() async { await sincronizzazione.adesso() }

    func collega(_ d: DatiCollegamento) async {
        Portachiavi.salva(d)
        UserDefaults.standard.removeObject(forKey: Sincronizzazione.chiaveUltimoIndirizzo)
        collegamento = d
        stato = .collegato
        sincronizzazione.azzeraRifiuti()
        await sincronizza()
    }

    /// Toglie il collegamento e le cifre del PC; le spese non ancora passate restano sul telefono.
    func scollega() async {
        Portachiavi.cancella()
        UserDefaults.standard.removeObject(forKey: Sincronizzazione.chiaveUltimoIndirizzo)
        blocco.nuovoCodice(nil)
        collegamento = nil
        stato = .maiCollegato
        await archivio.dimenticaRiepilogo()
        await aggiorna()
    }

    func contatto(_ d: Date) {
        ultimoContatto = d
        UserDefaults.standard.set(d.timeIntervalSince1970, forKey: Negozio.chiaveUltimoContatto)
        stato = .collegato
    }

    var oggi: String { Formato.giorno(adesso()) }

    var testoAvviso: String? {
        if case .avviso(let testo) = stato { return testo }
        return nil
    }

    /// Rilegge l'archivio e rifà la stima.
    func aggiorna() async {
        // Cifre del PC protette dal codice ma senza la verifica (telefono nuovo, portachiavi vuoto):
        // non si mostrano finché il PC non la rimanda con il prossimo collegamento.
        if blocco.codice == nil, await archivio.riepilogoProtetto() {
            await archivio.dimenticaRiepilogo()
        }
        let r = await archivio.riepilogo()
        let c = await archivio.coda()
        let v = await archivio.daControllare()
        riepilogo = r
        coda = c
        voci = v
        stima = r.map { Calcolatore.stima($0, locali: c, oggi: oggi) }
    }

    func aggiungi(_ m: Movimento) async {
        await archivio.aggiungi(m)
        await aggiorna()
        sincronizzazione.traPoco()
    }

    /// Falso se la spesa nel frattempo è passata al PC: allora si cambia dal PC.
    @discardableResult
    func modifica(_ m: Movimento) async -> Bool {
        let ok = await archivio.modifica(m)
        await aggiorna()
        if ok { sincronizzazione.traPoco() }
        return ok
    }

    @discardableResult
    func elimina(id: String) async -> Bool {
        let ok = await archivio.elimina(id: id)
        await aggiorna()
        if ok { sincronizzazione.traPoco() }
        return ok
    }

    func togliVoce(id: String) async {
        await archivio.togliVoce(id: id)
        await aggiorna()
    }

    /// Le spese del telefono non ancora nel riepilogo, poi le ultime del PC, dalla più recente.
    var righe: [RigaSpesa] {
        let ultime = riepilogo?.ultime ?? []
        let sulPC = Set(ultime.map { $0.id })
        let locali = coda.filter { !$0.eliminato && !sulPC.contains($0.id) }.map { RigaSpesa(movimento: $0, sulTelefono: true) }
        return (locali + ultime.map { RigaSpesa(movimento: $0, sulTelefono: false) }).sorted {
            ($0.movimento.data, $0.movimento.modificato) > ($1.movimento.data, $1.movimento.modificato)
        }
    }

    /// Le categorie del PC, con le più usate sul telefono per prime.
    var categorie: [Riepilogo.Categoria] {
        let dalTelefono = coda + (riepilogo?.ultime ?? []).filter { $0.fonte == "iphone" || $0.fonte == "sms" }
        return Categorie.ordinate(riepilogo?.categorie ?? [], usate: dalTelefono.map { $0.categoria })
    }

    static let nomiConti = ["bper": "Conto BPER", "bpercredito": "Credito BPER", "nexi": "Nexi", "revolut": "Revolut",
                            "contanti": "Contanti", "satispay": "Satispay", "paypal": "PayPal"]

    func nomeConto(_ id: String) -> String {
        riepilogo?.saldi.conti.first { $0.conto == id }?.nome ?? Negozio.nomiConti[id] ?? id
    }

    func nomeCategoria(_ id: String?) -> String? {
        guard let id = id else { return nil }
        return riepilogo?.categorie.first { $0.id == id }?.nome
    }

    /// Il titolo di una spesa: la descrizione, oppure la nota, la categoria o il tipo.
    func titolo(_ m: Movimento) -> String {
        for t in [m.descrizione, m.nota, nomeCategoria(m.categoria)] {
            if let t = t, !t.isEmpty { return t }
        }
        return m.centesimi > 0 ? "Entrata" : "Spesa"
    }
}
