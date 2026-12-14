import Foundation

/// Una spesa che il PC non ha accettato, con il suo messaggio.
public struct Rifiuto: Codable, Equatable, Sendable {
    public var id: String
    public var errore: String

    public init(id: String, errore: String) {
        self.id = id
        self.errore = errore
    }
}

/// La risposta del PC a uno scambio.
public struct RisultatoScambio: Equatable, Sendable {
    public var ricevuti: [String]
    public var rifiutati: [Rifiuto]
    public var riepilogo: Riepilogo?
}

/// Prepara la richiesta in chiaro per il PC e ne legge la risposta (la cifratura è in `Busta`).
public struct Sincronizzatore: Sendable {
    public static let messaggioRifiuti = "Il PC non accetta il telefono: controlla l'ora o ricollega"
    /// Dopo quanti rifiuti di fila (400 dal PC) si avvisa l'utente.
    public static let rifiutiPrimaDelMessaggio = 3

    public private(set) var rifiutiDiFila = 0

    /// `rifiutiDiFila` riprende il conto salvato dall'app, così vale anche tra un'apertura e l'altra.
    public init(rifiutiDiFila: Int = 0) { self.rifiutiDiFila = rifiutiDiFila }

    /// `{"dispositivo","ora","contatore","richiesta":{"movimenti":[…],"riepilogo":true}}`.
    public func richiesta(coda: [Movimento], dispositivo: String, contatore: Int, ora: Date) -> Data {
        struct Corpo: Encodable { let movimenti: [Movimento]; let riepilogo: Bool }
        struct Esterna: Encodable { let dispositivo: String; let ora: Int64; let contatore: Int; let richiesta: Corpo }
        let e = Esterna(dispositivo: dispositivo, ora: LettoreSMS.millisecondi(ora), contatore: contatore,
                        richiesta: Corpo(movimenti: coda, riepilogo: true))
        return (try? JSONEncoder().encode(e)) ?? Data()
    }

    /// La risposta del PC, oppure nil se non si legge o non è la risposta a questo contatore.
    public func leggiRisposta(_ testo: Data, contatore: Int) -> RisultatoScambio? {
        struct Interna: Decodable { let ricevuti: [String]?; let rifiutati: [Rifiuto]?; let riepilogo: Riepilogo? }
        struct Esterna: Decodable { let contatore: Int; let risposta: Interna }
        guard let e = try? JSONDecoder().decode(Esterna.self, from: testo), e.contatore == contatore else { return nil }
        return RisultatoScambio(ricevuti: e.risposta.ricevuti ?? [], rifiutati: e.risposta.rifiutati ?? [],
                                riepilogo: e.risposta.riepilogo)
    }

    public mutating func registraRifiuto() { rifiutiDiFila += 1 }

    public mutating func registraSuccesso() { rifiutiDiFila = 0 }

    /// Il messaggio da mostrare quando il PC rifiuta il telefono più volte di fila.
    public var messaggio: String? {
        rifiutiDiFila >= Sincronizzatore.rifiutiPrimaDelMessaggio ? Sincronizzatore.messaggioRifiuti : nil
    }
}
