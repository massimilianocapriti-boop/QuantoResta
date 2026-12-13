import Foundation
import Security
import QuantoRestaCore

/// Nel portachiavi dell'iPhone, leggibili dopo il primo sblocco e mai copiati su altri dispositivi:
/// il collegamento con il PC (con la chiave) e la verifica del codice di sblocco.
enum Portachiavi {
    static let servizio = "quantoresta"

    static func leggi() -> DatiCollegamento? { leggi(DatiCollegamento.self, voce: "collegamento") }

    @discardableResult
    static func salva(_ d: DatiCollegamento) -> Bool { salva(d, voce: "collegamento") }

    static func cancella() { cancella(voce: "collegamento") }

    static func leggiCodice() -> Riepilogo.Codice? { leggi(Riepilogo.Codice.self, voce: "codice") }

    @discardableResult
    static func salvaCodice(_ c: Riepilogo.Codice) -> Bool { salva(c, voce: "codice") }

    static func cancellaCodice() { cancella(voce: "codice") }

    // MARK: -

    static func ricerca(_ voce: String) -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: servizio,
         kSecAttrAccount as String: voce]
    }

    static func leggi<T: Decodable>(_ tipo: T.Type, voce: String) -> T? {
        var q = ricerca(voce)
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var risultato: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &risultato) == errSecSuccess, let dati = risultato as? Data else { return nil }
        return try? JSONDecoder().decode(tipo, from: dati)
    }

    @discardableResult
    static func salva<T: Encodable>(_ valore: T, voce: String) -> Bool {
        guard let dati = try? JSONEncoder().encode(valore) else { return false }
        cancella(voce: voce)
        var q = ricerca(voce)
        q[kSecValueData as String] = dati
        q[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        return SecItemAdd(q as CFDictionary, nil) == errSecSuccess
    }

    static func cancella(voce: String) {
        SecItemDelete(ricerca(voce) as CFDictionary)
    }
}
