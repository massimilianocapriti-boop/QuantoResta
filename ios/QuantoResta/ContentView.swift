import SwiftUI
import QuantoRestaCore

struct ContentView: View {
    enum Scheda: Hashable { case mese, spese, impostazioni }

    @EnvironmentObject var negozio: Negozio
    @EnvironmentObject var blocco: Blocco
    @State private var scheda: Scheda = ContentView.schedaIniziale

    var body: some View {
        ZStack {
            schede
            if blocco.bloccato {
                BloccoView(scopo: .apri).transition(.opacity)
            }
        }
        .animation(.easeOut(duration: 0.2), value: blocco.bloccato)
    }

    var schede: some View {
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
        case "impostazioni", "sms", "sms-prova": return .impostazioni
        default: return .mese
        }
        #else
        return .mese
        #endif
    }
}

/// Le impostazioni: il PC collegato, gli SMS delle carte, il codice e Face ID.
struct ImpostazioniView: View {
    @EnvironmentObject var negozio: Negozio
    @EnvironmentObject var blocco: Blocco
    @State private var collega = false
    @State private var chiediScollega = false
    @State private var attivaFaceID = false
    @State private var apriSMS = ImpostazioniView.smsIniziale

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
                Section("Spese dagli SMS") {
                    NavigationLink("SMS delle carte") { SMSView() }
                }
                Section("Codice di sblocco") {
                    if blocco.attivo {
                        Toggle("Apri con Face ID", isOn: Binding(
                            get: { blocco.faceID },
                            set: { if $0 { attivaFaceID = true } else { blocco.faceID = false } }))
                        Button("Blocca ora") { blocco.blocca() }
                    } else {
                        Text("Il codice è quello del programma sul PC: arriva al primo collegamento.")
                            .foregroundStyle(Tema.testo2)
                    }
                }
            }
            .navigationTitle("Impostazioni")
            .navigationDestination(isPresented: $apriSMS) { SMSView() }
            .sheet(isPresented: $attivaFaceID) { BloccoView(scopo: .attivaFaceID) { attivaFaceID = false } }
            .sheet(isPresented: $collega) { CollegaView() }
            .confirmationDialog("Scollegare il PC?", isPresented: $chiediScollega, titleVisibility: .visible) {
                Button("Scollega", role: .destructive) { Task { await negozio.scollega() } }
            } message: {
                Text("Le spese non ancora passate al PC restano sul telefono e partono quando lo ricolleghi.")
            }
        }
    }

    /// Solo per la foto di prova "sms": si apre direttamente la pagina degli SMS.
    static var smsIniziale: Bool {
        #if DEBUG
        return FotoProva.scheda?.hasPrefix("sms") == true
        #else
        return false
        #endif
    }

    /// "Ultimo collegamento: oggi alle 21:04", come sul PC.
    var ultimoCollegamento: String {
        guard let d = negozio.ultimoContatto else { return "Ancora nessun collegamento" }
        if Formato.giorno(d) == Formato.giorno(negozio.adesso()) { return "Ultimo collegamento: oggi alle \(Formato.ora(d))" }
        return "Ultimo collegamento: \(Mesi.breve(Formato.giorno(d))) alle \(Formato.ora(d))"
    }
}
