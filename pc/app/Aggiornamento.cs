// "Aggiorna ora", come nel Calendario ferie: compila.cmd mette la versione nuova in bin\aggiornamento\.
// Se il programma è aperto, la finestra mostra la barra; la versione nuova aspetta che la vecchia si chiuda,
// si copia al suo posto e la riavvia in sottofondo (la finestra aperta si ricollega da sola).
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace QuantoResta.App
{
    static class Aggiornamento
    {
        public static string PercorsoExe() { return Assembly.GetExecutingAssembly().Location; }

        public static Version VersioneAttuale() { return Assembly.GetExecutingAssembly().GetName().Version; }

        static string PercorsoNuova() { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "aggiornamento", "QuantoResta.exe"); }

        public static Version VersioneNuova()
        {
            try
            {
                string p = PercorsoNuova();
                if (!File.Exists(p)) return null;
                if (string.Equals(Path.GetFullPath(p), Path.GetFullPath(PercorsoExe()), StringComparison.OrdinalIgnoreCase)) return null;
                string fv = FileVersionInfo.GetVersionInfo(p).FileVersion;
                if (string.IsNullOrEmpty(fv)) return null;
                var v = new Version(fv);
                return v > VersioneAttuale() ? v : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>1.AAAA.MMGG.(secondi dalla mezzanotte / 2) → "8/12/2026 23:10"</summary>
        public static string Etichetta(Version v)
        {
            if (v == null) return null;
            if (v.Major == 1 && v.Minor >= 2020 && v.Build >= 101 && v.Revision >= 0)
            {
                int sec = v.Revision * 2;
                return string.Format("{0}/{1}/{2} {3:00}:{4:00}", v.Build % 100, v.Build / 100, v.Minor, sec / 3600, (sec / 60) % 60);
            }
            return v.ToString();
        }

        /// <summary>Avvia l'installazione della versione nuova; null se è partita, altrimenti il messaggio d'errore.</summary>
        public static string Avvia()
        {
            if (VersioneNuova() == null) return "Non c'è una versione nuova da installare.";
            try
            {
                var psi = new ProcessStartInfo(PercorsoNuova(), "--installa \"" + PercorsoExe() + "\" " + Process.GetCurrentProcess().Id);
                psi.UseShellExecute = true;
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                Process.Start(psi);
                return null;
            }
            catch (Exception ex) { return "Non riesco ad avviare l'aggiornamento: " + ex.Message; }
        }

        public static void Installa(string destinazione, int pid)
        {
            try { Process.GetProcessById(pid).WaitForExit(30000); } catch (Exception) { }
            Exception ultimo = null;
            bool ok = false;
            for (int i = 0; i < 60 && !ok; i++)
            {
                try { File.Copy(PercorsoExe(), destinazione, true); ok = true; }
                catch (Exception ex) { ultimo = ex; Thread.Sleep(250); }
            }
            var psi = new ProcessStartInfo(destinazione, "--sfondo");
            psi.UseShellExecute = true;
            psi.WorkingDirectory = Path.GetDirectoryName(destinazione);
            Process.Start(psi);
            if (!ok)
                MessageBox.Show("Non sono riuscito a installare la versione nuova di Quanto Resta.\n\n"
                    + (ultimo != null ? ultimo.Message : "") + "\n\nContinua la versione di prima: chiudila dall'icona vicino all'orologio, riaprila e riprova.",
                    Program.Nome, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
