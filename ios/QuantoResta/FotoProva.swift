#if DEBUG
import Foundation
import QuantoRestaCore

/// Dati inventati per le foto del simulatore: si lancia l'app con `-fotoProva mese|spese|nuova|impostazioni|collega|codice|nascosti|sms|sms-prova`.
/// Esiste solo nelle build di prova (Debug), mai in quella di TestFlight.
enum FotoProva {
    static var scheda: String? { UserDefaults.standard.string(forKey: "fotoProva") }

    /// Sempre il 12 gennaio 2027 alle 21:04, così le foto non cambiano.
    static let adesso: Date = {
        Formato.calendario.date(from: DateComponents(year: 2027, month: 1, day: 12, hour: 21, minute: 4)) ?? Date()
    }()

    static var bozza: Movimento? {
        guard scheda == "nuova" else { return nil }
        return Movimento(id: "bozza", data: "2027-01-12", centesimi: -1250, categoria: "ristoranti", conto: "nexi",
                         tipo: "spesa", provvisorio: true, fonte: "iphone", nota: "Pranzo")
    }

    /// Un negozio con un archivio a parte, se l'app è stata lanciata per le foto.
    /// "codice" mostra la schermata del codice (codice inventato 123456), "nascosti" gli importi nascosti.
    @MainActor
    static func negozio() -> Negozio? {
        guard scheda != nil else { return nil }
        UserDefaults.standard.set(scheda == "nascosti", forKey: "nascondi")
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("foto-prova.json")
        try? FileManager.default.removeItem(at: file)
        let ora = adesso
        let codice = Riepilogo.Codice(sale: "AQ4bKDVCT1xpdoOQnaq3xA==", iterazioni: 1000,
                                      verifica: "m6pXkn6dACiXrWuNJ82CR7pw6eFDomJ0qXSGrJPddJw=")
        let blocco = Blocco(conPortachiavi: false, codice: scheda == "codice" ? codice : nil, bloccato: scheda == "codice")
        return Negozio(archivio: Archivio(file: file, adesso: { ora }), conPortachiavi: false, adesso: { ora }, blocco: blocco)
    }

    @MainActor
    static func prepara(_ n: Negozio) async {
        guard scheda != nil, scheda != "collega" else { return }
        let a = n.archivio
        await a.salvaRiepilogo(riepilogo)
        for m in locali { await a.aggiungi(m) }
        let rifiutata = spesa("tel-3", "2027-01-11", -800, "contanti", nota: "Edicola")
        await a.aggiungi(rifiutata)
        await a.segnaPartite(ids: [rifiutata.id])
        await a.rifiuta([Rifiuto(id: rifiutata.id, errore: "Dati non validi: data sbagliata")])
        _ = await a.aggiungiSMS(testo: "Nexi: operazione negata EUR 9.99 11/01 12.10 - NEGOZIO ESEMPIO - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay",
                                ricevuto: adesso)
        await n.aggiorna()
        n.stato = .collegato
    }

    static func spesa(_ id: String, _ data: String, _ c: Int64, _ conto: String, categoria: String? = nil,
                      descrizione: String? = nil, nota: String? = nil, fonte: String = "iphone") -> Movimento {
        let portafoglio = conto == "contanti" || conto == "satispay" ? conto : nil
        let tipo = c > 0 ? "entrata" : (portafoglio != nil ? "portafoglio" : "spesa")
        return Movimento(id: id, data: data, centesimi: c, descrizione: descrizione, categoria: categoria, conto: conto,
                         tipo: tipo, portafoglio: portafoglio, provvisorio: tipo == "spesa" && conto != "bper",
                         fonte: fonte, nota: nota, modificato: 1, dispositivo: "foto")
    }

    static let locali = [
        spesa("tel-1", "2027-01-12", -2400, "nexi", categoria: "ristoranti", nota: "Pizzeria"),
        spesa("tel-2", "2027-01-12", -1200, "contanti", categoria: "spesa-alimentare", nota: "Mercato"),
    ]

    static let riepilogo = Riepilogo(
        versione: 1, pc: "PC-PROVA", ora: Formato.millisecondi(adesso) - 3 * 3_600_000, oggi: "2027-01-12",
        mese: .init(mese: "2027-01", entrate: 210_000, entrateStimate: false, messiDaParte: 20_000, spese: 81_200,
                    speseFisse: 45_000, speseVariabili: 36_200, daPagare: 12_000, tiRestano: 96_800,
                    giorniRimasti: 20, alGiorno: 4_840),
        saldi: .init(conti: [
            .init(conto: "bper", nome: "Conto BPER", tipo: "conto", seguito: true, centesimi: 84_350),
            .init(conto: "nexi", nome: "Carta Nexi", tipo: "carta", seguito: true, centesimi: -7_299),
            .init(conto: "bpercredito", nome: "Credito BPER", tipo: "carta", seguito: false, centesimi: 0),
            .init(conto: "satispay", nome: "Satispay", tipo: "portafoglio", seguito: false, centesimi: 0),
            .init(conto: "contanti", nome: "Contanti", tipo: "portafoglio", seguito: true, centesimi: 8_000),
        ], totale: 85_051, qualcunoSeguito: true),
        daDividere: .init(contanti: 3_000, satispay: 0),
        ultime: [
            spesa("pc-1", "2027-01-11", -4_520, "nexi", categoria: "spesa-alimentare", descrizione: "SUPERMERCATO ESEMPIO", fonte: "sms"),
            spesa("pc-2", "2027-01-10", -250, "contanti", categoria: "ristoranti", descrizione: "Caffè"),
            spesa("pc-3", "2027-01-09", -3_990, "bper", categoria: "bollette", descrizione: "Bolletta luce", fonte: "manuale"),
            spesa("pc-4", "2027-01-02", 210_000, "bper", descrizione: "Entrata del mese", fonte: "manuale"),
        ],
        categorie: [
            .init(id: "spesa-alimentare", nome: "Spesa alimentare"), .init(id: "ristoranti", nome: "Ristoranti e bar"),
            .init(id: "bollette", nome: "Bollette"), .init(id: "casa", nome: "Casa"),
            .init(id: "auto", nome: "Auto e carburante"), .init(id: "trasporti", nome: "Trasporti"),
            .init(id: "salute", nome: "Salute"), .init(id: "abbigliamento", nome: "Abbigliamento"),
            .init(id: "svago", nome: "Svago e viaggi"), .init(id: "altro", nome: "Altro"),
        ],
        codice: nil)
}
#endif
