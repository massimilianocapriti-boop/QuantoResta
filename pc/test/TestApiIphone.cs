using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class ApiIphoneTest
    {
        static readonly DateTime Adesso = new DateTime(2027, 1, 15, 12, 0, 0, DateTimeKind.Local);
        const string Oggi = "2027-01-15";

        static long Ms(DateTime t) { return (long)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

        static Archivio Nuovo()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            return a;
        }

        static Dictionary<string, object> Spesa(string id, long centesimi, string conto = "nexi", string descrizione = "NEGOZIO ESEMPIO")
        {
            var m = new Dictionary<string, object>();
            m["id"] = id; m["data"] = "2027-01-14"; m["centesimi"] = centesimi; m["descrizione"] = descrizione;
            m["conto"] = conto; m["tipo"] = "spesa"; m["provvisorio"] = true; m["fonte"] = "iphone";
            m["modificato"] = Ms(Adesso) - 60000; m["dispositivo"] = "iphone-prova"; m["eliminato"] = false;
            return m;
        }

        static Dictionary<string, object> Scambia(Archivio a, DateTime adesso, Codice codice, bool riepilogo, params Dictionary<string, object>[] movimenti)
        {
            var r = new Dictionary<string, object>();
            r["dispositivo"] = "iphone-prova";
            r["movimenti"] = movimenti;
            r["riepilogo"] = riepilogo;
            var js = new JavaScriptSerializer();
            string risposta = Api.ScambioIphone(a, codice, "PC-PROVA", js.Serialize(r), adesso);
            return (Dictionary<string, object>)js.DeserializeObject(risposta);
        }

        static Dictionary<string, object> Scambia(Archivio a, params Dictionary<string, object>[] movimenti)
        {
            return Scambia(a, Adesso, null, false, movimenti);
        }

        static List<string> Ricevuti(Dictionary<string, object> r) { return ((IEnumerable)r["ricevuti"]).Cast<string>().ToList(); }

        static List<Dictionary<string, object>> Rifiutati(Dictionary<string, object> r)
        {
            return ((IEnumerable)r["rifiutati"]).Cast<Dictionary<string, object>>().ToList();
        }

        static long Spese(Archivio a) { return Calcolo.Mese(a.Dati, "2027-01", Oggi).spese; }

        static Movimento Salvato(Archivio a, string id) { return a.Dati.movimenti.Single(m => m.id == id); }

        public static void TestScambioSpesaNuova()
        {
            var a = Nuovo();
            long prima = Spese(a);
            var r = Scambia(a, Spesa("u-1", -1234));
            T.Uguale(new List<string> { "u-1" }, Ricevuti(r), "ricevuta");
            T.Uguale(0, Rifiutati(r).Count, "nessun rifiuto");
            var m = Salvato(a, "u-1");
            T.Uguale("iphone", m.fonte, "fonte");
            T.Vero(m.provvisorio, "provvisoria");
            T.Uguale(-1234L, m.centesimi, "importo");
            T.Uguale(prima + 1234, Spese(a), "Già spesi cresce di 12,34 €");
        }

        public static void TestScambioFonteSconosciutaDiventaIphone()
        {
            var a = Nuovo();
            var s = Spesa("u-1", -500); s["fonte"] = "busta";
            Scambia(a, s);
            T.Uguale("iphone", Salvato(a, "u-1").fonte, "fonte");
            var sms = Spesa("u-2", -700); sms["fonte"] = "sms"; sms["chiave"] = "abc";
            Scambia(a, sms);
            T.Uguale("sms", Salvato(a, "u-2").fonte, "fonte sms");
        }

        public static void TestScambioRipetutoNonDoppia()
        {
            var a = Nuovo();
            var s = Spesa("u-1", -1234);
            var r1 = Scambia(a, s);
            var r2 = Scambia(a, Adesso.AddSeconds(5), null, false, s);
            T.Uguale(new List<string> { "u-1" }, Ricevuti(r1), "prima volta");
            T.Uguale(new List<string> { "u-1" }, Ricevuti(r2), "seconda volta");
            T.Uguale(1, a.Dati.movimenti.Count(m => m.id == "u-1"), "una sola spesa");
            T.Uguale(1, a.Dati.movimenti.Count(m => !m.eliminato && m.descrizione == "NEGOZIO ESEMPIO"), "nessun doppione");
        }

        public static void TestScambioModificaPiuRecente()
        {
            var a = Nuovo();
            Scambia(a, Spesa("u-1", -1234));
            var s = Spesa("u-1", -2000);
            s["modificato"] = Ms(Adesso) + 1000;
            var r = Scambia(a, Adesso.AddSeconds(2), null, false, s);
            T.Uguale(new List<string> { "u-1" }, Ricevuti(r), "ricevuta");
            T.Uguale(-2000L, Salvato(a, "u-1").centesimi, "importo nuovo");
        }

        public static void TestScambioModificaVecchiaIgnorata()
        {
            var a = Nuovo();
            Scambia(a, Spesa("u-1", -1234));
            var s = Spesa("u-1", -2000);
            s["modificato"] = Ms(Adesso) - 1000;
            var r = Scambia(a, Adesso.AddSeconds(2), null, false, s);
            T.Uguale(new List<string> { "u-1" }, Ricevuti(r), "ricevuta lo stesso");
            T.Uguale(-1234L, Salvato(a, "u-1").centesimi, "resta quello del PC");
        }

        public static void TestScambioEliminata()
        {
            var a = Nuovo();
            long prima = Spese(a);
            Scambia(a, Spesa("u-1", -1234));
            var s = Spesa("u-1", -1234);
            s["eliminato"] = true; s["modificato"] = Ms(Adesso) + 1000;
            var r = Scambia(a, Adesso.AddSeconds(2), null, false, s);
            T.Uguale(new List<string> { "u-1" }, Ricevuti(r), "ricevuta");
            T.Vero(Salvato(a, "u-1").eliminato, "lapide");
            T.Uguale(prima, Spese(a), "non conta più nel mese");
        }

        public static void TestScambioEliminataMaiArrivata()
        {
            var a = Nuovo();
            var s = Spesa("u-9", -1234);
            s["eliminato"] = true;
            var r = Scambia(a, s);
            T.Uguale(new List<string> { "u-9" }, Ricevuti(r), "ricevuta");
            T.Vero(!a.Dati.movimenti.Any(m => m.id == "u-9"), "non salvata");
        }

        public static void TestScambioRifiuti()
        {
            var a = Nuovo();
            var giro = Spesa("u-1", -1000); giro["tipo"] = "giroconto"; giro["altroConto"] = "nexi"; giro["conto"] = "bper";
            var zero = Spesa("u-2", 0);
            var buona = Spesa("u-3", -500);
            var senzaId = Spesa("", -500);
            var lungo = Spesa(new string('x', 65), -500);
            var r = Scambia(a, giro, zero, buona, senzaId, lungo);
            T.Uguale(new List<string> { "u-3" }, Ricevuti(r), "solo la buona");
            var rif = Rifiutati(r);
            T.Uguale(4, rif.Count, "quattro rifiutate");
            T.Uguale("u-1", rif[0]["id"], "giroconto");
            T.Uguale("Dal telefono si segnano solo spese ed entrate", rif[0]["errore"], "messaggio del giroconto");
            T.Uguale("u-2", rif[1]["id"], "importo zero");
            T.Uguale("L'importo non può essere zero", rif[1]["errore"], "messaggio dell'importo zero");
            T.Uguale("Manca l'identificativo", rif[2]["errore"], "senza id");
            T.Uguale("Manca l'identificativo", rif[3]["errore"], "id troppo lungo");
            T.Vero(!a.Dati.movimenti.Any(m => m.id == "u-1" || m.id == "u-2"), "le rifiutate non sono salvate");
        }

        public static void TestScambioNonToccaSpeseDelPc()
        {
            var a = Nuovo();
            var r0 = Api.Gestisci(a, "POST", "/api/movimenti",
                "{\"id\":\"m-pc\",\"data\":\"2027-01-10\",\"centesimi\":-3000,\"descrizione\":\"Spesa del PC\",\"tipo\":\"spesa\",\"conto\":\"bper\"}", Adesso);
            T.Uguale(200, r0.codice, "spesa del PC " + r0.json);
            var s = Spesa("m-pc", -1);
            s["modificato"] = Ms(Adesso) + 60000;
            var r = Scambia(a, Adesso.AddSeconds(2), null, false, s);
            T.Uguale(0, Ricevuti(r).Count, "non ricevuta");
            T.Uguale("Questa spesa si cambia solo dal PC", Rifiutati(r)[0]["errore"], "messaggio");
            T.Uguale(-3000L, Salvato(a, "m-pc").centesimi, "la spesa del PC non cambia");
        }

        public static void TestScambioSmsDoppio()
        {
            var a = Nuovo();
            var s1 = Spesa("u-1", -1234); s1["fonte"] = "sms"; s1["chiave"] = "impronta-uguale";
            var s2 = Spesa("u-2", -1234); s2["fonte"] = "sms"; s2["chiave"] = "impronta-uguale";
            var r = Scambia(a, s1, s2);
            T.Uguale(new List<string> { "u-1", "u-2" }, Ricevuti(r), "tutte e due ricevute");
            T.Uguale(1, a.Dati.movimenti.Count(m => m.chiave == "impronta-uguale"), "una sola spesa");
            var s3 = Spesa("u-3", -1234); s3["fonte"] = "sms"; s3["chiave"] = "impronta-uguale";
            Scambia(a, Adesso.AddSeconds(5), null, false, s3);
            T.Uguale(1, a.Dati.movimenti.Count(m => m.chiave == "impronta-uguale"), "anche in un altro scambio");
        }

        // ---------- riepilogo ----------

        static Dictionary<string, object> Contanti(string id, string data, long centesimi)
        {
            var m = Spesa(id, centesimi, "contanti", "Spesa in contanti");
            m["data"] = data; m["tipo"] = "portafoglio"; m["portafoglio"] = "contanti"; m["provvisorio"] = false;
            return m;
        }

        static void Pc(Archivio a, string json)
        {
            var r = Api.Gestisci(a, "POST", "/api/movimenti", json, Adesso);
            T.Uguale(200, r.codice, "movimento del PC " + r.json);
        }

        static Archivio DatiDelMese()
        {
            var a = Nuovo();
            var r = Api.Gestisci(a, "POST", "/api/saldi/partenza",
                "{\"data\":\"2027-01-01\",\"saldi\":{\"bper\":150000,\"nexi\":0,\"contanti\":0}}", Adesso);
            T.Uguale(200, r.codice, "partenza " + r.json);
            Pc(a, "{\"id\":\"m-entrata\",\"data\":\"2027-01-02\",\"centesimi\":180000,\"descrizione\":\"Entrata di prova\",\"tipo\":\"entrata\",\"conto\":\"bper\"}");
            Pc(a, "{\"id\":\"m-prelievo\",\"data\":\"2027-01-03\",\"centesimi\":-5000,\"descrizione\":\"Prelievo\",\"tipo\":\"carico\",\"portafoglio\":\"contanti\",\"conto\":\"bper\"}");
            Pc(a, "{\"id\":\"m-dicembre\",\"data\":\"2026-12-20\",\"centesimi\":-999,\"descrizione\":\"Mese prima\",\"tipo\":\"spesa\",\"conto\":\"bper\"}");
            Scambia(a, Contanti("u-contanti", "2027-01-04", -2000));
            return a;
        }

        public static void TestRiepilogoUgualeAllaHome()
        {
            var a = DatiDelMese();
            for (int i = 1; i <= 33; i++)
            {
                var s = Spesa("u-" + i.ToString("00"), -100 - i);
                s["data"] = "2027-01-" + (i % 14 + 1).ToString("00");
                Scambia(a, s);
            }
            var r = (Dictionary<string, object>)Scambia(a, Adesso, null, true)["riepilogo"];
            T.Uguale(1, r["versione"], "versione");
            T.Uguale("PC-PROVA", r["pc"], "nome del PC");
            T.Uguale(Ms(Adesso), r["ora"], "ora");
            T.Uguale(Oggi, r["oggi"], "oggi");

            var home = Calcolo.Mese(a.Dati, "2027-01", Oggi);
            var mese = (Dictionary<string, object>)r["mese"];
            T.Uguale("2027-01", mese["mese"], "mese");
            foreach (var campo in new[] { "entrate", "messiDaParte", "spese", "speseFisse", "speseVariabili", "daPagare", "tiRestano", "giorniRimasti", "alGiorno" })
                T.Uguale(Convert.ToInt64(typeof(RisultatoMese).GetProperty(campo).GetValue(home, null)), Convert.ToInt64(mese[campo]), "mese." + campo);
            T.Uguale(home.entrateStimate, mese["entrateStimate"], "mese.entrateStimate");

            var saldi = Saldi.Elenco(a.Dati, Oggi);
            var s2 = (Dictionary<string, object>)r["saldi"];
            T.Uguale(saldi.totale, Convert.ToInt64(s2["totale"]), "saldi.totale");
            T.Uguale(saldi.qualcunoSeguito, s2["qualcunoSeguito"], "saldi.qualcunoSeguito");
            var conti = ((IEnumerable)s2["conti"]).Cast<Dictionary<string, object>>().ToList();
            T.Uguale(saldi.conti.Count, conti.Count, "numero dei conti");
            for (int i = 0; i < conti.Count; i++)
            {
                T.Uguale(saldi.conti[i].conto, conti[i]["conto"], "conto " + i);
                T.Uguale(saldi.conti[i].nome, conti[i]["nome"], "nome " + i);
                T.Uguale(saldi.conti[i].tipo, conti[i]["tipo"], "tipo " + i);
                T.Uguale(saldi.conti[i].seguito, conti[i]["seguito"], "seguito " + i);
                T.Uguale(saldi.conti[i].centesimi, Convert.ToInt64(conti[i]["centesimi"]), "centesimi " + i);
            }

            var ultime = ((IEnumerable)r["ultime"]).Cast<Dictionary<string, object>>().ToList();
            T.Uguale(30, ultime.Count, "al massimo 30");
            for (int i = 1; i < ultime.Count; i++)
                T.Vero(string.CompareOrdinal((string)ultime[i - 1]["data"], (string)ultime[i]["data"]) >= 0, "dalla più recente, posizione " + i);
            T.Vero(ultime.All(u => ((string)u["data"]).StartsWith("2027-01-", StringComparison.Ordinal)), "solo il mese in corso");

            var dd = (Dictionary<string, object>)r["daDividere"];
            T.Uguale(3000L, Convert.ToInt64(dd["contanti"]), "da dividere: 50 € − 20 €");
            T.Uguale(0L, Convert.ToInt64(dd["satispay"]), "satispay");

            var cat = ((IEnumerable)r["categorie"]).Cast<Dictionary<string, object>>().ToList();
            T.Uguale("spesa-alimentare", cat[0]["id"], "prima categoria");
            T.Vero(!cat.Any(c => (string)c["id"] == "senza-categoria"), "niente categorie di sistema");
            T.Vero(r["codice"] == null, "senza codice");
        }

        public static void TestRiepilogoSenzaAltro()
        {
            var a = DatiDelMese();
            var js = new JavaScriptSerializer();
            var corpo = new Dictionary<string, object>();
            corpo["dispositivo"] = "iphone-prova"; corpo["movimenti"] = new object[0]; corpo["riepilogo"] = true;
            string testo = Api.ScambioIphone(a, null, "PC-PROVA", js.Serialize(corpo), Adesso);
            var r = (Dictionary<string, object>)((Dictionary<string, object>)js.DeserializeObject(testo))["riepilogo"];
            foreach (var chiave in new[] { "risparmi", "buste", "ricorrenti", "regole", "valoriRisparmio", "contributiBusta", "titoli", "operazioni" })
            {
                T.Vero(!r.ContainsKey(chiave), "niente " + chiave);
                T.Vero(!testo.Contains("\"" + chiave + "\""), "niente " + chiave + " nel testo");
            }
        }

        public static void TestRiepilogoSoloSeChiesto()
        {
            var a = DatiDelMese();
            T.Vero(!Scambia(a, Adesso, null, false).ContainsKey("riepilogo"), "senza richiesta niente riepilogo");
        }

        public static void TestRiepilogoCodice()
        {
            var a = DatiDelMese();
            var c = new Codice(Path.Combine(T.CartellaTemporanea(), "codice.json"), 1000);
            T.Vero(c.PerIphone() == null, "senza codice: null");
            T.Vero(((Dictionary<string, object>)Scambia(a, Adesso, c, true)["riepilogo"])["codice"] == null, "riepilogo senza codice");
            c.Imposta("246810");
            var atteso = c.PerIphone();
            var preso = (Dictionary<string, object>)((Dictionary<string, object>)Scambia(a, Adesso, c, true)["riepilogo"])["codice"];
            T.Uguale(3, preso.Count, "solo sale, iterazioni e verifica");
            T.Uguale(atteso["sale"], preso["sale"], "sale");
            T.Uguale(1000, preso["iterazioni"], "iterazioni");
            T.Uguale(atteso["verifica"], preso["verifica"], "verifica");
        }

        public static void TestRiepilogoFixture()
        {
            var a = DatiDelMese();
            Scambia(a, Spesa("u-carta", -1234));
            var js = new JavaScriptSerializer();
            var corpo = new Dictionary<string, object>();
            corpo["dispositivo"] = "iphone-prova"; corpo["movimenti"] = new object[0]; corpo["riepilogo"] = true;
            var risposta = (Dictionary<string, object>)js.DeserializeObject(Api.ScambioIphone(a, null, "PC-PROVA", js.Serialize(corpo), Adesso));
            var calcolato = risposta["riepilogo"];
            string file = FixtureTest.Iphone("riepilogo.json");
            object atteso = File.Exists(file) ? js.DeserializeObject(File.ReadAllText(file)) : null;
            string diverso = atteso == null ? "manca il file" : Differenza(atteso, calcolato, "riepilogo");
            if (diverso != null)
            {
                string fuori = Path.Combine(Path.GetDirectoryName(typeof(ApiIphoneTest).Assembly.Location), "riepilogo-calcolato.json");
                File.WriteAllText(fuori, js.Serialize(calcolato), new UTF8Encoding(false));
                throw new FallimentoTest("riepilogo diverso da fixtures/iphone/riepilogo.json (" + diverso + "); quello calcolato è in " + fuori);
            }
        }

        public static void TestCodiceFixture()
        {
            var f = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FixtureTest.Iphone("codice.json")));
            byte[] m = Codice.Deriva((string)f["codice"], Convert.FromBase64String((string)f["sale"]), (int)f["iterazioni"]);
            T.Uguale((string)f["verifica"], Convert.ToBase64String(Codice.Hmac(m, "verifica")), "verifica uguale a Node");
        }

        /// <summary>null se i due JSON letti sono uguali, altrimenti dove sono diversi.</summary>
        static string Differenza(object a, object b, string dove)
        {
            if (a == null || b == null) return a == b ? null : dove;
            var da = a as Dictionary<string, object>;
            if (da != null)
            {
                var db = b as Dictionary<string, object>;
                if (db == null || da.Count != db.Count) return dove + " (chiavi)";
                foreach (var kv in da)
                {
                    if (!db.ContainsKey(kv.Key)) return dove + "." + kv.Key + " (manca)";
                    string d = Differenza(kv.Value, db[kv.Key], dove + "." + kv.Key);
                    if (d != null) return d;
                }
                return null;
            }
            var la = a as object[];
            if (la != null)
            {
                var lb = b as object[];
                if (lb == null || la.Length != lb.Length) return dove + " (lunghezza)";
                for (int i = 0; i < la.Length; i++)
                {
                    string d = Differenza(la[i], lb[i], dove + "[" + i + "]");
                    if (d != null) return d;
                }
                return null;
            }
            if (a is int || a is long || a is decimal || a is double)
                return (b is int || b is long || b is decimal || b is double) && Convert.ToDecimal(a) == Convert.ToDecimal(b) ? null : dove;
            return Equals(a, b) ? null : dove;
        }
    }
}
