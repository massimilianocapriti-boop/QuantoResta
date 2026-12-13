import Foundation
import Crypto

/// La busta cifrata scambiata con il PC (uguale a BustaCifrata.cs):
/// AES-256-GCM, nonce di 12 byte, tag di 16, dati associati "quantoresta-v1",
/// sul filo `nonce ‖ cifrato ‖ tag`.
public enum Busta {
    static let datiAssociati = Data(Versione.etichettaBusta.utf8)

    /// Chiude il testo con un nonce casuale nuovo.
    public static func chiudi(_ testo: Data, chiave: SymmetricKey) throws -> Data {
        try sigilla(testo, chiave: chiave, nonce: AES.GCM.Nonce())
    }

    /// Solo per le prove: il nonce scelto da fuori, per confrontarsi con il file comune.
    static func chiudi(_ testo: Data, chiave: SymmetricKey, nonce: Data) throws -> Data {
        try sigilla(testo, chiave: chiave, nonce: AES.GCM.Nonce(data: nonce))
    }

    /// Il testo, oppure nil se la busta è corta, toccata o di un'altra chiave.
    public static func apri(_ busta: Data, chiave: SymmetricKey) -> Data? {
        guard busta.count >= 12 + 16, chiave.bitCount == 256,
              let scatola = try? AES.GCM.SealedBox(combined: busta) else { return nil }
        return try? AES.GCM.open(scatola, using: chiave, authenticating: datiAssociati)
    }

    private static func sigilla(_ testo: Data, chiave: SymmetricKey, nonce: AES.GCM.Nonce) throws -> Data {
        guard chiave.bitCount == 256 else { throw ErroreBusta.chiave }
        let scatola = try AES.GCM.seal(testo, using: chiave, nonce: nonce, authenticating: datiAssociati)
        guard let tutto = scatola.combined else { throw ErroreBusta.nonce }
        return tutto
    }

    enum ErroreBusta: Error { case chiave, nonce }
}
