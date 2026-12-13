using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuantoResta.Test
{
    public static class CodiceTest
    {
        static readonly DateTime T0 = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Local);
        const string Facile = "Codice troppo facile da indovinare: scegline un altro";
        const string SeiCifre = "Il codice deve avere 6 cifre";

        static string NuovoFile() { return Path.Combine(T.CartellaTemporanea(), "codice.json"); }
        static Codice Nuovo(string file) { return new Codice(file, 1000); }

        static int CodiceErrore(Action a)
        {
            try { a(); }
            catch (ErroreApi e) { return e.Codice; }
            throw new FallimentoTest("doveva dare un errore");
        }

        public static void TestCodiciTroppoFacili()
        {
            foreach (var c in new[] { "12345", "1234567", "12a456", "", null })
                T.Uguale(SeiCifre, Codice.Controlla(c), "codice " + (c ?? "null"));
            foreach (var c in new[] { "000000", "999999", "123456", "012345", "654321", "987654" })
                T.Uguale(Facile, Codice.Controlla(c), "codice " + c);
            foreach (var c in new[] { "246810", "135790", "112233" })
                T.Uguale(null, Codice.Controlla(c), "codice " + c);
        }

        public static void TestImpostaEVerifica()
        {
            string file = NuovoFile();
            var c = Nuovo(file);
            T.Vero(!c.Impostato, "all'inizio non c'è il codice");
            string riserva = c.Imposta("246810");
            T.Vero(Regex.IsMatch(riserva, "^[ACDEFHJKLMNPQRTUVWXY3479]{4}-[ACDEFHJKLMNPQRTUVWXY3479]{4}-[ACDEFHJKLMNPQRTUVWXY3479]{4}$"), "riserva: " + riserva);
            T.Vero(File.Exists(file), "il file c'è");
            string testo = File.ReadAllText(file);
            T.Vero(!testo.Contains("246810"), "il codice non è scritto in chiaro");
            T.Vero(!testo.Contains(riserva.Replace("-", "")), "la riserva non è scritta in chiaro");
            T.Uguale(EsitoCodice.Giusto, c.Prova("246810", T0).esito, "codice giusto");
            T.Uguale(EsitoCodice.Sbagliato, c.Prova("246811", T0).esito, "codice sbagliato");
            var dopo = Nuovo(file);
            T.Vero(dopo.Impostato, "riletto dal file è impostato");
            T.Uguale(EsitoCodice.Giusto, dopo.Prova("246810", T0).esito, "riletto dal file");
            T.Uguale(409, CodiceErrore(() => dopo.Imposta("135790")), "secondo Imposta");
            T.Uguale(400, CodiceErrore(() => Nuovo(NuovoFile()).Imposta("123456")), "codice facile");
        }

        public static void TestTentativi()
        {
            var c = Nuovo(NuovoFile());
            c.Imposta("246810");
            for (int i = 0; i < 5; i++) T.Uguale(EsitoCodice.Sbagliato, c.Prova("111111", T0).esito, "errore " + (i + 1));
            var p = c.Prova("246810", T0.AddSeconds(10));
            T.Uguale(EsitoCodice.Attendi, p.esito, "durante l'attesa");
            T.Uguale(50, p.secondi, "secondi rimasti");
            T.Uguale(EsitoCodice.Giusto, c.Prova("246810", T0.AddSeconds(61)).esito, "dopo l'attesa");

            var t1 = T0.AddMinutes(10);
            for (int i = 0; i < 5; i++) c.Prova("111111", t1);
            T.Uguale(60, c.Prova("246810", t1).secondi, "di nuovo 60 secondi");
            T.Uguale(EsitoCodice.Sbagliato, c.Prova("111111", t1.AddSeconds(61)).esito, "sesto errore");
            p = c.Prova("246810", t1.AddSeconds(62));
            T.Uguale(EsitoCodice.Attendi, p.esito, "attesa raddoppiata");
            T.Uguale(119, p.secondi, "secondi dell'attesa raddoppiata");

            var t2 = T0.AddDays(1);
            T.Uguale(EsitoCodice.Giusto, c.Prova("246810", t2).esito, "giusto azzera");
            var t = t2;
            int massimo = 0;
            for (int i = 0; i < 12; i++)
            {
                T.Uguale(EsitoCodice.Sbagliato, c.Prova("111111", t).esito, "errore " + (i + 1) + " dopo l'attesa");
                int s = c.SecondiDiAttesa(t);
                massimo = Math.Max(massimo, s);
                t = t.AddSeconds(s + 1);
            }
            T.Uguale(1800, massimo, "attesa al massimo 30 minuti");
        }

        public static void TestAttesaRestaDopoIlRiavvio()
        {
            string file = NuovoFile();
            var c = Nuovo(file);
            c.Imposta("246810");
            for (int i = 0; i < 5; i++) c.Prova("111111", T0);
            T.Uguale(EsitoCodice.Attendi, Nuovo(file).Prova("246810", T0.AddSeconds(10)).esito, "dopo il riavvio");
        }

        public static void TestRiserva()
        {
            var c = Nuovo(NuovoFile());
            string riserva = c.Imposta("246810");
            string scritta = " " + riserva.Replace("-", "").ToLowerInvariant().Insert(6, " ") + " ";
            T.Uguale(EsitoCodice.Giusto, c.ProvaRiserva(scritta, T0).esito, "riserva in minuscolo con spazi");
            T.Uguale(EsitoCodice.Sbagliato, c.ProvaRiserva("AAAA-AAAA-AAAA", T0).esito, "riserva sbagliata");
            c.Cambia("135790");
            T.Uguale(EsitoCodice.Giusto, c.Prova("135790", T0).esito, "codice nuovo");
            T.Uguale(EsitoCodice.Sbagliato, c.Prova("246810", T0).esito, "codice vecchio");
            T.Uguale(EsitoCodice.Giusto, c.ProvaRiserva(riserva, T0).esito, "la riserva resta");
            T.Uguale(400, CodiceErrore(() => c.Cambia("111111")), "cambio con codice facile");
            string nuova = c.NuovaRiserva();
            T.Vero(nuova != riserva, "riserva nuova diversa");
            T.Uguale(EsitoCodice.Sbagliato, c.ProvaRiserva(riserva, T0).esito, "riserva vecchia");
            T.Uguale(EsitoCodice.Giusto, c.ProvaRiserva(nuova, T0).esito, "riserva nuova");
        }

        public static void TestChiaveCopie()
        {
            string file = NuovoFile();
            var c = Nuovo(file);
            c.Imposta("246810");
            byte[] k = c.ChiaveCopie();
            T.Uguale(32, k.Length, "32 byte");
            var avvolte = c.Avvolte();
            T.Uguale(new[] { "codice", "riserva" }.ToList(), avvolte.Select(a => a.chi).ToList(), "voci chiuse");
            string sale = avvolte[0].sale;
            c.Cambia("135790");
            c.NuovaRiserva();
            T.Vero(k.SequenceEqual(c.ChiaveCopie()), "stessa chiave dopo i cambi");
            T.Vero(k.SequenceEqual(Nuovo(file).ChiaveCopie()), "stessa chiave rileggendo il file");
            T.Vero(c.Avvolte()[0].sale != sale, "il sale del codice cambia con il codice");
        }

        public static void TestTestoAttesa()
        {
            T.Uguale("30 secondi", Codice.TestoAttesa(30), "30");
            T.Uguale("1 minuto", Codice.TestoAttesa(60), "60");
            T.Uguale("2 minuti", Codice.TestoAttesa(61), "61");
            T.Uguale("30 minuti", Codice.TestoAttesa(1800), "1800");
        }
    }
}
