import XCTest
@testable import QuantoRestaCore

final class VersioneTests: XCTestCase {
    func testVersioneUgualeAlPC() {
        XCTAssertEqual(Versione.formato, 1)
        XCTAssertEqual(Versione.etichettaBusta, "quantoresta-v1")
    }
}
