using System;
using System.IO;
using System.Linq;

namespace QuantoResta.Test
{
    public static class ContributiBustaTest
    {
        // Righe nella forma di pdftotext -table, con un fondo e cifre inventati.
        const string Testo =
            "TRATTENUTE PREVIDENZIALI\n" +
            "F39        FONDO PROVA                                          c/DIP                                           2.000,00                                4,000                                                                     80,00\n" +
            "F40        FONDO PROVA                                          c/AZI                                           1.500,00                               30,000\n" +
            "000039     FONDO PROVA                                                                                               110,00\n" +
            "WC061C Vers.FONDO PROVA . corr.*                                                                                     100,00                                 150,25\n" +
            "Netto a pagare\n";

        public static void TestLeggeLeTreQuote()
        {
            var c = ContributiBusta.Leggi(Testo, "FONDO PROVA");
            T.Vero(c != null, "letto");
            T.Uguale(8000L, c.lavoratore, "lavoratore");
            T.Uguale(3000L, c.azienda, "azienda (3 decimali)");
            T.Uguale(15025L, c.tfr, "tfr");
        }

        public static void TestMaiuscoleDiverse()
        {
            var c = ContributiBusta.Leggi(Testo, "fondo prova");
            T.Vero(c != null, "letto");
            T.Uguale(8000L, c.lavoratore, "lavoratore");
            T.Uguale(15025L, c.tfr, "tfr");
        }

        public static void TestBustaSenzaFondo()
        {
            T.Vero(ContributiBusta.Leggi("Netto a pagare\n1.234,56\n", "FONDO PROVA") == null, "niente righe del fondo");
            T.Vero(ContributiBusta.Leggi(Testo, "ALTRO FONDO") == null, "fondo diverso");
            T.Vero(ContributiBusta.Leggi(null, "FONDO PROVA") == null, "testo mancante");
        }

        public static void TestTotaleCheNonTorna()
        {
            T.Vero(ContributiBusta.Leggi(Testo.Replace("110,00", "111,00"), "FONDO PROVA") == null, "totale sbagliato");
        }

        public static void TestSenzaRigaAzienda()
        {
            string t = string.Join("\n", Testo.Split('\n').Where(r => r.IndexOf("c/AZI", StringComparison.Ordinal) < 0 && !r.StartsWith("000039", StringComparison.Ordinal)));
            var c = ContributiBusta.Leggi(t, "FONDO PROVA");
            T.Vero(c != null, "letto");
            T.Uguale(0L, c.azienda, "azienda mancante");
            T.Uguale(8000L, c.lavoratore, "lavoratore");
            T.Uguale(15025L, c.tfr, "tfr");
        }

        public static void TestAggiornaSalvaUnaVoltaSola()
        {
            string cartella = T.CartellaTemporanea();
            Directory.CreateDirectory(Path.Combine(cartella, "2026"));
            File.WriteAllText(Path.Combine(cartella, "2026", "2026-10 Ottobre.pdf"), "");
            File.WriteAllText(Path.Combine(cartella, "2026", "2026-11 Novembre.pdf"), "");
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            a.Salva(new Risparmio { id = "ris-1", nome = "Fondo", tipo = "fondo", modo = "valore", testoBusta = "FONDO PROVA" }, 1000);
            a.Salva(new ValoreRisparmio { id = "vr-1", risparmio = "ris-1", data = "2026-11-05", valore = 100000, versato = 90000 }, 1000);
            Func<string, string> leggi = f => Testo;
            T.Uguale(1, ContributiBusta.Aggiorna(a, cartella, 2000, leggi), "solo la busta di novembre");
            var c = a.Dati.contributiBusta.Single();
            T.Uguale("2026-11", c.mese, "mese");
            T.Uguale("2026-11 Novembre.pdf", c.busta, "busta");
            T.Uguale("ris-1", c.risparmio, "risparmio");
            T.Uguale(0, ContributiBusta.Aggiorna(a, cartella, 3000, leggi), "la seconda volta niente");
        }

        /// <summary>Un fondo con la busta di novembre già letta, in un momento successivo alla scrittura del file.</summary>
        static Archivio FondoConBustaLetta(out string cartella, out long adesso)
        {
            cartella = T.CartellaTemporanea();
            Directory.CreateDirectory(Path.Combine(cartella, "2026"));
            File.WriteAllText(Path.Combine(cartella, "2026", "2026-11 Novembre.pdf"), "");
            adesso = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds + 3600000;
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            a.Salva(new Risparmio { id = "ris-1", nome = "Fondo", tipo = "fondo", modo = "valore", testoBusta = "FONDO PROVA" }, adesso);
            a.Salva(new ValoreRisparmio { id = "vr-1", risparmio = "ris-1", data = "2026-11-05", valore = 100000, versato = 90000 }, adesso);
            ContributiBusta.Aggiorna(a, cartella, adesso, f => Testo);
            return a;
        }

        static void CambiaTesto(Archivio a, string testo, long ms)
        {
            var r = a.Dati.risparmi.Single();
            r.testoBusta = testo;
            a.Salva(r, ms);
        }

        public static void TestCambioDelTestoRileggeLeBuste()
        {
            string cartella; long adesso;
            var a = FondoConBustaLetta(out cartella, out adesso);
            int letture = 0;
            Func<string, string> leggi = f => { letture++; return Testo; };
            T.Uguale(0, ContributiBusta.Aggiorna(a, cartella, adesso + 1, leggi), "busta già letta");
            T.Uguale(0, letture, "non la rilegge se nulla è cambiato");

            CambiaTesto(a, "ALTRO FONDO", adesso + 2);
            ContributiBusta.Aggiorna(a, cartella, adesso + 3, leggi);
            T.Uguale(0, a.Dati.contributiBusta.Count(x => !x.eliminato), "con il testo nuovo la busta non ha il fondo: il contributo va via");

            CambiaTesto(a, "FONDO PROVA", adesso + 4);
            ContributiBusta.Aggiorna(a, cartella, adesso + 5, leggi);
            var c = a.Dati.contributiBusta.SingleOrDefault(x => !x.eliminato);
            T.Vero(c != null, "rimesso il testo di prima, il contributo torna");
            T.Uguale(8000L, c.lavoratore, "lavoratore");

            letture = 0;
            ContributiBusta.Aggiorna(a, cartella, adesso + 6, leggi);
            T.Uguale(0, letture, "poi non la rilegge più");
        }

        public static void TestCambioDelTestoConBustaIlleggibile()
        {
            string cartella; long adesso;
            var a = FondoConBustaLetta(out cartella, out adesso);
            CambiaTesto(a, "ALTRO FONDO", adesso + 1);
            ContributiBusta.Aggiorna(a, cartella, adesso + 2, f => null);
            T.Uguale(1, a.Dati.contributiBusta.Count(x => !x.eliminato), "se il PDF non si legge, il contributo resta");
        }
    }
}
