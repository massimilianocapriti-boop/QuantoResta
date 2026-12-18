import SwiftUI
import QuantoRestaCore

/// Impostazioni → "SMS delle carte": i passi dell'automazione e una prova con un SMS inventato.
struct SMSView: View {
    static let esempio = "Nexi: richiesta autorizzazione EUR 12.34 05/01 18.30 - NEGOZIO ESEMPIO 12345678 - CITTA - verifica le spese della tua Carta 0000 su nexi.it o App Nexi Pay"

    @State private var prova: [String]? = SMSView.provaIniziale

    var body: some View {
        ScrollViewReader { lettore in
            elenco
                .task {
                    guard SMSView.vaiAllaProva else { return }
                    try? await Task.sleep(nanoseconds: 400_000_000)
                    lettore.scrollTo("prova", anchor: .top)
                }
        }
        .navigationTitle("SMS delle carte")
    }

    var elenco: some View {
        List {
            Section {
                Text("Ogni SMS di Nexi «richiesta autorizzazione» diventa una spesa provvisoria con la carta Nexi, senza aprire l'app, anche con il telefono bloccato. Le cifre della carta non si salvano.")
                    .fixedSize(horizontal: false, vertical: true)
            }
            Section("Come si imposta, una volta sola") {
                passo(1, "Apri l'app Comandi, crea un nuovo comando e aggiungi l'automazione «Messaggio»: compare «Quando ricevo un messaggio in cui».")
                passo(2, "Nel filtro tocca «Mittente» e scegli «Messaggio», poi «contiene». Se resta una riga «Mittente» vuota, toglila con il − azzurro.")
                passo(3, "Nel riquadro scrivi: richiesta autorizzazione. Controlla la parola: autoRIZZAZIONE, con due Z, non «automazione».")
                passo(4, "Tocca la freccetta accanto a «messaggio in cui»: lascia acceso «Automazione» e spegni «Conferma prima di eseguire».")
                passo(5, "In basso tocca «Cerca», scrivi «segna spesa» e aggiungi l'azione «Segna spesa da SMS» di Quanto Resta.")
                passo(6, "Nell'azione tocca «Testo» e scegli «Input comando rapido». Il riquadro «Ricevi…» che compare in cima va lasciato così.")
                passo(7, "Tocca ‹ in alto a sinistra per uscire: il comando si salva da solo.")
            }
            Section {
                Button("Prova con un SMS di esempio") { prova = SMSView.leggiEsempio() }
                    .id("prova")
                if let righe = prova {
                    ForEach(righe, id: \.self) { Text($0) }
                }
            } footer: {
                Text("La prova legge un SMS inventato e mostra cosa diventerebbe, senza salvarlo.")
            }
        }
    }

    func passo(_ n: Int, _ testo: String) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            Text("\(n)")
                .font(.footnote.bold())
                .frame(width: 22, height: 22)
                .foregroundStyle(Tema.suPrimario)
                .background(Tema.primario, in: Circle())
            Text(testo).fixedSize(horizontal: false, vertical: true)
        }
    }

    /// Cosa diventerebbe l'SMS di esempio, senza salvarlo.
    static func leggiEsempio(ricevuto: Date = Date()) -> [String] {
        let esito = LettoreSMS.leggi(esempio, ricevuto: ricevuto, fuso: .current, dispositivo: "prova", id: "prova")
        var righe = [LettoreSMS.risposta(esito)]
        if case .spesa(let m) = esito {
            righe.append("Giorno: \(Mesi.breve(m.data)) · Carta Nexi · provvisoria")
            if let d = m.descrizione { righe.append("Descrizione: \(d)") }
            righe.append("Categoria: da scegliere sul PC")
        }
        return righe
    }

    static var provaIniziale: [String]? {
        #if DEBUG
        return FotoProva.scheda?.hasPrefix("sms") == true ? leggiEsempio(ricevuto: FotoProva.adesso) : nil
        #else
        return nil
        #endif
    }

    /// Solo per la foto "sms-prova": scorre fino al risultato della prova.
    static var vaiAllaProva: Bool {
        #if DEBUG
        return FotoProva.scheda == "sms-prova"
        #else
        return false
        #endif
    }
}
