import Foundation

/// In che ordine provare gli indirizzi del PC, che può cambiare (DHCP, riavvio della rete):
/// prima l'ultimo che ha funzionato, poi quelli trovati con Bonjour, poi quelli del QR. Senza doppioni.
public enum OrdineIndirizzi {
    public static func ordine(ultimo: String?, bonjour: [String], qr: [String]) -> [String] {
        var visti = Set<String>()
        var risultato: [String] = []
        for indirizzo in [ultimo].compactMap({ $0 }) + bonjour + qr {
            let pulito = indirizzo.trimmingCharacters(in: .whitespacesAndNewlines)
            if pulito.isEmpty || visti.contains(pulito) { continue }
            visti.insert(pulito)
            risultato.append(pulito)
        }
        return risultato
    }
}
