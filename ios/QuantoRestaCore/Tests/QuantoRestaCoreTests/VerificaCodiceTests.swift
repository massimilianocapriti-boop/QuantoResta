import XCTest
@testable import QuantoRestaCore

final class VerificaCodiceTests: XCTestCase {
    struct FileCodice: Decodable { let codice: String; let sale: String; let iterazioni: Int; let verifica: String }

    func comune() throws -> FileCodice {
        try JSONDecoder().decode(FileCodice.self, from: Data(contentsOf: fileComune("codice.json")))
    }

    func testCodiceGiusto() throws {
        let f = try comune()
        XCTAssertTrue(VerificaCodice.giusto(f.codice, sale: try XCTUnwrap(Data(base64Encoded: f.sale)),
                                            iterazioni: f.iterazioni, verifica: try XCTUnwrap(Data(base64Encoded: f.verifica))))
    }

    func testCodiceSbagliato() throws {
        let f = try comune()
        let sale = try XCTUnwrap(Data(base64Encoded: f.sale)), verifica = try XCTUnwrap(Data(base64Encoded: f.verifica))
        XCTAssertFalse(VerificaCodice.giusto("123457", sale: sale, iterazioni: f.iterazioni, verifica: verifica))
        XCTAssertFalse(VerificaCodice.giusto("", sale: sale, iterazioni: f.iterazioni, verifica: verifica))
        XCTAssertFalse(VerificaCodice.giusto(f.codice, sale: sale, iterazioni: f.iterazioni, verifica: Data()))
    }

    /// RFC 7914 § 11: PBKDF2-HMAC-SHA256("passwd", "salt", 1).
    func testPBKDF2ComeLoStandard() {
        let atteso = "55ac046e56e3089fec1691c22544b605f94185216dde0465e68b9d57c20dacbc49ca9cccf179b645991664b39d77ef317c71b845b1e30bd509112041d3a19783"
        let m = VerificaCodice.pbkdf2(Data("passwd".utf8), sale: Data("salt".utf8), iterazioni: 1, lunghezza: 64)
        XCTAssertEqual(m.map { String(format: "%02x", $0) }.joined(), atteso)
    }
}

final class AttesaTests: XCTestCase {
    func testAttesaComeSulPC() {
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 0), 0)
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 4), 0)
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 5), 60)
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 6), 120)
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 9), 960)
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 12), 1800)
        XCTAssertEqual(Attesa.secondi(sbagliatiDiFila: 500), 1800)
    }
}
