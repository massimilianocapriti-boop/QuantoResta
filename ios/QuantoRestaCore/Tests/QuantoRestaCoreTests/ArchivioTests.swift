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
}
