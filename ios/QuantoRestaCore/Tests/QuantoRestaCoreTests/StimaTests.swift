import XCTest
@testable import QuantoRestaCore

final class StimaTests: XCTestCase {
    /// Gennaio 2027, oggi il 22: restano 10 giorni. Nexi e contanti seguiti, Satispay no.
    func riepilogo(tiRestano: Int64 = 100_000, daDividereContanti: Int64 = 0, ultime: [Movimento] = []) -> Riepilogo {
        Riepilogo(
            versione: 1, pc: "PC-PROVA", ora: 0, oggi: "2027-01-22",
            mese: .init(mese: "2027-01", entrate: 200_000, entrateStimate: false, messiDaParte: 0, spese: 100_000,
                        speseFisse: 0, speseVariabili: 100_000, daPagare: 0, tiRestano: tiRestano, giorniRimasti: 10,
                        alGiorno: tiRestano / 10),
            saldi: .init(conti: [
                .init(conto: "bper", nome: "Conto BPER", tipo: "conto", seguito: true, centesimi: 50_000),
                .init(conto: "nexi", nome: "Carta Nexi", tipo: "carta", seguito: true, centesimi: -5_000),
                .init(conto: "satispay", nome: "Satispay", tipo: "portafoglio", seguito: false, centesimi: 0),
                .init(conto: "contanti", nome: "Contanti", tipo: "portafoglio", seguito: true, centesimi: 3_000)
            ], totale: 48_000, qualcunoSeguito: true),
            daDividere: .init(contanti: daDividereContanti, satispay: 0),
            ultime: ultime, categorie: [.init(id: "spesa-alimentare", nome: "Spesa alimentare")], codice: nil)
    }

    func carta(_ id: String, _ c: Int64, conto: String = "nexi", data: String = "2027-01-20") -> Movimento {
        Movimento(id: id, data: data, centesimi: c, conto: conto, tipo: "spesa", provvisorio: true, fonte: "iphone", modificato: 1, dispositivo: "d")
    }

    func contanti(_ id: String, _ c: Int64, data: String = "2027-01-20", modificato: Int64 = 1) -> Movimento {
        Movimento(id: id, data: data, centesimi: c, conto: "contanti", tipo: "portafoglio", portafoglio: "contanti",
                  fonte: "iphone", modificato: modificato, dispositivo: "d")
    }

    func conto(_ s: Stima, _ id: String) -> Riepilogo.Conto { s.conti.first { $0.conto == id }! }

    func testSpesaConLaCarta() {
        let s = Calcolatore.stima(riepilogo(), locali: [carta("a", -1000)], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 99_000)
        XCTAssertEqual(s.spese, 101_000)
        XCTAssertEqual(conto(s, "nexi").centesimi, -6_000)
        XCTAssertEqual(s.totale, 47_000)
        XCTAssertEqual(s.daMandare, 1)
    }

    func testContantiDentroIlDaDividere() {
        let s = Calcolatore.stima(riepilogo(daDividereContanti: 3000), locali: [contanti("a", -2000)], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 100_000)
        XCTAssertEqual(s.spese, 100_000)
        XCTAssertEqual(conto(s, "contanti").centesimi, 1_000)
    }

    func testContantiOltreIlDaDividere() {
        let s = Calcolatore.stima(riepilogo(daDividereContanti: 3000), locali: [contanti("a", -5000)], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 98_000)
        XCTAssertEqual(s.spese, 102_000)
    }

    func testDueSpeseInContanti() {
        let s = Calcolatore.stima(riepilogo(daDividereContanti: 3000),
                                  locali: [contanti("b", -2000, data: "2027-01-21"), contanti("a", -2000, data: "2027-01-20")],
                                  oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 99_000, "la seconda spesa toglie solo i 10 € che avanzano")
    }

    func testEntrata() {
        let e = Movimento(id: "e", data: "2027-01-20", centesimi: 10_000, conto: "bper", tipo: "entrata", fonte: "iphone", modificato: 1, dispositivo: "d")
        let s = Calcolatore.stima(riepilogo(), locali: [e], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 110_000)
        XCTAssertEqual(conto(s, "bper").centesimi, 60_000)
        XCTAssertEqual(s.spese, 100_000)
    }

    func testContoNonSeguito() {
        let sat = Movimento(id: "s", data: "2027-01-20", centesimi: -700, conto: "satispay", tipo: "portafoglio", portafoglio: "satispay",
                            fonte: "iphone", modificato: 1, dispositivo: "d")
        let s = Calcolatore.stima(riepilogo(), locali: [sat], oggi: "2027-01-22")
        XCTAssertFalse(conto(s, "satispay").seguito)
        XCTAssertEqual(conto(s, "satispay").centesimi, 0)
        XCTAssertEqual(s.totale, 48_000)
        XCTAssertEqual(s.tiRestano, 99_300)
    }

    func testGiaNelRiepilogoIgnorato() {
        let m = carta("a", -1000)
        let s = Calcolatore.stima(riepilogo(ultime: [m]), locali: [m], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 100_000)
        XCTAssertEqual(s.daMandare, 0)
    }

    func testEliminataIgnorata() {
        var m = carta("a", -1000)
        m.eliminato = true
        let s = Calcolatore.stima(riepilogo(), locali: [m], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, 100_000)
        XCTAssertEqual(s.daMandare, 0)
    }

    func testAlGiornoPerDifettoAncheNegativo() {
        let s = Calcolatore.stima(riepilogo(tiRestano: -1), locali: [carta("a", -1000)], oggi: "2027-01-22")
        XCTAssertEqual(s.tiRestano, -1001)
        XCTAssertEqual(s.giorniRimasti, 10)
        XCTAssertEqual(s.alGiorno, -101)
    }

    func testGiorniDaOggi() {
        let s = Calcolatore.stima(riepilogo(), locali: [], oggi: "2027-01-31")
        XCTAssertEqual(s.giorniRimasti, 1)
        XCTAssertEqual(s.alGiorno, 100_000)
        XCTAssertFalse(s.meseVecchio)
    }

    func testMeseVecchio() {
        let s = Calcolatore.stima(riepilogo(), locali: [carta("a", -1000, data: "2027-02-01")], oggi: "2027-02-01")
        XCTAssertTrue(s.meseVecchio)
        XCTAssertEqual(s.giorniRimasti, 0)
        XCTAssertEqual(s.alGiorno, 0)
        XCTAssertEqual(s.tiRestano, 100_000, "una spesa del mese nuovo non tocca il mese vecchio")
        XCTAssertEqual(conto(s, "nexi").centesimi, -6_000, "ma cambia il saldo")
        XCTAssertEqual(s.daMandare, 1)
    }
}
