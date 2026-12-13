using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class CollegamentoTest
    {
        static readonly DateTime T0 = new DateTime(2027, 1, 15, 10, 0, 0, DateTimeKind.Local);

        static string NuovoFile() { return Path.Combine(T.CartellaTemporanea(), "iphone.json"); }

        static Dictionary<string, object> LeggiQr(string qr)
        {
            return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(qr);
        }

        public static void TestCollegamentoNuovo()
        {
            string file = NuovoFile();
            var c = new Collegamento(file);
            T.Vero(!c.Attivo, "all'inizio non è collegato");
            T.Vero(c.Chiave == null, "all'inizio non c'è la chiave");
            T.Vero(c.UltimoContatto == null, "nessun contatto");
            string qr = c.Nuovo("PC-PROVA", new[] { "192.168.1.10", "10.0.0.5" }, 47818);
            var q = LeggiQr(qr);
            T.Uguale(1, q["v"], "versione");
            T.Uguale("PC-PROVA", q["pc"], "nome del PC");
            T.Uguale(c.IdPc, q["id"], "identificativo del PC");
            T.Uguale(47818, q["porta"], "porta");
            var ip = (IList)q["ip"];
            T.Uguale(2, ip.Count, "due indirizzi");
            T.Uguale("192.168.1.10", ip[0], "primo indirizzo");
            byte[] k = Convert.FromBase64String((string)q["k"]);
            T.Uguale(32, k.Length, "chiave di 32 byte");
            T.Uguale(Convert.ToBase64String(k), Convert.ToBase64String(c.Chiave), "la chiave del QR è quella attiva");
            T.Vero(c.Attivo, "collegato");
            T.Vero(File.Exists(file), "il file c'è");
            T.Vero(!File.ReadAllText(file).Contains((string)q["k"]), "la chiave non è scritta in chiaro");
        }

        public static void TestCollegamentoRicarica()
        {
            string file = NuovoFile();
            var c = new Collegamento(file);
            c.Nuovo("PC-PROVA", new[] { "192.168.1.10" }, 47818);
            var dopo = new Collegamento(file);
            T.Vero(dopo.Attivo, "riletto: collegato");
            T.Uguale(Convert.ToBase64String(c.Chiave), Convert.ToBase64String(dopo.Chiave), "stessa chiave");
            T.Uguale(c.IdPc, dopo.IdPc, "stesso identificativo");
        }

        public static void TestCollegamentoScollega()
        {
            string file = NuovoFile();
            var c = new Collegamento(file);
            c.Nuovo("PC-PROVA", new[] { "192.168.1.10" }, 47818);
            string prima = Convert.ToBase64String(c.Chiave), id = c.IdPc;
            c.Scollega();
            T.Vero(!c.Attivo, "scollegato");
            T.Vero(c.Chiave == null, "niente chiave");
            T.Vero(!new Collegamento(file).Attivo, "scollegato anche riletto");
            c.Nuovo("PC-PROVA", new[] { "192.168.1.10" }, 47818);
            T.Vero(Convert.ToBase64String(c.Chiave) != prima, "chiave nuova");
            T.Uguale(id, c.IdPc, "l'identificativo del PC non cambia");
        }

        public static void TestContatori()
        {
            string file = NuovoFile();
            var c = new Collegamento(file);
            c.Nuovo("PC-PROVA", new[] { "192.168.1.10" }, 47818);
            T.Vero(c.AccettaContatore("A", 5, T0), "A 5");
            T.Vero(!c.AccettaContatore("A", 5, T0), "A 5 di nuovo");
            T.Vero(!c.AccettaContatore("A", 4, T0), "A 4");
            T.Vero(c.AccettaContatore("A", 6, T0.AddSeconds(30)), "A 6");
            T.Vero(c.AccettaContatore("B", 1, T0), "B 1");
            long atteso = (long)(T0.AddSeconds(30).ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            T.Uguale(atteso, c.UltimoContatto, "ultimo contatto = l'ultimo accettato più recente");
            var dopo = new Collegamento(file);
            T.Vero(!dopo.AccettaContatore("A", 6, T0), "riletto: A 6 già usato");
            T.Vero(dopo.AccettaContatore("A", 7, T0), "riletto: A 7");
            T.Uguale(atteso, dopo.UltimoContatto, "ultimo contatto riletto");
        }

        public static void TestContatoriSenzaCollegamento()
        {
            var c = new Collegamento(NuovoFile());
            T.Vero(!c.AccettaContatore("A", 1, T0), "senza collegamento niente contatori");
        }

        public static void TestCollegamentoFileRovinato()
        {
            string file = NuovoFile();
            File.WriteAllText(file, "{ non è json");
            var c = new Collegamento(file);
            T.Vero(!c.Attivo, "un file rovinato vale come non collegato");
            T.Vero(!string.IsNullOrEmpty(c.IdPc), "c'è comunque un identificativo");
        }
    }
}
