import SwiftUI
import QuantoRestaCore

/// Le ultime spese: "Da controllare" in cima, poi quelle del telefono e del PC.
struct SpeseView: View {
    @EnvironmentObject var negozio: Negozio
    @State private var daModificare: Movimento?
    @State private var avviso: String?

    var body: some View {
        NavigationStack {
            List {
                if !negozio.voci.isEmpty {
                    Section("Da controllare") {
                        ForEach(negozio.voci) { v in
                            voce(v).swipeActions {
                                Button("Togli", role: .destructive) { Task { await negozio.togliVoce(id: v.id) } }
                            }
                        }
                    }
                }
                Section {
                    if negozio.righe.isEmpty {
                        Text("Nessuna spesa").foregroundStyle(Tema.testo2)
                    }
                    ForEach(negozio.righe) { r in
                        riga(r).swipeActions {
                            if r.sulTelefono {
                                Button("Elimina", role: .destructive) {
                                    Task {
                                        let ok = await negozio.elimina(id: r.id)
                                        if !ok { avviso = Negozio.giaSulPC }
                                    }
                                }
                                Button("Modifica") { daModificare = r.movimento }.tint(Tema.primario)
                            }
                        }
                    }
                }
            }
            .scrollContentBackground(.hidden)
            .background(Tema.fondo)
            .navigationTitle("Spese")
            .refreshable { await negozio.sincronizza() }
            .toolbar { ToolbarItem(placement: .topBarTrailing) { Occhio() } }
            .sheet(item: $daModificare) { m in NuovaSpesaView(originale: m) }
            .alert(avviso ?? "", isPresented: Binding(get: { avviso != nil }, set: { if !$0 { avviso = nil } })) {
                Button("OK", role: .cancel) {}
            }
        }
    }

    func riga(_ r: RigaSpesa) -> some View {
        let m = r.movimento
        var dettagli = [Mesi.breve(m.data), negozio.nomeConto(m.portafoglio ?? m.conto)]
        if let c = negozio.nomeCategoria(m.categoria), c != negozio.titolo(m) { dettagli.append(c) }
        return HStack(alignment: .firstTextBaseline) {
            VStack(alignment: .leading, spacing: 3) {
                Text(negozio.titolo(m)).lineLimit(2)
                Text(dettagli.joined(separator: " · "))
                    .font(.caption)
                    .foregroundStyle(Tema.testo2)
                    .fixedSize(horizontal: false, vertical: true)
                if m.provvisorio || r.sulTelefono {
                    HStack(spacing: 6) {
                        if m.provvisorio { Text("provvisoria").foregroundStyle(Tema.arancio) }
                        if r.sulTelefono {
                            Text("sul telefono")
                                .padding(.horizontal, 6).padding(.vertical, 1)
                                .background(Tema.primarioChiaro, in: Capsule())
                                .foregroundStyle(Tema.primario)
                        }
                    }
                    .font(.caption)
                }
            }
            Spacer(minLength: 8)
            Cifra(centesimi: m.centesimi)
                .monospacedDigit()
                .foregroundStyle(m.centesimi < 0 ? Tema.testo : Tema.primario)
        }
        .listRowBackground(Tema.superficie)
    }

    func voce(_ v: Voce) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            if let m = v.movimento {
                HStack {
                    Text(negozio.titolo(m)).lineLimit(1)
                    Spacer()
                    Cifra(centesimi: m.centesimi).monospacedDigit()
                }
                Text(Mesi.breve(m.data)).font(.caption).foregroundStyle(Tema.testo2)
            } else if let t = v.testo {
                Text(t).font(.callout).lineLimit(3)
            }
            HStack(alignment: .firstTextBaseline, spacing: 4) {
                Image(systemName: "exclamationmark.circle")
                Text(v.errore)
            }
            .font(.caption)
            .foregroundStyle(Tema.rosso)
        }
        .listRowBackground(Tema.superficie)
    }
}
