// /api/copie/ripristina: rimette i dati da una copia di sicurezza (cifrata o, se vecchia, in chiaro).
// I dati di adesso restano in un file accanto, "prima del ripristino".
using System;
using System.Collections.Generic;

namespace QuantoResta
{
    public static partial class Api
    {
        static object RipristinaCopia(Archivio a, string corpo, DateTime adesso)
        {
            Dictionary<string, object> c;
            try { c = Json.Leggi<Dictionary<string, object>>(corpo); }
            catch (Exception) { c = null; }
            object v;
            string contenuto = c != null && c.TryGetValue("contenuto", out v) ? v as string : null;
            string codice = c != null && c.TryGetValue("codice", out v) ? v as string : null;
            if (string.IsNullOrEmpty(contenuto)) throw new ErroreApi(400, "Non è una copia di Quanto Resta");
            string json = CopiaCifrata.ECifrata(contenuto) ? CopiaCifrata.Apri(contenuto, codice) : contenuto;
            Dati d = Archivio.Leggi(json);
            if (d == null) throw new ErroreApi(400, "Non è una copia di Quanto Resta");
            string prima = a.SostituisciTutto(d, adesso);
            return new Dictionary<string, object> { { "primaDelRipristino", prima } };
        }
    }
}
