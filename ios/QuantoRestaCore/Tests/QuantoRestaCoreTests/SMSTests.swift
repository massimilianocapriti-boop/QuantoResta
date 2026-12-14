import XCTest
@testable import QuantoRestaCore

/// L'azione "Segna spesa da SMS" dei Comandi rapidi.
final class SMSTests: XCTestCase {
    let roma = TimeZone(identifier: "Europe/Rome")!
    let sms = "Nexi: richiesta autorizzazione EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO 12345678 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"

    func testRisposta() throws {
        let esito = LettoreSMS.leggi(sms, ricevuto: data(2027, 1, 5, 18, 31), fuso: roma, dispositivo: "d", id: "i")
        XCTAssertEqual(LettoreSMS.risposta(esito), "Spesa segnata: 12,34 € NEGOZIO ESEMPIO")
        XCTAssertEqual(LettoreSMS.risposta(.daControllare("Ciao")), "SMS da controllare")
        XCTAssertEqual(LettoreSMS.risposta(.giaVisto), "SMS già segnato")
    }

    /// L'azione gira anche con l'app bloccata: non chiede il codice e non legge il riepilogo.
    func testSMSDuranteBlocco() async throws {
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("archivio-\(UUID().uuidString).json")
        defer { try? FileManager.default.removeItem(at: file) }
        let a = Archivio(file: file, fuso: roma)
        let primo = await a.aggiungiSMS(testo: sms, ricevuto: data(2027, 1, 5, 18, 31))
        guard case .spesa = primo else { return XCTFail("senza riepilogo: \(primo)") }

        var r = try JSONDecoder().decode(Riepilogo.self, from: Data(contentsOf: fileComune("riepilogo.json")))
        r.codice = Riepilogo.Codice(sale: "AQ4bKDVCT1xpdoOQnaq3xA==", iterazioni: 1000,
                                    verifica: "m6pXkn6dACiXrWuNJ82CR7pw6eFDomJ0qXSGrJPddJw=")
        await a.salvaRiepilogo(r)
        let secondo = await a.aggiungiSMS(testo: sms.replacingOccurrences(of: "12.34", with: "5.00"), ricevuto: data(2027, 1, 5, 19))
        guard case .spesa = secondo else { return XCTFail("con il codice nel riepilogo: \(secondo)") }
        let letto = await a.riepilogo()
        var atteso = r
        atteso.codice = nil // la verifica del codice va nel portachiavi
        XCTAssertEqual(letto, atteso, "il riepilogo non si tocca")
        let coda = await a.coda()
        XCTAssertEqual(coda.count, 2)
    }
}
