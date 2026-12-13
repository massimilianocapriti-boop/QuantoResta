import SwiftUI
import QuantoRestaCore

@main
struct QuantoRestaApp: App {
    @StateObject private var negozio: Negozio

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
        }
    }
}
