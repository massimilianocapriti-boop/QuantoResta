import XCTest
@testable import QuantoRestaCore

final class RiepilogoTests: XCTestCase {
    func testIlFileComuneSiLegge() throws {
        let dati = try Data(contentsOf: fileComune("riepilogo.json"))
        let r = try JSONDecoder().decode(Riepilogo.self, from: dati)
        struct SoloMese: Decodable { let tiRestano: Int64 }
        struct SoloTiRestano: Decodable { let mese: SoloMese }
        let atteso = try JSONDecoder().decode(SoloTiRestano.self, from: dati).mese.tiRestano
        XCTAssertEqual(r.mese.tiRestano, atteso)
        XCTAssertEqual(r.versione, 1)
        XCTAssertEqual(r.pc, "PC-PROVA")
        XCTAssertEqual(r.oggi, "2027-01-15")
        XCTAssertLessThanOrEqual(r.ultime.count, 30)
        XCTAssertFalse(r.ultime.isEmpty)
        XCTAssertEqual(r.saldi.conti.first?.conto, "bper")
        XCTAssertEqual(r.daDividere.contanti, 3000)
        XCTAssertEqual(r.categorie.first?.id, "spesa-alimentare")
        XCTAssertNil(r.codice)
    }

    func testMovimentoOmetteINil() throws {
        let m = Movimento(id: "a", data: "2027-01-05", centesimi: -100, conto: "contanti", tipo: "portafoglio",
                          portafoglio: "contanti", fonte: "iphone", modificato: 5, dispositivo: "d")
        let testo = String(decoding: try JSONEncoder().encode(m), as: UTF8.self)
        XCTAssertFalse(testo.contains("categoria"), testo)
        XCTAssertFalse(testo.contains("null"), testo)
        let indietro = try JSONDecoder().decode(Movimento.self, from: Data(testo.utf8))
        XCTAssertEqual(indietro, m)
    }
}
