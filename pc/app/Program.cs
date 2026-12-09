// Quanto Resta per Windows: icona vicino all'orologio, server locale su 127.0.0.1:47816, finestra Edge --app.
using System;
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
        public const int Porta = 47816;
        public static readonly object Blocco = new object();
        public static Archivio Archivio;
        public static string UltimaBusta;     // data e ora dell'ultima lettura delle buste
        public static string UltimoBackup;    // data dell'ultima copia di sicurezza
        static System.Threading.Timer timer;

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
                Server.Avvia(Porta);
                timer = new System.Threading.Timer(delegate { LavoriPeriodici(); }, null, 2000, 10 * 60 * 1000);
                if (!sfondo) Finestra.Apri();
                Application.EnableVisualStyles();
                Application.Run(new Vassoio());
                timer.Dispose();
                Server.Ferma();
            }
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
                    // Mentre pdftotext legge un PDF il blocco si libera, così la finestra non aspetta.
                    int n = BustePaga.Aggiorna(Archivio, Archivio.Dati.impostazioni.cartellaBuste, ms, delegate (string pdf)
                    {
                        Monitor.Exit(Blocco);
                        try { return BustePaga.Pdftotext(pdf); }
                        finally { Monitor.Enter(Blocco); }
                    });
                    UltimaBusta = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                    if (n > 0) Registra("Buste paga lette: " + n);
                    if (Archivio.Dati.impostazioni.backup)
                    {
                        string onedrive = Environment.GetEnvironmentVariable("OneDrive");
                        if (string.IsNullOrEmpty(onedrive))
                            onedrive = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive");
                        string cartella = Path.Combine(onedrive, "Documenti", "Quanto Resta", "Backup");
                        if (Backup.Esegui(Archivio.JsonCompleto(), cartella, DateTime.Today, 30)) Registra("Copia di sicurezza in " + cartella);
                        UltimoBackup = DateTime.Today.ToString("dd/MM/yyyy");
                    }
                }
                finally { Monitor.Exit(Blocco); }
            }
            catch (Exception ex) { Registra("Lavori periodici: " + ex); }
            finally { Interlocked.Exchange(ref lavoriInCorso, 0); }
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

        public static void Apri()
        {
            string url = "http://127.0.0.1:" + Program.Porta + "/";
            string exe = TrovaBrowser();
            try
            {
                if (exe != null)
                {
                    string profilo = Path.Combine(Program.Cartella, "edge");
                    Directory.CreateDirectory(profilo);
                    var psi = new ProcessStartInfo(exe, "--app=" + url + " --user-data-dir=\"" + profilo
                        + "\" --no-first-run --no-default-browser-check --window-size=1200,900");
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
