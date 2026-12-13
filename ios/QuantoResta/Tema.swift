import SwiftUI
import UIKit

/// I colori della finestra del PC (stile.css), in chiaro e in scuro.
enum Tema {
    static let fondo = Color(chiaro: 0xf1f4f3, scuro: 0x121413)
    static let superficie = Color(chiaro: 0xffffff, scuro: 0x191919)
    static let testo = Color(chiaro: 0x191919, scuro: 0xefefef)
    static let testo2 = Color(chiaro: 0x5c6461, scuro: 0xa3aaa7)
    static let linea = Color(chiaro: 0xe1e5e3, scuro: 0x2f3432)
    static let primario = Color(chiaro: 0x0f5e59, scuro: 0x5cc2b8)
    static let primarioChiaro = Color(chiaro: 0xe3f0ee, scuro: 0x1d3331)
    static let suPrimario = Color(chiaro: 0xffffff, scuro: 0x0b2422)
    static let rosso = Color(chiaro: 0xb3261e, scuro: 0xff8a80)
    static let arancio = Color(chiaro: 0x9a4a10, scuro: 0xf3a66e)
}

extension Color {
    init(chiaro: UInt32, scuro: UInt32) {
        self.init(UIColor { tratti in
            let rgb = tratti.userInterfaceStyle == .dark ? scuro : chiaro
            return UIColor(red: CGFloat((rgb >> 16) & 0xff) / 255, green: CGFloat((rgb >> 8) & 0xff) / 255,
                           blue: CGFloat(rgb & 0xff) / 255, alpha: 1)
        })
    }
}

/// Un riquadro bianco con gli angoli arrotondati, come le schede del PC.
struct Riquadro<Contenuto: View>: View {
    @ViewBuilder var contenuto: Contenuto

    var body: some View {
        VStack(alignment: .leading, spacing: 10) { contenuto }
            .padding(16)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Tema.superficie, in: RoundedRectangle(cornerRadius: 14))
            .overlay(RoundedRectangle(cornerRadius: 14).stroke(Tema.linea, lineWidth: 1))
    }
}

/// Una riga "nome ……… cifra".
struct RigaCifra: View {
    let nome: String
    var nota: String? = nil
    let centesimi: Int64
    var grassetto = false

    var body: some View {
        HStack(alignment: .firstTextBaseline) {
            Text(nome).fontWeight(grassetto ? .semibold : .regular)
            if let nota = nota {
                Text(nota).font(.footnote).foregroundStyle(Tema.testo2)
            }
            Spacer(minLength: 8)
            Text(Formato.euro(centesimi))
                .monospacedDigit()
                .fontWeight(grassetto ? .semibold : .regular)
                .foregroundStyle(centesimi < 0 ? Tema.rosso : Tema.testo)
        }
    }
}
