// Quali richieste fare ai servizi e come mettere le risposte nell'archivio dei prezzi.
// Separato dalla rete: Program scarica gli indirizzi fuori dal blocco dei dati, poi chiama Applica.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class Richiesta
    {
        public string url { get; set; }
        /// <summary>prezzo | storico | cambi | cambiMensili | quote</summary>
        public string tipo { get; set; }
        /// <summary>sigla, valuta o indirizzo della pagina</summary>
        public string chiave { get; set; }
    }

    public static partial class Mercato
    {
        const long Ora = 3600000L;

        public static long Ms(DateTime t) { return (long)(t.ToUniversalTime() - Epoca).TotalMilliseconds; }

        /// <summary>GBp e GBX (pence) usano il cambio della sterlina.</summary>
        public static string ValutaBase(string valuta) { return valuta == "GBp" || valuta == "GBX" ? "GBP" : valuta; }

        static bool Vecchio(Dictionary<string, long> letti, string chiave, long ora, long massimo)
        {
            long l;
            return !letti.TryGetValue(chiave, out l) || ora - l > massimo;
        }

        public static List<Richiesta> Richieste(Quotazioni q, Dati d, DateTime adesso, bool forza)
        {
            long ora = Ms(adesso);
            var l = new List<Richiesta>();
            var sigle = d.titoli.Where(t => !t.eliminato && !string.IsNullOrEmpty(t.sigla)).Select(t => t.sigla).Distinct().ToList();
            foreach (var s in sigle)
            {
                PrezzoSalvato p;
                if (forza || !q.prezzi.TryGetValue(s, out p) || ora - p.letto > 4 * Ora)
                    l.Add(new Richiesta { url = UrlPrezzo(s), tipo = "prezzo", chiave = s });
                if (Vecchio(q.storiciLetti, s, ora, 7 * 24 * Ora))
                    l.Add(new Richiesta { url = UrlStorico(s), tipo = "storico", chiave = s });
            }
            var valute = sigle.Where(s => q.prezzi.ContainsKey(s) && !string.IsNullOrEmpty(q.prezzi[s].valuta))
                .Select(s => ValutaBase(q.prezzi[s].valuta)).Where(v => v != "EUR").Distinct().ToList();
            if (valute.Count > 0)
            {
                if (forza || ora - q.cambiLetti > 4 * Ora) l.Add(new Richiesta { url = UrlCambi(), tipo = "cambi", chiave = "" });
                foreach (var v in valute)
                    if (Vecchio(q.cambiMensiliLetti, v, ora, 7 * 24 * Ora))
                        l.Add(new Richiesta { url = UrlCambiMensili(v), tipo = "cambiMensili", chiave = v });
            }
            foreach (var pagina in d.risparmi.Where(r => !r.eliminato && r.modo == "quote" && !string.IsNullOrEmpty(r.paginaQuota))
                         .Select(r => r.paginaQuota).Distinct())
                if (forza || Vecchio(q.quoteLette, pagina, ora, 24 * Ora))
                    l.Add(new Richiesta { url = pagina, tipo = "quote", chiave = pagina });
            return l;
        }

        /// <summary>Mette nell'archivio le risposte che si leggono; quelle mancanti o rotte non toccano il dato vecchio.</summary>
        public static int Applica(Quotazioni q, IList<Richiesta> richieste, IDictionary<string, string> risposte, DateTime adesso)
        {
            long ora = Ms(adesso);
            int n = 0;
            foreach (var r in richieste)
            {
                string testo;
                if (!risposte.TryGetValue(r.url, out testo) || string.IsNullOrEmpty(testo)) continue;
                switch (r.tipo)
                {
                    case "prezzo":
                        var p = LeggiPrezzo(testo);
                        if (p == null) break;
                        q.prezzi[r.chiave] = new PrezzoSalvato { prezzo = p.prezzo, valuta = p.valuta, data = p.data, letto = ora, manuale = false };
                        n++;
                        break;
                    case "storico":
                        var s = LeggiStorico(testo);
                        if (s.Count == 0) break;
                        q.storici[r.chiave] = s; q.storiciLetti[r.chiave] = ora; n++;
                        break;
                    case "cambi":
                        string data;
                        var c = LeggiCambiBce(testo, out data);
                        if (c.Count == 0) break;
                        q.cambi = c; q.dataCambi = data; q.cambiLetti = ora; n++;
                        break;
                    case "cambiMensili":
                        var m = LeggiCambiMensili(testo);
                        if (m.Count == 0) break;
                        q.cambiMensili[r.chiave] = m; q.cambiMensiliLetti[r.chiave] = ora; n++;
                        break;
                    case "quote":
                        var t = LeggiTabellaQuote(testo);
                        if (t.Count == 0) break;
                        q.quote[r.chiave] = t; q.quoteLette[r.chiave] = ora; n++;
                        break;
                }
            }
            return n;
        }
    }
}
