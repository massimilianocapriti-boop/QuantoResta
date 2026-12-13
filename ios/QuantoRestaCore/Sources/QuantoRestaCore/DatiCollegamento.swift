import Foundation
import Crypto

/// Quello che il telefono sa del PC, letto dal QR di "Collega iPhone"
/// (Collegamento.cs: `{"v":1,"pc","id","ip":[…],"porta","k"}`).
public struct DatiCollegamento: Codable, Equatable, Sendable {
    /// Il nome del PC.
    public var pc: String
    /// L'identificativo del collegamento, annunciato anche con Bonjour.
    public var id: String
    /// Gli indirizzi del PC al momento del QR.
    public var ip: [String]
    public var porta: Int
    /// La chiave AES di 32 byte, in base64.
    public var k: String

    public init(pc: String, id: String, ip: [String], porta: Int, k: String) {
        self.pc = pc
        self.id = id
        self.ip = ip
        self.porta = porta
        self.k = k
    }

    public var chiave: SymmetricKey { SymmetricKey(data: Data(base64Encoded: k) ?? Data()) }

    /// I dati del QR, oppure nil se non è un QR di Quanto Resta di questa versione.
    public static func leggi(qr: String) -> DatiCollegamento? {
        struct Grezzo: Decodable { let v: Int; let pc: String; let id: String; let ip: [String]; let porta: Int; let k: String }
        guard let g = try? JSONDecoder().decode(Grezzo.self, from: Data(qr.utf8)),
              g.v == Versione.formato, !g.id.isEmpty, (1...65535).contains(g.porta),
              let k = Data(base64Encoded: g.k), k.count == 32 else { return nil }
        return DatiCollegamento(pc: g.pc, id: g.id, ip: g.ip, porta: g.porta, k: g.k)
    }
}
