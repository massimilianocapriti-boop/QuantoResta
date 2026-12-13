import XCTest
@testable import QuantoRestaCore

final class OrdineIndirizziTests: XCTestCase {
    /// L'indirizzo del PC cambia (DHCP, riavvio della rete): prima l'ultimo che ha funzionato,
    /// poi quelli trovati con Bonjour, poi quelli del QR, senza doppioni.
    func testOrdineIndirizzi() {
        XCTAssertEqual(
            OrdineIndirizzi.ordine(ultimo: "192.168.1.20", bonjour: ["192.168.1.30", "192.168.1.20"], qr: ["192.168.1.20", "10.0.0.5"]),
            ["192.168.1.20", "192.168.1.30", "10.0.0.5"])
    }

    func testSenzaUltimoNeBonjour() {
        XCTAssertEqual(OrdineIndirizzi.ordine(ultimo: nil, bonjour: [], qr: ["192.168.1.20", "10.0.0.5"]),
                       ["192.168.1.20", "10.0.0.5"])
    }

    func testIndirizziVuotiSaltati() {
        XCTAssertEqual(OrdineIndirizzi.ordine(ultimo: "", bonjour: [" ", "pc.local"], qr: []), ["pc.local"])
    }
}
