import XCTest
@testable import QuantoRestaCore

/// La busta esterna come la legge il PC.
private struct RichiestaLetta: Decodable {
    let dispositivo: String
    let ora: Int64
    let contatore: Int
    let richiesta: Corpo
    struct Corpo: Decodable {
        let movimenti: [Movimento]
        let riepilogo: Bool
    }
}

final class SincronizzatoreTests: XCTestCase {
    func spesa(_ id: String) -> Movimento {
        Movimento(id: id, data: "2027-01-20", centesimi: -500, conto: "nexi", tipo: "spesa", provvisorio: true,
                  fonte: "iphone", modificato: 1000, dispositivo: "tel-1")
    }

    func testLaRichiestaContieneLaCodaEIlRiepilogo() throws {
        let dati = Sincronizzatore().richiesta(coda: [spesa("a"), spesa("b")], dispositivo: "tel-1", contatore: 7,
                                               ora: Date(timeIntervalSince1970: 1_800_000_000))
        let r = try JSONDecoder().decode(RichiestaLetta.self, from: dati)
        XCTAssertEqual(r.dispositivo, "tel-1")
        XCTAssertEqual(r.contatore, 7)
        XCTAssertEqual(r.ora, 1_800_000_000_000)
        XCTAssertEqual(r.richiesta.movimenti.map { $0.id }, ["a", "b"])
        XCTAssertTrue(r.richiesta.riepilogo)
    }

    func testRispostaConUnAltroContatore() {
        let testo = Data(#"{"contatore":8,"ora":1,"risposta":{"ricevuti":[],"rifiutati":[]}}"#.utf8)
        XCTAssertNil(Sincronizzatore().leggiRisposta(testo, contatore: 7))
        XCTAssertNotNil(Sincronizzatore().leggiRisposta(testo, contatore: 8))
        XCTAssertNil(Sincronizzatore().leggiRisposta(Data("non json".utf8), contatore: 8))
    }

    func testRispostaCompleta() throws {
        let riepilogo = String(decoding: try Data(contentsOf: fileComune("riepilogo.json")), as: UTF8.self)
        let testo = #"{"contatore":3,"ora":1,"risposta":{"ricevuti":["a","b"],"rifiutati":[{"id":"c","errore":"Manca l'identificativo"}],"riepilogo":"#
            + riepilogo + "}}"
        let r = try XCTUnwrap(Sincronizzatore().leggiRisposta(Data(testo.utf8), contatore: 3))
        XCTAssertEqual(r.ricevuti, ["a", "b"])
        XCTAssertEqual(r.rifiutati, [Rifiuto(id: "c", errore: "Manca l'identificativo")])
        XCTAssertEqual(r.riepilogo?.pc, "PC-PROVA")
    }

    func testTreRifiutiDiFila() {
        var s = Sincronizzatore()
        s.registraRifiuto()
        s.registraRifiuto()
        XCTAssertNil(s.messaggio)
        s.registraRifiuto()
        XCTAssertEqual(s.messaggio, "Il PC non accetta il telefono: controlla l'ora o ricollega")
        s.registraSuccesso()
        XCTAssertNil(s.messaggio)
    }

    func testRifiutiRipresiDopoIlRiavvio() {
        var s = Sincronizzatore(rifiutiDiFila: 2)
        XCTAssertNil(s.messaggio)
        s.registraRifiuto()
        XCTAssertEqual(s.messaggio, Sincronizzatore.messaggioRifiuti)
    }

    func testRicollegaTieneLaCoda() async throws {
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("archivio-\(UUID().uuidString).json")
        defer { try? FileManager.default.removeItem(at: file) }
        func qr(_ byte: UInt8) -> String {
            let k = Data(repeating: byte, count: 32).base64EncodedString()
            return #"{"v":1,"pc":"PC-PROVA","id":"pc-123","ip":["192.168.1.20"],"porta":47818,"k":"\#(k)"}"#
        }
        let vecchio = try XCTUnwrap(DatiCollegamento.leggi(qr: qr(1)))
        let a = Archivio(file: file)
        await a.aggiungi(spesa("a"))
        await a.segnaPartite(ids: ["a"])
        // L'utente ricollega il PC: chiave nuova, la coda resta.
        let nuovo = try XCTUnwrap(DatiCollegamento.leggi(qr: qr(2)))
        let coda = await Archivio(file: file).coda()
        let contatore = await a.prossimoContatore()
        let testo = Sincronizzatore().richiesta(coda: coda, dispositivo: a.dispositivo, contatore: contatore, ora: Date())
        let busta = try Busta.chiudi(testo, chiave: nuovo.chiave)
        XCTAssertNil(Busta.apri(busta, chiave: vecchio.chiave))
        let aperta = try XCTUnwrap(Busta.apri(busta, chiave: nuovo.chiave))
        XCTAssertEqual(try JSONDecoder().decode(RichiestaLetta.self, from: aperta).richiesta.movimenti.map { $0.id }, ["a"])
    }
}
