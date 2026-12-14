import Foundation
import Crypto

/// Come è andata la lettura di un SMS.
public enum EsitoSMS: Equatable, Sendable {
    /// Una spesa Nexi riconosciuta, pronta per la coda.
    case spesa(Movimento)
    /// Un SMS che non è una richiesta di autorizzazione Nexi: si mostra in "Da controllare".
    case daControllare(String)
    /// Lo stesso SMS era già stato letto (solo da `Archivio.aggiungiSMS`).
    case giaVisto
}

/// Trasforma gli SMS Nexi di richiesta autorizzazione in spese provvisorie.
/// Dell'SMS si tengono solo importo, giorno, esercente e luogo: mai le cifre della carta.
public enum LettoreSMS {
    private static let testa = try! NSRegularExpression(
        pattern: #"^Nexi: richiesta autorizzazione EUR ([0-9][0-9.,]*) ([0-9]{1,2})/([0-9]{1,2}) ([0-9]{1,2})\.([0-9]{2}) - (.+)$"#,
        options: [.dotMatchesLineSeparators])
    private static let cifreCarta = try! NSRegularExpression(pattern: #"(?i)(carta)\W{0,3}[*•xX]*[0-9]{3,}"#)

    /// Il testo di un SMS da controllare senza le ultime cifre della carta ("Carta ••••").
    static func senzaCifreCarta(_ t: String) -> String {
        cifreCarta.stringByReplacingMatches(in: t, options: [], range: NSRange(t.startIndex..., in: t), withTemplate: "$1 ••••")
    }

    private static let codiceInFondo = try! NSRegularExpression(pattern: #"\s+[0-9]{6,8}$"#)

    public static func leggi(_ testo: String, ricevuto: Date, fuso: TimeZone, dispositivo: String, id: String) -> EsitoSMS {
        let pulito = testo.trimmingCharacters(in: .whitespacesAndNewlines)
        let tutto = NSRange(pulito.startIndex..., in: pulito)
        guard let m = testa.firstMatch(in: pulito, options: [], range: tutto), m.numberOfRanges == 7 else {
            return .daControllare(senzaCifreCarta(testo))
        }
        func gruppo(_ i: Int) -> String {
            guard let r = Range(m.range(at: i), in: pulito) else { return "" }
            return String(pulito[r])
        }
        guard let centesimi = importo(gruppo(1)), centesimi > 0,
              let giorno = Int(gruppo(2)), let mese = Int(gruppo(3)),
              let ora = Int(gruppo(4)), let minuto = Int(gruppo(5)), ora < 24, minuto < 60,
              let data = giornoDellaSpesa(giorno: giorno, mese: mese, ricevuto: ricevuto, fuso: fuso)
        else { return .daControllare(senzaCifreCarta(testo)) }

        var parti: [String] = []
        for parte in gruppo(6).components(separatedBy: " - ") {
            let p = parte.trimmingCharacters(in: .whitespacesAndNewlines)
            if p.lowercased().hasPrefix("verifica le spese") { break }
            if p.isEmpty || p.contains("Carta") || p.lowercased().contains("nexi.it") { continue }
            parti.append(p)
        }
        guard let prima = parti.first else { return .daControllare(senzaCifreCarta(testo)) }
        let esercente = codiceInFondo.stringByReplacingMatches(
            in: prima, options: [], range: NSRange(prima.startIndex..., in: prima), withTemplate: "")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        guard !esercente.isEmpty else { return .daControllare(senzaCifreCarta(testo)) }
        let descrizione = ([esercente] + parti.dropFirst()).joined(separator: " · ")

        return .spesa(Movimento(
            id: id, data: data, centesimi: -centesimi, descrizione: descrizione, esercente: esercente,
            categoria: nil, conto: "nexi", tipo: "spesa", portafoglio: nil, provvisorio: true, fonte: "sms",
            chiave: chiave(testo), nota: nil, modificato: millisecondi(ricevuto), dispositivo: dispositivo,
            eliminato: false))
    }

    /// La frase che l'azione dei Comandi rapidi mostra dopo l'SMS: niente cifre della carta.
    public static func risposta(_ esito: EsitoSMS) -> String {
        switch esito {
        case .spesa(let m):
            let chi = m.esercente.map { " " + $0 } ?? ""
            return "Spesa segnata: " + Euro.testo(-m.centesimi) + chi
        case .daControllare:
            return "SMS da controllare"
        case .giaVisto:
            return "SMS già segnato"
        }
    }

    /// L'impronta SHA-256 esadecimale del testo senza spazi in testa e in coda (come la `chiave` del PC).
    public static func chiave(_ testo: String) -> String {
        let pulito = testo.trimmingCharacters(in: .whitespacesAndNewlines)
        return SHA256.hash(data: Data(pulito.utf8)).map { String(format: "%02x", $0) }.joined()
    }

    /// Millisecondi UTC di una data.
    public static func millisecondi(_ d: Date) -> Int64 {
        Int64((d.timeIntervalSince1970 * 1000).rounded())
    }

    /// "12.34", "1,234.56", "1.234,56" o "15" in centesimi. I decimali ci sono solo se dopo
    /// l'ultimo separatore ci sono esattamente 2 cifre; gli altri separatori sono le migliaia.
    static func importo(_ s: String) -> Int64? {
        let separatori: Set<Character> = [".", ","]
        var interi = s
        var decimali = "00"
        if let ultimo = s.lastIndex(where: { separatori.contains($0) }) {
            let dopo = s[s.index(after: ultimo)...]
            if dopo.count == 2 {
                interi = String(s[..<ultimo])
                decimali = String(dopo)
            }
        }
        let cifre = interi.filter { !separatori.contains($0) }
        guard !cifre.isEmpty, cifre.count <= 12, cifre.allSatisfy({ $0.isASCII && $0.isNumber }),
              let euro = Int64(cifre), let cent = Int64(decimali) else { return nil }
        return euro * 100 + cent
    }

    /// Il giorno "aaaa-mm-gg": l'anno è quello di `ricevuto`, oppure quello prima se la data
    /// verrebbe dopo il giorno in cui è arrivato l'SMS (un SMS del 31/12 letto il 1° gennaio).
    static func giornoDellaSpesa(giorno: Int, mese: Int, ricevuto: Date, fuso: TimeZone) -> String? {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = fuso
        let oggi = cal.dateComponents([.year, .month, .day], from: ricevuto)
        guard let annoOggi = oggi.year, let meseOggi = oggi.month, let giornoOggi = oggi.day,
              (1...12).contains(mese), giorno >= 1 else { return nil }
        var anno = annoOggi
        if (mese, giorno) > (meseOggi, giornoOggi) { anno -= 1 }
        guard giorno <= giorniNelMese(anno: anno, mese: mese) else { return nil }
        return String(format: "%04d-%02d-%02d", anno, mese, giorno)
    }

    static func giorniNelMese(anno: Int, mese: Int) -> Int {
        switch mese {
        case 4, 6, 9, 11: return 30
        case 2: return (anno % 4 == 0 && anno % 100 != 0) || anno % 400 == 0 ? 29 : 28
        default: return 31
        }
    }
}
