// Copia di sicurezza cifrata (spec codice-sblocco). La chiave K delle copie viene da Codice: il PC la usa
// in sottofondo, senza il codice. Dentro ogni copia c'è K chiusa con il codice e con il codice di riserva,
// così la copia si riapre anche su un PC nuovo. Firma HMAC: una copia toccata non si apre.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace QuantoResta
{
    public static class CopiaCifrata
    {
        const string Formato = "quanto-resta-copia-cifrata";
        const string Rovinata = "Codice sbagliato o copia rovinata";
        const string NonCopia = "Non è una copia di Quanto Resta";

        public static string Cifra(string json, Codice codice)
        {
            byte[] k = codice.ChiaveCopie();
            byte[] iv = Codice.Casuali(16);
            byte[] dati = Codice.AesCifra(Codice.Hmac(k, "cifra"), iv, new UTF8Encoding(false).GetBytes(json));
            return Json.Scrivi(new Dictionary<string, object>
            {
                { "formato", Formato },
                { "versione", 1 },
                { "chiavi", codice.Avvolte() },
                { "iv", Convert.ToBase64String(iv) },
                { "dati", Convert.ToBase64String(dati) },
                { "firma", Convert.ToBase64String(Firma(k, iv, dati)) }
            });
        }

        public static bool ECifrata(string contenuto) { return Busta(contenuto) != null; }

        /// <summary>Restituisce il json dei dati. Accetta il codice o il codice di riserva.</summary>
        public static string Apri(string contenuto, string codiceORiserva)
        {
            var busta = Busta(contenuto);
            if (busta == null) throw new ErroreApi(400, NonCopia);
            byte[] iv, dati, firma;
            var chiavi = busta.ContainsKey("chiavi") ? busta["chiavi"] as ArrayList : null;
            try
            {
                iv = Convert.FromBase64String((string)busta["iv"]);
                dati = Convert.FromBase64String((string)busta["dati"]);
                firma = Convert.FromBase64String((string)busta["firma"]);
            }
            catch (Exception) { throw new ErroreApi(400, Rovinata); }
            if (chiavi == null) throw new ErroreApi(400, Rovinata);

            // Un codice ha 6 cifre, una riserva 12 caratteri: si prova solo la voce giusta (ognuna costa tempo).
            string riserva = Codice.NormalizzaRiserva(codiceORiserva);
            string chi = riserva.Length == 12 ? "riserva" : "codice";
            string segreto = chi == "riserva" ? riserva : (codiceORiserva ?? "").Trim();
            if (segreto.Length == 0) throw new ErroreApi(400, Rovinata);
            foreach (var voce in chiavi)
            {
                var v = voce as Dictionary<string, object>;
                if (v == null || !(v["chi"] is string) || (string)v["chi"] != chi) continue;
                byte[] k;
                try
                {
                    byte[] m = Codice.Deriva(segreto, Convert.FromBase64String((string)v["sale"]), Convert.ToInt32(v["iterazioni"]));
                    k = Codice.AesApri(Codice.Hmac(m, "copie"), Convert.FromBase64String((string)v["iv"]), Convert.FromBase64String((string)v["avvolta"]));
                }
                catch (Exception) { continue; }
                if (k.Length != 32 || !Uguali(Firma(k, iv, dati), firma)) continue;
                try { return new UTF8Encoding(false, true).GetString(Codice.AesApri(Codice.Hmac(k, "cifra"), iv, dati)); }
                catch (Exception) { throw new ErroreApi(400, Rovinata); }
            }
            throw new ErroreApi(400, Rovinata);
        }

        static Dictionary<string, object> Busta(string contenuto)
        {
            if (string.IsNullOrEmpty(contenuto)) return null;
            try
            {
                var d = Json.Leggi<Dictionary<string, object>>(contenuto);
                object f;
                return d != null && d.TryGetValue("formato", out f) && Formato.Equals(f) ? d : null;
            }
            catch (Exception) { return null; }
        }

        static byte[] Firma(byte[] k, byte[] iv, byte[] dati)
        {
            var tutto = new byte[iv.Length + dati.Length];
            Buffer.BlockCopy(iv, 0, tutto, 0, iv.Length);
            Buffer.BlockCopy(dati, 0, tutto, iv.Length, dati.Length);
            return Codice.Hmac(Codice.Hmac(k, "firma"), tutto);
        }

        static bool Uguali(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diversi = 0;
            for (int i = 0; i < a.Length; i++) diversi |= a[i] ^ b[i];
            return diversi == 0;
        }
    }
}
