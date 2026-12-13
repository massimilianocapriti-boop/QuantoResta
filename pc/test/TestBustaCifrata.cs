using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class BustaCifrataTest
    {
        class Caso { public byte[] chiave, nonce, testo, busta; }

        static Caso Comune()
        {
            var js = new JavaScriptSerializer();
            var f = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(FixtureTest.Iphone("busta.json")));
            return new Caso
            {
                chiave = Convert.FromBase64String((string)f["chiave"]),
                nonce = Convert.FromBase64String((string)f["nonce"]),
                testo = Encoding.UTF8.GetBytes((string)f["testo"]),
                busta = Convert.FromBase64String((string)f["busta"])
            };
        }

        static bool Uguali(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static void TestBustaCasoComune()
        {
            var c = Comune();
            T.Uguale(32, c.chiave.Length, "chiave di 32 byte");
            T.Uguale(12, c.nonce.Length, "nonce di 12 byte");
            byte[] chiusa = BustaCifrata.Chiudi(c.chiave, c.nonce, c.testo);
            T.Uguale(Convert.ToBase64String(c.busta), Convert.ToBase64String(chiusa), "stessi byte di Node");
            T.Vero(Uguali(c.testo, BustaCifrata.Apri(c.chiave, c.busta)), "si apre con il testo");
            T.Uguale("quantoresta-v1", BustaCifrata.Etichetta, "dati associati");
        }

        public static void TestBustaToccata()
        {
            var c = Comune();
            foreach (int i in new[] { 0, 11, 12, c.busta.Length / 2, c.busta.Length - 17, c.busta.Length - 1 })
            {
                var toccata = (byte[])c.busta.Clone();
                toccata[i] ^= 0x01;
                T.Vero(BustaCifrata.Apri(c.chiave, toccata) == null, "byte " + i + " cambiato");
            }
            var corta = new byte[c.busta.Length - 1];
            Array.Copy(c.busta, corta, corta.Length);
            T.Vero(BustaCifrata.Apri(c.chiave, corta) == null, "ultimo byte tolto");
        }

        public static void TestBustaChiaveSbagliata()
        {
            var c = Comune();
            var altra = (byte[])c.chiave.Clone();
            altra[5] ^= 0x80;
            T.Vero(BustaCifrata.Apri(altra, c.busta) == null, "chiave sbagliata");
        }

        public static void TestBustaCorta()
        {
            var c = Comune();
            T.Vero(BustaCifrata.Apri(c.chiave, new byte[27]) == null, "27 byte");
            T.Vero(BustaCifrata.Apri(c.chiave, new byte[0]) == null, "vuota");
            T.Vero(BustaCifrata.Apri(c.chiave, null) == null, "null");
        }

        public static void TestBustaNonceCasuale()
        {
            var c = Comune();
            byte[] a = BustaCifrata.Chiudi(c.chiave, c.testo), b = BustaCifrata.Chiudi(c.chiave, c.testo);
            T.Vero(!Uguali(a, b), "due buste diverse");
            T.Uguale(12 + c.testo.Length + 16, a.Length, "nonce + testo + tag");
            T.Vero(Uguali(c.testo, BustaCifrata.Apri(c.chiave, a)), "la prima si apre");
            T.Vero(Uguali(c.testo, BustaCifrata.Apri(c.chiave, b)), "la seconda si apre");
        }

        public static void TestBustaTestoVuoto()
        {
            var c = Comune();
            byte[] b = BustaCifrata.Chiudi(c.chiave, new byte[0]);
            T.Uguale(28, b.Length, "solo nonce e tag");
            var aperto = BustaCifrata.Apri(c.chiave, b);
            T.Vero(aperto != null && aperto.Length == 0, "si apre vuota");
        }
    }
}
