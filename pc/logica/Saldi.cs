// Saldi dei conti (spec saldi-conti). Il saldo di un conto è la somma degli effetti dei movimenti validi
// dal suo giorno di partenza (il primo allineamento) fino al giorno chiesto. I movimenti dei giorni prima
// non contano mai: correggerli non sposta i saldi. Le carte hanno saldo negativo = da pagare.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class SaldoConto
    {
        public string conto { get; set; }
        public string nome { get; set; }
        /// <summary>conto | carta | portafoglio</summary>
        public string tipo { get; set; }
        public bool seguito { get; set; }
        public long centesimi { get; set; }
        public string partenza { get; set; }
        public string ultimoAllineamento { get; set; }
    }

    public class RisultatoSaldi
    {
        public List<SaldoConto> conti { get; set; }
        /// <summary>Somma dei conti seguiti (le carte tolgono).</summary>
        public long totale { get; set; }
        public bool qualcunoSeguito { get; set; }
    }

    public static class Saldi
    {
        public static string Nome(string conto)
        {
            switch (conto)
            {
                case "bper": return "Conto BPER";
                case "revolut": return "Revolut";
                case "nexi": return "Carta Nexi";
                case "bpercredito": return "Carta di credito BPER";
                case "paypal": return "PayPal";
                case "satispay": return "Satispay";
                case "contanti": return "Contanti";
                default: return conto;
            }
        }

        public static string Tipo(string conto)
        {
            if (conto == "nexi" || conto == "bpercredito") return "carta";
            if (Elenchi.Portafogli.Contains(conto)) return "portafoglio";
            return "conto";
        }

        static bool Valido(Movimento m) { return !m.eliminato && m.unitoA == null && m.data != null; }

        /// <summary>Quanto il movimento cambia il saldo del conto.</summary>
        public static long Effetto(Movimento m, string conto)
        {
            switch (m.tipo)
            {
                case "portafoglio":
                    return m.portafoglio == conto ? m.centesimi : 0;
                case "carico":
                    return (m.conto == conto ? m.centesimi : 0) - (m.portafoglio == conto ? m.centesimi : 0);
                case "giroconto":
                    return (m.conto == conto ? m.centesimi : 0) - (m.altroConto == conto ? m.centesimi : 0);
                default:
                    return m.conto == conto ? m.centesimi : 0;
            }
        }

        static IEnumerable<Movimento> Allineamenti(Dati d, string conto)
        {
            return d.movimenti.Where(m => Valido(m) && m.tipo == "allineamento" && m.conto == conto);
        }

        /// <summary>Giorno del primo allineamento valido del conto, o null se il conto non è seguito.</summary>
        public static string Partenza(Dati d, string conto)
        {
            return Allineamenti(d, conto).Select(m => m.data).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault();
        }

        /// <summary>Saldo alla fine del giorno, o null se a quel giorno il conto non è ancora seguito.</summary>
        public static long? Saldo(Dati d, string conto, string giorno)
        {
            string partenza = Partenza(d, conto);
            if (partenza == null || string.CompareOrdinal(partenza, giorno) > 0) return null;
            return d.movimenti.Where(m => Valido(m)
                    && string.CompareOrdinal(m.data, partenza) >= 0 && string.CompareOrdinal(m.data, giorno) <= 0)
                .Sum(m => Effetto(m, conto));
        }

        /// <summary>Effetti dei movimenti validi di quel giorno (per il saldo di partenza).</summary>
        public static long SommaDelGiorno(Dati d, string conto, string giorno)
        {
            return d.movimenti.Where(m => Valido(m) && m.data == giorno).Sum(m => Effetto(m, conto));
        }

        public static RisultatoSaldi Elenco(Dati d, string giorno)
        {
            var r = new RisultatoSaldi { conti = new List<SaldoConto>() };
            foreach (var conto in Elenchi.Conti)
            {
                long? saldo = Saldo(d, conto, giorno);
                var riga = new SaldoConto
                {
                    conto = conto,
                    nome = Nome(conto),
                    tipo = Tipo(conto),
                    seguito = saldo.HasValue,
                    centesimi = saldo ?? 0,
                    partenza = saldo.HasValue ? Partenza(d, conto) : null,
                    ultimoAllineamento = saldo.HasValue
                        ? Allineamenti(d, conto).Where(m => string.CompareOrdinal(m.data, giorno) <= 0)
                            .Select(m => m.data).OrderByDescending(x => x, StringComparer.Ordinal).FirstOrDefault()
                        : null
                };
                r.conti.Add(riga);
                if (riga.seguito) { r.totale += riga.centesimi; r.qualcunoSeguito = true; }
            }
            return r;
        }
    }
}
