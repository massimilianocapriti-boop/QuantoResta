import Foundation
import QuantoRestaCore

/// Importi, giorni e ore all'italiana (come formato.js del PC), con il fuso del telefono.
enum Formato {
    static func euro(_ centesimi: Int64) -> String { Euro.testo(centesimi) }

    /// "12,50" da mettere in una casella, senza il segno e senza "€".
    static func casella(_ centesimi: Int64) -> String {
        String(Euro.testo(centesimi < 0 ? -centesimi : centesimi).dropLast(2))
    }

    static var calendario: Calendar {
        var c = Calendar(identifier: .gregorian)
        c.timeZone = .current
        return c
    }

    /// Il giorno "aaaa-mm-gg" di una data.
    static func giorno(_ d: Date) -> String {
        let c = calendario.dateComponents([.year, .month, .day], from: d)
        return String(format: "%04d-%02d-%02d", c.year ?? 0, c.month ?? 0, c.day ?? 0)
    }

    /// La data (a mezzogiorno) di un giorno "aaaa-mm-gg".
    static func data(_ giorno: String) -> Date? {
        let p = giorno.split(separator: "-").compactMap { Int($0) }
        guard p.count == 3 else { return nil }
        return calendario.date(from: DateComponents(year: p[0], month: p[1], day: p[2], hour: 12))
    }

    static func millisecondi(_ d: Date) -> Int64 { LettoreSMS.millisecondi(d) }

    static func data(millisecondi ms: Int64) -> Date { Date(timeIntervalSince1970: Double(ms) / 1000) }

    /// "21:04".
    static func ora(_ d: Date) -> String {
        let c = calendario.dateComponents([.hour, .minute], from: d)
        return String(format: "%02d:%02d", c.hour ?? 0, c.minute ?? 0)
    }

    /// "Aggiornato dal PC alle 21:04", oppure "… il 5 gen alle 21:04" se non è di oggi.
    static func aggiornato(_ ms: Int64, adesso: Date) -> String {
        let d = data(millisecondi: ms)
        if giorno(d) == giorno(adesso) { return "Aggiornato dal PC alle \(ora(d))" }
        return "Aggiornato dal PC il \(Mesi.breve(giorno(d))) alle \(ora(d))"
    }

    /// "45 secondi", "1 minuto", "30 minuti".
    static func durata(_ secondi: Int) -> String {
        if secondi < 60 { return secondi == 1 ? "1 secondo" : "\(secondi) secondi" }
        let minuti = (secondi + 59) / 60
        return minuti == 1 ? "1 minuto" : "\(minuti) minuti"
    }

    /// "Stima: 2 spese non ancora sul PC".
    static func stima(_ n: Int) -> String {
        n == 1 ? "Stima: 1 spesa non ancora sul PC" : "Stima: \(n) spese non ancora sul PC"
    }
}
