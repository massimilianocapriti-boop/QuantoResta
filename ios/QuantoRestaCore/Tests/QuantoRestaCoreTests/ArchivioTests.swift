import XCTest
@testable import QuantoRestaCore

final class ArchivioTests: XCTestCase {
    var file: URL!
    let roma = TimeZone(identifier: "Europe/Rome")!
    let sms = "Nexi: richiesta autorizzazione EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO 12345678 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"
    /// 2 000 000 secondi dopo il 1970: in millisecondi 2 000 000 000.
    let orologio: @Sendable () -> Date = { Date(timeIntervalSince1970: 2_000_000) }

    override func setUp() {
        file = FileManager.default.temporaryDirectory.appendingPathComponent("archivio-\(UUID().uuidString).json")
    }

    override func tearDown() {
        try? FileManager.default.removeItem(at: file)
        try? FileManager.default.removeItem(atPath: file.path + ".rotto")
    }

    func spesa(_ id: String, modificato: Int64 = 1000) -> Movimento {
        Movimento(id: id, data: "2027-01-20", centesimi: -500, conto: "contanti", tipo: "portafoglio",
                  portafoglio: "contanti", fonte: "iphone", modificato: modificato, dispositivo: "d")
    }

    func testDueAggiunteInsieme() async {
        let a = Archivio(file: file)
        let spese = (0..<50).map { spesa("s\($0)") }
        await withTaskGroup(of: Void.self) { gruppo in
            for m in spese { gruppo.addTask { await a.aggiungi(m) } }
        }
        let n = await a.coda().count
        XCTAssertEqual(n, 50)
        let riletto = Archivio(file: file)
        let n2 = await riletto.coda().count
        XCTAssertEqual(n2, 50)
        XCTAssertEqual(riletto.dispositivo, a.dispositivo)
        XCTAssertFalse(a.dispositivo.isEmpty)
    }

    func testStessoSMSDueVolte() async {
        let a = Archivio(file: file, fuso: roma)
        let primo = await a.aggiungiSMS(testo: sms, ricevuto: data(2027, 1, 5, 18, 31))
        let secondo = await a.aggiungiSMS(testo: sms + "\n", ricevuto: data(2027, 1, 5, 18, 32))
        guard case .spesa(let m) = primo else { return XCTFail("atteso una spesa: \(primo)") }
        XCTAssertEqual(secondo, .giaVisto)
        XCTAssertEqual(m.dispositivo, a.dispositivo)
        XCTAssertEqual(m.data, "2027-01-05")
        let coda = await a.coda()
        XCTAssertEqual(coda.map { $0.id }, [m.id])
    }

    func testSMSNonRiconosciutoVaInDaControllare() async {
        let a = Archivio(file: file)
        let esito = await a.aggiungiSMS(testo: "Ciao, ci vediamo alle 8", ricevuto: orologio())
        XCTAssertEqual(esito, .daControllare("Ciao, ci vediamo alle 8"))
        let voci = await a.daControllare()
        XCTAssertEqual(voci.count, 1)
        XCTAssertEqual(voci.first?.testo, "Ciao, ci vediamo alle 8")
        XCTAssertNil(voci.first?.movimento)
        let coda = await a.coda()
        XCTAssertTrue(coda.isEmpty)
        let ancora = await a.aggiungiSMS(testo: "Ciao, ci vediamo alle 8", ricevuto: orologio())
        XCTAssertEqual(ancora, .giaVisto)
    }

    func testTogliVoce() async {
        let a = Archivio(file: file)
        _ = await a.aggiungiSMS(testo: "Ciao", ricevuto: orologio())
        _ = await a.aggiungiSMS(testo: "Buongiorno", ricevuto: orologio())
        let voci = await a.daControllare()
        await a.togliVoce(id: voci[0].id)
        let restano = await Archivio(file: file).daControllare()
        XCTAssertEqual(restano.map { $0.testo }, ["Buongiorno"])
    }

    func testConfermataEsceDallaCoda() async {
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        await a.aggiungi(spesa("b"))
        await a.segnaPartite(ids: ["a", "b"])
        await a.conferma(ids: ["a"])
        let coda = await a.coda()
        XCTAssertEqual(coda.map { $0.id }, ["b"])
    }

    func testModificataDopoLaPartenzaRestaInCoda() async {
        let a = Archivio(file: file, adesso: orologio)
        await a.aggiungi(spesa("a"))
        await a.segnaPartite(ids: ["a"])
        var nuova = spesa("a")
        nuova.centesimi = -700
        let fatto = await a.modifica(nuova)
        XCTAssertTrue(fatto)
        await a.conferma(ids: ["a"]) // la conferma era per la versione partita prima
        let coda = await a.coda()
        XCTAssertEqual(coda.first?.centesimi, -700)
        XCTAssertEqual(coda.first?.modificato, 2_000_000_000 + 300_001, "vale più del salvataggio del PC")
    }

    func testModificaDiUnaSpesaCheNonCe() async {
        let a = Archivio(file: file)
        let fatto = await a.modifica(spesa("nessuna"))
        XCTAssertFalse(fatto)
        let coda = await a.coda()
        XCTAssertTrue(coda.isEmpty)
    }

    func testRifiutataVaInDaControllare() async {
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        await a.segnaPartite(ids: ["a"])
        await a.rifiuta([Rifiuto(id: "a", errore: "Questa spesa si cambia solo dal PC")])
        let coda = await a.coda()
        XCTAssertTrue(coda.isEmpty, "non riparte")
        let voci = await Archivio(file: file).daControllare()
        XCTAssertEqual(voci.count, 1)
        XCTAssertEqual(voci.first?.movimento?.id, "a")
        XCTAssertEqual(voci.first?.errore, "Questa spesa si cambia solo dal PC")
    }

    func testEliminaUnaSpesaGiaPartita() async {
        let a = Archivio(file: file, adesso: orologio)
        await a.aggiungi(spesa("a"))
        await a.segnaPartite(ids: ["a"])
        await a.elimina(id: "a")
        let coda = await a.coda()
        XCTAssertEqual(coda.count, 1)
        XCTAssertEqual(coda.first?.eliminato, true)
        XCTAssertEqual(coda.first?.modificato, 2_000_000_000 + 300_001)
    }

    func testEliminaUnaSpesaMaiPartita() async {
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        await a.elimina(id: "a")
        let coda = await a.coda()
        XCTAssertTrue(coda.isEmpty)
    }

    func testIlRiepilogoSiSalva() async throws {
        let r = try JSONDecoder().decode(Riepilogo.self, from: Data(contentsOf: fileComune("riepilogo.json")))
        let a = Archivio(file: file)
        await a.salvaRiepilogo(r)
        let letto = await Archivio(file: file).riepilogo()
        XCTAssertEqual(letto, r)
    }

    func testIlContatoreCresceSempre() async {
        let a = Archivio(file: file)
        let uno = await a.prossimoContatore()
        let due = await a.prossimoContatore()
        let tre = await Archivio(file: file).prossimoContatore()
        XCTAssertEqual([uno, due, tre], [1, 2, 3])
    }

    func testUnFileRovinatoNonBlocca() async throws {
        try Data("{rotto".utf8).write(to: file)
        let a = Archivio(file: file)
        let coda = await a.coda()
        XCTAssertTrue(coda.isEmpty)
        XCTAssertTrue(FileManager.default.fileExists(atPath: file.path + ".rotto"), "il file rovinato si mette da parte")
    }

    // MARK: dalla revisione finale

    func testFileCheNonSiLeggeNonSiSovrascrive() async throws {
        let vecchio = Archivio(file: file)
        await vecchio.aggiungi(spesa("a"))
        let dati = try Data(contentsOf: file)
        // Il file c'è ma non si legge (come prima del primo sblocco): al suo posto una cartella.
        try FileManager.default.removeItem(at: file)
        try FileManager.default.createDirectory(at: file, withIntermediateDirectories: false)
        let a = Archivio(file: file)
        await a.aggiungi(spesa("b"))
        var cartella: ObjCBool = false
        XCTAssertTrue(FileManager.default.fileExists(atPath: file.path, isDirectory: &cartella))
        XCTAssertTrue(cartella.boolValue, "il file che non si legge non si sovrascrive")
        // Il file torna leggibile: restano le spese di prima e quelle nuove.
        try FileManager.default.removeItem(at: file)
        try dati.write(to: file)
        await a.aggiungi(spesa("c"))
        let coda = await a.coda()
        XCTAssertEqual(Set(coda.map { $0.id }), ["a", "b", "c"])
        let riletta = await Archivio(file: file).coda()
        XCTAssertEqual(Set(riletta.map { $0.id }), ["a", "b", "c"])
    }

    func testPreparaInvio() async {
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        let (coda, contatore) = await a.preparaInvio()
        XCTAssertEqual(coda.map { $0.id }, ["a"])
        XCTAssertEqual(contatore, 1)
        // Cambiata dopo la partenza: la conferma della versione vecchia non la toglie.
        var cambiata = spesa("a")
        cambiata.centesimi = -700
        let ok = await a.modifica(cambiata)
        XCTAssertTrue(ok)
        await a.conferma(ids: ["a"])
        let resta = await a.coda()
        XCTAssertEqual(resta.map { $0.centesimi }, [-700])
        let (_, secondo) = await Archivio(file: file).preparaInvio()
        XCTAssertEqual(secondo, 2)
    }

    func testRifiutoDiUnaVersioneGiaCorretta() async {
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        _ = await a.preparaInvio()
        var corretta = spesa("a")
        corretta.data = "2027-01-21"
        _ = await a.modifica(corretta)
        await a.rifiuta([Rifiuto(id: "a", errore: "Dati non validi: data sbagliata")])
        let coda = await a.coda()
        XCTAssertEqual(coda.map { $0.data }, ["2027-01-21"], "la versione corretta riparte")
        let voci = await a.daControllare()
        XCTAssertTrue(voci.isEmpty)
    }

    func testEliminaDiUnaSpesaGiaSulPC() async {
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        _ = await a.preparaInvio()
        await a.conferma(ids: ["a"])
        let tolta = await a.elimina(id: "a")
        XCTAssertFalse(tolta, "già sul PC: il telefono non la può togliere")
        await a.aggiungi(spesa("b"))
        let tolta2 = await a.elimina(id: "b")
        XCTAssertTrue(tolta2)
    }

    func testRiepilogoConCodice() async throws {
        var r = try JSONDecoder().decode(Riepilogo.self, from: Data(contentsOf: fileComune("riepilogo.json")))
        r.codice = Riepilogo.Codice(sale: "AQ4bKDVCT1xpdoOQnaq3xA==", iterazioni: 1000,
                                    verifica: "m6pXkn6dACiXrWuNJ82CR7pw6eFDomJ0qXSGrJPddJw=")
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        await a.salvaRiepilogo(r)
        let salvato = await a.riepilogo()
        XCTAssertNotNil(salvato)
        XCTAssertNil(salvato?.codice, "la verifica del codice va nel portachiavi, non nel file")
        let testo = String(decoding: try Data(contentsOf: file), as: UTF8.self)
        XCTAssertFalse(testo.contains("m6pXkn6dACiXrWuNJ82CR7pw6eFDomJ0qXSGrJPddJw="))
        let protetto = await Archivio(file: file).riepilogoProtetto()
        XCTAssertTrue(protetto, "si ricorda che quelle cifre stanno dietro il codice")
        await a.dimenticaRiepilogo()
        let dopo = await a.riepilogo()
        XCTAssertNil(dopo)
        let ancora = await a.riepilogoProtetto()
        XCTAssertFalse(ancora)
        let coda = await a.coda()
        XCTAssertEqual(coda.count, 1, "le spese del telefono restano")
    }
}
