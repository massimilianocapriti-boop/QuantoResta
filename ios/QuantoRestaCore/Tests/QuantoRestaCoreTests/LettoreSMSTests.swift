import XCTest
import Crypto
@testable import QuantoRestaCore

final class LettoreSMSTests: XCTestCase {
    let roma = TimeZone(identifier: "Europe/Rome")!
    let esempio = "Nexi: richiesta autorizzazione EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO 12345678 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"

    func leggi(_ testo: String, _ ricevuto: Date) -> EsitoSMS {
        LettoreSMS.leggi(testo, ricevuto: ricevuto, fuso: roma, dispositivo: "iphone-prova", id: "id-prova")
    }

    func spesa(_ e: EsitoSMS, file: StaticString = #filePath, line: UInt = #line) -> Movimento? {
        if case .spesa(let m) = e { return m }
        XCTFail("atteso una spesa, ottenuto \(e)", file: file, line: line)
        return nil
    }

    func testEsempioDiventaSpesa() throws {
        let m = try XCTUnwrap(spesa(leggi(esempio, data(2027, 1, 5, 18, 31))))
        XCTAssertEqual(m.id, "id-prova")
        XCTAssertEqual(m.centesimi, -1234)
        XCTAssertEqual(m.data, "2027-01-05")
        XCTAssertEqual(m.descrizione, "NEGOZIO ESEMPIO · CITTA")
        XCTAssertEqual(m.esercente, "NEGOZIO ESEMPIO")
        XCTAssertEqual(m.conto, "nexi")
        XCTAssertEqual(m.tipo, "spesa")
        XCTAssertTrue(m.provvisorio)
        XCTAssertEqual(m.fonte, "sms")
        XCTAssertNil(m.categoria)
        XCTAssertNil(m.portafoglio)
        XCTAssertEqual(m.dispositivo, "iphone-prova")
        XCTAssertFalse(m.eliminato)
        let impronta = SHA256.hash(data: Data(esempio.utf8)).map { String(format: "%02x", $0) }.joined()
        XCTAssertEqual(m.chiave, impronta)
    }

    func testChiaveSenzaSpaziInTestaEInCoda() throws {
        let a = try XCTUnwrap(spesa(leggi(esempio, data(2027, 1, 5))))
        let b = try XCTUnwrap(spesa(leggi("  \n" + esempio + "\n ", data(2027, 1, 5))))
        XCTAssertEqual(a.chiave, b.chiave)
        XCTAssertEqual(LettoreSMS.chiave("  " + esempio + "\n"), a.chiave)
    }

    func testOnline() throws {
        let t = "Nexi: richiesta autorizzazione EUR 6.50 05/01 14.06 - Sito.it - www.sito - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"
        let m = try XCTUnwrap(spesa(leggi(t, data(2027, 1, 5, 15))))
        XCTAssertEqual(m.descrizione, "Sito.it · www.sito")
        XCTAssertEqual(m.esercente, "Sito.it")
        XCTAssertEqual(m.centesimi, -650)
    }

    func testPaypal() throws {
        let t = "Nexi: richiesta autorizzazione EUR 9.99 05/01 10.15 - PAYPAL *NEGOZIO 00412345 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"
        let m = try XCTUnwrap(spesa(leggi(t, data(2027, 1, 5, 11))))
        XCTAssertEqual(m.esercente, "PAYPAL *NEGOZIO")
        XCTAssertEqual(m.descrizione, "PAYPAL *NEGOZIO · CITTA")
    }

    func testImportiConLeMigliaia() throws {
        for importo in ["1234.56", "1,234.56", "1.234,56"] {
            let t = esempio.replacingOccurrences(of: "12.34", with: importo)
            let m = try XCTUnwrap(spesa(leggi(t, data(2027, 1, 5, 19))), importo)
            XCTAssertEqual(m.centesimi, -123456, importo)
        }
        let intero = try XCTUnwrap(spesa(leggi(esempio.replacingOccurrences(of: "12.34", with: "15"), data(2027, 1, 5, 19))))
        XCTAssertEqual(intero.centesimi, -1500)
    }

    func testAnnoPrimaACapodanno() throws {
        let t = esempio.replacingOccurrences(of: "05/01 18.30", with: "31/12 23.50")
        let m = try XCTUnwrap(spesa(leggi(t, data(2027, 1, 1, 0, 5))))
        XCTAssertEqual(m.data, "2026-12-31")
    }

    func testAltriSMSDaControllare() {
        let negata = "Nexi: operazione negata EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"
        for t in [negata, "Ciao, ci vediamo alle 8", esempio.replacingOccurrences(of: "12.34", with: "0.00"),
                  esempio.replacingOccurrences(of: "05/01", with: "31/02")] {
            if case .daControllare(let testo) = leggi(t, data(2027, 1, 5, 19)) {
                XCTAssertEqual(testo, t.replacingOccurrences(of: "Carta 0000", with: "Carta ••••"))
            } else {
                XCTFail("doveva essere da controllare: \(t)")
            }
        }
    }

    func testSMSDaControllareSenzaCifreDellaCarta() {
        let t = "Nexi: operazione negata EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO - verifica le spese della tua Carta 9876 su nexi.it o App Nexi Pay"
        guard case .daControllare(let testo) = leggi(t, data(2027, 1, 5, 19)) else { return XCTFail("doveva essere da controllare") }
        XCTAssertFalse(testo.contains("9876"), "le ultime cifre della carta non si salvano")
        XCTAssertTrue(testo.contains("Carta ••••"))
    }

    func testNienteCifreDellaCarta() throws {
        // Solo i campi di testo: un numero come `modificato` può contenere "0000" per caso.
        let m = try XCTUnwrap(spesa(leggi(esempio, data(2027, 1, 5, 19))))
        for testo in [m.id, m.data, m.descrizione, m.esercente, m.categoria, m.conto, m.tipo, m.portafoglio,
                      m.fonte, m.chiave, m.nota, m.dispositivo].compactMap({ $0 }) {
            XCTAssertFalse(testo.contains("Carta"), testo)
            XCTAssertFalse(testo.contains("0000"), testo)
            XCTAssertFalse(testo.contains("nexi.it"), testo)
        }
    }
}
