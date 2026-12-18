// Quanto Resta per Windows: icona vicino all'orologio, server locale su 127.0.0.1:47816, finestra Edge --app.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QuantoResta.App
{
    static class Program
    {
        public const string Nome = "Quanto Resta";
        /// <summary>47816; nelle prove (QUANTORESTA_PROVA=1) 47817, così la finestra vera non parla mai
        /// con il programma di prova, che lavora su una copia dei dati poi buttata.</summary>
        public static int Porta
        {
            get { return Prova ? 47817 : 47816; }
        }
        /// <summary>La porta per l'iPhone: 47818 su tutte le schede di rete; in prova 47819 e solo su 127.0.0.1.</summary>
        public static int PortaPerIphone
        {
            get { return Prova ? 47819 : 47818; }
        }
        public static readonly object Blocco = new object();
        public static Archivio Archivio;
        public static Quotazioni Quotazioni;  // prezzi e cambi, in quotazioni.json (fuori da dati.json)
        public static Sicurezza Sicurezza;    // codice di sblocco (codice.json) e sessioni della finestra
        public static Collegamento Collegamento; // chiave del collegamento con l'iPhone (iphone.json; in prova iphone-prova.json)
        public static string UltimaBusta;     // data e ora dell'ultima lettura delle buste
        public static string UltimoBackup;    // data dell'ultima copia di sicurezza
        static System.Threading.Timer timer;

        /// <summary>Con QUANTORESTA_SENZA_RETE=1 (le prove) il programma non scarica niente.</summary>
        public static bool SenzaRete
        {
            get { return Environment.GetEnvironmentVariable("QUANTORESTA_SENZA_RETE") == "1"; }
        }

        /// <summary>Con QUANTORESTA_PROVA=1 (le prove) il programma non fa copie di sicurezza.</summary>
        public static bool Prova
        {
            get { return Environment.GetEnvironmentVariable("QUANTORESTA_PROVA") == "1"; }
        }

        public static string Cartella
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuantoResta"); }
        }

        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                int i = Array.IndexOf(args, "--installa");
                if (i >= 0 && i + 2 < args.Length) { Aggiornamento.Installa(args[i + 1], int.Parse(args[i + 2])); return; }
                Avvia(Array.IndexOf(args, "--sfondo") >= 0);
            }
            catch (Exception ex)
            {
                Registra("Avvio non riuscito: " + ex);
                MessageBox.Show("Quanto Resta non è riuscito ad avviarsi.\n\n" + ex.Message, Nome, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static void Avvia(bool sfondo)
        {
            bool nuovo;
            using (var unico = new Mutex(true, @"Local\QuantoResta-unico", out nuovo))
            {
                if (!nuovo)
                {
                    // Già aperto: chiede a quello di aprire la finestra e si chiude.
                    if (!sfondo) ChiediFinestra();
                    return;
                }
                Directory.CreateDirectory(Cartella);
                AvvioAutomatico();
                Archivio = new Archivio(Path.Combine(Cartella, "dati.json"));
                try { Archivio.Carica(); }
                catch (ArchivioIllegibile ex)
                {
                    Registra(ex.Message);
                    MessageBox.Show("Non riesco a leggere i tuoi dati e, per non perderli, non li tocco.\n\n" + ex.Message
                        + "\n\nScrivi a Claude per farti aiutare a recuperarli.", Nome, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                Quotazioni = Quotazioni.Carica(Path.Combine(Cartella, "quotazioni.json"));
                try { Sicurezza = new Sicurezza(new Codice(Path.Combine(Cartella, "codice.json"), Codice.IterazioniNormali)); }
                catch (InvalidDataException ex)
                {
                    Registra(ex.Message);
                    MessageBox.Show("Non riesco a leggere il file del codice di sblocco e, per sicurezza, non apro i dati.\n\n" + ex.Message
                        + "\n\nScrivi a Claude per farti aiutare.", Nome, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                // Windows bloccato o PC in sospensione: la finestra chiede di nuovo il codice.
                SystemEvents.SessionSwitch += SessioneCambiata;
                SystemEvents.PowerModeChanged += AlimentazioneCambiata;
                Server.Avvia(Porta);
                Collegamento = new Collegamento(Path.Combine(Cartella, Prova ? "iphone-prova.json" : "iphone.json"));
                AggiornaIphone();
                timer = new System.Threading.Timer(delegate { LavoriPeriodici(); }, null, 2000, 10 * 60 * 1000);
                if (!sfondo) Finestra.Apri();
                Application.EnableVisualStyles();
                Application.Run(new Vassoio());
                timer.Dispose();
                SystemEvents.SessionSwitch -= SessioneCambiata;
                SystemEvents.PowerModeChanged -= AlimentazioneCambiata;
                Server.Ferma();
                PortaIphone.Ferma();
                Bonjour.Togli();
            }
        }

        /// <summary>Con un iPhone collegato apre la porta e annuncia il PC; senza, chiude tutto.
        /// Il firewall di Windows chiede il permesso solo la prima volta che la porta si apre.</summary>
        public static void AggiornaIphone()
        {
            if (Collegamento.Attivo)
            {
                PortaIphone.Avvia(PortaPerIphone, Prova);
                if (!Prova) Bonjour.Registra(PortaPerIphone, Collegamento.IdPc);
            }
            else
            {
                PortaIphone.Ferma();
                Bonjour.Togli();
            }
        }

        static void SessioneCambiata(object o, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) Sicurezza.BloccaTutto();
        }

        static void AlimentazioneCambiata(object o, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend) Sicurezza.BloccaTutto();
        }

        static void ChiediFinestra()
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Porta + "/api/apri");
                req.Proxy = null;
                req.Timeout = 3000;
                req.Headers.Add("X-QuantoResta", "1");
                using (req.GetResponse()) { }
            }
            catch (Exception ex) { Registra("Non riesco a chiedere la finestra: " + ex.Message); }
        }

        static void AvvioAutomatico()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    k.SetValue("QuantoResta", "\"" + Aggiornamento.PercorsoExe() + "\" --sfondo");
            }
            catch (Exception ex) { Registra("Avvio automatico non impostato: " + ex.Message); }
        }

        static int lavoriInCorso;

        public static void LavoriPeriodici()
        {
            if (Interlocked.Exchange(ref lavoriInCorso, 1) == 1) return;
            try
            {
                long ms = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                Monitor.Enter(Blocco);
                try
                {
                    // Prima degli altri lavori: se le buste danno errore, gli spostamenti fissi si segnano lo stesso.
                    int sf = SpostamentiFissi.Genera(Archivio, Giorni.Data(DateTime.Today), ms);
                    if (sf > 0) Registra("Spostamenti fissi segnati: " + sf);
                    // Mentre pdftotext legge un PDF il blocco si libera, così la finestra non aspetta.
                    int n = BustePaga.Aggiorna(Archivio, Archivio.Dati.impostazioni.cartellaBuste, ms, delegate (string pdf)
                    {
                        Monitor.Exit(Blocco);
                        try { return BustePaga.Pdftotext(pdf); }
                        finally { Monitor.Enter(Blocco); }
                    });
                    UltimaBusta = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                    if (n > 0) Registra("Buste paga lette: " + n);
                    int c = ContributiBusta.Aggiorna(Archivio, Archivio.Dati.impostazioni.cartellaBuste, ms, delegate (string pdf)
                    {
                        Monitor.Exit(Blocco);
                        try { return BustePaga.Pdftotext(pdf); }
                        finally { Monitor.Enter(Blocco); }
                    });
                    if (c > 0) Registra("Contributi ai fondi letti dalle buste: " + c);
                    // Copia cifrata: senza codice scelto non si fa, e nemmeno dal programma delle prove.
                    if (Archivio.Dati.impostazioni.backup && !Prova && Sicurezza.Codice.Impostato)
                    {
                        string onedrive = Environment.GetEnvironmentVariable("OneDrive");
                        if (string.IsNullOrEmpty(onedrive))
                            onedrive = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive");
                        string cartella = Path.Combine(onedrive, "Documenti", "Quanto Resta", "Backup");
                        if (Backup.Esegui(CopiaCifrata.Cifra(Archivio.JsonCompleto(), Sicurezza.Codice), cartella, DateTime.Today, 30))
                            Registra("Copia di sicurezza cifrata in " + cartella);
                        UltimoBackup = DateTime.Today.ToString("dd/MM/yyyy");
                    }
                }
                finally { Monitor.Exit(Blocco); }
                int p = AggiornaMercato(false);
                if (p > 0) Registra("Prezzi e valori aggiornati: " + p);
            }
            catch (Exception ex) { Registra("Lavori periodici: " + ex); }
            finally { Interlocked.Exchange(ref lavoriInCorso, 0); }
        }

        static int mercatoInCorso;

        /// <summary>Scarica prezzi, cambi e valori della quota che servono; restituisce quante voci ha aggiornato.
        /// La rete si usa fuori dal blocco dei dati, così la finestra non aspetta.</summary>
        public static int AggiornaMercato(bool forza)
        {
            if (SenzaRete) return 0;
            if (Interlocked.Exchange(ref mercatoInCorso, 1) == 1) return 0;
            try
            {
                int totale = 0;
                // Secondo giro solo per i cambi: il primo prezzo di un titolo nuovo porta la valuta,
                // e così il valore in euro c'è subito invece che al giro dopo.
                for (int giro = 0; giro < 2; giro++)
                {
                    List<Richiesta> richieste;
                    lock (Blocco) richieste = Mercato.Richieste(Quotazioni, Archivio.Dati, DateTime.Now, forza && giro == 0);
                    if (giro == 1) richieste = richieste.FindAll(r => r.tipo == "cambi" || r.tipo == "cambiMensili");
                    if (richieste.Count == 0) break;
                    var risposte = new Dictionary<string, string>();
                    foreach (var r in richieste)
                        if (!risposte.ContainsKey(r.url)) risposte[r.url] = Rete.Scarica(r.url);
                    lock (Blocco)
                    {
                        int n = Mercato.Applica(Quotazioni, richieste, risposte, DateTime.Now);
                        if (n > 0) Quotazioni.Salva();
                        totale += n;
                    }
                }
                return totale;
            }
            catch (Exception ex) { Registra("Prezzi non aggiornati: " + ex.Message); return 0; }
            finally { Interlocked.Exchange(ref mercatoInCorso, 0); }
        }

        static readonly object bloccoRegistro = new object();

        public static void Registra(string testo)
        {
            try
            {
                lock (bloccoRegistro)
                {
                    Directory.CreateDirectory(Cartella);
                    string f = Path.Combine(Cartella, "registro.txt");
                    if (File.Exists(f) && new FileInfo(f).Length > 1024 * 1024) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + testo + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch (Exception) { }
        }

        public static void Esci()
        {
            try { Application.Exit(); } catch (Exception) { }
        }
    }

    static class Finestra
    {
        static string TrovaBrowser()
        {
            foreach (string env in new[] { "ProgramFiles(x86)", "ProgramFiles", "LocalAppData" })
            {
                string root = Environment.GetEnvironmentVariable(env);
                if (string.IsNullOrEmpty(root)) continue;
                string c = Path.Combine(root, @"Microsoft\Edge\Application\msedge.exe");
                if (File.Exists(c)) return c;
            }
            return null;
        }

        public static void Apri() { Apri(""); }

        /// <summary>Apre la finestra su una vista, per esempio "#impostazioni".</summary>
        public static void Apri(string vista)
        {
            string url = "http://127.0.0.1:" + Program.Porta + "/" + vista;
            string exe = TrovaBrowser();
            try
            {
                if (exe != null)
                {
                    string profilo = Path.Combine(Program.Cartella, "edge");
                    Directory.CreateDirectory(profilo);
                    var psi = new ProcessStartInfo(exe, "--app=" + url + " --user-data-dir=\"" + profilo
                        + "\" --no-first-run --no-default-browser-check --window-size=1440,960");
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    return;
                }
                Process.Start(url);
            }
            catch (Exception ex) { Program.Registra("Finestra non aperta: " + ex.Message); }
        }
    }
}
