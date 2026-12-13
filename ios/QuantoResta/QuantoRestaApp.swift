import SwiftUI
import QuantoRestaCore

@main
struct QuantoRestaApp: App {
    @StateObject private var negozio: Negozio
    @Environment(\.scenePhase) private var fase

    init() {
        #if DEBUG
        if let foto = FotoProva.negozio() {
            _negozio = StateObject(wrappedValue: foto)
            return
        }
        #endif
        _negozio = StateObject(wrappedValue: Negozio(archivio: .principale))
    }

    var body: some Scene {
        WindowGroup {
            ContentView()
                .environmentObject(negozio)
                .task {
                    #if DEBUG
                    await FotoProva.prepara(negozio)
                    #endif
                    await negozio.aggiorna()
                }
                .onChange(of: fase) { _, nuova in
                    switch nuova {
                    case .active: Task { await negozio.sincronizza() }
                    case .background: Sincronizzazione.programma()
                    default: break
                    }
                }
        }
        .backgroundTask(.appRefresh(Sincronizzazione.idAttivita)) { [negozio] in
            await negozio.sincronizza()
            await Sincronizzazione.programma()
        }
    }
}
