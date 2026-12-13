import XCTest
@testable import QuantoRestaCore

final class DatiCollegamentoTests: XCTestCase {
    let chiave32 = Data((0..<32).map { UInt8($0) }).base64EncodedString()

    func qr(v: Int = 1, k: String? = nil, porta: Int = 47818) -> String {
        #"{"v":\#(v),"pc":"PC-PROVA","id":"pc-123","ip":["192.168.1.20","10.0.0.5"],"porta":\#(porta),"k":"\#(k ?? chiave32)"}"#
    }

    func testUnQRSiLegge() throws {
        let d = try XCTUnwrap(DatiCollegamento.leggi(qr: qr()))
        XCTAssertEqual(d.pc, "PC-PROVA")
        XCTAssertEqual(d.id, "pc-123")
        XCTAssertEqual(d.ip, ["192.168.1.20", "10.0.0.5"])
        XCTAssertEqual(d.porta, 47818)
        XCTAssertEqual(d.k, chiave32)
        XCTAssertEqual(d.chiave.bitCount, 256)
    }

    func testQRSbagliati() {
        let chiave31 = Data(count: 31).base64EncodedString()
        XCTAssertNil(DatiCollegamento.leggi(qr: qr(k: chiave31)))
        XCTAssertNil(DatiCollegamento.leggi(qr: qr(k: "non base64!")))
        XCTAssertNil(DatiCollegamento.leggi(qr: qr(v: 2)))
        XCTAssertNil(DatiCollegamento.leggi(qr: qr(porta: 0)))
        XCTAssertNil(DatiCollegamento.leggi(qr: "https://esempio.it"))
        XCTAssertNil(DatiCollegamento.leggi(qr: ""))
    }

    func testSiSalvaESiRilegge() throws {
        let d = try XCTUnwrap(DatiCollegamento.leggi(qr: qr()))
        let indietro = try JSONDecoder().decode(DatiCollegamento.self, from: JSONEncoder().encode(d))
        XCTAssertEqual(indietro, d)
    }
}
