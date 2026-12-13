import XCTest
@testable import QuantoRestaCore

/// Come formato.js del PC.
final class EuroTests: XCTestCase {
    func testTesto() {
        XCTAssertEqual(Euro.testo(123_450), "1.234,50 €")
        XCTAssertEqual(Euro.testo(-81_200), "−812,00 €")
        XCTAssertEqual(Euro.testo(0), "0,00 €")
        XCTAssertEqual(Euro.testo(5), "0,05 €")
        XCTAssertEqual(Euro.testo(-1), "−0,01 €")
        XCTAssertEqual(Euro.testo(123_456_789), "1.234.567,89 €")
    }

    func testLeggi() {
        XCTAssertEqual(Euro.leggi("12,50"), 1250)
        XCTAssertEqual(Euro.leggi("1.234,56"), 123_456)
        XCTAssertEqual(Euro.leggi("12.5"), 1250)
        XCTAssertEqual(Euro.leggi("12"), 1200)
        XCTAssertEqual(Euro.leggi("1.234"), 123_400)
        XCTAssertEqual(Euro.leggi("€ 3,20"), 320)
        XCTAssertEqual(Euro.leggi(" 7,5 € "), 750)
        XCTAssertEqual(Euro.leggi("1 234,56"), 123_456)
    }

    func testNonImporti() {
        for t in ["", "0", "0,00", "abc", "12,345", "12 50", "-5", "1,2,3", "12,", ",5"] {
            XCTAssertNil(Euro.leggi(t), t)
        }
    }
}

final class MesiTests: XCTestCase {
    func testNomi() {
        XCTAssertEqual(Mesi.esteso("2027-01"), "Gennaio 2027")
        XCTAssertEqual(Mesi.esteso("2026-12"), "Dicembre 2026")
        XCTAssertEqual(Mesi.nome("2026-12"), "dicembre")
        XCTAssertEqual(Mesi.breve("2027-01-05"), "5 gen")
        XCTAssertEqual(Mesi.breve("2026-12-31"), "31 dic")
        XCTAssertEqual(Mesi.esteso("rotto"), "rotto")
    }

    func testAvvisoMeseVecchio() {
        XCTAssertEqual(Mesi.avvisoMeseVecchio("2026-12"), "Dati di dicembre: collegati al Wi-Fi di casa per il mese nuovo")
    }
}

final class CategorieTests: XCTestCase {
    func testLePiuUsatePerPrime() {
        let tutte = ["a", "b", "c", "d"].map { Riepilogo.Categoria(id: $0, nome: $0.uppercased()) }
        let ordinate = Categorie.ordinate(tutte, usate: ["c", "c", "b", nil, "x"])
        XCTAssertEqual(ordinate.map { $0.id }, ["c", "b", "a", "d"])
    }

    func testSenzaUsateRestaLOrdineDelPC() {
        let tutte = ["a", "b"].map { Riepilogo.Categoria(id: $0, nome: $0) }
        XCTAssertEqual(Categorie.ordinate(tutte, usate: []).map { $0.id }, ["a", "b"])
    }
}
