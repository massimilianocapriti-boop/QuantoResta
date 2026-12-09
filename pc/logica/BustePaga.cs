// Entrate dalle buste paga archiviate in OneDrive (spec §8.5): netto a pagare e valuta dell'accredito.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace QuantoResta
{
    public class Busta
    {
        public long centesimi { get; set; }
        public string valuta { get; set; }
    }

    public static class BustePaga
    {
        static readonly Regex Importo = new Regex(@"\d{1,3}(?:\.\d{3})*,\d{2}");
        static readonly Regex Valuta = new Regex(@"Valuta\s+(\d{2})-(\d{2})-(\d{4})");
        static readonly Regex NomeBusta = new Regex(@"^\d{4}-\d{2} ");
        static readonly Regex Anno = new Regex(@"^\d{4}$");
        const int AttributoNonScaricato = 0x400000; // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS (OneDrive)

        public static Busta Leggi(string testo)
        {
            if (string.IsNullOrEmpty(testo)) return null;
            var righe = testo.Replace("\r", "").Split('\n');
            for (int i = 0; i < righe.Length; i++)
            {
                if (righe[i].IndexOf("Netto a pagare", StringComparison.Ordinal) < 0) continue;
                for (int j = i + 1; j <= i + 3 && j < righe.Length; j++)
                {
                    var importi = Importo.Matches(righe[j]);
                    if (importi.Count == 0) continue;
                    string valuta = null;
                    for (int k = j + 1; k <= j + 5 && k < righe.Length && valuta == null; k++)
                    {
                        var v = Valuta.Match(righe[k]);
                        if (v.Success) valuta = v.Groups[3].Value + "-" + v.Groups[2].Value + "-" + v.Groups[1].Value;
                    }
                    if (valuta != null && Giorni.DataValida(valuta))
                    {
                        string cifre = importi[importi.Count - 1].Value.Replace(".", "").Replace(",", "");
                        return new Busta { centesimi = long.Parse(cifre, CultureInfo.InvariantCulture), valuta = valuta };
                    }
                    break;
                }
            }
            return null;
        }

        /// <summary>Lo stipendio accreditato dal 25 in poi si spende nel mese dopo.</summary>
        public static string MeseAssegnato(string valuta)
        {
            string mese = Giorni.Mese(valuta);
            return int.Parse(valuta.Substring(8, 2)) >= 25 ? Giorni.MeseDopo(mese, 1) : mese;
        }

        public static List<string> FileDaLeggere(string cartella)
        {
            var l = new List<string>();
            if (string.IsNullOrEmpty(cartella) || !Directory.Exists(cartella)) return l;
            foreach (var anno in Directory.GetDirectories(cartella))
            {
                if (!Anno.IsMatch(Path.GetFileName(anno))) continue;
                foreach (var f in Directory.GetFiles(anno, "*.pdf"))
                {
                    string nome = Path.GetFileName(f);
                    if (NomeBusta.IsMatch(nome) && !nome.StartsWith("CUD", StringComparison.OrdinalIgnoreCase)) l.Add(f);
                }
            }
            return l.OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
        }

        static string TrovaPdftotext()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidati =
            {
                Path.Combine(pf, @"Git\ucrt64\bin\pdftotext.exe"),
                Path.Combine(pf, @"Git\mingw64\bin\pdftotext.exe"),
                @"C:\Program Files\Git\ucrt64\bin\pdftotext.exe",
                @"C:\Program Files\Git\mingw64\bin\pdftotext.exe",
            };
            foreach (var c in candidati) if (File.Exists(c)) return c;
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string c = Path.Combine(dir.Trim(), "pdftotext.exe");
                    if (File.Exists(c)) return c;
                }
                catch (ArgumentException) { }
            }
            return null;
        }

        /// <summary>Testo del PDF, o null se non si può leggere adesso (programma mancante, file non scaricato, errore).</summary>
        public static string Pdftotext(string percorsoPdf)
        {
            try
            {
                if (((int)File.GetAttributes(percorsoPdf) & AttributoNonScaricato) != 0) return null;
                string exe = TrovaPdftotext();
                if (exe == null) return null;
                var psi = new ProcessStartInfo(exe, "-table \"" + percorsoPdf + "\" -")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    var errore = p.StandardError.ReadToEndAsync();
                    string testo = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(30000)) { try { p.Kill(); } catch (Exception) { } return null; }
                    errore.Wait(1000);
                    return p.ExitCode == 0 ? testo : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Legge le buste nuove o cambiate e salva un movimento "stipendio" per ognuna.
        /// Restituisce quanti movimenti ha salvato. Una busta eliminata dall'utente non torna.
        /// </summary>
        public static int Aggiorna(Archivio a, string cartella, long adessoMs, Func<string, string> leggiPdf)
        {
            int salvati = 0;
            foreach (var f in FileDaLeggere(cartella))
            {
                string nome = Path.GetFileName(f);
                string senzaEstensione = Path.GetFileNameWithoutExtension(f);
                string id = "busta-" + senzaEstensione.Replace(' ', '-');
                var esistente = a.Dati.movimenti.FirstOrDefault(x => x.id == id);
                if (esistente != null)
                {
                    if (esistente.eliminato) continue;
                    long scritto = (long)(File.GetLastWriteTimeUtc(f) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                    if (scritto <= esistente.modificato) continue;
                }
                var b = Leggi(leggiPdf(f));
                if (b == null) continue;
                if (esistente != null && esistente.centesimi == b.centesimi && esistente.data == b.valuta) continue;
                var m = esistente ?? new Movimento { id = id };
                m.tipo = "stipendio"; m.fonte = "busta"; m.conto = "bper";
                m.data = b.valuta; m.meseAssegnato = MeseAssegnato(b.valuta); m.centesimi = b.centesimi;
                m.chiave = nome;
                m.descrizione = "Busta paga " + senzaEstensione.Substring(8) + " " + senzaEstensione.Substring(0, 4);
                a.Salva(m, adessoMs);
                salvati++;
            }
            return salvati;
        }
    }
}
