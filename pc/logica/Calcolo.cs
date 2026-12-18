// "Ti restano" del mese (spec §9.1), confronto per categoria (§9.2) e riepilogo dell'anno.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class VoceDaPagare
    {
        public string ricorrente { get; set; }
        public string nome { get; set; }
        public string scadenza { get; set; }
        public long centesimi { get; set; }
        public bool inRitardo { get; set; }
    }

    public class VoceCategoria
    {
        public string categoria { get; set; }
        public string nome { get; set; }
        public long speso { get; set; }
        public long? solito { get; set; }
        public int? variazionePercento { get; set; }
        public bool evidenzia { get; set; }
        /// <summary>Gruppo delle spese fisse: la stessa categoria può comparire una volta per gruppo.</summary>
        public bool fissa { get; set; }
    }

    public class RisultatoMese
    {
        public string mese { get; set; }
        public string oggi { get; set; }
        public long entrate { get; set; }
        public bool entrateStimate { get; set; }
        public long quota { get; set; }
        public long spostati { get; set; }
        public long rientrati { get; set; }
        /// <summary>Versamenti fissi verso i risparmi previsti nel mese e non ancora segnati.</summary>
        public long daSpostare { get; set; }
        public long messiDaParte { get; set; }
        public long spese { get; set; }
        /// <summary>Parte di "spese" fatta di spese fisse; speseFisse + speseVariabili = spese.</summary>
        public long speseFisse { get; set; }
        public long speseVariabili { get; set; }
        public long daPagare { get; set; }
        public List<VoceDaPagare> daPagareVoci { get; set; }
        public long tiRestano { get; set; }
        public int giorniRimasti { get; set; }
        public long alGiorno { get; set; }
        public string speseImportateFino { get; set; }
        public bool importazioneVecchia { get; set; }
        public List<VoceCategoria> categorie { get; set; }
    }

    public class RiepilogoMese
    {
        public string mese { get; set; }
        public long entrate { get; set; }
        public long spese { get; set; }
        public long speseFisse { get; set; }
        public long quota { get; set; }
        public long messiDaParte { get; set; }
        /// <summary>Entrate meno spese, solo per un mese chiuso e seguito; altrimenti null.</summary>
        public long? risparmioVero { get; set; }
        /// <summary>"chiuso", "in-corso" o "futuro" rispetto a oggi.</summary>
        public string stato { get; set; }
        /// <summary>Vero dal primo mese in cui ci sono spese segnate.</summary>
        public bool seguito { get; set; }
        public bool entrateStimate { get; set; }
    }

    public static class Calcolo
    {
        const int MesiDiStoria = 6;
        const long DifferenzaMinima = 2000;
        const int PercentualeMinima = 25;

        static bool Valido(Movimento m) { return !m.eliminato && m.unitoA == null; }

        static bool NelMese(string data, string mese) { return data != null && data.StartsWith(mese + "-", StringComparison.Ordinal); }

        static int Giorno(string data) { return int.Parse(data.Substring(8, 2)); }

        /// <summary>Spesa fissa: collegata a un pagamento della pagina Pagamenti, o in una categoria segnata come fissa.</summary>
        public static bool EFissa(Dati d, Movimento m)
        {
            if (m.tipo != "spesa" && m.tipo != "portafoglio") return false;
            return m.ricorrente != null || QuantoResta.Categorie.Fissa(d, m.categoria);
        }

        public static List<VoceSpesa> VociSpesa(Dati d)
        {
            var voci = d.movimenti.Where(m => Valido(m) && m.tipo == "spesa" && m.data != null)
                .Select(m => new VoceSpesa
                {
                    data = m.data,
                    categoria = m.categoria ?? "senza-categoria",
                    importo = -m.centesimi,
                    inTotale = true,
                    inCategorie = true,
                    fissa = EFissa(d, m)
                }).ToList();
            foreach (var p in Elenchi.Portafogli) voci.AddRange(Portafogli.Voci(d.movimenti, p, m => EFissa(d, m)));
            return voci;
        }

        public static RisultatoMese Mese(Dati d, string mese, string oggi)
        {
            return Mese(d, mese, oggi, VociSpesa(d));
        }

        static RisultatoMese Mese(Dati d, string mese, string oggi, List<VoceSpesa> voci)
        {
            var r = new RisultatoMese { mese = mese, oggi = oggi };
            var validi = d.movimenti.Where(Valido).ToList();

            long stipendi = validi.Where(m => m.tipo == "stipendio" && m.meseAssegnato == mese).Sum(m => m.centesimi);
            bool ciSono = validi.Any(m => m.tipo == "stipendio" && m.meseAssegnato == mese);
            if (!ciSono)
            {
                string prima = Giorni.MeseDopo(mese, -1);
                var stima = validi.Where(m => m.tipo == "stipendio" && m.meseAssegnato == prima
                    && (m.chiave ?? "").IndexOf("tredicesima", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                stipendi = stima.Sum(m => m.centesimi);
                r.entrateStimate = stima.Count > 0;
            }
            r.entrate = stipendi + validi.Where(m => m.tipo == "entrata" && NelMese(m.data, mese)).Sum(m => m.centesimi);

            var imp = d.impostazioni ?? new Impostazioni { quotaTipo = "euro" };
            r.quota = imp.quotaTipo == "percento"
                ? (long)Math.Floor(r.entrate * (decimal)imp.quotaPercento / 100m)
                : imp.quotaCentesimi;
            var spostamenti = validi.Where(m => m.tipo == "spostamento" && NelMese(m.data, mese)).ToList();
            r.spostati = -spostamenti.Where(m => m.centesimi < 0).Sum(m => m.centesimi);
            r.rientrati = spostamenti.Where(m => m.centesimi > 0).Sum(m => m.centesimi);
            r.daSpostare = SpostamentiFissi.DaSpostare(d, mese);
            r.messiDaParte = Math.Max(r.quota, r.spostati + r.daSpostare) - r.rientrati;

            r.spese = voci.Where(v => v.inTotale && NelMese(v.data, mese)).Sum(v => v.importo);
            r.speseFisse = voci.Where(v => v.inTotale && v.fissa && NelMese(v.data, mese)).Sum(v => v.importo);
            r.speseVariabili = r.spese - r.speseFisse;

            r.daPagareVoci = new List<VoceDaPagare>();
            foreach (var ric in d.ricorrenti.Where(x => !x.eliminato))
                foreach (var s in Ricorrenti.Scadenze(ric, mese))
                    if (!Ricorrenti.Pagata(ric, s, d.movimenti))
                        r.daPagareVoci.Add(new VoceDaPagare
                        {
                            ricorrente = ric.id,
                            nome = ric.nome,
                            scadenza = s,
                            centesimi = Ricorrenti.ImportoPrevisto(ric, d.movimenti),
                            inRitardo = string.CompareOrdinal(s, oggi) < 0
                        });
            r.daPagareVoci = r.daPagareVoci.OrderBy(v => v.scadenza, StringComparer.Ordinal).ToList();
            r.daPagare = r.daPagareVoci.Sum(v => v.centesimi);

            r.tiRestano = r.entrate - r.messiDaParte - r.spese - r.daPagare;

            string meseOggi = Giorni.Mese(oggi);
            int confronto = string.CompareOrdinal(mese, meseOggi);
            if (confronto == 0) r.giorniRimasti = Giorni.GiorniNelMese(mese) - Giorno(oggi) + 1;
            else if (confronto < 0) r.giorniRimasti = 0;
            else r.giorniRimasti = Giorni.GiorniNelMese(mese);
            r.alGiorno = r.giorniRimasti == 0 ? 0 : DivisionePerDifetto(r.tiRestano, r.giorniRimasti);

            r.categorie = Categorie(d, mese, confronto == 0 ? Giorno(oggi) : Giorni.GiorniNelMese(mese), voci);
            return r;
        }

        static long DivisionePerDifetto(long a, long b)
        {
            long q = a / b;
            if (a % b != 0 && ((a < 0) != (b < 0))) q--;
            return q;
        }

        static List<VoceCategoria> Categorie(Dati d, string mese, int g, List<VoceSpesa> voci)
        {
            var nelleCategorie = voci.Where(v => v.inCategorie).ToList();
            // Chiave "F|casa" o "V|casa": la stessa categoria può stare tra le fisse e tra quelle di tutti i giorni.
            var speso = nelleCategorie.Where(v => NelMese(v.data, mese) && Giorno(v.data) <= g)
                .GroupBy(Chiave).ToDictionary(x => x.Key, x => x.Sum(v => v.importo));

            var mesiStoria = new List<string>();
            for (int i = 1; i <= MesiDiStoria; i++)
            {
                string m = Giorni.MeseDopo(mese, -i);
                if (voci.Any(v => NelMese(v.data, m))) mesiStoria.Add(m);
            }
            var solito = new Dictionary<string, long>();
            if (mesiStoria.Count >= 2)
            {
                var somme = new Dictionary<string, long>();
                foreach (var m in mesiStoria)
                {
                    int limite = Math.Min(g, Giorni.GiorniNelMese(m));
                    foreach (var v in nelleCategorie.Where(v => NelMese(v.data, m) && Giorno(v.data) <= limite))
                    {
                        long s;
                        somme.TryGetValue(Chiave(v), out s);
                        somme[Chiave(v)] = s + v.importo;
                    }
                }
                foreach (var kv in somme)
                    solito[kv.Key] = (long)Math.Round((decimal)kv.Value / mesiStoria.Count, MidpointRounding.AwayFromZero);
            }

            var ids = new HashSet<string>(speso.Keys);
            ids.UnionWith(solito.Keys);
            var risultato = new List<VoceCategoria>();
            foreach (var id in ids)
            {
                long sp; speso.TryGetValue(id, out sp);
                long? so = null;
                if (mesiStoria.Count >= 2) { long x; solito.TryGetValue(id, out x); so = x; }
                if (sp <= 0 && (so ?? 0) <= 0) continue;
                string categoria = id.Substring(2);
                var vc = new VoceCategoria { categoria = categoria, nome = NomeCategoria(d, categoria), speso = sp, solito = so, fissa = id[0] == 'F' };
                if (so.HasValue && so.Value > 0)
                    vc.variazionePercento = (int)Math.Round((decimal)(sp - so.Value) * 100m / so.Value, MidpointRounding.AwayFromZero);
                vc.evidenzia = vc.variazionePercento.HasValue && Math.Abs(sp - so.Value) >= DifferenzaMinima
                    && Math.Abs(vc.variazionePercento.Value) >= PercentualeMinima;
                risultato.Add(vc);
            }
            return risultato.OrderByDescending(x => x.speso).ThenBy(x => x.nome, StringComparer.CurrentCulture).ToList();
        }

        static string Chiave(VoceSpesa v) { return (v.fissa ? "F|" : "V|") + v.categoria; }

        static string NomeCategoria(Dati d, string id)
        {
            var c = d.categorie.FirstOrDefault(x => x.id == id) ?? QuantoResta.Categorie.Iniziali().FirstOrDefault(x => x.id == id);
            return c == null ? id : c.nome;
        }

        public static List<RiepilogoMese> Anno(Dati d, int anno, string oggi)
        {
            var voci = VociSpesa(d);
            string meseOggi = Giorni.Mese(oggi);
            // Il primo mese in cui l'utente ha segnato spese: prima, "entrate meno spese" sarebbe tutto lo stipendio.
            string primoSeguito = d.movimenti
                .Where(m => Valido(m) && (m.tipo == "spesa" || m.tipo == "portafoglio" || m.tipo == "carico") && Giorni.DataValida(m.data))
                .Select(m => Giorni.Mese(m.data))
                .OrderBy(m => m, StringComparer.Ordinal).FirstOrDefault();
            var l = new List<RiepilogoMese>();
            for (int i = 1; i <= 12; i++)
            {
                string mese = anno.ToString("0000") + "-" + i.ToString("00");
                var r = Mese(d, mese, oggi, voci);
                int c = string.CompareOrdinal(mese, meseOggi);
                string stato = c < 0 ? "chiuso" : c == 0 ? "in-corso" : "futuro";
                bool seguito = primoSeguito != null && string.CompareOrdinal(mese, primoSeguito) >= 0;
                l.Add(new RiepilogoMese
                {
                    mese = mese,
                    entrate = r.entrate,
                    spese = r.spese,
                    speseFisse = r.speseFisse,
                    quota = r.quota,
                    messiDaParte = r.messiDaParte,
                    stato = stato,
                    seguito = seguito,
                    entrateStimate = r.entrateStimate,
                    risparmioVero = stato == "chiuso" && seguito && !r.entrateStimate ? (long?)(r.entrate - r.spese) : null
                });
            }
            return l;
        }
    }
}
