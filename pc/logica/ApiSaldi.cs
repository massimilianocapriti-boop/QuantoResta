// /api/saldi (spec saldi-conti): saldi di oggi, saldi di partenza e Allinea. Un saldo di partenza o un
// allineamento è un movimento "allineamento" con la differenza tra la cifra della banca e il saldo calcolato;
// le "Spese non segnate" sono invece una spesa normale, che conta nel mese.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public static partial class Api
    {
        static object ElencoSaldi(Dati d, Dictionary<string, string> query, string oggi)
        {
            string data = Valore(query, "data");
            if (data == null) data = oggi;
            if (!Giorni.DataValida(data)) throw new ErroreApi(400, "Data non valida");
            return Saldi.Elenco(d, data);
        }

        static object PartenzaSaldi(Archivio a, string corpo, long ms, string oggi)
        {
            var c = Oggetto(corpo);
            string data = Testo(c, "data");
            ControllaDataSaldo(data, oggi);
            var saldi = Sotto(c, "saldi");
            if (saldi == null || saldi.Count == 0) throw new ErroreApi(400, "Scrivi almeno un saldo");
            var d = a.Dati;
            var valori = new List<KeyValuePair<string, long>>();
            foreach (var kv in saldi)
            {
                if (!Elenchi.Conti.Contains(kv.Key)) throw new ErroreApi(400, "Conto non valido");
                if (Saldi.Partenza(d, kv.Key) != null)
                    throw new ErroreApi(409, "«" + Saldi.Nome(kv.Key) + "» ha già il saldo di partenza: usa Allinea");
                long? v = Centesimi(saldi, kv.Key);
                if (v == null) throw new ErroreApi(400, "Importo non valido: " + kv.Key);
                valori.Add(new KeyValuePair<string, long>(kv.Key, v.Value));
            }
            foreach (var kv in valori)
                a.Salva(Allineamento(kv.Key, data, kv.Value - Saldi.SommaDelGiorno(d, kv.Key, data), "Saldo di partenza"), ms);
            return new Dictionary<string, object> { { "creati", valori.Count } };
        }

        static object AllineaSaldo(Archivio a, string corpo, long ms, string oggi)
        {
            var c = Oggetto(corpo);
            string conto = Testo(c, "conto");
            if (!Elenchi.Conti.Contains(conto)) throw new ErroreApi(400, "Conto non valido");
            string data = Testo(c, "data");
            ControllaDataSaldo(data, oggi);
            long? valore = Centesimi(c, "centesimi");
            if (valore == null) throw new ErroreApi(400, "Importo non valido");
            object v;
            bool spese = c.TryGetValue("spese", out v) && v is bool && (bool)v;

            var d = a.Dati;
            string partenza = Saldi.Partenza(d, conto);
            long differenza;
            Movimento m;
            if (partenza == null)
            {
                // Conto non ancora seguito: è il suo saldo di partenza.
                differenza = valore.Value - Saldi.SommaDelGiorno(d, conto, data);
                m = Allineamento(conto, data, differenza, "Saldo di partenza");
            }
            else
            {
                if (string.CompareOrdinal(data, partenza) < 0)
                    throw new ErroreApi(400, "La data è prima del saldo di partenza di «" + Saldi.Nome(conto) + "»");
                differenza = valore.Value - Saldi.Saldo(d, conto, data).Value;
                if (differenza == 0) return new Dictionary<string, object> { { "differenza", 0L }, { "movimento", null } };
                m = differenza < 0 && spese ? SpeseNonSegnate(conto, data, differenza) : Allineamento(conto, data, differenza, "Allineamento del saldo");
            }
            a.Salva(m, ms);
            return new Dictionary<string, object> { { "differenza", differenza }, { "movimento", m } };
        }

        static void ControllaDataSaldo(string data, string oggi)
        {
            if (!Giorni.DataValida(data)) throw new ErroreApi(400, "Data non valida");
            if (string.CompareOrdinal(data, oggi) > 0) throw new ErroreApi(400, "La data non può essere nel futuro");
        }

        static Movimento Allineamento(string conto, string data, long centesimi, string descrizione)
        {
            return new Movimento
            {
                id = "m-" + Guid.NewGuid().ToString("N"), data = data, centesimi = centesimi, descrizione = descrizione,
                tipo = "allineamento", conto = conto, fonte = "manuale"
            };
        }

        /// <summary>Per contanti e Satispay è una spesa dal portafoglio: consuma i prelievi, che contano già come spesa.</summary>
        static Movimento SpeseNonSegnate(string conto, string data, long centesimi)
        {
            bool portafoglio = Elenchi.Portafogli.Contains(conto);
            return new Movimento
            {
                id = "m-" + Guid.NewGuid().ToString("N"), data = data, centesimi = centesimi, descrizione = "Spese non segnate",
                tipo = portafoglio ? "portafoglio" : "spesa", conto = conto, portafoglio = portafoglio ? conto : null,
                categoria = "spese-non-segnate", fonte = "manuale"
            };
        }
    }
}
