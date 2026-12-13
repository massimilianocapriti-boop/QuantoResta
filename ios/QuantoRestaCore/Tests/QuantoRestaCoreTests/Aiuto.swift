import Foundation
@testable import QuantoRestaCore

/// La cartella fixtures/iphone del repository, trovata partendo da questo file.
func fileComune(_ nome: String, file: String = #filePath) -> URL {
    var url = URL(fileURLWithPath: file)
    for _ in 0..<5 { url.deleteLastPathComponent() } // …/ios/QuantoRestaCore/Tests/QuantoRestaCoreTests/Aiuto.swift → radice
    return url.appendingPathComponent("fixtures").appendingPathComponent("iphone").appendingPathComponent(nome)
}

/// Una data in un fuso orario: 2027-01-05 18:40 a Roma.
func data(_ anno: Int, _ mese: Int, _ giorno: Int, _ ora: Int = 12, _ minuto: Int = 0, fuso: TimeZone = TimeZone(identifier: "Europe/Rome")!) -> Date {
    var c = DateComponents()
    c.year = anno; c.month = mese; c.day = giorno; c.hour = ora; c.minute = minuto
    var cal = Calendar(identifier: .gregorian)
    cal.timeZone = fuso
    return cal.date(from: c)!
}
