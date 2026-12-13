import Foundation
import BackgroundTasks
import QuantoRestaCore

/// Passa le spese del telefono al PC e riceve il riepilogo del mese, sul Wi-Fi di casa.
@MainActor
final class Sincronizzazione {
    static let nonRaggiungibile = "PC non raggiungibile: le spese partono appena sei a casa"
    static let chiaveUltimoIndirizzo = "ultimoIndirizzoPC"
    static var idAttivita: String { (Bundle.main.bundleIdentifier ?? "quantoresta") + ".sincronizza" }

    unowned let negozio: Negozio
    private var sincronizzatore = Sincronizzatore()
    private var inCorso = false
    private var prossima: Task<Void, Never>?

    init(negozio: Negozio) { self.negozio = negozio }

    /// 2 secondi dopo una spesa nuova, così più spese segnate di fila partono insieme.
    func traPoco() {
        prossima?.cancel()
        prossima = Task { [weak self] in
            try? await Task.sleep(nanoseconds: 2_000_000_000)
            guard !Task.isCancelled else { return }
            await self?.adesso()
        }
    }

    func adesso() async {
        guard let dati = negozio.collegamento else {
            await negozio.aggiorna()
            return
        }
        guard !inCorso else { return }
        inCorso = true
        defer { inCorso = false }

        let a = negozio.archivio
        let coda = await a.coda()
        let contatore = await a.prossimoContatore() // salvato prima di mandare
        await a.segnaPartite(ids: coda.map { $0.id })
        let testo = sincronizzatore.richiesta(coda: coda, dispositivo: a.dispositivo, contatore: contatore, ora: Date())
        guard let busta = try? Busta.chiudi(testo, chiave: dati.chiave) else { return }

        // Prima l'ultimo indirizzo che ha funzionato; se non risponde, Bonjour e poi gli indirizzi del QR.
        let ultimo = UserDefaults.standard.string(forKey: Sincronizzazione.chiaveUltimoIndirizzo)
        var provati = Set<String>()
        for giro in 0..<2 {
            var indirizzi = [ultimo].compactMap { $0 }
            if giro == 1 {
                let bonjour = await Rete.cercaPC(id: dati.id)
                indirizzi = OrdineIndirizzi.ordine(ultimo: ultimo, bonjour: bonjour, qr: dati.ip)
            }
            for host in indirizzi where !provati.contains(host) {
                provati.insert(host)
                guard let risposta = try? await Rete.manda(busta, a: host, porta: dati.porta) else { continue }
                let (stato, corpo) = risposta
                if stato == 400 {
                    // Il PC ha rifiutato la busta: ora del telefono sbagliata o collegamento vecchio.
                    sincronizzatore.registraRifiuto()
                    if let m = sincronizzatore.messaggio { negozio.stato = .avviso(m) }
                    return
                }
                guard stato == 200, let aperta = Busta.apri(corpo, chiave: dati.chiave),
                      let r = sincronizzatore.leggiRisposta(aperta, contatore: contatore) else { continue }
                UserDefaults.standard.set(host, forKey: Sincronizzazione.chiaveUltimoIndirizzo)
                await a.conferma(ids: r.ricevuti)
                await a.rifiuta(r.rifiutati)
                if var riepilogo = r.riepilogo {
                    // La verifica del codice va nel portachiavi, non nel file dell'archivio.
                    negozio.blocco.nuovoCodice(riepilogo.codice)
                    riepilogo.codice = nil
                    await a.salvaRiepilogo(riepilogo)
                }
                sincronizzatore.registraSuccesso()
                negozio.contatto(Date())
                await negozio.aggiorna()
                return
            }
        }
        await negozio.aggiorna()
        negozio.stato = negozio.coda.contains { !$0.eliminato } ? .avviso(Sincronizzazione.nonRaggiungibile) : .collegato
    }

    /// Chiede a iOS di svegliare l'app ogni tanto per passare le spese anche senza aprirla.
    static func programma() {
        let r = BGAppRefreshTaskRequest(identifier: idAttivita)
        r.earliestBeginDate = Date(timeIntervalSinceNow: 30 * 60)
        try? BGTaskScheduler.shared.submit(r)
    }
}
