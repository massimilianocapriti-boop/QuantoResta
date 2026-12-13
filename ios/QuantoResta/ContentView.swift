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

/// Le impostazioni: il collegamento con il PC arriva con il Task 10, Face ID con l'11, gli SMS con il 12.
struct ImpostazioniView: View {
    @EnvironmentObject var negozio: Negozio

    var body: some View {
        NavigationStack {
            List {
                Section("PC") {
                    Text(negozio.riepilogo.map { "Collegato a \($0.pc)" } ?? "Nessun PC collegato")
                }
            }
            .navigationTitle("Impostazioni")
        }
    }
}
