import XCTest
import Crypto
@testable import QuantoRestaCore

final class BustaTests: XCTestCase {
    struct FileBusta: Decodable { let chiave: String; let nonce: String; let testo: String; let busta: String }

    func comune() throws -> FileBusta {
        try JSONDecoder().decode(FileBusta.self, from: Data(contentsOf: fileComune("busta.json")))
    }

    func testIlFileComuneUgualeAlPC() throws {
        let f = try comune()
        let chiave = SymmetricKey(data: try XCTUnwrap(Data(base64Encoded: f.chiave)))
        let nonce = try XCTUnwrap(Data(base64Encoded: f.nonce))
        let busta = try XCTUnwrap(Data(base64Encoded: f.busta))
        XCTAssertEqual(try Busta.chiudi(Data(f.testo.utf8), chiave: chiave, nonce: nonce), busta)
        XCTAssertEqual(Busta.apri(busta, chiave: chiave), Data(f.testo.utf8))
    }

    func testBustaToccata() throws {
        let f = try comune()
        let chiave = SymmetricKey(data: try XCTUnwrap(Data(base64Encoded: f.chiave)))
        var busta = try XCTUnwrap(Data(base64Encoded: f.busta))
        busta[20] ^= 0x01
        XCTAssertNil(Busta.apri(busta, chiave: chiave))
    }

    func testChiaveSbagliata() throws {
        let f = try comune()
        let busta = try XCTUnwrap(Data(base64Encoded: f.busta))
        XCTAssertNil(Busta.apri(busta, chiave: SymmetricKey(size: .bits256)))
    }

    func testBustaCorta() {
        XCTAssertNil(Busta.apri(Data(count: 27), chiave: SymmetricKey(size: .bits256)))
        XCTAssertNil(Busta.apri(Data(), chiave: SymmetricKey(size: .bits256)))
    }

    func testNonceSempreNuovo() throws {
        let chiave = SymmetricKey(size: .bits256)
        let a = try Busta.chiudi(Data("ciao".utf8), chiave: chiave)
        let b = try Busta.chiudi(Data("ciao".utf8), chiave: chiave)
        XCTAssertNotEqual(a.prefix(12), b.prefix(12))
        XCTAssertEqual(a.count, 12 + 4 + 16)
        XCTAssertEqual(Busta.apri(a, chiave: chiave), Data("ciao".utf8))
        XCTAssertEqual(Busta.apri(b, chiave: chiave), Data("ciao".utf8))
    }
}
