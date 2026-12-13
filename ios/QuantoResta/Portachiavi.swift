import Foundation
import Security
import QuantoRestaCore

/// Il collegamento con il PC (con la chiave) nel portachiavi dell'iPhone: leggibile dopo il primo
/// sblocco, mai copiato su altri dispositivi né nei backup su altri telefoni.
enum Portachiavi {
    static let servizio = "quantoresta"
    static let voce = "collegamento"

    static var ricerca: [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: servizio,
         kSecAttrAccount as String: voce]
    }

    static func leggi() -> DatiCollegamento? {
        var q = ricerca
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var risultato: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &risultato) == errSecSuccess, let dati = risultato as? Data else { return nil }
        return try? JSONDecoder().decode(DatiCollegamento.self, from: dati)
    }

    @discardableResult
    static func salva(_ d: DatiCollegamento) -> Bool {
        guard let dati = try? JSONEncoder().encode(d) else { return false }
        cancella()
        var q = ricerca
        q[kSecValueData as String] = dati
        q[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        return SecItemAdd(q as CFDictionary, nil) == errSecSuccess
    }

    static func cancella() {
        SecItemDelete(ricerca as CFDictionary)
    }
}
