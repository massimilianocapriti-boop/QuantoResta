import SwiftUI
import AVFoundation
import VisionKit
import QuantoRestaCore

/// "Collega il PC": si inquadra il QR che il PC mostra con "Collega iPhone".
struct CollegaView: View {
    @EnvironmentObject var negozio: Negozio
    @Environment(\.dismiss) private var chiudi
    @State private var errore: String?
    @State private var inCorso = false
    /// La fotocamera si può usare solo dopo il permesso: si chiede all'apertura di questa schermata.
    @State private var fotocamera = CollegaView.fotocameraPronta
    @State private var negata = false

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    Riquadro {
                        passo(1, "Sul PC apri Quanto Resta, vai in Impostazioni e premi «Collega iPhone».")
                        passo(2, "Inquadra qui sotto il codice che compare sul PC.")
                        passo(3, "Il telefono e il PC devono essere sulla stessa rete Wi-Fi di casa.")
                    }
                    if fotocamera {
                        LettoreQR { testo in leggi(testo) }
                            .frame(height: 320)
                            .clipShape(RoundedRectangle(cornerRadius: 16))
                    } else if negata {
                        Riquadro {
                            Label("La fotocamera è spenta per Quanto Resta.", systemImage: "camera")
                                .font(.headline)
                            Text("Per leggere il codice del PC accendila nelle Impostazioni dell'iPhone.")
                                .foregroundStyle(Tema.testo2)
                            Button("Apri Impostazioni") {
                                if let u = URL(string: UIApplication.openSettingsURLString) { UIApplication.shared.open(u) }
                            }
                        }
                    } else {
                        Riquadro {
                            Label("La fotocamera non è disponibile.", systemImage: "camera")
                                .font(.headline)
                            Text("Inquadra il codice con l'app Fotocamera, tieni premuto il testo che compare, copialo e torna qui.")
                                .foregroundStyle(Tema.testo2)
                        }
                    }
                    Button { leggi(UIPasteboard.general.string ?? "") } label: {
                        Label("Incolla il codice", systemImage: "doc.on.clipboard")
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 12)
                            .foregroundStyle(Tema.primario)
                            .background(Tema.primarioChiaro, in: RoundedRectangle(cornerRadius: 12))
                    }
                    if inCorso { ProgressView("Collego il PC…").frame(maxWidth: .infinity) }
                    if let errore = errore {
                        Text(errore).foregroundStyle(Tema.rosso)
                    }
                }
                .padding()
            }
            .background(Tema.fondo)
            .navigationTitle("Collega il PC")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Annulla") { chiudi() } }
            }
            .task { await chiediFotocamera() }
        }
    }

    /// Alla prima apertura iOS chiede il permesso; se l'utente l'ha negato, si spiega dove riaccenderla.
    func chiediFotocamera() async {
        guard DataScannerViewController.isSupported else { return }
        if AVCaptureDevice.authorizationStatus(for: .video) == .notDetermined {
            _ = await AVCaptureDevice.requestAccess(for: .video)
        }
        let stato = AVCaptureDevice.authorizationStatus(for: .video)
        negata = stato == .denied || stato == .restricted
        fotocamera = CollegaView.fotocameraPronta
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

    static var fotocameraPronta: Bool {
        DataScannerViewController.isSupported && DataScannerViewController.isAvailable
    }

    func leggi(_ testo: String) {
        guard !inCorso else { return }
        guard let dati = DatiCollegamento.leggi(qr: testo.trimmingCharacters(in: .whitespacesAndNewlines)) else {
            errore = "Questo non è il codice di Quanto Resta: usa quello che compare sul PC con «Collega iPhone»."
            return
        }
        errore = nil
        inCorso = true
        Task {
            await negozio.collega(dati)
            inCorso = false
            chiudi()
        }
    }
}

/// La fotocamera che legge i QR (VisionKit).
struct LettoreQR: UIViewControllerRepresentable {
    let trovato: (String) -> Void

    func makeUIViewController(context: Context) -> DataScannerViewController {
        let v = DataScannerViewController(recognizedDataTypes: [.barcode(symbologies: [.qr])],
                                          qualityLevel: .balanced, recognizesMultipleItems: false,
                                          isHighFrameRateTrackingEnabled: false, isHighlightingEnabled: true)
        v.delegate = context.coordinator
        return v
    }

    func updateUIViewController(_ v: DataScannerViewController, context: Context) {
        if !v.isScanning { try? v.startScanning() }
    }

    static func dismantleUIViewController(_ v: DataScannerViewController, coordinator: Coordinatore) {
        v.stopScanning()
    }

    func makeCoordinator() -> Coordinatore { Coordinatore(trovato: trovato) }

    final class Coordinatore: NSObject, DataScannerViewControllerDelegate {
        let trovato: (String) -> Void

        init(trovato: @escaping (String) -> Void) { self.trovato = trovato }

        func dataScanner(_ dataScanner: DataScannerViewController, didAdd addedItems: [RecognizedItem], allItems: [RecognizedItem]) {
            for item in addedItems {
                if case .barcode(let codice) = item, let testo = codice.payloadStringValue { trovato(testo) }
            }
        }
    }
}
