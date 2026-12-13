import Foundation

/// Le versioni dei formati che il telefono condivide con il PC.
public enum Versione {
    /// Il QR del PC e il riepilogo hanno "v"/"versione" uguale a questa.
    public static let formato = 1
    /// I dati associati della busta cifrata AES-256-GCM (uguali a BustaCifrata.Etichetta del PC).
    public static let etichettaBusta = "quantoresta-v1"
}
