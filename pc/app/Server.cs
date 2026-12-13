// HTTP minimo solo su 127.0.0.1: pagine incorporate e /api/* (stesso schema del Calendario ferie).
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace QuantoResta.App
{
    static class Server
    {
        static TcpListener ascolto;
        static string origine;

        // Le prese di rete di .NET Framework passano ai processi figli (Edge, installatore):
        // senza questo la porta resterebbe occupata dopo la chiusura del programma.
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetHandleInformation(IntPtr hObject, int dwMask, int dwFlags);
        internal static void NonEreditare(Socket s) { try { SetHandleInformation(s.Handle, 1, 0); } catch (Exception) { } }

        public static void Avvia(int porta)
        {
            origine = "http://127.0.0.1:" + porta;
            Exception ultimo = null;
            for (int t = 0; t < 40 && ascolto == null; t++)
            {
                try
                {
                    var l = new TcpListener(IPAddress.Loopback, porta);
                    NonEreditare(l.Server);
                    l.Start();
                    ascolto = l;
                }
                catch (SocketException ex) { ultimo = ex; Thread.Sleep(500); }
            }
            if (ascolto == null)
                throw new Exception("La porta " + porta + " è occupata da un altro programma. " + (ultimo != null ? ultimo.Message : ""));
            var t2 = new Thread(Accetta);
            t2.IsBackground = true;
            t2.Start();
        }

        public static void Ferma()
        {
            try { if (ascolto != null) ascolto.Stop(); } catch (Exception) { }
        }

        static void Accetta()
        {
            while (true)
            {
                TcpClient c;
                try { c = ascolto.AcceptTcpClient(); } catch (Exception) { return; }
                ThreadPool.QueueUserWorkItem(delegate { Gestisci(c); });
            }
        }

        static void Gestisci(TcpClient c)
        {
            using (c)
            {
                try
                {
                    NonEreditare(c.Client);
                    c.ReceiveTimeout = 10000;
                    c.SendTimeout = 10000;
                    var s = c.GetStream();
                    string metodo, percorso;
                    Dictionary<string, string> h;
                    byte[] corpo;
                    if (!LeggiRichiesta(s, 4 * 1024 * 1024, out metodo, out percorso, out h, out corpo)) return;
                    Instrada(s, metodo, percorso, h, corpo);
                }
                catch (Exception ex) { Program.Registra("Richiesta non riuscita: " + ex.Message); }
            }
        }

        static int Cerca(byte[] pagliaio, int lunghezza, byte[] ago)
        {
            for (int i = 0; i + ago.Length <= lunghezza; i++)
            {
                int j = 0;
                while (j < ago.Length && pagliaio[i + j] == ago[j]) j++;
                if (j == ago.Length) return i;
            }
            return -1;
        }

        /// <summary>Legge testa e corpo di una richiesta HTTP; falso se è rotta o il corpo supera "massimo" byte.</summary>
        internal static bool LeggiRichiesta(NetworkStream s, int massimo, out string metodo, out string percorso, out Dictionary<string, string> h, out byte[] corpo)
        {
            metodo = null; percorso = null; corpo = new byte[0];
            h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var buf = new MemoryStream();
            var pezzo = new byte[8192];
            var fine = new byte[] { 13, 10, 13, 10 };
            int fineTesta = -1;
            while (fineTesta < 0)
            {
                int n = s.Read(pezzo, 0, pezzo.Length);
                if (n <= 0) return false;
                buf.Write(pezzo, 0, n);
                if (buf.Length > 65536) return false;
                fineTesta = Cerca(buf.GetBuffer(), (int)buf.Length, fine);
            }
            byte[] tutto = buf.ToArray();
            string[] righe = Encoding.ASCII.GetString(tutto, 0, fineTesta).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] prima = righe[0].Split(' ');
            if (prima.Length < 2) return false;
            metodo = prima[0].ToUpperInvariant();
            percorso = prima[1];
            for (int i = 1; i < righe.Length; i++)
            {
                int k = righe[i].IndexOf(':');
                if (k > 0) h[righe[i].Substring(0, k).Trim()] = righe[i].Substring(k + 1).Trim();
            }
            int lung = 0;
            string cl;
            if (h.TryGetValue("Content-Length", out cl) && !int.TryParse(cl, out lung)) return false;
            if (lung < 0 || lung > massimo) return false;
            corpo = new byte[lung];
            int presi = Math.Min(tutto.Length - (fineTesta + 4), lung);
            Array.Copy(tutto, fineTesta + 4, corpo, 0, presi);
            while (presi < lung)
            {
                int n = s.Read(corpo, presi, lung - presi);
                if (n <= 0) return false;
                presi += n;
            }
            return true;
        }

        const string TipoJson = "application/json; charset=utf-8";
        const string TipoTesto = "text/plain; charset=utf-8";

        static void Invia(Stream s, int codice, string tipo, string testo) { Invia(s, codice, tipo, testo, null); }

        static void Invia(Stream s, int codice, string tipo, string testo, string intestazione)
        {
            byte[] dati = new UTF8Encoding(false).GetBytes(testo ?? "");
            string motivo = codice == 200 ? "OK" : codice == 400 ? "Bad Request" : codice == 401 ? "Unauthorized" : codice == 403 ? "Forbidden"
                : codice == 404 ? "Not Found" : codice == 409 ? "Conflict" : codice == 429 ? "Too Many Requests" : codice == 502 ? "Bad Gateway"
                : codice == 503 ? "Service Unavailable" : "Internal Server Error";
            string testa = "HTTP/1.1 " + codice + " " + motivo + "\r\n"
                + (intestazione != null ? intestazione + "\r\n" : "")
                + "Content-Type: " + tipo + "\r\n"
                + "Content-Length: " + dati.Length + "\r\n"
                + "Cache-Control: no-store\r\n"
                + "X-Content-Type-Options: nosniff\r\n"
                + "X-Frame-Options: DENY\r\n"
                + "Connection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(testa);
            s.Write(hb, 0, hb.Length);
            s.Write(dati, 0, dati.Length);
            s.Flush();
        }

        static readonly Dictionary<string, string[]> FileWeb = new Dictionary<string, string[]>
        {
            { "/", new[] { "pagina.html", "text/html; charset=utf-8" } },
            { "/index.html", new[] { "pagina.html", "text/html; charset=utf-8" } },
            { "/stile.css", new[] { "stile.css", "text/css; charset=utf-8" } },
            { "/formato.js", new[] { "formato.js", "text/javascript; charset=utf-8" } },
            { "/qrcode.js", new[] { "qrcode.js", "text/javascript; charset=utf-8" } },
            { "/app.js", new[] { "app.js", "text/javascript; charset=utf-8" } },
        };

        static string Risorsa(string nome)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
            {
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        static void Instrada(Stream s, string metodo, string percorso, Dictionary<string, string> h, byte[] corpo)
        {
            // Risponde solo a chi lo chiama come 127.0.0.1 o localhost (niente DNS rebinding).
            string host;
            h.TryGetValue("Host", out host);
            if (host != "127.0.0.1:" + Program.Porta && host != "localhost:" + Program.Porta) { Invia(s, 403, TipoTesto, "Accesso negato."); return; }

            string solo = percorso;
            int q = solo.IndexOf('?');
            if (q >= 0) solo = solo.Substring(0, q);

            if (metodo == "GET" && FileWeb.ContainsKey(solo))
            {
                string testo = Risorsa(FileWeb[solo][0]);
                if (testo == null) { Invia(s, 404, TipoTesto, "Non trovato."); return; }
                Invia(s, 200, FileWeb[solo][1], testo);
                return;
            }
            if (!solo.StartsWith("/api/")) { Invia(s, 404, TipoTesto, "Non trovato."); return; }

            // Altri siti aperti nel browser non possono leggere né modificare i dati:
            // l'intestazione X-QuantoResta obbliga un controllo che il server non concede.
            string org;
            if (!h.ContainsKey("X-QuantoResta")) { Invia(s, 403, TipoTesto, "Accesso negato."); return; }
            if (h.TryGetValue("Origin", out org) && org != origine && org != "http://localhost:" + Program.Porta)
            { Invia(s, 403, TipoTesto, "Accesso negato."); return; }

            // Il codice di sblocco: senza la sessione (cookie qr-sessione) nessuna cifra esce da qui.
            string token = Cookie(h, "qr-sessione");
            string testoCorpo = new UTF8Encoding(false).GetString(corpo);
            if (solo == "/api/codice" || solo.StartsWith("/api/codice/", StringComparison.Ordinal))
            {
                string nuovo;
                var rc = Program.Sicurezza.GestisciCodice(metodo, percorso, testoCorpo, token, DateTime.Now, out nuovo);
                string cookie = nuovo == null ? null
                    : "Set-Cookie: qr-sessione=" + nuovo + "; Path=/; HttpOnly; SameSite=Strict" + (nuovo.Length == 0 ? "; Max-Age=0" : "");
                Invia(s, rc.codice, TipoJson, rc.json, cookie);
                return;
            }
            if (metodo == "GET" && solo == "/api/apri") { Finestra.Apri(); Invia(s, 200, TipoJson, "{}"); return; }
            if (metodo == "GET" && solo == "/api/stato") { Invia(s, 200, TipoJson, Stato(token)); return; }
            var negato = Program.Sicurezza.Controlla(metodo, percorso, testoCorpo, token, DateTime.Now);
            if (negato != null) { Invia(s, negato.codice, TipoJson, negato.json); return; }
            if (solo == "/api/iphone" || solo.StartsWith("/api/iphone/", StringComparison.Ordinal)) { Iphone(s, metodo, solo); return; }
            if (metodo == "POST" && solo == "/api/aggiorna")
            {
                string errore = Aggiornamento.Avvia();
                if (errore != null) { Invia(s, 400, TipoJson, Json.Scrivi(new Dictionary<string, object> { { "errore", errore } })); return; }
                Invia(s, 200, TipoJson, "{}");
                Program.Esci();
                return;
            }

            if (metodo == "GET" && solo == "/api/titoli/cerca") { CercaTitoli(s, percorso); return; }
            if (metodo == "POST" && solo == "/api/quotazioni/aggiorna")
            {
                int n = Program.AggiornaMercato(true);
                Invia(s, 200, TipoJson, Json.Scrivi(new Dictionary<string, object> { { "aggiornati", n } }));
                return;
            }

            Risposta r;
            lock (Program.Blocco) r = Api.Gestisci(Program.Archivio, Program.Quotazioni, metodo, percorso, testoCorpo, DateTime.Now);
            Invia(s, r.codice, TipoJson, r.json);
            // Un fondo nuovo o cambiato legge subito le buste; un titolo nuovo chiede subito il prezzo.
            if (r.codice == 200 && metodo == "POST" && solo == "/api/risparmi")
                ThreadPool.QueueUserWorkItem(delegate { Program.LavoriPeriodici(); });
            else if (r.codice == 200 && metodo == "POST" && solo == "/api/titoli")
                ThreadPool.QueueUserWorkItem(delegate { Program.AggiornaMercato(false); });
        }

        /// <summary>"Collega iPhone": stato, QR nuovo (la chiave vecchia smette di valere), Scollega.
        /// Collega e Scollega chiedono il codice (Sicurezza.RichiedeConferma).</summary>
        static void Iphone(Stream s, string metodo, string solo)
        {
            var c = Program.Collegamento;
            var r = new Dictionary<string, object>();
            if (metodo == "GET" && solo == "/api/iphone")
            {
                r["collegato"] = c.Attivo;
                r["ultimoContatto"] = c.UltimoContatto;
            }
            else if (metodo == "POST" && solo == "/api/iphone/collega")
            {
                string[] indirizzi = Program.Prova ? new[] { "127.0.0.1" } : IndirizziDiCasa();
                lock (Program.Blocco) r["qr"] = c.Nuovo(Environment.MachineName, indirizzi, Program.PortaPerIphone);
                Program.AggiornaIphone();
                Program.Registra("iPhone: nuovo collegamento (QR mostrato)");
            }
            else if (metodo == "POST" && solo == "/api/iphone/scollega")
            {
                lock (Program.Blocco) c.Scollega();
                Program.AggiornaIphone();
                Program.Registra("iPhone scollegato");
            }
            else { Invia(s, 404, TipoJson, Json.Scrivi(new Dictionary<string, object> { { "errore", "Pagina sconosciuta" } })); return; }
            Invia(s, 200, TipoJson, Json.Scrivi(r));
        }

        /// <summary>Gli IPv4 privati delle schede di rete attive, senza loopback e schede virtuali; prima quelle con il router.</summary>
        static string[] IndirizziDiCasa()
        {
            var con = new List<string>();
            var senza = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string nome = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    if (nome.Contains("virtual") || nome.Contains("vethernet") || nome.Contains("hyper-v") || nome.Contains("vmware")
                        || nome.Contains("virtualbox") || nome.Contains("wsl") || nome.Contains("bluetooth")) continue;
                    var p = ni.GetIPProperties();
                    bool router = false;
                    foreach (var g in p.GatewayAddresses) if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) router = true;
                    foreach (var u in p.UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] b = u.Address.GetAddressBytes();
                        bool privato = b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
                        if (!privato) continue;
                        string ip = u.Address.ToString();
                        if (con.Contains(ip) || senza.Contains(ip)) continue;
                        (router ? con : senza).Add(ip);
                    }
                }
            }
            catch (Exception ex) { Program.Registra("Indirizzi di rete non letti: " + ex.Message); }
            con.AddRange(senza);
            return con.ToArray();
        }

        /// <summary>Cerca un titolo su Yahoo: esce solo il testo scritto nella ricerca.</summary>
        static void CercaTitoli(Stream s, string percorso)
        {
            string testo = "";
            int i = percorso.IndexOf('?');
            if (i >= 0)
                foreach (var coppia in percorso.Substring(i + 1).Split('&'))
                    if (coppia.StartsWith("q=", StringComparison.Ordinal))
                        testo = Uri.UnescapeDataString(coppia.Substring(2).Replace('+', ' ')).Trim();
            if (testo.Length == 0) { Errore(s, 400, "Scrivi il nome o la sigla da cercare"); return; }
            if (Program.SenzaRete) { Errore(s, 503, "La ricerca non è disponibile adesso"); return; }
            string risposta = Rete.Scarica(Mercato.UrlRicerca(testo));
            if (risposta == null) { Errore(s, 502, "Il servizio dei prezzi non risponde"); return; }
            Invia(s, 200, TipoJson, Json.Scrivi(Mercato.LeggiRicerca(risposta)));
        }

        static void Errore(Stream s, int codice, string messaggio)
        {
            Invia(s, codice, TipoJson, Json.Scrivi(new Dictionary<string, object> { { "errore", messaggio } }));
        }

        static string Cookie(Dictionary<string, string> h, string nome)
        {
            string c;
            if (!h.TryGetValue("Cookie", out c)) return null;
            foreach (var parte in c.Split(';'))
            {
                string p = parte.Trim();
                if (p.StartsWith(nome + "=", StringComparison.Ordinal)) return p.Substring(nome.Length + 1);
            }
            return null;
        }

        static string Stato(string token)
        {
            string ultima = null;
            lock (Program.Blocco)
            {
                foreach (var m in Program.Archivio.Dati.movimenti)
                    if (!m.eliminato && m.tipo == "stipendio" && m.fonte == "busta" && (ultima == null || string.CompareOrdinal(m.data, ultima) > 0))
                        ultima = m.data;
            }
            return Json.Scrivi(new Dictionary<string, object>
            {
                { "versione", Aggiornamento.Etichetta(Aggiornamento.VersioneAttuale()) },
                { "versioneNuova", Aggiornamento.Etichetta(Aggiornamento.VersioneNuova()) },
                { "ultimaLetturaBuste", Program.UltimaBusta },
                { "ultimaBusta", ultima },
                { "ultimoBackup", Program.UltimoBackup },
                { "fileDati", Program.Archivio.Percorso },
                { "sbloccato", Program.Sicurezza.Sbloccato(token, DateTime.Now) }
            });
        }
    }
}
