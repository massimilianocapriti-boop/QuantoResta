import Foundation
import Network

/// La rete di casa: trovare il PC con Bonjour e mandargli una busta.
enum Rete {
    static let tipo = "_quantoresta._tcp"

    static let sessione: URLSession = {
        let c = URLSessionConfiguration.ephemeral
        c.timeoutIntervalForRequest = 8
        c.timeoutIntervalForResource = 8
        c.waitsForConnectivity = false
        return URLSession(configuration: c)
    }()

    /// Manda la busta a `http://<host>:<porta>/iphone`; lo stato HTTP e il corpo della risposta.
    static func manda(_ busta: Data, a host: String, porta: Int) async throws -> (Int, Data) {
        var c = URLComponents()
        c.scheme = "http"
        c.host = host
        c.port = porta
        c.path = "/iphone"
        guard let url = c.url else { throw URLError(.badURL) }
        var richiesta = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 8)
        richiesta.httpMethod = "POST"
        richiesta.setValue("application/octet-stream", forHTTPHeaderField: "Content-Type")
        richiesta.httpBody = busta
        let (dati, risposta) = try await sessione.data(for: richiesta)
        return ((risposta as? HTTPURLResponse)?.statusCode ?? 0, dati)
    }

    /// Gli indirizzi IPv4 del PC che si annuncia con questo id, cercati al massimo per `attesa` secondi.
    static func cercaPC(id: String, attesa: TimeInterval = 3) async -> [String] {
        var indirizzi: [String] = []
        for servizio in await cercaServizi(id: id, attesa: attesa) {
            if let ip = await risolvi(servizio, attesa: 3) { indirizzi.append(ip) }
        }
        return indirizzi
    }

    static func cercaServizi(id: String, attesa: TimeInterval) async -> [NWEndpoint] {
        await withCheckedContinuation { (continua: CheckedContinuation<[NWEndpoint], Never>) in
            let una = UnaVolta(continua)
            let browser = NWBrowser(for: .bonjourWithTXTRecord(type: tipo, domain: "local."), using: .tcp)
            let coda = DispatchQueue(label: "quantoresta.bonjour")
            browser.browseResultsChangedHandler = { risultati, _ in
                let trovati = Rete.delPC(risultati, id: id)
                if !trovati.isEmpty {
                    una.fine(trovati)
                    browser.cancel()
                }
            }
            browser.stateUpdateHandler = { stato in
                if case .failed = stato {
                    una.fine([])
                    browser.cancel()
                }
            }
            browser.start(queue: coda)
            coda.asyncAfter(deadline: .now() + attesa) {
                una.fine(Rete.delPC(browser.browseResults, id: id))
                browser.cancel()
            }
        }
    }

    static func delPC(_ risultati: Set<NWBrowser.Result>, id: String) -> [NWEndpoint] {
        risultati.compactMap { r in
            if case .bonjour(let txt) = r.metadata, txt["id"] == id { return r.endpoint }
            return nil
        }
    }

    /// L'indirizzo IPv4 di un servizio Bonjour: si apre una connessione e si guarda dove arriva.
    static func risolvi(_ servizio: NWEndpoint, attesa: TimeInterval) async -> String? {
        await withCheckedContinuation { (continua: CheckedContinuation<String?, Never>) in
            let una = UnaVolta(continua)
            let parametri = NWParameters.tcp
            if let ip = parametri.defaultProtocolStack.internetProtocol as? NWProtocolIP.Options { ip.version = .v4 }
            let connessione = NWConnection(to: servizio, using: parametri)
            let coda = DispatchQueue(label: "quantoresta.risolvi")
            connessione.stateUpdateHandler = { stato in
                switch stato {
                case .ready:
                    var indirizzo: String?
                    if case .hostPort(let host, _)? = connessione.currentPath?.remoteEndpoint, case .ipv4(let a) = host {
                        indirizzo = "\(a)".components(separatedBy: "%")[0]
                    }
                    una.fine(indirizzo)
                    connessione.cancel()
                case .failed, .cancelled:
                    una.fine(nil)
                default:
                    break
                }
            }
            connessione.start(queue: coda)
            coda.asyncAfter(deadline: .now() + attesa) {
                una.fine(nil)
                connessione.cancel()
            }
        }
    }
}

/// Riprende un'attesa una volta sola, anche se più gestori arrivano insieme.
private final class UnaVolta<T>: @unchecked Sendable {
    private let blocco = NSLock()
    private var continua: CheckedContinuation<T, Never>?

    init(_ c: CheckedContinuation<T, Never>) { continua = c }

    func fine(_ valore: T) {
        blocco.lock()
        let c = continua
        continua = nil
        blocco.unlock()
        c?.resume(returning: valore)
    }
}
