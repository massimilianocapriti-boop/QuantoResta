import SwiftUI
import QuantoRestaCore

struct ContentView: View {
    enum Scheda: Hashable { case mese, spese, impostazioni }

    @EnvironmentObject var negozio: Negozio
    @State private var scheda: Scheda = ContentView.schedaIniziale

    var body: some View {
        TabView(selection: $scheda) {
            MeseView()
                .tabItem { Label("Mese", systemImage: "eurosign.circle") }
                .tag(Scheda.mese)
            SpeseView()
                .tabItem { Label("Spese", systemImage: "list.bullet") }
                .tag(Scheda.spese)
            ImpostazioniView()
                .tabItem { Label("Impostazioni", systemImage: "gearshape") }
                .tag(Scheda.impostazioni)
        }
        .tint(Tema.primario)
    }

    static var schedaIniziale: Scheda {
        #if DEBUG
        switch FotoProva.scheda {
        case "spese": return .spese
        case "impostazioni": return .impostazioni
        default: return .mese
        }
        #else
        return .mese
        #endif
    }
}

/// Le impostazioni: il PC collegato (Face ID arriva con il Task 11, gli SMS con il 12).
struct ImpostazioniView: View {
    @EnvironmentObject var negozio: Negozio
    @State private var collega = false
    @State private var chiediScollega = false

    var body: some View {
        NavigationStack {
            List {
                Section("PC") {
                    if let d = negozio.collegamento {
                        LabeledContent("Collegato a", value: d.pc)
                        Text(ultimoCollegamento).foregroundStyle(Tema.testo2)
                        if let testo = negozio.testoAvviso { Text(testo).foregroundStyle(Tema.arancio) }
                        Button("Collega ora") { Task { await negozio.sincronizza() } }
                        Button("Collega con un codice nuovo") { collega = true }
                        Button("Scollega", role: .destructive) { chiediScollega = true }
                    } else {
                        Text("Nessun PC collegato")
                        Button("Collega il PC") { collega = true }
                    }
                }
            }
            .navigationTitle("Impostazioni")
            .sheet(isPresented: $collega) { CollegaView() }
            .confirmationDialog("Scollegare il PC?", isPresented: $chiediScollega, titleVisibility: .visible) {
                Button("Scollega", role: .destructive) { negozio.scollega() }
            } message: {
                Text("Le spese non ancora passate al PC restano sul telefono e partono quando lo ricolleghi.")
            }
        }
    }

    /// "Ultimo collegamento: oggi alle 21:04", come sul PC.
    var ultimoCollegamento: String {
        guard let d = negozio.ultimoContatto else { return "Ancora nessun collegamento" }
        if Formato.giorno(d) == Formato.giorno(negozio.adesso()) { return "Ultimo collegamento: oggi alle \(Formato.ora(d))" }
        return "Ultimo collegamento: \(Mesi.breve(Formato.giorno(d))) alle \(Formato.ora(d))"
    }
}
