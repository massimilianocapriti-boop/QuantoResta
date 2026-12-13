// Contributi al fondo pensione letti dalla busta paga (spec Risparmi, "Contributi dalla busta paga").
// Il fondo si riconosce dal testo scelto dall'utente (Risparmio.testoBusta): nel codice non ci sono nomi di fondi.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuantoResta
{
    public class Contributo
    {
        public long lavoratore { get; set; }
        public long azienda { get; set; }
        public long tfr { get; set; }
    }

    public static class ContributiBusta
    {
        static readonly Regex Importo = new Regex(@"\d{1,3}(?:\.\d{3})*,\d{2,3}(?!\d)");

        /// <summary>
        /// Quote del lavoratore (riga c/DIP), dell'azienda (riga c/AZI) e TFR al fondo (riga "Vers." + fondo).
        /// Null se nella busta non c'è il fondo, o se la riga col totale delle due quote non torna.
        /// </summary>
        public static Contributo Leggi(string testo, string testoFondo)
        {
            if (string.IsNullOrEmpty(testo) || string.IsNullOrWhiteSpace(testoFondo)) return null;
            string fondo = Regex.Escape(testoFondo.Trim()).Replace(@"\ ", @"\s+");
            var delFondo = new Regex(@"(?<![\p{L}\p{N}])" + fondo + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase);
            var versamento = new Regex(@"Vers\.\s*" + fondo, RegexOptions.IgnoreCase);
            long? lavoratore = null, azienda = null, tfr = null, totale = null;
            foreach (var riga in testo.Replace("\r", "").Split('\n'))
            {
                if (!delFondo.IsMatch(riga)) continue;
                var importi = Importo.Matches(riga);
                if (importi.Count == 0) continue;
                long ultimo = Centesimi(importi[importi.Count - 1].Value);
                if (versamento.IsMatch(riga)) tfr = ultimo;
                else if (riga.IndexOf("c/DIP", StringComparison.OrdinalIgnoreCase) >= 0) lavoratore = ultimo;
                else if (riga.IndexOf("c/AZI", StringComparison.OrdinalIgnoreCase) >= 0) azienda = ultimo;
                else if (importi.Count == 1) totale = ultimo;
            }
            if (lavoratore == null && azienda == null && tfr == null) return null;
            var c = new Contributo { lavoratore = lavoratore ?? 0, azienda = azienda ?? 0, tfr = tfr ?? 0 };
            if (totale.HasValue && Math.Abs(c.lavoratore + c.azienda - totale.Value) > 1) return null;
            return c;
        }

        /// <summary>"1.234,56" → 123456; "49,140" → 4914 (arrotondato al centesimo).</summary>
        static long Centesimi(string importo)
        {
            decimal d = decimal.Parse(importo.Replace(".", "").Replace(",", "."), CultureInfo.InvariantCulture);
            return (long)Math.Round(d * 100m, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Per ogni fondo con il testo in busta, legge le buste dal mese della partenza in poi e salva i contributi.
        /// Restituisce quanti record ha salvato. Se il testo in busta del fondo cambia, le buste già lette si rileggono:
        /// un contributo che con il testo nuovo non c'è più si elimina, e torna se si rimette il testo di prima.
        /// </summary>
        public static int Aggiorna(Archivio a, string cartella, long adessoMs, Func<string, string> leggiPdf)
        {
            var fondi = a.Dati.risparmi.Where(r => !r.eliminato && r.tipo == "fondo" && !string.IsNullOrWhiteSpace(r.testoBusta)).ToList();
            if (fondi.Count == 0) return 0;
            var buste = BustePaga.FileDaLeggere(cartella);
            int salvati = 0;
            foreach (var r in fondi)
            {
                var partenza = a.Dati.valoriRisparmio
                    .Where(v => !v.eliminato && v.risparmio == r.id && Giorni.DataValida(v.data))
                    .OrderBy(v => v.data, StringComparer.Ordinal).FirstOrDefault();
                if (partenza == null) continue;
                string meseDa = partenza.data.Substring(0, 7);
                foreach (var f in buste)
                {
                    string nome = Path.GetFileName(f);
                    string mese = nome.Substring(0, 7);
                    if (string.CompareOrdinal(mese, meseDa) < 0) continue;
                    string id = "cb-" + r.id + "-" + Path.GetFileNameWithoutExtension(f).Replace(' ', '-');
                    var esistente = a.Dati.contributiBusta.FirstOrDefault(x => x.id == id);
                    bool stessoTesto = esistente != null && esistente.testo == r.testoBusta;
                    if (esistente != null && stessoTesto)
                    {
                        if (esistente.eliminato) continue;
                        long scritto = (long)(File.GetLastWriteTimeUtc(f) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                        if (scritto <= esistente.modificato) continue;
                    }
                    string testoPdf = leggiPdf(f);
                    var c = Leggi(testoPdf, r.testoBusta);
                    if (c == null)
                    {
                        // Con il testo nuovo la busta non ha più il fondo: il contributo letto con quello vecchio non vale.
                        // Se invece il PDF non si è letto, non si tocca niente.
                        if (esistente != null && !stessoTesto && testoPdf != null)
                        {
                            esistente.testo = r.testoBusta; esistente.eliminato = true;
                            a.Salva(esistente, adessoMs);
                            salvati++;
                        }
                        continue;
                    }
                    if (esistente != null && stessoTesto && esistente.lavoratore == c.lavoratore && esistente.azienda == c.azienda && esistente.tfr == c.tfr) continue;
                    var cb = esistente ?? new ContributoBusta { id = id };
                    cb.risparmio = r.id; cb.mese = mese; cb.busta = nome; cb.testo = r.testoBusta; cb.eliminato = false;
                    cb.lavoratore = c.lavoratore; cb.azienda = c.azienda; cb.tfr = c.tfr;
                    a.Salva(cb, adessoMs);
                    salvati++;
                }
            }
            return salvati;
        }
    }
}
