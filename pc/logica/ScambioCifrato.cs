// La busta esterna dello scambio con l'iPhone (spec app-iphone-compagna, "Busta cifrata"):
// apre la busta, controlla ora e contatore, passa la richiesta interna allo scambio e chiude la risposta.
// Qualunque cosa non vada → null, cioè "400 senza corpo": chi manda non sa perché.
using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace QuantoResta
{
    public static class ScambioCifrato
    {
        /// <summary>Distanza massima tra l'ora del telefono e quella del PC.</summary>
        public const long FinestraMs = 300000;

        public static byte[] Gestisci(Collegamento c, Func<string, string> scambio, byte[] corpo, DateTime adesso)
        {
            byte[] chiave = c.Chiave;
            if (chiave == null) return null;
            byte[] testo = BustaCifrata.Apri(chiave, corpo);
            if (testo == null) return null;

            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            Dictionary<string, object> busta;
            try { busta = js.DeserializeObject(new UTF8Encoding(false, true).GetString(testo)) as Dictionary<string, object>; }
            catch (Exception) { return null; }
            if (busta == null) return null;
            string dispositivo = Valore(busta, "dispositivo") as string;
            long ora, contatore;
            if (string.IsNullOrEmpty(dispositivo) || !Intero(Valore(busta, "ora"), out ora) || !Intero(Valore(busta, "contatore"), out contatore)) return null;
            var richiesta = Valore(busta, "richiesta") as Dictionary<string, object>;
            if (richiesta == null) return null;

            long ms = (long)(adesso.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            if (Math.Abs(ora - ms) > FinestraMs) return null;
            // Il contatore si consuma solo dopo che busta e ora vanno bene.
            if (!c.AccettaContatore(dispositivo, contatore, adesso)) return null;

            string risposta;
            try { risposta = scambio(js.Serialize(richiesta)); }
            catch (Exception e)
            {
                // Dati della richiesta non validi: 400. Altri errori (disco…) salgono a chi ascolta, che li scrive nel registro.
                if (e is ArgumentException || e is InvalidOperationException || e is InvalidCastException || e is FormatException) return null;
                throw;
            }
            string fuori = "{\"contatore\":" + contatore + ",\"ora\":" + ms + ",\"risposta\":" + risposta + "}";
            return BustaCifrata.Chiudi(chiave, new UTF8Encoding(false).GetBytes(fuori));
        }

        static object Valore(Dictionary<string, object> d, string chiave)
        {
            object v;
            return d.TryGetValue(chiave, out v) ? v : null;
        }

        static bool Intero(object v, out long n)
        {
            n = 0;
            if (v is int) { n = (int)v; return true; }
            if (v is long) { n = (long)v; return true; }
            if (v is decimal && decimal.Truncate((decimal)v) == (decimal)v && Math.Abs((decimal)v) < long.MaxValue) { n = (long)(decimal)v; return true; }
            return false;
        }
    }
}
