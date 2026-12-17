import SwiftUI
import QuantoRestaCore

/// "+ Spesa": una spesa (o un'entrata) in pochi secondi. Serve anche per cambiare una spesa
/// del telefono non ancora confermata dal PC.
struct NuovaSpesaView: View {
    enum Modo: String, CaseIterable, Identifiable {
        case contanti = "Contanti", carta = "Carta", satispay = "Satispay", entrata = "Entrata"
        var id: String { rawValue }
    }

    enum Carta: String, CaseIterable, Identifiable {
        case bper, bpercredito, nexi, revolut
        var id: String { rawValue }
        var nome: String {
            switch self {
            case .bper: return "Bancomat BPER"
            case .bpercredito: return "Credito BPER"
            case .nexi: return "Nexi"
            case .revolut: return "Revolut"
            }
        }
    }

    @EnvironmentObject var negozio: Negozio
    @Environment(\.dismiss) private var chiudi

    /// La spesa da cambiare, oppure nil per una nuova.
    let originale: Movimento?

    @State private var importo = ""
    @State private var modo = Modo.contanti
    @State private var carta = Carta.nexi
    @State private var categoria: String?
    @State private var giorno = Date()
    @State private var nota = ""
    @State private var errore: String?
    /// L'id della spesa nuova si sceglie una volta sola: due tocchi su Salva non fanno due spese.
    @State private var idNuovo = UUID().uuidString
    @State private var salvando = false
    @FocusState private var sullImporto: Bool

    init(originale: Movimento?) {
        self.originale = originale
        var bozza = originale
        #if DEBUG
        if originale == nil { bozza = FotoProva.bozza }
        #endif
        guard let m = bozza else { return }
        _importo = State(initialValue: Formato.casella(m.centesimi))
        _categoria = State(initialValue: m.categoria)
        _giorno = State(initialValue: Formato.data(m.data) ?? Date())
        _nota = State(initialValue: m.nota ?? "")
        switch m.tipo {
        case "entrata": _modo = State(initialValue: .entrata)
        case "spesa":
            _modo = State(initialValue: .carta)
            _carta = State(initialValue: Carta(rawValue: m.conto) ?? .nexi)
        default:
            _modo = State(initialValue: (m.portafoglio ?? m.conto) == "satispay" ? .satispay : .contanti)
        }
    }

    var body: some View {
        NavigationStack {
            Form {
                Section("Importo") {
                    HStack {
                        TextField("0,00", text: $importo)
                            .keyboardType(.decimalPad)
                            .font(.system(size: 34, weight: .semibold, design: .rounded))
                            .monospacedDigit()
                            .focused($sullImporto)
                        Text("€").font(.title2).foregroundStyle(Tema.testo2)
                    }
                }
                Section("Come") {
                    Picker("Come", selection: $modo) {
                        ForEach(Modo.allCases) { Text($0.rawValue).tag($0) }
                    }
                    .pickerStyle(.segmented)
                    if modo == .carta {
                        Picker("Carta", selection: $carta) {
                            ForEach(Carta.allCases) { Text($0.nome).tag($0) }
                        }
                        Text(carta == .revolut ? "Con Revolut la spesa è subito definitiva." : "Con la carta la spesa è provvisoria finché arriva l'estratto conto.")
                            .font(.footnote).foregroundStyle(Tema.testo2)
                    }
                }
                if modo != .entrata && !negozio.categorie.isEmpty {
                    Section("Categoria") {
                        LazyVGrid(columns: [GridItem(.adaptive(minimum: 104), spacing: 8)], spacing: 8) {
                            ForEach(negozio.categorie, id: \.id) { c in
                                Button { categoria = categoria == c.id ? nil : c.id } label: {
                                    Text(c.nome)
                                        .font(.footnote)
                                        .lineLimit(2)
                                        .multilineTextAlignment(.center)
                                        .frame(maxWidth: .infinity, minHeight: 36)
                                        .padding(.horizontal, 4)
                                        .foregroundStyle(categoria == c.id ? Tema.suPrimario : Tema.testo)
                                        .background(categoria == c.id ? Tema.primario : Tema.primarioChiaro,
                                                    in: RoundedRectangle(cornerRadius: 8))
                                }
                                .buttonStyle(.plain)
                            }
                        }
                        .padding(.vertical, 4)
                    }
                }
                Section {
                    DatePicker("Data", selection: $giorno, displayedComponents: .date)
                    TextField("Nota (facoltativa)", text: $nota)
                }
                if let errore = errore {
                    Text(errore).foregroundStyle(Tema.rosso)
                }
            }
            .navigationTitle(titolo)
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Annulla") { chiudi() } }
                ToolbarItem(placement: .confirmationAction) { Button("Salva") { salva() }.fontWeight(.semibold).disabled(salvando) }
            }
            .onAppear { if importo.isEmpty { sullImporto = true } }
        }
    }

    /// Dove va la spesa: conto, tipo e portafoglio come sul PC.
    var destinazione: (String, String, String?) {
        switch modo {
        case .contanti: return ("contanti", "portafoglio", "contanti")
        case .satispay: return ("satispay", "portafoglio", "satispay")
        case .carta: return (carta.rawValue, "spesa", nil)
        case .entrata: return ("bper", "entrata", nil)
        }
    }

    var titolo: String {
        if originale != nil { return "Modifica" }
        return modo == .entrata ? "Nuova entrata" : "Nuova spesa"
    }

    func salva() {
        guard !salvando else { return }
        guard let centesimi = Euro.leggi(importo) else {
            errore = "Scrivi l'importo, per esempio 12,50"
            return
        }
        let (conto, tipo, portafoglio) = destinazione
        let testoNota = nota.trimmingCharacters(in: .whitespacesAndNewlines)
        let m = Movimento(
            id: originale?.id ?? idNuovo,
            data: Formato.giorno(giorno),
            centesimi: modo == .entrata ? centesimi : -centesimi,
            descrizione: originale?.descrizione,
            esercente: originale?.esercente,
            categoria: modo == .entrata ? nil : categoria,
            conto: conto,
            tipo: tipo,
            portafoglio: portafoglio,
            provvisorio: modo == .carta && carta != .revolut,
            fonte: originale?.fonte ?? "iphone",
            chiave: originale?.chiave,
            nota: testoNota.isEmpty ? nil : testoNota,
            modificato: Formato.millisecondi(Date()),
            dispositivo: negozio.archivio.dispositivo,
            eliminato: false)
        salvando = true
        Task {
            if originale == nil {
                await negozio.aggiungi(m)
                chiudi()
            } else if await negozio.modifica(m) {
                chiudi()
            } else {
                errore = Negozio.giaSulPC
                salvando = false
            }
        }
    }
}
