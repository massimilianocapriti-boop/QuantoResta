using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class ApiSpostamentiFissiTest
    {
        static readonly DateTime Adesso = new DateTime(2026, 12, 8, 20, 0, 0, DateTimeKind.Local);

        static Archivio Nuovo()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            a.Salva(new Risparmio { id = "r-prova", nome = "Fondo di prova", tipo = "fondo" }, 1797000000000);
            return a;
        }

        static Risposta Chiama(Archivio a, string metodo, string percorso, string corpo)
        {
            return Api.Gestisci(a, metodo, percorso, corpo, Adesso);
        }

        static Dictionary<string, object> Oggetto(Risposta r)
        {
            return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(r.json);
        }

        const string Modello = "{\"tipo\":\"spostamento\",\"conto\":\"bper\",\"centesimi\":-12345,\"risparmio\":\"r-prova\",\"descrizione\":\"Messo da parte · Fondo di prova\"}";

        static string Corpo(string modello, string altro)
        {
            return "{\"modello\":" + modello + ",\"frequenzaMesi\":1,\"inizio\":\"2026-12-05\"" + altro + "}";
        }

        static List<Movimento> Fissi(Archivio a)
        {
            return a.Dati.movimenti.Where(m => !m.eliminato && m.fonte == "fisso").ToList();
        }

        public static void TestSpostamentoFissoSalvaESegnaSubito()
        {
            var a = Nuovo();
            var r = Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello, ""));
            T.Uguale(200, r.codice, "salvato: " + r.json);
            var o = Oggetto(r);
            T.Uguale(1, o["segnati"], "segnato subito il 5 dicembre");
            T.Uguale("2027-01-05", o["prossima"], "prossima");
            T.Vero(((string)o["id"]).StartsWith("sf-"), "id");
            var mov = Fissi(a);
            T.Uguale(1, mov.Count, "un movimento");
            T.Uguale("2026-12-05", mov[0].data, "data");
            T.Uguale(-12345L, mov[0].centesimi, "importo");

            var elenco = (object[])new JavaScriptSerializer().DeserializeObject(Chiama(a, "GET", "/api/spostamenti-fissi", null).json);
            T.Uguale(1, elenco.Length, "elencato");
            T.Uguale("2027-01-05", ((Dictionary<string, object>)elenco[0])["prossima"], "prossima nell'elenco");
        }

        public static void TestSpostamentoFissoRifiutaDatiSbagliati()
        {
            var a = Nuovo();
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello, "").Replace("\"frequenzaMesi\":1", "\"frequenzaMesi\":5")).codice, "frequenza");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello, "").Replace("2026-12-05", "2026-13-05")).codice, "inizio");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello, ",\"fine\":\"2026-11-01\"")).codice, "fine prima dell'inizio");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello.Replace("\"spostamento\"", "\"spesa\""), "")).codice, "tipo spesa");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello.Replace("-12345", "0"), "")).codice, "importo zero");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello.Replace("r-prova", "r-boh"), "")).codice, "risparmio sconosciuto");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi",
                Corpo("{\"tipo\":\"giroconto\",\"conto\":\"bper\",\"altroConto\":\"bper\",\"centesimi\":-5000}", "")).codice, "stesso conto");
            T.Uguale(400, Chiama(a, "POST", "/api/spostamenti-fissi", "{\"frequenzaMesi\":1,\"inizio\":\"2026-12-05\"}").codice, "senza modello");
            T.Uguale(0, a.Dati.spostamentiFissi.Count, "niente salvato");
            T.Uguale(0, a.Dati.movimenti.Count, "niente segnato");
        }

        public static void TestModificaAManoNonRicrea()
        {
            var a = Nuovo();
            var sf = Oggetto(Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello, "")));
            var m = Fissi(a)[0];
            string corpo = "{\"id\":\"" + m.id + "\",\"data\":\"2026-12-05\",\"centesimi\":-21000,\"tipo\":\"spostamento\",\"conto\":\"bper\","
                + "\"risparmio\":\"r-prova\",\"descrizione\":\"Messo da parte · Fondo di prova\",\"nota\":\"cambiata\",\"fonte\":\"fisso\"}";
            var r = Chiama(a, "POST", "/api/movimenti", corpo);
            T.Uguale(200, r.codice, "modificato: " + r.json);
            var dopo = a.Dati.movimenti.First(x => x.id == m.id);
            T.Uguale("sf-", dopo.spostamentoFisso.Substring(0, 3), "resta collegato");
            T.Uguale("2026-12-05", dopo.dataPrevista, "data prevista conservata");
            T.Uguale(-21000L, dopo.centesimi, "importo nuovo");

            string rimandato = Corpo(Modello, "").Replace("{\"modello\"", "{\"id\":\"" + sf["id"] + "\",\"modello\"");
            var o = Oggetto(Chiama(a, "POST", "/api/spostamenti-fissi", rimandato));
            T.Uguale(0, o["segnati"], "non ricrea dicembre");
            T.Uguale(1, Fissi(a).Count, "sempre uno");
        }

        public static void TestMovimentoNuovoNonPuoFingersiFisso()
        {
            var a = Nuovo();
            var r = Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-06\",\"centesimi\":-500,\"tipo\":\"spesa\",\"conto\":\"contanti\","
                + "\"descrizione\":\"Caffè\",\"spostamentoFisso\":\"x\",\"dataPrevista\":\"2026-12-06\"}");
            T.Uguale(200, r.codice, "salvato: " + r.json);
            var m = a.Dati.movimenti.Single();
            T.Uguale(null, m.spostamentoFisso, "senza collegamento");
            T.Uguale(null, m.dataPrevista, "senza data prevista");
        }

        public static void TestFermareUnoSpostamentoFisso()
        {
            var a = Nuovo();
            var sf = Oggetto(Chiama(a, "POST", "/api/spostamenti-fissi", Corpo(Modello, "")));
            T.Uguale(200, Chiama(a, "DELETE", "/api/spostamenti-fissi/" + sf["id"], null).codice, "fermato");
            var elenco = (object[])new JavaScriptSerializer().DeserializeObject(Chiama(a, "GET", "/api/spostamenti-fissi", null).json);
            T.Uguale(0, elenco.Length, "non più elencato");
            T.Uguale(1, Fissi(a).Count, "dicembre resta");
        }
    }
}
