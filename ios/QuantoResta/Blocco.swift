import Foundation
import LocalAuthentication
import QuantoRestaCore

/// Il codice di sblocco: lo stesso del programma sul PC, controllato sul telefono con la verifica
/// che il PC manda nel riepilogo (tenuta nel portachiavi). Si chiede all'apertura e dopo 5 minuti
/// in background; dopo 5 tentativi sbagliati di fila c'è un'attesa, come sul PC.
@MainActor
final class Blocco: ObservableObject {
    enum Esito: Equatable { case giusto, sbagliato, attendi(Int) }

    static let secondiInBackground: TimeInterval = 5 * 60

    @Published private(set) var bloccato = false
    @Published private(set) var sbagliati = 0
    @Published private(set) var attesaFino: Date? = nil
    @Published var faceID = false {
        didSet { if salva { UserDefaults.standard.set(faceID, forKey: "faceID") } }
    }
    @Published private(set) var codice: Riepilogo.Codice? = nil

    private let salva: Bool
    private var inBackgroundDa: Date?

    /// `conPortachiavi` è falso solo per le foto di prova.
    init(conPortachiavi: Bool = true, codice: Riepilogo.Codice? = nil, bloccato: Bool = false) {
        salva = conPortachiavi
        if conPortachiavi {
            let d = UserDefaults.standard
            self.codice = Portachiavi.leggiCodice()
            sbagliati = d.integer(forKey: "codiceSbagliati")
            let t = d.double(forKey: "codiceAttesaFino")
            attesaFino = t > 0 ? Date(timeIntervalSince1970: t) : nil
            faceID = d.bool(forKey: "faceID")
            self.bloccato = self.codice != nil
        } else {
            self.codice = codice
            self.bloccato = bloccato
        }
    }

    /// C'è un codice da chiedere (arriva dal PC con il riepilogo).
    var attivo: Bool { codice != nil }

    func blocca() { if attivo { bloccato = true } }

    func entraInBackground() { inBackgroundDa = Date() }

    func tornaAttiva() {
        if let d = inBackgroundDa, Date().timeIntervalSince(d) >= Blocco.secondiInBackground { blocca() }
        inBackgroundDa = nil
    }

    func secondiDiAttesa(_ adesso: Date = Date()) -> Int {
        guard let fine = attesaFino else { return 0 }
        return max(0, Int(fine.timeIntervalSince(adesso).rounded(.up)))
    }

    func prova(_ testo: String) async -> Esito {
        let attesa = secondiDiAttesa()
        if attesa > 0 { return .attendi(attesa) }
        guard let c = codice, let sale = Data(base64Encoded: c.sale), let verifica = Data(base64Encoded: c.verifica) else {
            return .sbagliato
        }
        let iterazioni = c.iterazioni
        let giusto = await Task.detached(priority: .userInitiated) {
            VerificaCodice.giusto(testo, sale: sale, iterazioni: iterazioni, verifica: verifica)
        }.value
        if giusto {
            sbagliati = 0
            attesaFino = nil
            bloccato = false
            registra()
            return .giusto
        }
        sbagliati += 1
        let secondi = Attesa.secondi(sbagliatiDiFila: sbagliati)
        attesaFino = secondi > 0 ? Date().addingTimeInterval(TimeInterval(secondi)) : nil
        registra()
        return secondi > 0 ? .attendi(secondi) : .sbagliato
    }

    /// Apre con Face ID, se l'utente l'ha attivato in Impostazioni.
    @discardableResult
    func sbloccaConFaceID() async -> Bool {
        guard faceID, attivo, bloccato else { return false }
        let contesto = LAContext()
        var errore: NSError?
        guard contesto.canEvaluatePolicy(.deviceOwnerAuthenticationWithBiometrics, error: &errore) else { return false }
        let ok = (try? await contesto.evaluatePolicy(.deviceOwnerAuthenticationWithBiometrics,
                                                     localizedReason: "Per aprire Quanto Resta")) ?? false
        if ok { bloccato = false }
        return ok
    }

    /// La verifica del codice arrivata dal PC: nel portachiavi, mai nel file dell'archivio.
    func nuovoCodice(_ c: Riepilogo.Codice?) {
        guard c != codice else { return }
        codice = c
        if c == nil { faceID = false }
        guard salva else { return }
        if let c = c { Portachiavi.salvaCodice(c) } else { Portachiavi.cancellaCodice() }
    }

    private func registra() {
        guard salva else { return }
        UserDefaults.standard.set(sbagliati, forKey: "codiceSbagliati")
        UserDefaults.standard.set(attesaFino?.timeIntervalSince1970 ?? 0, forKey: "codiceAttesaFino")
    }
}
