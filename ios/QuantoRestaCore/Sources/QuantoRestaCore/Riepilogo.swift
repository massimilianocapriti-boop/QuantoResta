import Foundation

/// Il riepilogo del mese che il PC manda al telefono (ApiIphone.cs, `ScambioIphone`).
public struct Riepilogo: Codable, Equatable, Sendable {
    public var versione: Int
    /// Il nome del PC.
    public var pc: String
    /// Millisecondi UTC del riepilogo.
    public var ora: Int64
    /// Il giorno del PC, "aaaa-mm-gg".
    public var oggi: String
    public var mese: Mese
    public var saldi: Saldi
    public var daDividere: DaDividere
    /// Le ultime spese del mese, al massimo 30.
    public var ultime: [Movimento]
    public var categorie: [Categoria]
    /// Per controllare il codice di sblocco; nil se sul PC non c'è un codice.
    public var codice: Codice?

    public init(versione: Int, pc: String, ora: Int64, oggi: String, mese: Mese, saldi: Saldi,
                daDividere: DaDividere, ultime: [Movimento], categorie: [Categoria], codice: Codice?) {
        self.versione = versione
        self.pc = pc
        self.ora = ora
        self.oggi = oggi
        self.mese = mese
        self.saldi = saldi
        self.daDividere = daDividere
        self.ultime = ultime
        self.categorie = categorie
        self.codice = codice
    }

    /// Gli stessi numeri della Home del PC.
    public struct Mese: Codable, Equatable, Sendable {
        /// "aaaa-mm".
        public var mese: String
        public var entrate: Int64
        public var entrateStimate: Bool
        public var messiDaParte: Int64
        public var spese: Int64
        public var speseFisse: Int64
        public var speseVariabili: Int64
        public var daPagare: Int64
        public var tiRestano: Int64
        public var giorniRimasti: Int
        public var alGiorno: Int64

        public init(mese: String, entrate: Int64, entrateStimate: Bool, messiDaParte: Int64, spese: Int64,
                    speseFisse: Int64, speseVariabili: Int64, daPagare: Int64, tiRestano: Int64,
                    giorniRimasti: Int, alGiorno: Int64) {
            self.mese = mese
            self.entrate = entrate
            self.entrateStimate = entrateStimate
            self.messiDaParte = messiDaParte
            self.spese = spese
            self.speseFisse = speseFisse
            self.speseVariabili = speseVariabili
            self.daPagare = daPagare
            self.tiRestano = tiRestano
            self.giorniRimasti = giorniRimasti
            self.alGiorno = alGiorno
        }
    }

    /// Una riga di "Nei tuoi conti". Un conto non seguito ha `seguito` falso e il saldo non conta.
    public struct Conto: Codable, Equatable, Sendable {
        public var conto: String
        public var nome: String
        public var tipo: String
        public var seguito: Bool
        public var centesimi: Int64

        public init(conto: String, nome: String, tipo: String, seguito: Bool, centesimi: Int64) {
            self.conto = conto
            self.nome = nome
            self.tipo = tipo
            self.seguito = seguito
            self.centesimi = centesimi
        }
    }

    public struct Saldi: Codable, Equatable, Sendable {
        public var conti: [Conto]
        /// La somma dei conti seguiti.
        public var totale: Int64
        public var qualcunoSeguito: Bool

        public init(conti: [Conto], totale: Int64, qualcunoSeguito: Bool) {
            self.conti = conti
            self.totale = totale
            self.qualcunoSeguito = qualcunoSeguito
        }
    }

    /// Quanto resta da dividere dei prelievi e delle ricariche (centesimi positivi).
    public struct DaDividere: Codable, Equatable, Sendable {
        public var contanti: Int64
        public var satispay: Int64

        public init(contanti: Int64, satispay: Int64) {
            self.contanti = contanti
            self.satispay = satispay
        }
    }

    public struct Categoria: Codable, Equatable, Sendable {
        public var id: String
        public var nome: String

        public init(id: String, nome: String) {
            self.id = id
            self.nome = nome
        }
    }

    public struct Codice: Codable, Equatable, Sendable {
        /// Base64.
        public var sale: String
        public var iterazioni: Int
        /// Base64.
        public var verifica: String

        public init(sale: String, iterazioni: Int, verifica: String) {
            self.sale = sale
            self.iterazioni = iterazioni
            self.verifica = verifica
        }
    }
}
