// Date "AAAA-MM-GG" e mesi "AAAA-MM".
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace QuantoResta
{
    public static class Giorni
    {
        static readonly Regex FormatoData = new Regex(@"^\d{4}-\d{2}-\d{2}$");
        static readonly Regex FormatoMese = new Regex(@"^\d{4}-\d{2}$");

        public static DateTime Leggi(string aaaaMmGg)
        {
            if (!DataValida(aaaaMmGg)) throw new FormatException("Data non valida: " + aaaaMmGg);
            return DateTime.ParseExact(aaaaMmGg, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string Data(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public static string Mese(string data) { return data.Substring(0, 7); }

        public static bool DataValida(string s)
        {
            DateTime d;
            return s != null && FormatoData.IsMatch(s)
                && DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        public static bool MeseValido(string s)
        {
            DateTime d;
            return s != null && FormatoMese.IsMatch(s)
                && DateTime.TryParseExact(s + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        static DateTime PrimoDelMese(string mese)
        {
            return DateTime.ParseExact(mese + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string MeseDopo(string mese, int n)
        {
            return PrimoDelMese(mese).AddMonths(n).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }

        public static int GiorniNelMese(string mese)
        {
            var d = PrimoDelMese(mese);
            return DateTime.DaysInMonth(d.Year, d.Month);
        }

        /// <summary>Aggiunge n mesi; il giorno resta quello della data, ridotto alla fine del mese.</summary>
        public static string AggiungiMesi(string data, int n)
        {
            var d = Leggi(data);
            return Data(d.AddMonths(n));
        }
    }
}
