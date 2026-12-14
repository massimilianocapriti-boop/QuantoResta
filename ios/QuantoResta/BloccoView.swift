import SwiftUI
import QuantoRestaCore

/// La schermata del codice: 6 cifre, come il codice di sblocco del PC.
struct BloccoView: View {
    enum Scopo { case apri, attivaFaceID }

    let scopo: Scopo
    var fatto: () -> Void = {}

    @EnvironmentObject var blocco: Blocco
    @State private var cifre = ""
    @State private var messaggio: String?
    @State private var controllo = false

    var body: some View {
        VStack(spacing: 22) {
            Spacer(minLength: 20)
            Image(systemName: "lock.fill")
                .font(.system(size: 34))
                .foregroundStyle(Tema.primario)
            Text(scopo == .apri ? "Quanto Resta" : "Attiva Face ID")
                .font(.title2.bold())
            Text("Scrivi il codice di sblocco del programma sul PC")
                .multilineTextAlignment(.center)
                .foregroundStyle(Tema.testo2)
            HStack(spacing: 16) {
                ForEach(0..<6, id: \.self) { i in
                    Circle()
                        .fill(i < cifre.count ? Tema.primario : Color.clear)
                        .overlay(Circle().stroke(Tema.primario, lineWidth: 1.5))
                        .frame(width: 14, height: 14)
                }
            }
            .accessibilityElement()
            .accessibilityLabel("\(cifre.count) cifre su 6")
            TimelineView(.periodic(from: .now, by: 1)) { contesto in
                let attesa = blocco.secondiDiAttesa(contesto.date)
                Text(attesa > 0 ? "Troppi tentativi: riprova tra \(Formato.durata(attesa))" : (messaggio ?? " "))
                    .font(.subheadline)
                    .foregroundStyle(Tema.rosso)
                    .multilineTextAlignment(.center)
            }
            Spacer(minLength: 10)
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 18), count: 3), spacing: 14) {
                ForEach(["1", "2", "3", "4", "5", "6", "7", "8", "9", "faceid", "0", "cancella"], id: \.self) { tasto($0) }
            }
            .frame(maxWidth: 300)
            if scopo == .attivaFaceID {
                Button("Annulla") { fatto() }.padding(.top, 4)
            }
        }
        .padding()
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Tema.fondo.ignoresSafeArea())
        .tint(Tema.primario)
        .task { if scopo == .apri { await blocco.sbloccaConFaceID() } }
    }

    @ViewBuilder
    func tasto(_ t: String) -> some View {
        switch t {
        case "faceid":
            if scopo == .apri && blocco.faceID {
                Button { Task { await blocco.sbloccaConFaceID() } } label: {
                    Image(systemName: "faceid").font(.title).frame(width: 72, height: 72)
                }
                .accessibilityLabel("Apri con Face ID")
            } else {
                Color.clear.frame(width: 72, height: 72)
            }
        case "cancella":
            Button { if !cifre.isEmpty { cifre.removeLast() } } label: {
                Image(systemName: "delete.left").font(.title2).frame(width: 72, height: 72)
            }
            .accessibilityLabel("Cancella")
            .disabled(cifre.isEmpty || controllo)
        default:
            Button { premi(t) } label: {
                Text(t)
                    .font(.system(size: 30, weight: .regular, design: .rounded))
                    .foregroundStyle(Tema.testo)
                    .frame(width: 72, height: 72)
                    .background(Tema.superficie, in: Circle())
                    .overlay(Circle().stroke(Tema.linea, lineWidth: 1))
            }
            .disabled(controllo)
        }
    }

    func premi(_ c: String) {
        guard !controllo, cifre.count < 6 else { return }
        cifre += c
        messaggio = nil
        guard cifre.count == 6 else { return }
        let codice = cifre
        controllo = true
        Task {
            let esito = await blocco.prova(codice)
            controllo = false
            cifre = ""
            switch esito {
            case .giusto:
                if scopo == .attivaFaceID { blocco.faceID = true }
                fatto()
            case .sbagliato:
                messaggio = "Codice sbagliato"
            case .attendi:
                messaggio = nil
            }
        }
    }
}

/// Un importo che l'occhio può nascondere.
struct Cifra: View {
    let centesimi: Int64
    @AppStorage("nascondi") private var nascondi = false

    var body: some View {
        Text(nascondi ? "••••• €" : Formato.euro(centesimi))
            .accessibilityLabel(nascondi ? "importo nascosto" : Formato.euro(centesimi))
    }
}

/// L'occhio in alto a destra: nasconde o mostra gli importi in tutte le schede.
struct Occhio: View {
    @AppStorage("nascondi") private var nascondi = false

    var body: some View {
        Button { nascondi.toggle() } label: {
            Image(systemName: nascondi ? "eye.slash" : "eye")
        }
        .accessibilityLabel(nascondi ? "Mostra gli importi" : "Nascondi gli importi")
    }
}
