// Contanti e Satispay (spec §8.3). Un prelievo o una ricarica conta subito come spesa;
// le spese segnate a mano dicono soltanto dove sono finiti quei soldi.
// Gli acquisti consumano i prelievi rimasti, dal più vecchio; quello che li supera conta come spesa nuova.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class VoceSpesa
    {
        public string data { get; set; }
        public string categoria { get; set; }
        /// <summary>positivo = uscita, negativo = rimborso</summary>
        public long importo { get; set; }
        public bool inTotale { get; set; }
        public bool inCategorie { get; set; }
        /// <summary>Spesa fissa (bollette, rate, abbonamenti…); i prelievi da dividere non lo sono mai.</summary>
        public bool fissa { get; set; }
    }

    public static class Portafogli
    {
        class Residuo { public Movimento carico; public long resto; }

        /// <summary>Quanto resta dei prelievi (o delle ricariche) non ancora diviso in spese, in centesimi.</summary>
        public static long DaDividere(List<Movimento> movimenti, string portafoglio)
        {
            string daDividere = portafoglio + "-da-dividere";
            return Voci(movimenti, portafoglio).Where(v => v.inCategorie && v.categoria == daDividere).Sum(v => v.importo);
        }

        public static List<VoceSpesa> Voci(List<Movimento> movimenti, string portafoglio, Func<Movimento, bool> eFissa = null)
        {
            string daDividere = portafoglio + "-da-dividere";
            var eventi = movimenti
                .Where(m => !m.eliminato && m.unitoA == null && m.portafoglio == portafoglio
                    && (m.tipo == "carico" || m.tipo == "portafoglio"))
                .Select((m, i) => new { m, i })
                .OrderBy(x => x.m.data, StringComparer.Ordinal)
                .ThenBy(x => x.m.tipo == "carico" ? 0 : 1)
                .ThenBy(x => x.i)
                .Select(x => x.m)
                .ToList();

            var voci = new List<VoceSpesa>();
            var coda = new List<Residuo>();
            foreach (var m in eventi)
            {
                long importo = -m.centesimi;
                if (m.tipo == "carico")
                {
                    voci.Add(new VoceSpesa { data = m.data, categoria = daDividere, importo = importo, inTotale = true });
                    if (importo > 0) coda.Add(new Residuo { carico = m, resto = importo });
                    continue;
                }
                string categoria = m.categoria ?? "senza-categoria";
                bool fissa = eFissa != null && eFissa(m);
                voci.Add(new VoceSpesa { data = m.data, categoria = categoria, importo = importo, inCategorie = true, fissa = fissa });
                if (importo <= 0)
                {
                    // Contanti rientrati (per esempio un reso pagato in contanti): abbassano le spese.
                    voci.Add(new VoceSpesa { data = m.data, categoria = categoria, importo = importo, inTotale = true, fissa = fissa });
                    continue;
                }
                long daCoprire = importo;
                foreach (var r in coda)
                {
                    if (daCoprire == 0) break;
                    long preso = Math.Min(daCoprire, r.resto);
                    r.resto -= preso;
                    daCoprire -= preso;
                }
                coda.RemoveAll(r => r.resto == 0);
                if (daCoprire > 0)
                    voci.Add(new VoceSpesa { data = m.data, categoria = categoria, importo = daCoprire, inTotale = true, fissa = fissa });
            }
            foreach (var r in coda)
                voci.Add(new VoceSpesa { data = r.carico.data, categoria = daDividere, importo = r.resto, inCategorie = true });
            return voci;
        }
    }
}
