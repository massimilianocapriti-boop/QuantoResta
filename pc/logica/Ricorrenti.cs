// Rate e contratti: scadenze, pagamenti riconosciuti, importo previsto, suggerimenti.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class Abbinamento
    {
        public string ricorrente { get; set; }
        public string scadenza { get; set; }
    }

    public static class Ricorrenti
    {
        const int GiorniTolleranzaData = 10;

        static bool Valido(Movimento m) { return !m.eliminato && m.unitoA == null; }

        /// <summary>Tutte le scadenze del ricorrente, in ordine, finché la condizione dice di continuare.</summary>
        static IEnumerable<string> TutteLeScadenze(Ricorrente r)
        {
            if (r.frequenzaMesi < 1 || !Giorni.DataValida(r.inizio)) yield break;
            for (int k = 0; k < 2400; k++)
            {
                if (r.rate > 0 && k >= r.rate) yield break;
                string data = Giorni.AggiungiMesi(r.inizio, k * r.frequenzaMesi);
                if (!string.IsNullOrEmpty(r.fine) && string.CompareOrdinal(data, r.fine) > 0) yield break;
                yield return data;
            }
        }

        public static List<string> Scadenze(Ricorrente r, string mese)
        {
            var l = new List<string>();
            foreach (var s in TutteLeScadenze(r))
            {
                string m = Giorni.Mese(s);
                int c = string.CompareOrdinal(m, mese);
                if (c > 0) break;
                if (c == 0) l.Add(s);
            }
            return l;
        }

        public static bool Pagata(Ricorrente r, string scadenza, List<Movimento> movimenti)
        {
            return Pagata(r, scadenza, movimenti, null);
        }

        /// <summary>Come Pagata, senza contare il movimento con id escluso (quello che si sta salvando).</summary>
        public static bool Pagata(Ricorrente r, string scadenza, List<Movimento> movimenti, string escluso)
        {
            return movimenti.Any(m => Valido(m) && m.id != escluso && m.ricorrente == r.id && m.scadenza == scadenza);
        }

        /// <summary>Vero se la data è una delle scadenze del ricorrente.</summary>
        public static bool EScadenza(Ricorrente r, string data)
        {
            return Giorni.DataValida(data) && Scadenze(r, Giorni.Mese(data)).Contains(data);
        }

        /// <summary>
        /// La scadenza non ancora pagata più vicina alla data, nel mese della data, in quello prima o in quello dopo
        /// (a parità di distanza la prima); null se non ce n'è. Serve quando l'utente collega a mano un pagamento
        /// e quando cambia il calendario di un ricorrente già pagato.
        /// </summary>
        public static string ScadenzaPiuVicina(Ricorrente r, string data, List<Movimento> movimenti, string escluso)
        {
            if (!Giorni.DataValida(data)) return null;
            DateTime giorno = Giorni.Leggi(data);
            string migliore = null;
            double distanzaMigliore = double.MaxValue;
            for (int delta = -1; delta <= 1; delta++)
            {
                foreach (var s in Scadenze(r, Giorni.MeseDopo(Giorni.Mese(data), delta)))
                {
                    if (Pagata(r, s, movimenti, escluso)) continue;
                    double dist = Math.Abs((Giorni.Leggi(s) - giorno).TotalDays);
                    if (dist < distanzaMigliore || (dist == distanzaMigliore && string.CompareOrdinal(s, migliore) < 0))
                    {
                        migliore = s;
                        distanzaMigliore = dist;
                    }
                }
            }
            return migliore;
        }

        public static long ImportoPrevisto(Ricorrente r, List<Movimento> movimenti)
        {
            if (!r.variabile) return r.centesimi;
            var ultimi = movimenti.Where(m => Valido(m) && m.ricorrente == r.id)
                .OrderByDescending(m => m.data, StringComparer.Ordinal).Take(3)
                .Select(m => Math.Abs(m.centesimi)).ToList();
            if (ultimi.Count == 0) return r.centesimi;
            return (long)Math.Round(ultimi.Average(), MidpointRounding.AwayFromZero);
        }

        public static Abbinamento Riconosci(Movimento m, Dati d)
        {
            if ((m.tipo != "spesa" && m.tipo != "portafoglio") || m.centesimi >= 0 || m.ricorrente != null || !Giorni.DataValida(m.data)) return null;
            string desc = Categorie.Normalizza(m.descrizione);
            long importo = Math.Abs(m.centesimi);
            DateTime giorno = Giorni.Leggi(m.data);
            Abbinamento migliore = null;
            double distanzaMigliore = double.MaxValue;
            foreach (var r in d.ricorrenti)
            {
                if (r.eliminato || string.IsNullOrEmpty(r.testo)) continue;
                if (!Categorie.Contiene(desc, Categorie.Normalizza(r.testo))) continue;
                if (!string.IsNullOrEmpty(r.conto) && r.conto != m.conto) continue;
                long previsto = ImportoPrevisto(r, d.movimenti);
                if (Math.Abs(importo - previsto) * 100 > previsto * r.tolleranzaPercento) continue;
                for (int delta = -1; delta <= 1; delta++)
                {
                    foreach (var s in Scadenze(r, Giorni.MeseDopo(Giorni.Mese(m.data), delta)))
                    {
                        double dist = Math.Abs((Giorni.Leggi(s) - giorno).TotalDays);
                        if (dist > GiorniTolleranzaData || Pagata(r, s, d.movimenti)) continue;
                        bool meglio = dist < distanzaMigliore
                            || (dist == distanzaMigliore && string.CompareOrdinal(s, migliore.scadenza) < 0);
                        if (meglio)
                        {
                            migliore = new Abbinamento { ricorrente = r.id, scadenza = s };
                            distanzaMigliore = dist;
                        }
                    }
                }
            }
            return migliore;
        }

        public static string ProssimaScadenza(Ricorrente r, List<Movimento> movimenti, string oggi)
        {
            string limite = Giorni.Data(Giorni.Leggi(oggi).AddDays(-GiorniTolleranzaData));
            string oltre = Giorni.Data(Giorni.Leggi(oggi).AddYears(5));
            foreach (var s in TutteLeScadenze(r))
            {
                if (string.CompareOrdinal(s, oltre) > 0) return null;
                if (string.CompareOrdinal(s, limite) < 0) continue;
                if (!Pagata(r, s, movimenti)) return s;
            }
            return null;
        }

        public static List<Ricorrente> Suggerimenti(Dati d)
        {
            var esistenti = d.ricorrenti.Where(r => !r.eliminato && !string.IsNullOrEmpty(r.testo))
                .Select(r => Categorie.Normalizza(r.testo)).ToList();
            var gruppi = d.movimenti
                .Where(m => Valido(m) && m.tipo == "spesa" && m.centesimi < 0 && m.ricorrente == null && Giorni.DataValida(m.data))
                .GroupBy(m => Categorie.Normalizza(m.descrizione))
                .Where(g => g.Key.Length > 0 && g.Count() >= 3);
            var risultato = new List<Ricorrente>();
            foreach (var g in gruppi)
            {
                if (esistenti.Any(t => Categorie.Contiene(g.Key, t))) continue;
                var ordinati = g.OrderBy(m => m.data, StringComparer.Ordinal).ToList();
                bool regolare = true;
                for (int i = 1; i < ordinati.Count && regolare; i++)
                {
                    double giorni = (Giorni.Leggi(ordinati[i].data) - Giorni.Leggi(ordinati[i - 1].data)).TotalDays;
                    regolare = giorni >= 25 && giorni <= 35;
                }
                if (!regolare) continue;
                var ultimo = ordinati[ordinati.Count - 1];
                var s = new Ricorrente();
                s.nome = g.Key; s.testo = g.Key; s.categoria = ultimo.categoria;
                s.centesimi = Math.Abs(ultimo.centesimi); s.frequenzaMesi = 1; s.inizio = ultimo.data;
                s.tolleranzaPercento = 20; s.variabile = true; s.conto = ultimo.conto;
                risultato.Add(s);
            }
            return risultato;
        }
    }
}
