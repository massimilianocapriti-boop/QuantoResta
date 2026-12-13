import SwiftUI
import QuantoRestaCore

@main
struct QuantoRestaApp: App {
    var body: some Scene {
        WindowGroup {
            VStack(spacing: 12) {
                Text("Quanto Resta")
                    .font(.largeTitle.bold())
                    .foregroundStyle(Color(red: 0x14 / 255, green: 0x52 / 255, blue: 0x4a / 255))
                Text("Formato \(Versione.formato)")
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
        }
    }
}
