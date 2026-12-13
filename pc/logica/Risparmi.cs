// Versato, valore e guadagno di un fondo, di una polizza o di un conto (spec Risparmi, "Versato, valore e guadagno",
// "Fondi a quote"; spec interesse-conto per il saldo stimato dei conti).
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class Punto
    {
        public string data { get; set; }
        public long centesimi { get; set; }
    }

    public class RisultatoRisparmio
    {
        public string id { get; set; }
        public string nome { get; set; }
        public string tipo { get; set; }
        public string modo { get; set; }
        public string sito { get; set; }
        public long? valore { get; set; }
        public string dataValore { get; set; }
        public long versatoAllaData { get; set; }
        public long versatoOggi { get; set; }
        public long? guadagno { get; set; }
        public double? percento { get; set; }
        public long versatoAnno { get; set; }
        public decimal? quote { get; set; }
        public bool quoteStimate { get; set; }
        public decimal? valoreQuota { get; set; }
        public string meseQuota { get; set; }
        public bool senzaAzienda { get; set; }
        /// <summary>Conti con l'interesse annuo: il valore è il saldo stimato a oggi.</summary>
        public decimal? tasso { get; set; }
        public bool stimato { get; set; }
        public long? saldoBanca { get; set; }
        public string dataSaldoBanca { get; set; }
        public long? interesseAnno { get; set; }
        public List<Punto> puntiValore { get; set; }
        public List<Punto> puntiVersato { get; set; }
    }

    public static class Risparmi
    {
        /// <summary>Sugli interessi dei conti la banca trattiene il 26%: resta il 74%.</summary>
        const decimal Netto = 0.74m;

        public static string FineMese(string mese) { return mese + "-" + Giorni.GiorniNelMese(mese).ToString("00"); }

        static List<ValoreRisparmio> Valori(Dati d, Risparmio r)
        {
            return d.valoriRisparmio.Where(v => !v.eliminato && v.risparmio == r.id && Giorni.DataValida(v.data))
                .OrderBy(v => v.data, StringComparer.Ordinal).ThenBy(v => v.seq).ToList();
        }

        /// <summary>Contributi letti dalle buste. Contano solo finché il fondo ha il testo in busta:
        /// se l'utente lo toglie, smettono di contare (e tornano se lo rimette).</summary>
        public static List<ContributoBusta> Contributi(Dati d, Risparmio r)
        {
            if (r.tipo != "fondo" || string.IsNullOrWhiteSpace(r.testoBusta)) return new List<ContributoBusta>();
            return d.contributiBusta.Where(c => !c.eliminato && c.risparmio == r.id && Giorni.MeseValido(c.mese)).ToList();
        }

        /// <summary>Versamenti automatici: contributi in busta (a fine mese) e spostamenti collegati (segno girato).</summary>
        public static List<Punto> Versamenti(Dati d, Risparmio r)
        {
            var l = new List<Punto>();
            foreach (var c in Contributi(d, r))
                l.Add(new Punto { data = FineMese(c.mese), centesimi = c.lavoratore + c.azienda + c.tfr });
            foreach (var m in d.movimenti.Where(m => !m.eliminato && m.unitoA == null && m.tipo == "spostamento" && m.risparmio == r.id && Giorni.DataValida(m.data)))
                l.Add(new Punto { data = m.data, centesimi = -m.centesimi });
            return l.OrderBy(p => p.data, StringComparer.Ordinal).ToList();
        }

        static ValoreRisparmio Base(List<ValoreRisparmio> valori, string data)
        {
            return valori.LastOrDefault(v => v.versato.HasValue && string.CompareOrdinal(v.data, data) <= 0);
        }

        static long VersatoAl(List<ValoreRisparmio> valori, List<Punto> versamenti, string data)
        {
            var b = Base(valori, data);
            if (b == null) return 0;
            return b.versato.Value + versamenti
                .Where(p => string.CompareOrdinal(p.data, b.data) > 0 && string.CompareOrdinal(p.data, data) <= 0)
                .Sum(p => p.centesimi);
        }

        public static long VersatoAl(Dati d, Risparmio r, string data)
        {
            return VersatoAl(Valori(d, r), Versamenti(d, r), data);
        }

        public static RisultatoRisparmio Calcola(Dati d, Risparmio r, string oggi, IDictionary<string, decimal> quoteMensili)
        {
            var valori = Valori(d, r);
            var versamenti = Versamenti(d, r);
            string fineOggi = FineMese(Giorni.Mese(oggi));
            var x = new RisultatoRisparmio
            {
                id = r.id, nome = r.nome, tipo = r.tipo, modo = r.modo, sito = r.sito,
                tasso = r.tipo == "conto" && r.tasso.HasValue && r.tasso.Value > 0 ? r.tasso : null,
                puntiValore = new List<Punto>(), puntiVersato = new List<Punto>()
            };
            // Le buste del mese in corso sono già arrivate anche se il contributo ha la data di fine mese.
            x.versatoOggi = VersatoAl(valori, versamenti, fineOggi);
            string anno = oggi.Substring(0, 4);
            x.versatoAnno = versamenti.Where(p => p.data.StartsWith(anno, StringComparison.Ordinal) && string.CompareOrdinal(p.data, fineOggi) <= 0).Sum(p => p.centesimi);
            var contributi = Contributi(d, r).OrderBy(c => c.mese, StringComparer.Ordinal).ToList();
            x.senzaAzienda = contributi.Count > 0 && contributi.Last().azienda == 0;
            if (valori.Count == 0) return x;
            string partenza = valori[0].data;

            if (r.modo == "quote") CalcolaQuote(x, valori, versamenti, quoteMensili, partenza, fineOggi);
            else
            {
                var ultimo = valori.LastOrDefault(v => v.valore.HasValue);
                if (ultimo != null)
                {
                    x.valore = ultimo.valore; x.dataValore = ultimo.data;
                    x.versatoAllaData = VersatoAl(valori, versamenti, ultimo.data);
                }
                foreach (var v in valori.Where(v => v.valore.HasValue)) x.puntiValore.Add(new Punto { data = v.data, centesimi = v.valore.Value });
                if (ultimo != null && x.tasso.HasValue && string.CompareOrdinal(ultimo.data, oggi) < 0)
                    StimaSaldo(x, valori, versamenti, ultimo, x.tasso.Value, oggi);
            }
            if (x.valore.HasValue)
            {
                x.guadagno = x.valore.Value - x.versatoAllaData;
                if (x.versatoAllaData > 0) x.percento = x.guadagno.Value * 100.0 / x.versatoAllaData;
                if (x.tasso.HasValue)
                    x.interesseAnno = (long)Math.Round(Math.Max(0, x.valore.Value) * x.tasso.Value * Netto / 100m, MidpointRounding.AwayFromZero);
            }

            for (string m = Giorni.Mese(partenza); string.CompareOrdinal(m, Giorni.Mese(oggi)) <= 0; m = Giorni.MeseDopo(m, 1))
            {
                bool ultimoMese = m == Giorni.Mese(oggi);
                x.puntiVersato.Add(new Punto
                {
                    data = ultimoMese ? oggi : FineMese(m),
                    centesimi = ultimoMese ? x.versatoOggi : VersatoAl(valori, versamenti, FineMese(m))
                });
            }
            return x;
        }

        /// <summary>Saldo di oggi di un conto con l'interesse annuo: l'ultimo saldo copiato, i movimenti
        /// fino a oggi e gli interessi netti di ogni giorno (un saldo sotto zero non frutta).</summary>
        static void StimaSaldo(RisultatoRisparmio x, List<ValoreRisparmio> valori, List<Punto> versamenti,
            ValoreRisparmio ultimo, decimal tasso, string oggi)
        {
            var tappe = versamenti.Where(p => string.CompareOrdinal(p.data, ultimo.data) > 0 && string.CompareOrdinal(p.data, oggi) <= 0).ToList();
            tappe.Add(new Punto { data = oggi, centesimi = 0 });
            long saldo = ultimo.valore.Value;
            decimal interessi = 0;
            string da = ultimo.data;
            foreach (var p in tappe)
            {
                int giorni = (Giorni.Leggi(p.data) - Giorni.Leggi(da)).Days;
                if (saldo > 0) interessi += saldo * tasso * Netto * giorni / 36500m;
                saldo += p.centesimi;
                da = p.data;
            }
            x.saldoBanca = ultimo.valore;
            x.dataSaldoBanca = ultimo.data;
            x.valore = saldo + (long)Math.Round(interessi, MidpointRounding.AwayFromZero);
            x.dataValore = oggi;
            x.stimato = true;
            x.versatoAllaData = VersatoAl(valori, versamenti, oggi);
            x.puntiValore.Add(new Punto { data = oggi, centesimi = x.valore.Value });
        }

        static void CalcolaQuote(RisultatoRisparmio x, List<ValoreRisparmio> valori, List<Punto> versamenti,
            IDictionary<string, decimal> quoteMensili, string partenza, string fineOggi)
        {
            var mesi = (quoteMensili ?? new Dictionary<string, decimal>()).Where(k => k.Value > 0)
                .OrderBy(k => k.Key, StringComparer.Ordinal).ToList();
            Func<string, decimal?> quotaPer = mese =>
            {
                if (mesi.Count == 0) return null;
                var prima = mesi.LastOrDefault(k => string.CompareOrdinal(k.Key, mese) <= 0);
                return prima.Key != null ? prima.Value : mesi[0].Value;
            };
            bool stimate = false;
            Func<string, decimal?> quoteAl = data =>
            {
                var b = valori.LastOrDefault(v => v.quote.HasValue && string.CompareOrdinal(v.data, data) <= 0)
                        ?? valori.FirstOrDefault(v => v.quote.HasValue);
                if (b == null) return null;
                decimal q = b.quote.Value;
                foreach (var p in versamenti.Where(p => string.CompareOrdinal(p.data, b.data) > 0 && string.CompareOrdinal(p.data, data) <= 0))
                {
                    var vq = quotaPer(Giorni.Mese(p.data));
                    if (vq == null) continue;
                    q += (p.centesimi / 100m) / vq.Value;
                    stimate = true;
                }
                return Math.Round(q, 6);
            };

            x.quote = quoteAl(fineOggi);
            x.quoteStimate = stimate;
            if (mesi.Count == 0) return;
            var ultimo = mesi.Last();
            x.meseQuota = ultimo.Key;
            x.valoreQuota = ultimo.Value;
            x.dataValore = FineMese(ultimo.Key);
            var quoteAllaData = quoteAl(x.dataValore);
            if (quoteAllaData.HasValue)
                x.valore = (long)Math.Round(quoteAllaData.Value * ultimo.Value * 100m, MidpointRounding.AwayFromZero);
            string confronto = string.CompareOrdinal(x.dataValore, partenza) < 0 ? partenza : x.dataValore;
            x.versatoAllaData = VersatoAl(valori, versamenti, confronto);
            foreach (var k in mesi.Where(k => string.CompareOrdinal(k.Key, Giorni.Mese(partenza)) >= 0))
            {
                var q = quoteAl(FineMese(k.Key));
                if (q.HasValue) x.puntiValore.Add(new Punto { data = FineMese(k.Key), centesimi = (long)Math.Round(q.Value * k.Value * 100m, MidpointRounding.AwayFromZero) });
            }
        }
    }
}
