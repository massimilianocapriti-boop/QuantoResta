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
                .environmentObject(negozio.blocco)
                .overlay {
                    // Nell'elenco delle app aperte non si vedono gli importi.
                    if fase != .active && negozio.blocco.attivo { Tema.fondo.ignoresSafeArea() }
                }
                .task {
                    #if DEBUG
                    await FotoProva.prepara(negozio)
                    #endif
                    await negozio.aggiorna()
                }
                .onChange(of: fase) { _, nuova in
                    switch nuova {
                    case .active:
                        negozio.blocco.tornaAttiva()
                        Task { await negozio.sincronizza() }
                    case .background:
                        negozio.blocco.entraInBackground()
                        Sincronizzazione.programma()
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
