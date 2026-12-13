import AppIntents
import QuantoRestaCore

/// L'azione per i Comandi rapidi: l'automazione "Messaggio" le passa il testo di ogni SMS Nexi
/// di richiesta autorizzazione. Gira senza aprire l'app e anche con l'app bloccata: non mostra
/// importi del mese, segna solo la spesa.
struct SegnaSpesaDaSMS: AppIntent {
    static let title: LocalizedStringResource = "Segna spesa da SMS"
    static let openAppWhenRun = false

    @Parameter(title: "Testo")
    var testo: String

    func perform() async throws -> some IntentResult & ReturnsValue<String> & ProvidesDialog {
        let esito = await Archivio.principale.aggiungiSMS(testo: testo, ricevuto: Date())
        let risposta = LettoreSMS.risposta(esito)
        return .result(value: risposta, dialog: IntentDialog(stringLiteral: risposta))
    }
}

struct QuantoRestaShortcuts: AppShortcutsProvider {
    static var appShortcuts: [AppShortcut] {
        AppShortcut(intent: SegnaSpesaDaSMS(),
                    phrases: ["Segna spesa da SMS in \(.applicationName)"],
                    shortTitle: "Segna spesa da SMS",
                    systemImageName: "message")
    }
}
