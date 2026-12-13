import Foundation
import Crypto

/// Controlla sul telefono il codice di sblocco del PC (Codice.cs, `Verifica`), senza mai conoscerlo:
/// m = PBKDF2-HMAC-SHA256(codice, sale, iterazioni, 32 byte); giusto se HMAC(m, "verifica") è uguale.
public enum VerificaCodice {
    public static func giusto(_ codice: String, sale: Data, iterazioni: Int, verifica: Data) -> Bool {
        guard !codice.isEmpty, (1...10_000_000).contains(iterazioni), verifica.count == 32 else { return false }
        let m = pbkdf2(Data(codice.utf8), sale: sale, iterazioni: iterazioni, lunghezza: 32)
        let calcolata = Data(HMAC<SHA256>.authenticationCode(for: Data("verifica".utf8), using: SymmetricKey(data: m)))
        guard calcolata.count == verifica.count else { return false }
        var diversi: UInt8 = 0
        for (a, b) in zip(calcolata, verifica) { diversi |= a ^ b } // a tempo costante
        return diversi == 0
    }

    /// PBKDF2 (RFC 8018) con HMAC-SHA256 di swift-crypto.
    static func pbkdf2(_ password: Data, sale: Data, iterazioni: Int, lunghezza: Int) -> Data {
        let chiave = SymmetricKey(data: password)
        var uscita = Data()
        var blocco: UInt32 = 1
        while uscita.count < lunghezza {
            var numero = blocco.bigEndian
            let indice = withUnsafeBytes(of: &numero) { Data($0) }
            var u = Data(HMAC<SHA256>.authenticationCode(for: sale + indice, using: chiave))
            var t = [UInt8](u)
            if iterazioni > 1 {
                for _ in 2...iterazioni {
                    u = Data(HMAC<SHA256>.authenticationCode(for: u, using: chiave))
                    var i = 0
                    for b in u { t[i] ^= b; i += 1 }
                }
            }
            uscita.append(contentsOf: t)
            blocco += 1
        }
        return Data(uscita.prefix(lunghezza))
    }
}

/// Quanto aspettare dopo i codici sbagliati, come sul PC: niente fino a 4 di fila,
/// poi 60 secondi che raddoppiano a ogni errore, al massimo mezz'ora.
public enum Attesa {
    public static func secondi(sbagliatiDiFila n: Int) -> Int {
        guard n >= 5 else { return 0 }
        return min(1800, 60 << min(n - 5, 10))
    }
}
