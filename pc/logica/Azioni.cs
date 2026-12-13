// Valore, pagato e guadagno delle azioni (spec Risparmi, "Azioni e prezzi").
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class RigaTitolo
    {
        public string id { get; set; }
        public string sigla { get; set; }
        public string nome { get; set; }
        public string valuta { get; set; }
        public decimal quantita { get; set; }
        public long pagatoNetto { get; set; }
        public decimal? prezzo { get; set; }
        public string dataPrezzo { get; set; }
        public bool prezzoManuale { get; set; }
        public bool nonAggiornato { get; set; }
        public long? valore { get; set; }
        public long? guadagno { get; set; }
        public double? percento { get; set; }
    }

    public class RisultatoAzioni
    {
        public List<RigaTitolo> righe { get; set; }
        public long? valore { get; set; }
        public long? guadagno { get; set; }
        public long pagatoNetto { get; set; }
        public double? percento { get; set; }
        public List<Punto> puntiValore { get; set; }
        public List<Punto> puntiPagato { get; set; }
        /// <summary>Operazioni valide dei titoli validi, dalla più recente.</summary>
        public List<Operazione> operazioni { get; set; }
    }

    public static class Azioni
    {
        static long Cent(decimal euro) { return (long)Math.Round(euro * 100m, MidpointRounding.AwayFromZero); }

        public static RisultatoAzioni Calcola(Dati d, Quotazioni q, DateTime adesso)
        {
            var x = new RisultatoAzioni { righe = new List<RigaTitolo>(), puntiValore = new List<Punto>(), puntiPagato = new List<Punto>() };
            var titoli = d.titoli.Where(t => !t.eliminato).OrderBy(t => t.ordine).ThenBy(t => t.nome, StringComparer.CurrentCulture).ToList();
            var ops = d.operazioni.Where(o => !o.eliminato && Giorni.DataValida(o.data) && titoli.Any(t => t.id == o.titolo)).ToList();
            foreach (var t in titoli)
            {
                var mie = ops.Where(o => o.titolo == t.id).ToList();
                var r = new RigaTitolo { id = t.id, sigla = t.sigla, nome = t.nome, quantita = mie.Sum(o => o.quantita), pagatoNetto = -mie.Sum(o => o.centesimi) };
                PrezzoSalvato p;
                if (q.prezzi.TryGetValue(t.sigla ?? "", out p))
                {
                    r.prezzo = p.prezzo; r.valuta = p.valuta; r.dataPrezzo = p.data; r.prezzoManuale = p.manuale;
                    r.nonAggiornato = Giorni.DataValida(p.data) && (adesso.Date - Giorni.Leggi(p.data)).TotalDays > 5;
                    var upe = Mercato.UnitaPerEuro(p.valuta, q);
                    if (upe.HasValue) r.valore = Cent(r.quantita * p.prezzo / upe.Value);
                }
                if (r.quantita == 0) r.valore = 0;
                if (r.valore.HasValue)
                {
                    r.guadagno = r.valore.Value - r.pagatoNetto;
                    if (r.pagatoNetto > 0) r.percento = r.guadagno.Value * 100.0 / r.pagatoNetto;
                }
                x.righe.Add(r);
            }
            x.pagatoNetto = x.righe.Sum(r => r.pagatoNetto);
            x.operazioni = ops.OrderByDescending(o => o.data, StringComparer.Ordinal).ThenByDescending(o => o.seq).ToList();
            if (x.righe.Count > 0 && x.righe.All(r => r.valore.HasValue))
            {
                x.valore = x.righe.Sum(r => r.valore.Value);
                x.guadagno = x.valore.Value - x.pagatoNetto;
                if (x.pagatoNetto > 0) x.percento = x.guadagno.Value * 100.0 / x.pagatoNetto;
            }
            if (ops.Count == 0) return x;

            string oggi = Giorni.Data(adesso.Date), meseOggi = Giorni.Mese(oggi);
            for (string m = Giorni.Mese(ops.Min(o => o.data)); string.CompareOrdinal(m, meseOggi) <= 0; m = Giorni.MeseDopo(m, 1))
            {
                string fine = m == meseOggi ? oggi : Risparmi.FineMese(m);
                var finora = ops.Where(o => string.CompareOrdinal(o.data, fine) <= 0).ToList();
                x.puntiPagato.Add(new Punto { data = fine, centesimi = -finora.Sum(o => o.centesimi) });
                decimal totale = 0; bool completo = true;
                foreach (var t in titoli)
                {
                    decimal quante = finora.Where(o => o.titolo == t.id).Sum(o => o.quantita);
                    if (quante == 0) continue;
                    decimal? euro = m == meseOggi ? ValoreOggi(q, t.sigla) : ValoreMese(q, t.sigla, m);
                    if (euro == null) { completo = false; break; }
                    totale += quante * euro.Value;
                }
                if (completo) x.puntiValore.Add(new Punto { data = fine, centesimi = Cent(totale) });
            }
            return x;
        }

        /// <summary>Prezzo di oggi in euro (la media del mese in corso la BCE non l'ha ancora pubblicata).</summary>
        static decimal? ValoreOggi(Quotazioni q, string sigla)
        {
            PrezzoSalvato p;
            if (sigla == null || !q.prezzi.TryGetValue(sigla, out p)) return null;
            var upe = Mercato.UnitaPerEuro(p.valuta, q);
            return upe.HasValue && upe.Value > 0 ? p.prezzo / upe.Value : (decimal?)null;
        }

        /// <summary>Chiusura del mese in euro, con il cambio mensile della BCE; null se manca qualcosa.</summary>
        static decimal? ValoreMese(Quotazioni q, string sigla, string mese)
        {
            Dictionary<string, decimal> storico;
            decimal chiusura;
            if (sigla == null || !q.storici.TryGetValue(sigla, out storico) || !storico.TryGetValue(mese, out chiusura)) return null;
            PrezzoSalvato p;
            string valuta = q.prezzi.TryGetValue(sigla, out p) ? p.valuta : null;
            if (valuta == "EUR") return chiusura;
            if (valuta == null) return null;
            Dictionary<string, decimal> cambi;
            decimal cambio;
            if (!q.cambiMensili.TryGetValue(Mercato.ValutaBase(valuta), out cambi) || !cambi.TryGetValue(mese, out cambio) || cambio <= 0) return null;
            if (valuta != Mercato.ValutaBase(valuta)) cambio *= 100m;
            return chiusura / cambio;
        }
    }
}
