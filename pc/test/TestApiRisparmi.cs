using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    // Dati inventati: "Fondo prova", sigla "PROVA".
    public static class ApiRisparmiTest
    {
        static readonly DateTime Adesso = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Local);

        static Archivio Nuovo()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            return a;
        }

        static Risposta Chiama(Archivio a, Quotazioni q, string metodo, string percorso, string corpo)
        {
            return Api.Gestisci(a, q, metodo, percorso, corpo, Adesso);
        }

        static Dictionary<string, object> Oggetto(Risposta r)
        {
            return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(r.json);
        }

        static long Lungo(object o) { return Convert.ToInt64(o); }

        const string Fondo = "{\"nome\":\"Fondo prova\",\"tipo\":\"fondo\",\"modo\":\"valore\",\"partenza\":{\"data\":\"2026-01-31\",\"valore\":1000000,\"versato\":900000}}";

        static string CreaFondo(Archivio a, Quotazioni q)
        {
            var r = Chiama(a, q, "POST", "/api/risparmi", Fondo);
            T.Uguale(200, r.codice, "creazione " + r.json);
            return (string)Oggetto(r)["id"];
        }

        static Dictionary<string, object> PrimaVoce(Archivio a, Quotazioni q)
        {
            var r = Chiama(a, q, "GET", "/api/risparmi", null);
            T.Uguale(200, r.codice, "riepilogo " + r.json);
            var voci = (object[])Oggetto(r)["voci"];
            T.Uguale(1, voci.Length, "una voce");
            return (Dictionary<string, object>)voci[0];
        }

        public static void TestCreaRisparmioConPartenza()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaFondo(a, q);
            T.Vero(id.StartsWith("ris-"), "id nuovo");
            var v = PrimaVoce(a, q);
            T.Uguale(900000L, Lungo(v["versatoOggi"]), "versato della partenza");
            T.Uguale(1000000L, Lungo(v["valore"]), "valore della partenza");
            T.Uguale(1, a.Dati.valoriRisparmio.Count, "la partenza è il primo valore");
        }

        public static void TestRisparmioSenzaPartenza()
        {
            var a = Nuovo(); var q = new Quotazioni();
            var r = Chiama(a, q, "POST", "/api/risparmi", "{\"nome\":\"Fondo prova\",\"tipo\":\"fondo\",\"modo\":\"valore\"}");
            T.Uguale(400, r.codice, "senza partenza");
            T.Uguale(0, a.Dati.risparmi.Count, "niente salvato");
            T.Uguale(400, Chiama(a, q, "POST", "/api/risparmi", Fondo.Replace("\"fondo\"", "\"azione\"")).codice, "tipo");
            T.Uguale(400, Chiama(a, q, "POST", "/api/risparmi", Fondo.Replace("\"nome\":\"Fondo prova\",", "")).codice, "nome");
            T.Uguale(400, Chiama(a, q, "POST", "/api/risparmi", Fondo.Replace("\"tipo\"", "\"sito\":\"javascript:alert(1)\",\"tipo\"")).codice, "sito");
        }

        public static void TestContoDeposito()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string corpo = Fondo.Replace("\"tipo\":\"fondo\"", "\"tipo\":\"conto\",\"testoBusta\":\"FONDO PROVA\"");
            var r = Chiama(a, q, "POST", "/api/risparmi", corpo);
            T.Uguale(200, r.codice, "conto salvato " + r.json);
            var c = a.Dati.risparmi.Single();
            T.Uguale("conto", c.tipo, "tipo");
            T.Uguale("valore", c.modo, "modo");
            T.Vero(c.testoBusta == null, "un conto non ha il testo in busta");
            var riepilogo = Oggetto(Chiama(a, q, "GET", "/api/risparmi", null));
            T.Uguale(1000000L, Lungo(riepilogo["totale"]), "entra nel totale");
            string modifica = "{\"id\":\"" + c.id + "\",\"nome\":\"Libretto\",\"tipo\":\"conto\",\"modo\":\"valore\"}";
            T.Uguale(200, Chiama(a, q, "POST", "/api/risparmi", modifica).codice, "modifica");
            T.Uguale("conto", a.Dati.risparmi.Single().tipo, "resta un conto");
            T.Uguale("Libretto", a.Dati.risparmi.Single().nome, "nome cambiato");
        }

        public static void TestTassoDelConto()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string conto = Fondo.Replace("\"tipo\":\"fondo\"", "\"tipo\":\"conto\",\"tasso\":3");
            var r = Chiama(a, q, "POST", "/api/risparmi", conto);
            T.Uguale(200, r.codice, "conto con il tasso " + r.json);
            var c = a.Dati.risparmi.Single();
            T.Uguale(3m, c.tasso, "tasso salvato");
            var riepilogo = Oggetto(Chiama(a, q, "GET", "/api/risparmi", null));
            T.Uguale(1019159L, Lungo(riepilogo["totale"]), "il totale usa il saldo stimato: 315 giorni al 3%");
            var dettaglio = Oggetto(Chiama(a, q, "GET", "/api/risparmi/" + c.id, null));
            var ris = (Dictionary<string, object>)dettaglio["risultato"];
            T.Vero(true.Equals(ris["stimato"]), "dettaglio stimato");
            T.Uguale(3m, Convert.ToDecimal(ris["tasso"]), "tasso nel dettaglio");

            var b = Nuovo();
            r = Chiama(b, q, "POST", "/api/risparmi", Fondo.Replace("\"tipo\":\"fondo\"", "\"tipo\":\"fondo\",\"tasso\":3"));
            T.Uguale(200, r.codice, "fondo " + r.json);
            T.Vero(b.Dati.risparmi.Single().tasso == null, "un fondo non ha il tasso");

            foreach (var sbagliato in new[] { "25", "-1", "1.2345" })
            {
                var e = Nuovo();
                r = Chiama(e, q, "POST", "/api/risparmi", Fondo.Replace("\"tipo\":\"fondo\"", "\"tipo\":\"conto\",\"tasso\":" + sbagliato));
                T.Uguale(400, r.codice, "tasso " + sbagliato);
                T.Vero(r.json.Contains("L'interesse annuo deve essere tra 0 e 20%") || r.json.Contains("L\\u0027interesse annuo deve essere tra 0 e 20%"), "messaggio " + r.json);
                T.Uguale(0, e.Dati.risparmi.Count, "niente salvato con " + sbagliato);
            }

            var z = Nuovo();
            r = Chiama(z, q, "POST", "/api/risparmi", Fondo.Replace("\"tipo\":\"fondo\"", "\"tipo\":\"conto\",\"tasso\":0"));
            T.Uguale(200, r.codice, "tasso zero " + r.json);
            T.Vero(z.Dati.risparmi.Single().tasso == null, "zero = nessuna crescita");
        }

        public static void TestContoSenzaQuote()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string corpo = "{\"nome\":\"Libretto\",\"tipo\":\"conto\",\"modo\":\"quote\",\"paginaQuota\":\"https://esempio.invalid/q/\",\"partenza\":{\"data\":\"2026-01-31\",\"quote\":100,\"versato\":900000}}";
            var r = Chiama(a, q, "POST", "/api/risparmi", corpo);
            T.Uguale(400, r.codice, "un conto non ha quote");
            T.Uguale(0, a.Dati.risparmi.Count, "niente salvato");
        }

        public static void TestQuoteSenzaPagina()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string corpo = "{\"nome\":\"Fondo prova\",\"tipo\":\"fondo\",\"modo\":\"quote\",\"partenza\":{\"data\":\"2026-01-31\",\"quote\":100.5,\"versato\":900000}}";
            T.Uguale(400, Chiama(a, q, "POST", "/api/risparmi", corpo).codice, "manca la pagina");
            var r = Chiama(a, q, "POST", "/api/risparmi", corpo.Replace("\"modo\"", "\"paginaQuota\":\"https://esempio.invalid/quote/\",\"modo\""));
            T.Uguale(200, r.codice, "con la pagina " + r.json);
            T.Uguale(100.5m, a.Dati.valoriRisparmio[0].quote.Value, "quote della partenza");
        }

        public static void TestAggiornaValore()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaFondo(a, q);
            var r = Chiama(a, q, "POST", "/api/valori-risparmio", "{\"risparmio\":\"" + id + "\",\"data\":\"2026-11-30\",\"valore\":1100000}");
            T.Uguale(200, r.codice, "nuovo valore " + r.json);
            T.Vero(((string)Oggetto(r)["id"]).StartsWith("vr-"), "id del valore");
            var v = PrimaVoce(a, q);
            T.Uguale(1100000L, Lungo(v["valore"]), "valore nuovo");
            T.Uguale("2026-11-30", v["dataValore"], "data nuova");
            T.Uguale(400, Chiama(a, q, "POST", "/api/valori-risparmio", "{\"risparmio\":\"" + id + "\",\"data\":\"2026-11-30\",\"valore\":-1}").codice, "negativo");
            T.Uguale(400, Chiama(a, q, "POST", "/api/valori-risparmio", "{\"risparmio\":\"nessuno\",\"data\":\"2026-11-30\",\"valore\":1}").codice, "risparmio sconosciuto");
            var dettaglio = Oggetto(Chiama(a, q, "GET", "/api/risparmi/" + id, null));
            var valori = (object[])dettaglio["valori"];
            T.Uguale("2026-11-30", ((Dictionary<string, object>)valori[0])["data"], "il più recente per primo");
        }

        public static void TestEliminaERipristinaUnValore()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaFondo(a, q);
            string vr = (string)Oggetto(Chiama(a, q, "POST", "/api/valori-risparmio", "{\"risparmio\":\"" + id + "\",\"data\":\"2026-11-30\",\"valore\":1100000}"))["id"];
            T.Uguale(200, Chiama(a, q, "DELETE", "/api/valori-risparmio/" + vr, null).codice, "elimina");
            T.Uguale(1000000L, Lungo(PrimaVoce(a, q)["valore"]), "torna il valore della partenza");
            T.Uguale(200, Chiama(a, q, "POST", "/api/valori-risparmio/" + vr + "/ripristina", null).codice, "ripristina");
            T.Uguale(1100000L, Lungo(PrimaVoce(a, q)["valore"]), "torna il valore nuovo");
        }

        public static void TestNonEliminaLaPartenza()
        {
            var a = Nuovo(); var q = new Quotazioni();
            CreaFondo(a, q);
            string idPartenza = a.Dati.valoriRisparmio[0].id;
            var r = Chiama(a, q, "DELETE", "/api/valori-risparmio/" + idPartenza, null);
            T.Uguale(409, r.codice, "partenza");
            T.Uguale("È il punto di partenza: non si può eliminare", Oggetto(r)["errore"], "messaggio");
        }

        public static void TestEliminaRisparmioLasciaIMovimenti()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaFondo(a, q);
            var m = Chiama(a, q, "POST", "/api/movimenti", "{\"data\":\"2026-12-03\",\"centesimi\":-20000,\"descrizione\":\"Versamento al fondo\",\"tipo\":\"spostamento\",\"conto\":\"bper\",\"fonte\":\"manuale\",\"risparmio\":\"" + id + "\"}");
            T.Uguale(200, m.codice, "spostamento " + m.json);
            T.Uguale(id, Oggetto(m)["risparmio"], "collegato");
            T.Uguale(920000L, Lungo(PrimaVoce(a, q)["versatoOggi"]), "lo spostamento conta nel versato");
            long prima = Lungo(Oggetto(Chiama(a, q, "GET", "/api/mese?m=2026-12", null))["messiDaParte"]);

            T.Uguale(200, Chiama(a, q, "DELETE", "/api/risparmi/" + id, null).codice, "elimina");
            T.Uguale(1, a.Dati.movimenti.Count(x => !x.eliminato && x.tipo == "spostamento"), "il movimento resta");
            long dopo = Lungo(Oggetto(Chiama(a, q, "GET", "/api/mese?m=2026-12", null))["messiDaParte"]);
            T.Uguale(prima, dopo, "messi da parte uguali");
            T.Uguale(0, ((object[])Oggetto(Chiama(a, q, "GET", "/api/risparmi", null))["voci"]).Length, "sparito dal riepilogo");
            T.Uguale(404, Chiama(a, q, "GET", "/api/risparmi/" + id, null).codice, "dettaglio sparito");
            T.Uguale(200, Chiama(a, q, "POST", "/api/risparmi/" + id + "/ripristina", null).codice, "ripristina");
        }

        const string Titolo = "{\"sigla\":\"prova\",\"nome\":\"Prova SpA\",\"primoAcquisto\":{\"data\":\"2026-03-02\",\"quantita\":10,\"importo\":100000}}";

        static string CreaTitolo(Archivio a, Quotazioni q)
        {
            var r = Chiama(a, q, "POST", "/api/titoli", Titolo);
            T.Uguale(200, r.codice, "titolo " + r.json);
            return (string)Oggetto(r)["id"];
        }

        public static void TestTitoloConPrimoAcquisto()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaTitolo(a, q);
            T.Vero(id.StartsWith("tit-"), "id nuovo");
            T.Uguale("PROVA", a.Dati.titoli[0].sigla, "sigla in maiuscolo");
            var op = a.Dati.operazioni.Single();
            T.Uguale(10m, op.quantita, "quantità");
            T.Uguale(-100000L, op.centesimi, "pagato in negativo");
            T.Uguale(400, Chiama(a, q, "POST", "/api/titoli", Titolo.Replace("\"prova\"", "\"pro va\"")).codice, "sigla con spazio");
            T.Uguale(400, Chiama(a, q, "POST", "/api/titoli", "{\"sigla\":\"ALTRA\",\"nome\":\"Altra\"}").codice, "senza primo acquisto");
        }

        public static void TestTitoloDoppio()
        {
            var a = Nuovo(); var q = new Quotazioni();
            CreaTitolo(a, q);
            var r = Chiama(a, q, "POST", "/api/titoli", Titolo.Replace("\"prova\"", "\"PROVA\""));
            T.Uguale(409, r.codice, "doppio");
            T.Uguale("Questo titolo c'è già", Oggetto(r)["errore"], "messaggio");
        }

        public static void TestVenditaTroppoGrande()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaTitolo(a, q);
            string vendita = "{\"titolo\":\"" + id + "\",\"data\":\"2026-06-01\",\"tipo\":\"vendita\",\"quantita\":11,\"importo\":150000}";
            var r = Chiama(a, q, "POST", "/api/operazioni", vendita);
            T.Uguale(400, r.codice, "troppe");
            T.Uguale("Non ne hai così tante", Oggetto(r)["errore"], "messaggio");
            var ok = Chiama(a, q, "POST", "/api/operazioni", vendita.Replace("\"quantita\":11", "\"quantita\":4"));
            T.Uguale(200, ok.codice, "vendita giusta " + ok.json);
            var op = a.Dati.operazioni.Single(o => o.id == (string)Oggetto(ok)["id"]);
            T.Uguale(-4m, op.quantita, "quantità in negativo");
            T.Uguale(150000L, op.centesimi, "incasso in positivo");
            T.Vero(op.id.StartsWith("op-"), "id dell'operazione");
        }

        public static void TestEliminaERipristinaUnaOperazione()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaTitolo(a, q);
            string op = (string)Oggetto(Chiama(a, q, "POST", "/api/operazioni", "{\"titolo\":\"" + id + "\",\"data\":\"2026-06-01\",\"tipo\":\"acquisto\",\"quantita\":1,\"importo\":9000}"))["id"];
            T.Uguale(200, Chiama(a, q, "DELETE", "/api/operazioni/" + op, null).codice, "elimina");
            T.Uguale(200, Chiama(a, q, "POST", "/api/operazioni/" + op + "/ripristina", null).codice, "ripristina");
            T.Uguale(11m, a.Dati.operazioni.Where(o => !o.eliminato).Sum(o => o.quantita), "di nuovo 11");
        }

        public static void TestPrezzoAMano()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaTitolo(a, q);
            var r = Chiama(a, q, "POST", "/api/titoli/" + id + "/prezzo", "{\"prezzo\":12.5}");
            T.Uguale(200, r.codice, "prezzo " + r.json);
            var p = q.prezzi["PROVA"];
            T.Vero(p.manuale, "manuale");
            T.Uguale("EUR", p.valuta, "valuta");
            T.Uguale("2026-12-12", p.data, "data di oggi");
            var azioni = Oggetto(Chiama(a, q, "GET", "/api/azioni", null));
            T.Uguale(12500L, Lungo(azioni["valore"]), "10 × 12,50 €");
            T.Uguale(400, Chiama(a, q, "POST", "/api/titoli/" + id + "/prezzo", "{\"prezzo\":0}").codice, "zero");
        }

        public static void TestRisparmioSoloSuSpostamenti()
        {
            var a = Nuovo(); var q = new Quotazioni();
            string id = CreaFondo(a, q);
            var r = Chiama(a, q, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-4520,\"descrizione\":\"SPESA\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"fonte\":\"manuale\",\"risparmio\":\"" + id + "\"}");
            T.Uguale(200, r.codice, "spesa " + r.json);
            T.Uguale(null, Oggetto(r)["risparmio"], "tolto dalla spesa");
            var s = Chiama(a, q, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-4520,\"descrizione\":\"X\",\"tipo\":\"spostamento\",\"conto\":\"bper\",\"fonte\":\"manuale\",\"risparmio\":\"non-esiste\"}");
            T.Uguale(400, s.codice, "risparmio sconosciuto");
            T.Uguale("Risparmio sconosciuto", Oggetto(s)["errore"], "messaggio");
        }
    }
}
