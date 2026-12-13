using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class ScambioCifratoTest
    {
        static readonly DateTime Adesso = new DateTime(2027, 1, 15, 12, 0, 0, DateTimeKind.Local);

        static long Ms(DateTime t) { return (long)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

        static Collegamento Collegato()
        {
            var c = new Collegamento(Path.Combine(T.CartellaTemporanea(), "iphone.json"));
            c.Nuovo("PC-PROVA", new[] { "192.168.1.10" }, 47819);
            return c;
        }

        static byte[] Richiesta(byte[] chiave, long ora, long contatore, string richiesta = "{\"prova\":1}")
        {
            string testo = "{\"dispositivo\":\"iphone-prova\",\"ora\":" + ora + ",\"contatore\":" + contatore + ",\"richiesta\":" + richiesta + "}";
            return BustaCifrata.Chiudi(chiave, Encoding.UTF8.GetBytes(testo));
        }

        // Lo scambio finto: rimanda quello che ha ricevuto dentro "eco".
        static readonly Func<string, string> Eco = delegate (string r) { return "{\"eco\":" + r + "}"; };

        public static void TestCifratoGiro()
        {
            var c = Collegato();
            byte[] risposta = ScambioCifrato.Gestisci(c, Eco, Richiesta(c.Chiave, Ms(Adesso), 7), Adesso);
            T.Vero(risposta != null, "risposta");
            byte[] aperta = BustaCifrata.Apri(c.Chiave, risposta);
            T.Vero(aperta != null, "la risposta si apre con la chiave");
            var r = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(aperta));
            T.Uguale(7, r["contatore"], "stesso contatore");
            T.Uguale(Ms(Adesso), r["ora"], "ora del PC");
            var eco = (Dictionary<string, object>)((Dictionary<string, object>)r["risposta"])["eco"];
            T.Uguale(1, eco["prova"], "lo scambio ha ricevuto la richiesta interna");
        }

        public static void TestCifratoOraLontana()
        {
            var c = Collegato();
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(c.Chiave, Ms(Adesso) + 300001, 1), Adesso) == null, "5 minuti e 1 ms avanti");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(c.Chiave, Ms(Adesso) - 300001, 1), Adesso) == null, "5 minuti e 1 ms indietro");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(c.Chiave, Ms(Adesso) + 300000, 1), Adesso) != null,
                "il contatore 1 non era stato consumato; 5 minuti esatti vanno ancora bene");
        }

        public static void TestCifratoContatoreRipetuto()
        {
            var c = Collegato();
            byte[] busta = Richiesta(c.Chiave, Ms(Adesso), 3);
            T.Vero(ScambioCifrato.Gestisci(c, Eco, busta, Adesso) != null, "prima volta");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, busta, Adesso) == null, "la stessa busta rimandata");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(c.Chiave, Ms(Adesso), 2), Adesso) == null, "contatore più piccolo");
        }

        public static void TestCifratoNonCollegato()
        {
            var c = Collegato();
            byte[] chiave = c.Chiave;
            c.Scollega();
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(chiave, Ms(Adesso), 1), Adesso) == null, "scollegato");
        }

        public static void TestCifratoChiaveVecchia()
        {
            var c = Collegato();
            byte[] vecchia = c.Chiave;
            c.Nuovo("PC-PROVA", new[] { "192.168.1.10" }, 47819);
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(vecchia, Ms(Adesso), 1), Adesso) == null, "chiave di prima del ricollegamento");
        }

        public static void TestCifratoToccata()
        {
            var c = Collegato();
            byte[] busta = Richiesta(c.Chiave, Ms(Adesso), 1);
            busta[20] ^= 0x01;
            T.Vero(ScambioCifrato.Gestisci(c, Eco, busta, Adesso) == null, "toccata");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, new byte[0], Adesso) == null, "vuota");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, null, Adesso) == null, "null");
        }

        public static void TestCifratoJsonRotto()
        {
            var c = Collegato();
            T.Vero(ScambioCifrato.Gestisci(c, Eco, BustaCifrata.Chiudi(c.Chiave, Encoding.UTF8.GetBytes("non è json")), Adesso) == null, "non JSON");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, BustaCifrata.Chiudi(c.Chiave, Encoding.UTF8.GetBytes("[1,2]")), Adesso) == null, "non un oggetto");
            string senzaContatore = "{\"dispositivo\":\"iphone-prova\",\"ora\":" + Ms(Adesso) + ",\"richiesta\":{}}";
            T.Vero(ScambioCifrato.Gestisci(c, Eco, BustaCifrata.Chiudi(c.Chiave, Encoding.UTF8.GetBytes(senzaContatore)), Adesso) == null, "senza contatore");
            T.Vero(ScambioCifrato.Gestisci(c, Eco, Richiesta(c.Chiave, Ms(Adesso), 1, "[]"), Adesso) == null, "richiesta interna non oggetto");
        }

        public static void TestCifratoScambioVero()
        {
            // Il giro intero con lo scambio del PC: una spesa dal telefono arriva nei dati.
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            var c = Collegato();
            Func<string, string> scambio = delegate (string testo) { return Api.ScambioIphone(a, null, "PC-PROVA", testo, Adesso); };
            string richiesta = "{\"dispositivo\":\"iphone-prova\",\"movimenti\":[{\"id\":\"u-1\",\"data\":\"2027-01-15\",\"centesimi\":-420,"
                + "\"descrizione\":\"Prova iPhone\",\"conto\":\"contanti\",\"tipo\":\"portafoglio\",\"portafoglio\":\"contanti\",\"fonte\":\"iphone\"}],\"riepilogo\":true}";
            byte[] risposta = ScambioCifrato.Gestisci(c, scambio, Richiesta(c.Chiave, Ms(Adesso), 1, richiesta), Adesso);
            var r = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(BustaCifrata.Apri(c.Chiave, risposta)));
            var dentro = (Dictionary<string, object>)r["risposta"];
            T.Uguale("u-1", ((object[])dentro["ricevuti"])[0], "ricevuta");
            T.Vero(dentro.ContainsKey("riepilogo"), "con il riepilogo");
            T.Vero(a.Dati.movimenti.Exists(m => m.id == "u-1"), "salvata");
        }
    }
}
