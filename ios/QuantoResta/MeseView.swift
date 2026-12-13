import SwiftUI
import QuantoRestaCore

/// Il mese, con gli stessi numeri della Home del PC corretti dalla stima.
struct MeseView: View {
    @EnvironmentObject var negozio: Negozio
    @State private var nuovaSpesa = MeseView.apriNuovaSpesa

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    if let testo = negozio.testoAvviso { avviso(testo) }
                    if let r = negozio.riepilogo, let s = negozio.stima {
                        if s.meseVecchio { avviso(Mesi.avvisoMeseVecchio(r.mese.mese)) }
                        tiRestano(s)
                        Riquadro {
                            RigaCifra(nome: "Già spesi", centesimi: -s.spese)
                            RigaCifra(nome: "Ancora da pagare", centesimi: -r.mese.daPagare)
                            RigaCifra(nome: "Messi da parte", centesimi: -r.mese.messiDaParte)
                        }
                        if r.saldi.qualcunoSeguito { conti(s) }
                        VStack(alignment: .leading, spacing: 4) {
                            Text(Formato.aggiornato(r.ora, adesso: negozio.adesso()))
                            if s.daMandare > 0 { Text(Formato.stima(s.daMandare)).foregroundStyle(Tema.arancio) }
                        }
                        .font(.footnote)
                        .foregroundStyle(Tema.testo2)
                    } else {
                        Riquadro {
                            Text("Ancora nessun dato dal PC").font(.headline)
                            Text("Collega il PC in Impostazioni: qui vedrai quanto ti resta fino a fine mese. Intanto puoi già segnare le spese.")
                                .foregroundStyle(Tema.testo2)
                            if let s = negozio.stima, s.daMandare > 0 { Text(Formato.stima(s.daMandare)).font(.footnote) }
                        }
                    }
                    Button { nuovaSpesa = true } label: {
                        Label("Spesa", systemImage: "plus")
                            .font(.headline)
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 14)
                            .foregroundStyle(Tema.suPrimario)
                            .background(Tema.primario, in: RoundedRectangle(cornerRadius: 12))
                    }
                    .accessibilityLabel("Nuova spesa")
                }
                .padding()
            }
            .background(Tema.fondo)
            .navigationTitle(negozio.riepilogo.map { Mesi.esteso($0.mese.mese) } ?? "Quanto Resta")
            .refreshable { await negozio.aggiorna() }
            .sheet(isPresented: $nuovaSpesa) { NuovaSpesaView(originale: nil) }
        }
    }

    func tiRestano(_ s: Stima) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("Ti restano").font(.headline).foregroundStyle(Tema.suPrimario.opacity(0.85))
            Text(Formato.euro(s.tiRestano))
                .font(.system(size: 40, weight: .bold, design: .rounded))
                .monospacedDigit()
                .minimumScaleFactor(0.5)
                .lineLimit(1)
                .foregroundStyle(Tema.suPrimario)
            if s.giorniRimasti > 0 {
                Text("\(s.giorniRimasti == 1 ? "1 giorno" : "\(s.giorniRimasti) giorni") · \(Formato.euro(s.alGiorno))/giorno")
                    .foregroundStyle(Tema.suPrimario.opacity(0.85))
            }
        }
        .padding(18)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(s.tiRestano < 0 ? Tema.rosso : Tema.primario, in: RoundedRectangle(cornerRadius: 16))
    }

    func conti(_ s: Stima) -> some View {
        Riquadro {
            Text("Nei tuoi conti").font(.headline)
            ForEach(s.conti.filter { $0.seguito }, id: \.conto) { c in
                RigaCifra(nome: c.nome, nota: c.tipo == "carta" ? "da pagare" : nil, centesimi: c.centesimi)
            }
            Divider()
            RigaCifra(nome: "Soldi tuoi oggi", centesimi: s.totale, grassetto: true)
        }
    }

    func avviso(_ testo: String) -> some View {
        Label(testo, systemImage: "exclamationmark.triangle")
            .font(.subheadline)
            .foregroundStyle(Tema.arancio)
            .padding(12)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Tema.superficie, in: RoundedRectangle(cornerRadius: 12))
    }

    static var apriNuovaSpesa: Bool {
        #if DEBUG
        return FotoProva.scheda == "nuova"
        #else
        return false
        #endif
    }
}
