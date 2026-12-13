// Lettura delle risposte dei servizi pubblici: prezzi e ricerca (Yahoo Finance), cambi (BCE),
// valori della quota (pagina pubblica del fondo). Nessuna rete qui dentro: le richieste le fa pc/app/Rete.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;

namespace QuantoResta
{
    public class Prezzo
    {
        public decimal prezzo { get; set; }
        public string valuta { get; set; }
        public string data { get; set; }
    }

    public static partial class Mercato
    {
        static readonly DateTime Epoca = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static string UrlPrezzo(string sigla) { return "https://query1.finance.yahoo.com/v8/finance/chart/" + Uri.EscapeDataString(sigla) + "?range=5d&interval=1d"; }
        public static string UrlStorico(string sigla) { return "https://query1.finance.yahoo.com/v8/finance/chart/" + Uri.EscapeDataString(sigla) + "?period1=0&period2=9999999999&interval=1mo"; }
        public static string UrlRicerca(string testo) { return "https://query1.finance.yahoo.com/v1/finance/search?q=" + Uri.EscapeDataString(testo) + "&quotesCount=8&newsCount=0"; }
        public static string UrlCambi() { return "https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml"; }
        public static string UrlCambiMensili(string valuta) { return "https://data-api.ecb.europa.eu/service/data/EXR/M." + Uri.EscapeDataString(valuta) + ".EUR.SP00.A?format=csvdata"; }

        // ---------- JSON ----------

        static object Leggi(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json); }
            catch (Exception) { return null; }
        }

        static object Campo(object o, string nome)
        {
            var d = o as Dictionary<string, object>;
            object v;
            return d != null && d.TryGetValue(nome, out v) ? v : null;
        }

        static object Primo(object o)
        {
            var a = o as object[];
            return a != null && a.Length > 0 ? a[0] : null;
        }

        static decimal? Numero(object o)
        {
            if (o is decimal || o is int || o is long || o is double)
                return Convert.ToDecimal(o, CultureInfo.InvariantCulture);
            return null;
        }

        static object RisultatoChart(string json) { return Primo(Campo(Campo(Leggi(json), "chart"), "result")); }

        /// <summary>Prezzo di oggi dalla risposta del grafico; null se manca qualcosa.</summary>
        public static Prezzo LeggiPrezzo(string json)
        {
            var meta = Campo(RisultatoChart(json), "meta");
            decimal? prezzo = Numero(Campo(meta, "regularMarketPrice"));
            decimal? quando = Numero(Campo(meta, "regularMarketTime"));
            string valuta = Campo(meta, "currency") as string;
            if (prezzo == null || prezzo <= 0 || quando == null || string.IsNullOrEmpty(valuta)) return null;
            return new Prezzo { prezzo = prezzo.Value, valuta = valuta, data = Giorni.Data(Epoca.AddSeconds((double)quando.Value)) };
        }

        /// <summary>Chiusure mensili: mese (UTC) → chiusura. Vuoto se la risposta non si legge.</summary>
        public static Dictionary<string, decimal> LeggiStorico(string json)
        {
            var l = new Dictionary<string, decimal>();
            var r = RisultatoChart(json);
            var tempi = Campo(r, "timestamp") as object[];
            var chiusure = Campo(Primo(Campo(Campo(r, "indicators"), "quote")), "close") as object[];
            if (tempi == null || chiusure == null) return l;
            // Ogni mese comincia a mezzanotte nell'ora della borsa: si passa a quell'ora (più 3 ore per l'ora legale).
            decimal spostamento = (Numero(Campo(Campo(r, "meta"), "gmtoffset")) ?? 0) + 3 * 3600;
            for (int i = 0; i < tempi.Length && i < chiusure.Length; i++)
            {
                decimal? t = Numero(tempi[i]), c = Numero(chiusure[i]);
                if (t == null || c == null || c <= 0) continue;
                l[Epoca.AddSeconds((double)(t.Value + spostamento)).ToString("yyyy-MM", CultureInfo.InvariantCulture)] = c.Value;
            }
            return l;
        }

        /// <summary>Risultati della ricerca per nome: solo azioni ed ETF.</summary>
        public static List<Dictionary<string, string>> LeggiRicerca(string json)
        {
            var l = new List<Dictionary<string, string>>();
            var risultati = Campo(Leggi(json), "quotes") as object[];
            if (risultati == null) return l;
            foreach (var q in risultati)
            {
                string tipo = Campo(q, "quoteType") as string;
                string sigla = Campo(q, "symbol") as string;
                if ((tipo != "EQUITY" && tipo != "ETF") || string.IsNullOrEmpty(sigla)) continue;
                l.Add(new Dictionary<string, string>
                {
                    { "sigla", sigla },
                    { "nome", (Campo(q, "shortname") as string) ?? (Campo(q, "longname") as string) ?? sigla },
                    { "borsa", (Campo(q, "exchDisp") as string) ?? (Campo(q, "exchange") as string) ?? "" },
                    { "tipo", tipo }
                });
            }
            return l;
        }

        // ---------- BCE ----------

        /// <summary>Cambi del giorno della BCE: valuta → unità per 1 €.</summary>
        public static Dictionary<string, decimal> LeggiCambiBce(string xml, out string data)
        {
            var l = new Dictionary<string, decimal>();
            data = null;
            if (string.IsNullOrWhiteSpace(xml)) return l;
            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                foreach (XmlElement e in doc.GetElementsByTagName("Cube", "*"))
                {
                    if (e.HasAttribute("time")) data = e.GetAttribute("time");
                    decimal v;
                    if (e.HasAttribute("currency") && decimal.TryParse(e.GetAttribute("rate"), NumberStyles.Number, CultureInfo.InvariantCulture, out v) && v > 0)
                        l[e.GetAttribute("currency")] = v;
                }
            }
            catch (XmlException) { l.Clear(); data = null; }
            return l;
        }

        /// <summary>Cambi mensili della BCE (CSV): mese → unità per 1 €.</summary>
        public static Dictionary<string, decimal> LeggiCambiMensili(string csv)
        {
            var l = new Dictionary<string, decimal>();
            if (string.IsNullOrWhiteSpace(csv)) return l;
            var righe = csv.Replace("\r", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (righe.Length < 2) return l;
            var testa = Colonne(righe[0]);
            int iMese = testa.IndexOf("TIME_PERIOD"), iValore = testa.IndexOf("OBS_VALUE");
            if (iMese < 0 || iValore < 0) return l;
            foreach (var riga in righe.Skip(1))
            {
                var c = Colonne(riga);
                decimal v;
                if (c.Count > Math.Max(iMese, iValore) && Giorni.MeseValido(c[iMese])
                    && decimal.TryParse(c[iValore], NumberStyles.Number, CultureInfo.InvariantCulture, out v) && v > 0)
                    l[c[iMese]] = v;
            }
            return l;
        }

        /// <summary>Divide una riga CSV rispettando i campi tra virgolette.</summary>
        static List<string> Colonne(string riga)
        {
            var l = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool virgolette = false;
            for (int i = 0; i < riga.Length; i++)
            {
                char ch = riga[i];
                if (ch == '"') { if (virgolette && i + 1 < riga.Length && riga[i + 1] == '"') { sb.Append('"'); i++; } else virgolette = !virgolette; }
                else if (ch == ',' && !virgolette) { l.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            l.Add(sb.ToString());
            return l;
        }

        // ---------- pagina pubblica dei valori della quota ----------

        static readonly Regex Tabella = new Regex(@"<table\b.*?</table>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        static readonly Regex Testa = new Regex(@"<thead\b.*?</thead>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        static readonly Regex Tag = new Regex(@"<[^>]+>");
        static readonly Regex Coppia = new Regex(@"(?<![\d/])(\d{2})/(\d{4})\s+(\d{1,3}(?:\.\d{3})*,\d{1,6})(?![\d,])");

        /// <summary>Valori mensili della quota: mese → valore. Usa la tabella con "quota" nell'intestazione.</summary>
        public static Dictionary<string, decimal> LeggiTabellaQuote(string html)
        {
            if (string.IsNullOrEmpty(html)) return new Dictionary<string, decimal>();
            Dictionary<string, decimal> scelta = null, migliore = new Dictionary<string, decimal>();
            foreach (Match t in Tabella.Matches(html))
            {
                var coppie = Coppie(t.Value);
                string testa = Tag.Replace(Testa.Match(t.Value).Value, " ").ToLowerInvariant();
                if (scelta == null && testa.Contains("quota") && !testa.Contains("rendiment") && coppie.Count > 0) scelta = coppie;
                if (coppie.Count > migliore.Count) migliore = coppie;
            }
            return scelta ?? migliore;
        }

        static Dictionary<string, decimal> Coppie(string tabella)
        {
            var l = new Dictionary<string, decimal>();
            string testo = System.Net.WebUtility.HtmlDecode(Tag.Replace(tabella, " "));
            foreach (Match m in Coppia.Matches(testo))
            {
                int mese = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int anno = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                decimal v = decimal.Parse(m.Groups[3].Value.Replace(".", "").Replace(",", "."), CultureInfo.InvariantCulture);
                if (mese < 1 || mese > 12 || anno < 1990 || anno > 2100 || v <= 0) continue;
                l[anno.ToString("0000") + "-" + mese.ToString("00")] = v;
            }
            return l;
        }

        // ---------- cambi ----------

        /// <summary>Unità della valuta per 1 €: EUR → 1, GBp (pence) → cambio della sterlina × 100, null se il cambio manca.</summary>
        public static decimal? UnitaPerEuro(string valuta, Quotazioni q)
        {
            if (string.IsNullOrEmpty(valuta)) return null;
            if (valuta == "EUR") return 1m;
            decimal v;
            if (valuta == "GBp" || valuta == "GBX") return q.cambi.TryGetValue("GBP", out v) ? v * 100m : (decimal?)null;
            return q.cambi.TryGetValue(valuta, out v) ? v : (decimal?)null;
        }
    }
}
