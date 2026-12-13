import Foundation

/// Gli importi all'italiana, come formato.js del PC: "1.234,50 €", "−812,00 €".
public enum Euro {
    public static func testo(_ centesimi: Int64) -> String {
        let segno = centesimi < 0 ? "−" : ""
        let a = centesimi.magnitude
        let cent = a % 100
        return segno + migliaia(String(a / 100)) + "," + (cent < 10 ? "0" : "") + String(cent) + " €"
    }

    /// "12,50" → 1250; "1.234,56" → 123456; "12.5" → 1250; "€ 3,20" → 320.
    /// Nil se il testo non è un importo positivo (come `leggiEuro` del PC).
    public static func leggi(_ testo: String) -> Int64? {
        var s = testo.trimmingCharacters(in: .whitespacesAndNewlines)
        if s.hasPrefix("€") { s = String(s.dropFirst()).trimmingCharacters(in: .whitespaces) }
        if s.hasSuffix("€") { s = String(s.dropLast()).trimmingCharacters(in: .whitespaces) }
        // Spazi ammessi solo tra i gruppi delle migliaia ("1 234,56"): "12 50" non è 1.250 €.
        if s.contains(where: { $0.isWhitespace }) {
            guard gruppi(s, #"^[0-9]{1,3}(\s[0-9]{3})+(,[0-9]{1,2})?$"#) != nil else { return nil }
            s.removeAll { $0.isWhitespace }
        }
        var c: Int64?
        if gruppi(s, #"^[0-9]+$"#) != nil {
            c = centesimi(s, "")
        } else if gruppi(s, #"^[0-9]{1,3}(\.[0-9]{3})+$"#) != nil {
            c = centesimi(s.replacingOccurrences(of: ".", with: ""), "")
        } else if let g = gruppi(s, #"^([0-9]+)\.([0-9]{1,2})$"#) {
            c = centesimi(g[1], g[2])
        } else if let g = gruppi(s, #"^([0-9]{1,3}(?:\.[0-9]{3})+|[0-9]+),([0-9]{1,2})$"#) {
            c = centesimi(g[1].replacingOccurrences(of: ".", with: ""), g[2])
        }
        guard let v = c, v > 0 else { return nil }
        return v
    }

    static func centesimi(_ intera: String, _ decimali: String) -> Int64? {
        guard intera.count <= 13, let e = Int64(intera) else { return nil }
        let d = decimali.count == 1 ? decimali + "0" : (decimali.isEmpty ? "00" : decimali)
        guard let dd = Int64(d) else { return nil }
        return e * 100 + dd
    }

    static func migliaia(_ cifre: String) -> String {
        var r = ""
        for (i, ch) in cifre.enumerated() {
            if i > 0 && (cifre.count - i) % 3 == 0 { r.append(".") }
            r.append(ch)
        }
        return r
    }

    /// I gruppi della prima corrispondenza (0 = tutto), oppure nil.
    static func gruppi(_ s: String, _ schema: String) -> [String]? {
        guard let re = try? NSRegularExpression(pattern: schema),
              let m = re.firstMatch(in: s, range: NSRange(s.startIndex..., in: s)) else { return nil }
        return (0..<m.numberOfRanges).map { i in
            Range(m.range(at: i), in: s).map { String(s[$0]) } ?? ""
        }
    }
}

/// I nomi dei mesi, come formato.js del PC.
public enum Mesi {
    static let nomi = ["gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio", "agosto",
                       "settembre", "ottobre", "novembre", "dicembre"]

    /// "2026-12" → "dicembre"; un testo che non è un mese resta com'è.
    public static func nome(_ mese: String) -> String {
        guard let n = numero(mese, posto: 1) else { return mese }
        return nomi[n - 1]
    }

    /// "2026-12" → "Dicembre 2026".
    public static func esteso(_ mese: String) -> String {
        guard numero(mese, posto: 1) != nil else { return mese }
        let n = nome(mese)
        return n.prefix(1).uppercased() + n.dropFirst() + " " + mese.prefix(4)
    }

    /// "2027-01-05" → "5 gen".
    public static func breve(_ data: String) -> String {
        let p = data.split(separator: "-")
        guard p.count == 3, let m = numero(data, posto: 1), let g = Int(p[2]) else { return data }
        return "\(g) " + nomi[m - 1].prefix(3)
    }

    public static func avvisoMeseVecchio(_ mese: String) -> String {
        "Dati di \(nome(mese)): collegati al Wi-Fi di casa per il mese nuovo"
    }

    static func numero(_ testo: String, posto: Int) -> Int? {
        let p = testo.split(separator: "-")
        guard p.count > posto, p[0].count == 4, let n = Int(p[posto]), (1...12).contains(n) else { return nil }
        return n
    }
}

public enum Categorie {
    /// Le categorie del PC con le più usate per prime; a parità, l'ordine del PC.
    public static func ordinate(_ tutte: [Riepilogo.Categoria], usate: [String?]) -> [Riepilogo.Categoria] {
        var conta: [String: Int] = [:]
        for u in usate { if let u = u { conta[u, default: 0] += 1 } }
        return tutte.enumerated().sorted { a, b in
            let ca = conta[a.element.id] ?? 0, cb = conta[b.element.id] ?? 0
            return ca != cb ? ca > cb : a.offset < b.offset
        }.map { $0.element }
    }
}
