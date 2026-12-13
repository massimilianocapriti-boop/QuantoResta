using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class CopiaCifrataTest
    {
        static readonly DateTime Adesso = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Local);
        const string Rovinata = "Codice sbagliato o copia rovinata";
        const string NonCopia = "Non è una copia di Quanto Resta";

        static Codice NuovoCodice(out string riserva)
        {
            var c = new Codice(Path.Combine(T.CartellaTemporanea(), "codice.json"), 1000);
            riserva = c.Imposta("246810");
            return c;
        }

        static string Errore(Action a, out int codice)
        {
            try { a(); }
            catch (ErroreApi e) { codice = e.Codice; return e.Message; }
            throw new FallimentoTest("doveva dare un errore");
        }

        static void DeveDare(string messaggio, Action a, string cosa)
        {
            int codice;
            T.Uguale(messaggio, Errore(a, out codice), cosa);
            T.Uguale(400, codice, cosa + " (codice)");
        }

        public static void TestCopiaSiApreConCodiceERiserva()
        {
            string riserva;
            var c = NuovoCodice(out riserva);
            string json = "{\"versione\":1,\"nota\":\"PROVA-SEGRETA àè\"}";
            string copia = CopiaCifrata.Cifra(json, c);
            T.Vero(!copia.Contains("PROVA-SEGRETA"), "il contenuto non si legge");
            T.Vero(CopiaCifrata.ECifrata(copia), "è una copia cifrata");
            T.Vero(!CopiaCifrata.ECifrata("{\"versione\":1}"), "i dati in chiaro non sono una copia cifrata");
            T.Uguale(json, CopiaCifrata.Apri(copia, "246810"), "aperta con il codice");
            T.Uguale(json, CopiaCifrata.Apri(copia, riserva.Replace("-", "").ToLowerInvariant()), "aperta con la riserva");
            DeveDare(Rovinata, () => CopiaCifrata.Apri(copia, "111222"), "codice sbagliato");
        }

        public static void TestCopiaToccataNonSiApre()
        {
            string riserva;
            var c = NuovoCodice(out riserva);
            string copia = CopiaCifrata.Cifra("{\"versione\":1}", c);
            var busta = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(copia);
            var dati = ((string)busta["dati"]).ToCharArray();
            dati[5] = dati[5] == 'A' ? 'B' : 'A';
            busta["dati"] = new string(dati);
            string toccata = new JavaScriptSerializer().Serialize(busta);
            DeveDare(Rovinata, () => CopiaCifrata.Apri(toccata, "246810"), "copia toccata");
            DeveDare(NonCopia, () => CopiaCifrata.Apri("ciao", "246810"), "non è una copia");
        }

        public static void TestCambiaCodiceTieneLeCopie()
        {
            string riserva;
            var c = NuovoCodice(out riserva);
            string a = CopiaCifrata.Cifra("{\"copia\":\"A\"}", c);
            c.Cambia("135790");
            string b = CopiaCifrata.Cifra("{\"copia\":\"B\"}", c);
            T.Uguale("{\"copia\":\"A\"}", CopiaCifrata.Apri(a, "246810"), "copia vecchia con il codice di allora");
            T.Uguale("{\"copia\":\"A\"}", CopiaCifrata.Apri(a, riserva), "copia vecchia con la riserva");
            T.Uguale("{\"copia\":\"B\"}", CopiaCifrata.Apri(b, "135790"), "copia nuova con il codice nuovo");
            DeveDare(Rovinata, () => CopiaCifrata.Apri(b, "246810"), "copia nuova con il codice vecchio");
        }

        // ---------- ripristino ----------

        static Archivio NuovoArchivio()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            return a;
        }

        static void Spesa(Archivio a, string descrizione)
        {
            var r = Api.Gestisci(a, "POST", "/api/movimenti", "{\"data\":\"2026-12-05\",\"centesimi\":-4520,\"descrizione\":\"" + descrizione
                + "\",\"tipo\":\"spesa\",\"conto\":\"bper\",\"fonte\":\"manuale\"}", Adesso);
            T.Uguale(200, r.codice, "spesa " + descrizione + ": " + r.json);
        }

        static Risposta Ripristina(Archivio a, string contenuto, string codice)
        {
            string corpo = new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "contenuto", contenuto }, { "codice", codice } });
            return Api.Gestisci(a, "POST", "/api/copie/ripristina", corpo, Adesso);
        }

        static List<string> FilePrima(Archivio a)
        {
            return Directory.GetFiles(Path.GetDirectoryName(a.Percorso), "dati.prima-del-ripristino-*").ToList();
        }

        public static void TestRipristinoSostituisceIDati()
        {
            string riserva;
            var c = NuovoCodice(out riserva);
            foreach (bool cifrata in new[] { true, false })
            {
                var vecchio = NuovoArchivio();
                Spesa(vecchio, "VECCHIA");
                var a = NuovoArchivio();
                Spesa(a, "ADESSO");
                string contenuto = cifrata ? CopiaCifrata.Cifra(vecchio.JsonCompleto(), c) : vecchio.JsonCompleto();
                var r = Ripristina(a, contenuto, cifrata ? "246810" : "");
                string cosa = cifrata ? "copia cifrata" : "copia in chiaro";
                T.Uguale(200, r.codice, cosa + ": " + r.json);
                var descr = a.Dati.movimenti.Select(m => m.descrizione).ToList();
                T.Vero(descr.Contains("VECCHIA") && !descr.Contains("ADESSO"), cosa + ": dati in memoria " + string.Join(",", descr));
                T.Vero(File.ReadAllText(a.Percorso).Contains("VECCHIA"), cosa + ": dati.json su disco");
                var prima = (string)((Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(r.json))["primaDelRipristino"];
                T.Vero(File.Exists(prima) && File.ReadAllText(prima).Contains("ADESSO"), cosa + ": file prima del ripristino " + prima);
                T.Uguale(1, FilePrima(a).Count, cosa + ": un solo file prima del ripristino");
            }
        }

        public static void TestRipristinoRifiutaCopiaRovinata()
        {
            string riserva;
            var c = NuovoCodice(out riserva);
            var vecchio = NuovoArchivio();
            Spesa(vecchio, "VECCHIA");
            var a = NuovoArchivio();
            Spesa(a, "ADESSO");
            string primaDelTentativo = File.ReadAllText(a.Percorso);
            string copia = CopiaCifrata.Cifra(vecchio.JsonCompleto(), c);
            var busta = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(copia);
            var dati = ((string)busta["dati"]).ToCharArray();
            dati[5] = dati[5] == 'A' ? 'B' : 'A';
            busta["dati"] = new string(dati);
            string toccata = new JavaScriptSerializer().Serialize(busta);

            var r = Ripristina(a, toccata, "246810");
            T.Uguale(400, r.codice, "copia toccata");
            T.Vero(r.json.Contains(Rovinata), "messaggio copia toccata: " + r.json);
            r = Ripristina(a, "ciao", "246810");
            T.Uguale(400, r.codice, "non è una copia");
            T.Vero(r.json.Contains(NonCopia), "messaggio non è una copia: " + r.json);
            r = Ripristina(a, "{\"versione\":1}", "");
            T.Uguale(400, r.codice, "json che non sono dati");
            r = Ripristina(a, copia, "111222");
            T.Uguale(400, r.codice, "codice sbagliato");
            T.Uguale(primaDelTentativo, File.ReadAllText(a.Percorso), "dati.json non toccato");
            T.Uguale(0, FilePrima(a).Count, "nessun file prima del ripristino");
            T.Vero(a.Dati.movimenti.Any(m => m.descrizione == "ADESSO"), "dati in memoria non toccati");
        }
    }
}
