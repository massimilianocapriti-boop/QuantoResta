using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class ApiTest
    {
        static readonly DateTime Adesso = new DateTime(2026, 12, 8, 20, 0, 0, DateTimeKind.Local);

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

        static object[] Lista(Risposta r)
        {
            return (object[])new JavaScriptSerializer().DeserializeObject(r.json);
        }

        const string SpesaEsselunga = "{\"data\":\"2026-12-05\",\"centesimi\":-4520,\"descrizione\":\"PAG. POS ESSELUNGA 123\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"fonte\":\"manuale\"}";

        public static void TestNuovaSpesaPrendeLaCategoriaDalleRegole()
        {
            var a = Nuovo();
            var r = Chiama(a, "POST", "/api/movimenti", SpesaEsselunga);
            T.Uguale(200, r.codice, "codice " + r.json);
            var m = Oggetto(r);
            T.Uguale("spesa-alimentare", m["categoria"], "categoria");
            T.Vero(!string.IsNullOrEmpty((string)m["id"]), "id nuovo");
        }

        public static void TestDataNonValida()
        {
            var a = Nuovo();
            var r = Chiama(a, "POST", "/api/movimenti", SpesaEsselunga.Replace("2026-12-05", "2026-02-30"));
            T.Uguale(400, r.codice, "data non valida");
            T.Vero(Oggetto(r).ContainsKey("errore"), "messaggio d'errore");
            T.Uguale(0, a.Dati.movimenti.Count, "niente salvato");
        }

        public static void TestValoriNonAmmessi()
        {
            var a = Nuovo();
            T.Uguale(400, Chiama(a, "POST", "/api/movimenti", SpesaEsselunga.Replace("-4520", "0")).codice, "importo zero");
            T.Uguale(400, Chiama(a, "POST", "/api/movimenti", SpesaEsselunga.Replace("\"spesa\"", "\"regalo\"")).codice, "tipo");
            T.Uguale(400, Chiama(a, "POST", "/api/movimenti", SpesaEsselunga.Replace("\"bper\"", "\"posta\"")).codice, "conto");
            T.Uguale(400, Chiama(a, "POST", "/api/movimenti", "{ rotto").codice, "JSON rotto");
            var portafoglio = SpesaEsselunga.Replace("\"spesa\"", "\"portafoglio\"").Replace("\"bper\"", "\"contanti\"");
            T.Uguale(400, Chiama(a, "POST", "/api/movimenti", portafoglio).codice, "portafoglio mancante");
            T.Uguale(200, Chiama(a, "POST", "/api/movimenti", portafoglio.Replace("\"fonte\"", "\"portafoglio\":\"contanti\",\"fonte\"")).codice, "portafoglio presente");
        }

        public static void TestEliminaERipristina()
        {
            var a = Nuovo();
            string id = (string)Oggetto(Chiama(a, "POST", "/api/movimenti", SpesaEsselunga))["id"];
            T.Uguale(200, Chiama(a, "DELETE", "/api/movimenti/" + id, null).codice, "elimina");
            T.Uguale(0, Lista(Chiama(a, "GET", "/api/movimenti?m=2026-12", null)).Length, "sparito");
            T.Uguale(200, Chiama(a, "POST", "/api/movimenti/" + id + "/ripristina", null).codice, "ripristina");
            T.Uguale(1, Lista(Chiama(a, "GET", "/api/movimenti?m=2026-12", null)).Length, "tornato");
            T.Uguale(404, Chiama(a, "DELETE", "/api/movimenti/non-esiste", null).codice, "id sconosciuto");
        }

        public static void TestCategoriaDiSistemaNonSiElimina()
        {
            var a = Nuovo();
            T.Uguale(409, Chiama(a, "DELETE", "/api/categorie/senza-categoria", null).codice, "di sistema");
        }

        public static void TestCategoriaInUsoNonSiElimina()
        {
            var a = Nuovo();
            Chiama(a, "POST", "/api/movimenti", SpesaEsselunga);
            T.Uguale(409, Chiama(a, "DELETE", "/api/categorie/spesa-alimentare", null).codice, "in uso");
            T.Uguale(200, Chiama(a, "DELETE", "/api/categorie/regali", null).codice, "non usata");
        }

        public static void TestMeseSuDatiVuoti()
        {
            var a = Nuovo();
            var r = Chiama(a, "GET", "/api/mese?m=2026-12", null);
            T.Uguale(200, r.codice, "codice");
            T.Uguale(0, Convert.ToInt32(Oggetto(r)["tiRestano"]), "ti restano");
            T.Uguale(400, Chiama(a, "GET", "/api/mese?m=2026-13", null).codice, "mese non valido");
        }

        public static void TestPercorsoSconosciuto()
        {
            T.Uguale(404, Chiama(Nuovo(), "GET", "/api/niente", null).codice, "sconosciuto");
        }

        public static void TestImparaRegola()
        {
            var a = Nuovo();
            var prima = "{\"data\":\"2026-12-05\",\"centesimi\":-350,\"descrizione\":\"BAR SPORT\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"categoria\":\"svago\",\"imparaRegola\":\"BAR SPORT\"}";
            T.Uguale(200, Chiama(a, "POST", "/api/movimenti", prima).codice, "prima spesa");
            var dopo = Oggetto(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-06\",\"centesimi\":-400,\"descrizione\":\"BAR SPORT CENTRO\",\"tipo\":\"spesa\",\"conto\":\"bper\"}"));
            T.Uguale("svago", dopo["categoria"], "regola imparata");
        }

        public static void TestRiconosceLaBolletta()
        {
            var a = Nuovo();
            var ric = "{\"nome\":\"Luce\",\"categoria\":\"bollette\",\"centesimi\":10000,\"frequenzaMesi\":1,\"inizio\":\"2026-11-20\",\"testo\":\"ENEL\",\"tolleranzaPercento\":20}";
            var r = Chiama(a, "POST", "/api/ricorrenti", ric);
            T.Uguale(200, r.codice, "ricorrente " + r.json);
            var m = Oggetto(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-19\",\"centesimi\":-10500,\"descrizione\":\"SDD ENEL ENERGIA\",\"tipo\":\"spesa\",\"conto\":\"bper\"}"));
            T.Uguale("2026-12-20", m["scadenza"], "scadenza riconosciuta");
            var elenco = Lista(Chiama(a, "GET", "/api/ricorrenti", null));
            var luce = (Dictionary<string, object>)elenco[0];
            T.Uguale("2027-01-20", luce["prossimaScadenza"], "prossima scadenza");
            T.Uguale(10000, Convert.ToInt32(luce["importoPrevisto"]), "importo previsto");
        }

        public static void TestNuovoRicorrenteRiconosceSpeseGiaFatte()
        {
            var a = Nuovo();
            Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-02\",\"centesimi\":-4500,\"descrizione\":\"ILIAD\",\"tipo\":\"spesa\",\"conto\":\"bper\"}");
            var ric = "{\"nome\":\"Telefono\",\"categoria\":\"bollette\",\"centesimi\":4500,\"frequenzaMesi\":1,\"inizio\":\"2026-12-01\",\"testo\":\"ILIAD\",\"tolleranzaPercento\":0}";
            Chiama(a, "POST", "/api/ricorrenti", ric);
            var mese = Oggetto(Chiama(a, "GET", "/api/mese?m=2026-12", null));
            T.Uguale(0, Convert.ToInt32(mese["daPagare"]), "la spesa già fatta conta come pagata");
        }

        public static void TestEliminaCategoriaTogliLeSueRegole()
        {
            var a = Nuovo();
            T.Uguale(200, Chiama(a, "DELETE", "/api/categorie/tecnologia", null).codice, "elimina");
            var m = Oggetto(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-9900,\"descrizione\":\"MEDIAWORLD\",\"tipo\":\"spesa\",\"conto\":\"bper\"}"));
            T.Uguale(null, m["categoria"], "nessuna categoria eliminata suggerita");
        }

        public static void TestDaSistemare()
        {
            var a = Nuovo();
            Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-990,\"descrizione\":\"NEGOZIO STRANO\",\"tipo\":\"spesa\",\"conto\":\"bper\"}");
            Chiama(a, "POST", "/api/movimenti", SpesaEsselunga);
            T.Uguale(1, Lista(Chiama(a, "GET", "/api/da-sistemare", null)).Length, "una da sistemare");
        }

        public static void TestRicerca()
        {
            var a = Nuovo();
            Chiama(a, "POST", "/api/movimenti", SpesaEsselunga);
            Chiama(a, "POST", "/api/movimenti", SpesaEsselunga.Replace("2026-12-05", "2026-10-01"));
            T.Uguale(2, Lista(Chiama(a, "GET", "/api/movimenti?q=esselunga", null)).Length, "trovate in mesi diversi");
            T.Uguale(0, Lista(Chiama(a, "GET", "/api/movimenti?q=conad", null)).Length, "nessuna");
        }

        public static void TestImpostazioniEAnno()
        {
            var a = Nuovo();
            var imp = Oggetto(Chiama(a, "GET", "/api/impostazioni", null));
            imp["quotaCentesimi"] = 40000;
            T.Uguale(200, Chiama(a, "POST", "/api/impostazioni", new JavaScriptSerializer().Serialize(imp)).codice, "salva impostazioni");
            T.Uguale(40000L, a.Dati.impostazioni.quotaCentesimi, "quota salvata");
            var anno = Oggetto(Chiama(a, "GET", "/api/anno?a=2026", null));
            T.Uguale(12, ((object[])anno["mesi"]).Length, "dodici mesi");
            T.Vero(anno.ContainsKey("categorie"), "totali per categoria");
        }

        public static void TestSuggerimenti()
        {
            var a = Nuovo();
            foreach (var d in new[] { "2026-09-03", "2026-10-03", "2026-11-04" })
                Chiama(a, "POST", "/api/movimenti", "{\"data\":\"" + d + "\",\"centesimi\":-1399,\"descrizione\":\"NETFLIX.COM\",\"tipo\":\"spesa\",\"conto\":\"nexi\"}");
            var s = Lista(Chiama(a, "GET", "/api/ricorrenti/suggerimenti", null));
            T.Uguale(1, s.Length, "un suggerimento");
        }

        const string Luce = "{\"nome\":\"Luce\",\"categoria\":\"bollette\",\"centesimi\":10000,\"frequenzaMesi\":1,\"inizio\":\"2026-12-20\",\"testo\":\"ENEL\",\"tolleranzaPercento\":20}";

        static long DaPagare(Archivio a)
        {
            return Convert.ToInt64(Oggetto(Chiama(a, "GET", "/api/mese?m=2026-12", null))["daPagare"]);
        }

        // Revisione finale I1: cambiare il primo pagamento non deve far contare due volte la bolletta già pagata.
        public static void TestCambioDataRicorrenteTieneIlPagamento()
        {
            var a = Nuovo();
            var ric = Oggetto(Chiama(a, "POST", "/api/ricorrenti", Luce));
            var m = Oggetto(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-18\",\"centesimi\":-10000,\"descrizione\":\"SDD ENEL\",\"tipo\":\"spesa\",\"conto\":\"bper\"}"));
            T.Uguale("2026-12-20", m["scadenza"], "collegata");
            T.Uguale(0L, DaPagare(a), "pagata");
            ric["inizio"] = "2026-12-22";
            T.Uguale(200, Chiama(a, "POST", "/api/ricorrenti", new JavaScriptSerializer().Serialize(ric)).codice, "salva");
            T.Uguale(0L, DaPagare(a), "ancora pagata dopo il cambio di data");
            T.Uguale("2026-12-22", a.Trova("movimenti", (string)m["id"]) == null ? null : ((Movimento)a.Trova("movimenti", (string)m["id"])).scadenza, "scadenza spostata");
        }

        // Revisione finale I2: una bolletta pagata a mano, scegliendo il pagamento, conta come pagata.
        public static void TestSpesaCollegataAMano()
        {
            var a = Nuovo();
            var ric = Oggetto(Chiama(a, "POST", "/api/ricorrenti", Luce.Replace("2026-12-20", "2026-12-05")));
            var r = Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-06\",\"centesimi\":-8000,\"descrizione\":\"Bollette\",\"tipo\":\"spesa\",\"provvisorio\":true,\"conto\":\"bper\",\"categoria\":\"bollette\",\"ricorrente\":\"" + ric["id"] + "\"}");
            T.Uguale(200, r.codice, "salvata " + r.json);
            T.Uguale("2026-12-05", Oggetto(r)["scadenza"], "scadenza scelta da sola");
            T.Uguale(0L, DaPagare(a), "non resta da pagare");
        }

        public static void TestRicorrenteSconosciutoRifiutato()
        {
            var a = Nuovo();
            var r = Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-06\",\"centesimi\":-8000,\"descrizione\":\"Bollette\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"ricorrente\":\"ric-inesistente\"}");
            T.Uguale(400, r.codice, "rifiutata");
        }

        // Revisione finale I2: la bolletta pagata in contanti viene riconosciuta come quella con la carta.
        public static void TestContantiRiconosconoLaBolletta()
        {
            var a = Nuovo();
            Chiama(a, "POST", "/api/ricorrenti", "{\"nome\":\"Rifiuti\",\"categoria\":\"casa\",\"centesimi\":12000,\"frequenzaMesi\":12,\"inizio\":\"2026-12-10\",\"testo\":\"TARI\",\"tolleranzaPercento\":0}");
            var m = Oggetto(Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-09\",\"centesimi\":-12000,\"descrizione\":\"TARI\",\"tipo\":\"portafoglio\",\"portafoglio\":\"contanti\",\"conto\":\"contanti\"}"));
            T.Uguale("2026-12-10", m["scadenza"], "riconosciuta");
            T.Uguale(0L, DaPagare(a), "non resta da pagare");
        }

        // Spese fisse (progetto 2026-12-10)
        static Dictionary<string, object> Categoria(Archivio a, string id)
        {
            return Lista(Chiama(a, "GET", "/api/categorie", null)).Cast<Dictionary<string, object>>().Single(c => (string)c["id"] == id);
        }

        public static void TestCategorieFisseIniziali()
        {
            var a = Nuovo();
            T.Uguale(true, Categoria(a, "bollette")["fissa"], "bollette fisse");
            T.Uguale(true, Categoria(a, "abbonamenti")["fissa"], "abbonamenti fissi");
            T.Uguale(false, Categoria(a, "casa")["fissa"], "casa di tutti i giorni");
            T.Uguale(false, Categoria(a, "senza-categoria")["fissa"], "da sistemare mai fissa");
        }

        public static void TestSpuntaFissaSiSalva()
        {
            var a = Nuovo();
            T.Uguale(200, Chiama(a, "POST", "/api/categorie", "{\"id\":\"casa\",\"nome\":\"Casa\",\"fissa\":true}").codice, "salva la spunta");
            T.Uguale(true, Categoria(a, "casa")["fissa"], "casa ora fissa");
            Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-7000,\"descrizione\":\"Condominio\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"categoria\":\"casa\"}");
            var mese = Oggetto(Chiama(a, "GET", "/api/mese?m=2026-12", null));
            T.Uguale(7000, mese["speseFisse"], "la spesa in casa è fissa");
            T.Uguale(200, Chiama(a, "POST", "/api/categorie", "{\"id\":\"senza-categoria\",\"nome\":\"Da sistemare\",\"fissa\":true}").codice, "salva il nome");
            T.Uguale(false, Categoria(a, "senza-categoria")["fissa"], "una categoria di sistema non diventa fissa");
        }

        public static void TestAnnoCategorieConFissa()
        {
            var a = Nuovo();
            Chiama(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-6000,\"descrizione\":\"Luce\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"categoria\":\"bollette\"}");
            var anno = Oggetto(Chiama(a, "GET", "/api/anno?a=2026", null));
            var cat = ((object[])anno["categorie"]).Cast<Dictionary<string, object>>().Single(c => (string)c["categoria"] == "bollette");
            T.Uguale(true, cat["fissa"], "bollette fisse nell'anno");
            var dic = ((object[])anno["mesi"]).Cast<Dictionary<string, object>>().Last();
            T.Uguale(6000, dic["speseFisse"], "dicembre: fisse");
        }
    }
}
