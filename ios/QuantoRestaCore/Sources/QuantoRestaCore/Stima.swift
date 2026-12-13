import Foundation

/// Le cifre del mese mostrate sul telefono: quelle del riepilogo del PC, corrette con le spese
/// del telefono che il PC non ha ancora.
public struct Stima: Equatable, Sendable {
    public var tiRestano: Int64
    public var alGiorno: Int64
    public var giorniRimasti: Int
    /// "Già spesi".
    public var spese: Int64
    public var conti: [Riepilogo.Conto]
    /// La somma dei conti seguiti.
    public var totale: Int64
    /// Quante spese del telefono non sono ancora nel riepilogo ("Stima: N spese non ancora sul PC").
    public var daMandare: Int
    /// Vero se il riepilogo è di un mese passato.
    public var meseVecchio: Bool

    public init(tiRestano: Int64, alGiorno: Int64, giorniRimasti: Int, spese: Int64, conti: [Riepilogo.Conto],
                totale: Int64, daMandare: Int, meseVecchio: Bool) {
        self.tiRestano = tiRestano
        self.alGiorno = alGiorno
        self.giorniRimasti = giorniRimasti
        self.spese = spese
        self.conti = conti
        self.totale = totale
        self.daMandare = daMandare
        self.meseVecchio = meseVecchio
    }
}

public enum Calcolatore {
    /// La stima secondo lo spec ("Stima sul telefono"):
    /// - una spesa con la carta toglie da "Ti restano" e aggiunge a "Già spesi";
    /// - una spesa in contanti o con Satispay consuma prima il "da dividere" di quel portafoglio
    ///   e toglie da "Ti restano" solo la parte che avanza;
    /// - un'entrata si aggiunge a "Ti restano".
    /// Solo le spese del mese del riepilogo cambiano le cifre del mese; tutte cambiano i saldi
    /// dei conti seguiti, come `Saldi.Effetto` sul PC. `oggi` è "aaaa-mm-gg".
    public static func stima(_ r: Riepilogo, locali: [Movimento], oggi: String) -> Stima {
        let gia = Set(r.ultime.map { $0.id })
        let nuove = locali
            .filter { !$0.eliminato && !gia.contains($0.id) }
            .sorted { ($0.data, $0.modificato, $0.id) < ($1.data, $1.modificato, $1.id) }

        var tiRestano = r.mese.tiRestano
        var spese = r.mese.spese
        var conti = r.saldi.conti
        var daDividere: [String: Int64] = ["contanti": r.daDividere.contanti, "satispay": r.daDividere.satispay]

        for m in nuove {
            for i in conti.indices where conti[i].seguito {
                conti[i].centesimi += effetto(m, conto: conti[i].conto)
            }
            guard m.data.hasPrefix(r.mese.mese + "-") else { continue }
            switch m.tipo {
            case "entrata":
                tiRestano += m.centesimi
            case "portafoglio":
                let uscita = -m.centesimi
                let portafoglio = m.portafoglio ?? m.conto
                let disponibile = max(0, daDividere[portafoglio] ?? 0)
                let coperta = min(max(0, uscita), disponibile)
                daDividere[portafoglio] = disponibile - coperta
                tiRestano -= uscita - coperta
                spese += uscita - coperta
            default:
                tiRestano += m.centesimi
                spese -= m.centesimi
            }
        }

        let giorni = giorniRimasti(mese: r.mese.mese, oggi: oggi)
        let totale = conti.filter { $0.seguito }.reduce(Int64(0)) { $0 + $1.centesimi }
        return Stima(
            tiRestano: tiRestano,
            alGiorno: giorni == 0 ? 0 : divisionePerDifetto(tiRestano, Int64(giorni)),
            giorniRimasti: giorni,
            spese: spese,
            conti: conti,
            totale: totale,
            daMandare: nuove.count,
            meseVecchio: !oggi.hasPrefix(r.mese.mese + "-"))
    }

    /// Come `Saldi.Effetto` del PC, per i tipi che nascono sul telefono.
    static func effetto(_ m: Movimento, conto: String) -> Int64 {
        if m.tipo == "portafoglio" { return (m.portafoglio ?? m.conto) == conto ? m.centesimi : 0 }
        return m.conto == conto ? m.centesimi : 0
    }

    /// Come `Calcolo` del PC: i giorni da oggi alla fine del mese, oggi compreso;
    /// 0 per un mese passato, tutti per un mese futuro.
    static func giorniRimasti(mese: String, oggi: String) -> Int {
        let pm = mese.split(separator: "-").compactMap { Int($0) }
        let po = oggi.split(separator: "-").compactMap { Int($0) }
        guard pm.count == 2, po.count == 3 else { return 0 }
        let nelMese = LettoreSMS.giorniNelMese(anno: pm[0], mese: pm[1])
        if (po[0], po[1]) == (pm[0], pm[1]) { return max(0, nelMese - po[2] + 1) }
        if (po[0], po[1]) > (pm[0], pm[1]) { return 0 }
        return nelMese
    }

    static func divisionePerDifetto(_ a: Int64, _ b: Int64) -> Int64 {
        let q = a / b
        return (a % b != 0 && (a < 0) != (b < 0)) ? q - 1 : q
    }
}
