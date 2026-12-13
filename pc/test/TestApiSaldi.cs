// API dei saldi (spec saldi-conti): saldi di partenza, Allinea, giroconti. Dati inventati.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class ApiSaldiTest
    {
        static readonly DateTime Adesso = new DateTime(2027, 1, 5, 20, 0, 0, DateTimeKind.Local);

        static Archivio Nuovo()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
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

        static Dictionary<string, object> Ok(Risposta r, string cosa)
        {
            T.Uguale(200, r.codice, cosa + ": " + r.json);
            return Oggetto(r);
        }

        static void Errore(Risposta r, int codice, string testo, string cosa)
        {
            T.Uguale(codice, r.codice, cosa + ": " + r.json);
            T.Uguale(testo, (string)Oggetto(r)["errore"], cosa);
        }

        static Dictionary<string, object> Riga(Archivio a, string conto, string data)
        {
            var r = Ok(Chiama(a, "GET", "/api/saldi" + (data == null ? "" : "?data=" + data), null), "GET saldi");
            return ((object[])r["conti"]).Cast<Dictionary<string, object>>().First(c => (string)c["conto"] == conto);
        }

        static long Saldo(Archivio a, string conto)
        {
            var c = Riga(a, conto, null);
            T.Vero((bool)c["seguito"], conto + " seguito");
            return Convert.ToInt64(c["centesimi"]);
        }

        static long Spese(Archivio a) { return Convert.ToInt64(Ok(Chiama(a, "GET", "/api/mese?m=2027-01", null), "mese")["spese"]); }

        static void Partenza(Archivio a, string data, string saldi)
        {
            Ok(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"" + data + "\",\"saldi\":{" + saldi + "}}"), "partenza");
        }

        static Dictionary<string, object> Allinea(Archivio a, string conto, string data, long centesimi, bool spese)
        {
            return Ok(Chiama(a, "POST", "/api/saldi/allinea", "{\"conto\":\"" + conto + "\",\"data\":\"" + data + "\",\"centesimi\":" + centesimi
                + ",\"spese\":" + (spese ? "true" : "false") + "}"), "allinea");
        }

        static void Movimento(Archivio a, string json) { Ok(Chiama(a, "POST", "/api/movimenti", json), "movimento"); }

        public static void TestPartenzaCreaGliAllineamenti()
        {
            var a = Nuovo();
            var r = Ok(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"2027-01-01\",\"saldi\":{\"bper\":150000,\"nexi\":-30000}}"), "partenza");
            T.Uguale(2L, Convert.ToInt64(r["creati"]), "creati");
            T.Uguale(150000L, Saldo(a, "bper"), "bper");
            T.Uguale(-30000L, Saldo(a, "nexi"), "nexi");
            T.Vero(!(bool)Riga(a, "bper", "2026-12-31")["seguito"], "il 31/12 bper non è ancora seguito");
            var nuovi = a.Dati.movimenti.Where(m => m.tipo == "allineamento").ToList();
            T.Uguale(2, nuovi.Count, "due allineamenti");
            T.Vero(nuovi.All(m => m.descrizione == "Saldo di partenza" && m.data == "2027-01-01"), "descrizione e data");
            Errore(Chiama(a, "GET", "/api/saldi?data=boh", null), 400, "Data non valida", "data sbagliata");
        }

        public static void TestPartenzaTieneContoDelloStessoGiorno()
        {
            var a = Nuovo();
            Movimento(a, "{\"data\":\"2027-01-01\",\"centesimi\":-2000,\"tipo\":\"spesa\",\"conto\":\"bper\",\"descrizione\":\"Pane\"}");
            Partenza(a, "2027-01-01", "\"bper\":150000");
            T.Uguale(150000L, Saldo(a, "bper"), "la spesa già segnata è dentro il saldo della banca");
            Movimento(a, "{\"data\":\"2027-01-01\",\"centesimi\":-500,\"tipo\":\"spesa\",\"conto\":\"bper\",\"descrizione\":\"Caffè\"}");
            T.Uguale(149500L, Saldo(a, "bper"), "una spesa segnata dopo, nello stesso giorno, conta");
        }

        public static void TestPartenzaDueVolteRifiutata()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-01", "\"bper\":150000");
            Errore(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"2027-01-02\",\"saldi\":{\"bper\":1}}"), 409,
                "«Conto BPER» ha già il saldo di partenza: usa Allinea", "seconda partenza");
        }

        public static void TestPartenzaVuotaODataFutura()
        {
            var a = Nuovo();
            Errore(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"2027-01-01\",\"saldi\":{}}"), 400, "Scrivi almeno un saldo", "vuota");
            Errore(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"2027-01-06\",\"saldi\":{\"bper\":1}}"), 400, "La data non può essere nel futuro", "futuro");
            Errore(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"boh\",\"saldi\":{\"bper\":1}}"), 400, "Data non valida", "data");
            Errore(Chiama(a, "POST", "/api/saldi/partenza", "{\"data\":\"2027-01-01\",\"saldi\":{\"cassaforte\":1}}"), 400, "Conto non valido", "conto");
            T.Uguale(0, a.Dati.movimenti.Count, "niente salvato");
        }

        public static void TestAllineaConSpeseNonSegnate()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-01", "\"bper\":150000");
            long prima = Spese(a);
            var r = Allinea(a, "bper", "2027-01-05", 142000, true);
            T.Uguale(-8000L, Convert.ToInt64(r["differenza"]), "differenza");
            var m = (Dictionary<string, object>)r["movimento"];
            T.Uguale("spesa", (string)m["tipo"], "tipo");
            T.Uguale("spese-non-segnate", (string)m["categoria"], "categoria");
            T.Uguale("Spese non segnate", (string)m["descrizione"], "descrizione");
            T.Uguale(-8000L, Convert.ToInt64(m["centesimi"]), "importo");
            T.Uguale(prima + 8000, Spese(a), "le spese non segnate contano nel mese");
            T.Uguale(142000L, Saldo(a, "bper"), "saldo allineato");
        }

        public static void TestAllineaContantiNonContaDueVolte()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-01", "\"contanti\":0");
            Movimento(a, "{\"data\":\"2027-01-02\",\"centesimi\":-10000,\"tipo\":\"carico\",\"conto\":\"bper\",\"portafoglio\":\"contanti\",\"descrizione\":\"Prelievo\"}");
            T.Uguale(10000L, Spese(a), "il prelievo conta subito");
            T.Uguale(10000L, Saldo(a, "contanti"), "contanti dopo il prelievo");
            var r = Allinea(a, "contanti", "2027-01-05", 7000, true);
            var m = (Dictionary<string, object>)r["movimento"];
            T.Uguale("portafoglio", (string)m["tipo"], "dal portafoglio");
            T.Uguale("contanti", (string)m["portafoglio"], "portafoglio");
            T.Uguale(10000L, Spese(a), "le spese non cambiano: i soldi erano già contati col prelievo");
            T.Uguale(7000L, Saldo(a, "contanti"), "saldo dei contanti");
        }

        public static void TestAllineaPositivoCambiaSoloIlSaldo()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-01", "\"bper\":1000");
            long prima = Spese(a);
            var r = Allinea(a, "bper", "2027-01-05", 1500, true);
            T.Uguale(500L, Convert.ToInt64(r["differenza"]), "differenza");
            var m = (Dictionary<string, object>)r["movimento"];
            T.Uguale("allineamento", (string)m["tipo"], "tipo");
            T.Uguale("Allineamento del saldo", (string)m["descrizione"], "descrizione");
            T.Uguale(prima, Spese(a), "nessuna spesa");
            T.Uguale(1500L, Saldo(a, "bper"), "saldo");
            r = Allinea(a, "bper", "2027-01-05", 1400, false);
            T.Uguale("allineamento", (string)((Dictionary<string, object>)r["movimento"])["tipo"], "negativa ma solo il saldo");
            T.Uguale(prima, Spese(a), "ancora nessuna spesa");
        }

        public static void TestAllineaSenzaDifferenza()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-01", "\"bper\":1000");
            int prima = a.Dati.movimenti.Count;
            var r = Allinea(a, "bper", "2027-01-05", 1000, true);
            T.Uguale(0L, Convert.ToInt64(r["differenza"]), "differenza");
            T.Vero(r["movimento"] == null, "nessun movimento");
            T.Uguale(prima, a.Dati.movimenti.Count, "niente di nuovo");
        }

        public static void TestAllineaContoNonSeguitoFaLaPartenza()
        {
            var a = Nuovo();
            var r = Allinea(a, "paypal", "2027-01-03", 2500, true);
            var m = (Dictionary<string, object>)r["movimento"];
            T.Uguale("allineamento", (string)m["tipo"], "tipo");
            T.Uguale("Saldo di partenza", (string)m["descrizione"], "descrizione");
            T.Uguale(2500L, Saldo(a, "paypal"), "saldo");
        }

        public static void TestAllineaPrimaDellaPartenzaRifiutato()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-03", "\"bper\":1000");
            Errore(Chiama(a, "POST", "/api/saldi/allinea", "{\"conto\":\"bper\",\"data\":\"2027-01-02\",\"centesimi\":5,\"spese\":true}"), 400,
                "La data è prima del saldo di partenza di «Conto BPER»", "prima della partenza");
            Errore(Chiama(a, "POST", "/api/saldi/allinea", "{\"conto\":\"bper\",\"data\":\"2027-01-09\",\"centesimi\":5,\"spese\":true}"), 400,
                "La data non può essere nel futuro", "futuro");
            Errore(Chiama(a, "POST", "/api/saldi/allinea", "{\"conto\":\"boh\",\"data\":\"2027-01-04\",\"centesimi\":5,\"spese\":true}"), 400,
                "Conto non valido", "conto");
        }

        public static void TestGirocontoNonESpesa()
        {
            var a = Nuovo();
            Partenza(a, "2027-01-01", "\"bper\":100000,\"nexi\":-30000");
            long prima = Spese(a);
            Movimento(a, "{\"data\":\"2027-01-04\",\"centesimi\":-30000,\"tipo\":\"giroconto\",\"conto\":\"bper\",\"altroConto\":\"nexi\",\"descrizione\":\"Pagamento carta Nexi\"}");
            T.Uguale(70000L, Saldo(a, "bper"), "bper");
            T.Uguale(0L, Saldo(a, "nexi"), "carta pagata");
            T.Uguale(prima, Spese(a), "il pagamento della carta non è una spesa");
        }

        public static void TestGirocontoStessoConto()
        {
            var a = Nuovo();
            Errore(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2027-01-04\",\"centesimi\":-100,\"tipo\":\"giroconto\",\"conto\":\"bper\",\"altroConto\":\"bper\"}"),
                400, "Scegli due conti diversi", "stesso conto");
            Errore(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2027-01-04\",\"centesimi\":-100,\"tipo\":\"giroconto\",\"conto\":\"bper\",\"altroConto\":\"boh\"}"),
                400, "Conto non valido", "altro conto sconosciuto");
            Movimento(a, "{\"data\":\"2027-01-04\",\"centesimi\":-100,\"tipo\":\"spesa\",\"conto\":\"bper\",\"altroConto\":\"nexi\"}");
            T.Vero(a.Dati.movimenti.Single().altroConto == null, "altroConto solo nei giroconti");
        }

        public static void TestCategoriaSpeseNonSegnateNeiDatiVecchi()
        {
            string file = Path.Combine(T.CartellaTemporanea(), "dati.json");
            File.WriteAllText(file, "{\"versione\":1,\"dispositivo\":\"pc-vecchio\",\"seq\":3,\"movimenti\":[],\"categorie\":["
                + "{\"id\":\"altro\",\"nome\":\"Altro\",\"ordine\":0,\"sistema\":false,\"modificato\":1,\"seq\":1},"
                + "{\"id\":\"senza-categoria\",\"nome\":\"Da sistemare\",\"ordine\":1,\"sistema\":true,\"modificato\":1,\"seq\":2}],"
                + "\"regole\":[],\"ricorrenti\":[],\"impostazioni\":{\"quotaTipo\":\"euro\",\"quotaCentesimi\":0,\"modificato\":1,\"seq\":3}}");
            var a = new Archivio(file);
            a.Carica();
            var r = Chiama(a, "GET", "/api/categorie", null);
            T.Uguale(200, r.codice, r.json);
            var c = ((object[])new JavaScriptSerializer().DeserializeObject(r.json)).Cast<Dictionary<string, object>>()
                .FirstOrDefault(x => (string)x["id"] == "spese-non-segnate");
            T.Vero(c != null, "la categoria nuova c'è");
            T.Uguale("Spese non segnate", (string)c["nome"], "nome");
            T.Vero((bool)c["sistema"], "di sistema");
            T.Uguale(1, a.Dati.categorie.Count(x => x.id == "senza-categoria"), "le altre non si doppiano");
        }
    }
}
