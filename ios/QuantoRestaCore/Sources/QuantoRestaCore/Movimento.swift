import Foundation

/// Una spesa o un'entrata, con gli stessi nomi JSON del PC (Modello.cs, `Movimento`).
/// I campi opzionali vuoti non si scrivono nel JSON.
public struct Movimento: Codable, Equatable, Identifiable, Sendable {
    public var id: String
    /// Giorno "aaaa-mm-gg".
    public var data: String
    /// Negativo per le uscite.
    public var centesimi: Int64
    public var descrizione: String?
    public var esercente: String?
    public var categoria: String?
    public var conto: String
    /// "spesa", "entrata" o "portafoglio" dal telefono; nel riepilogo anche "stipendio" e "carico".
    public var tipo: String
    public var portafoglio: String?
    public var provvisorio: Bool
    /// "iphone" o "sms" dal telefono.
    public var fonte: String
    /// Per gli SMS: l'impronta SHA-256 del testo, per non segnarli due volte.
    public var chiave: String?
    public var nota: String?
    /// Millisecondi UTC dell'ultima modifica sul telefono.
    public var modificato: Int64
    public var dispositivo: String?
    public var eliminato: Bool

    public init(id: String, data: String, centesimi: Int64, descrizione: String? = nil, esercente: String? = nil,
                categoria: String? = nil, conto: String, tipo: String, portafoglio: String? = nil,
                provvisorio: Bool = false, fonte: String, chiave: String? = nil, nota: String? = nil,
                modificato: Int64 = 0, dispositivo: String? = nil, eliminato: Bool = false) {
        self.id = id
        self.data = data
        self.centesimi = centesimi
        self.descrizione = descrizione
        self.esercente = esercente
        self.categoria = categoria
        self.conto = conto
        self.tipo = tipo
        self.portafoglio = portafoglio
        self.provvisorio = provvisorio
        self.fonte = fonte
        self.chiave = chiave
        self.nota = nota
        self.modificato = modificato
        self.dispositivo = dispositivo
        self.eliminato = eliminato
    }

    enum CodingKeys: String, CodingKey {
        case id, data, centesimi, descrizione, esercente, categoria, conto, tipo, portafoglio
        case provvisorio, fonte, chiave, nota, modificato, dispositivo, eliminato
    }

    /// Le righe del riepilogo del PC non hanno tutti i campi: quelli che mancano prendono un valore vuoto.
    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        id = try c.decode(String.self, forKey: .id)
        data = try c.decode(String.self, forKey: .data)
        centesimi = try c.decode(Int64.self, forKey: .centesimi)
        descrizione = try c.decodeIfPresent(String.self, forKey: .descrizione)
        esercente = try c.decodeIfPresent(String.self, forKey: .esercente)
        categoria = try c.decodeIfPresent(String.self, forKey: .categoria)
        conto = try c.decodeIfPresent(String.self, forKey: .conto) ?? ""
        tipo = try c.decodeIfPresent(String.self, forKey: .tipo) ?? ""
        portafoglio = try c.decodeIfPresent(String.self, forKey: .portafoglio)
        provvisorio = try c.decodeIfPresent(Bool.self, forKey: .provvisorio) ?? false
        fonte = try c.decodeIfPresent(String.self, forKey: .fonte) ?? ""
        chiave = try c.decodeIfPresent(String.self, forKey: .chiave)
        nota = try c.decodeIfPresent(String.self, forKey: .nota)
        modificato = try c.decodeIfPresent(Int64.self, forKey: .modificato) ?? 0
        dispositivo = try c.decodeIfPresent(String.self, forKey: .dispositivo)
        eliminato = try c.decodeIfPresent(Bool.self, forKey: .eliminato) ?? false
    }
}
