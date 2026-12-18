using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class SicurezzaTest
    {
        static readonly DateTime T0 = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Local);

        static Sicurezza Nuova() { return new Sicurezza(new Codice(Path.Combine(T.CartellaTemporanea(), "codice.json"), 1000)); }

        static Dictionary<string, object> Oggetto(Risposta r)
        {
            return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(r.json);
        }

        static Risposta Cod(Sicurezza s, string metodo, string percorso, string corpo, string token, DateTime t)
        {
            string nuovo;
            return s.GestisciCodice(metodo, percorso, corpo, token, t, out nuovo);
        }

        static Risposta Cod(Sicurezza s, string metodo, string percorso, string corpo, string token, DateTime t, out string nuovo)
        {
            return s.GestisciCodice(metodo, percorso, corpo, token, t, out nuovo);
        }

        /// <summary>Sceglie 246810 e restituisce il token della sessione.</summary>
        static string Apri(Sicurezza s, DateTime t, out string riserva)
        {
            string token;
            var r = Cod(s, "POST", "/api/codice/imposta", "{\"codice\":\"246810\"}", null, t, out token);
            T.Uguale(200, r.codice, "imposta: " + r.json);
            riserva = (string)Oggetto(r)["riserva"];
            T.Vero(!string.IsNullOrEmpty(token), "token dopo imposta");
            return token;
        }

        static string Apri(Sicurezza s, DateTime t) { string riserva; return Apri(s, t, out riserva); }

        static void Bloccato(Risposta r, string cosa)
        {
            T.Vero(r != null, cosa + ": doveva essere bloccato");
            T.Uguale(401, r.codice, cosa);
            var o = Oggetto(r);
            T.Uguale(true, o["bloccato"], cosa + " bloccato");
            T.Uguale("Quanto Resta è bloccato", o["errore"], cosa + " messaggio");
        }

        static void ServeCodice(Risposta r, string cosa)
        {
            T.Vero(r != null, cosa + ": doveva chiedere il codice");
            T.Uguale(403, r.codice, cosa);
            var o = Oggetto(r);
            T.Uguale(true, o["serveCodice"], cosa + " serveCodice");
            T.Uguale("Per salvare questa modifica serve il codice", o["errore"], cosa + " messaggio");
        }

        public static void TestRichiedeConferma()
        {
            var si = new[]
            {
                new[] { "DELETE", "/api/movimenti/x", "" }, new[] { "DELETE", "/api/categorie/x", "" },
                new[] { "POST", "/api/ricorrenti", "{}" }, new[] { "POST", "/api/impostazioni", "{}" },
                new[] { "POST", "/api/risparmi", "{}" }, new[] { "POST", "/api/valori-risparmio", "{}" },
                new[] { "POST", "/api/titoli", "{}" }, new[] { "POST", "/api/titoli/x/prezzo", "{}" },
                new[] { "POST", "/api/operazioni", "{}" }, new[] { "POST", "/api/copie/ripristina", "{}" },
                new[] { "POST", "/api/movimenti", "{\"tipo\":\"spostamento\",\"centesimi\":-100}" },
                new[] { "POST", "/api/spostamenti-fissi", "{}" }, new[] { "DELETE", "/api/spostamenti-fissi/sf-1", "" },
            };
            foreach (var c in si) T.Vero(Sicurezza.RichiedeConferma(c[0], c[1], c[2]), "chiede il codice: " + c[0] + " " + c[1] + " " + c[2]);
            var no = new[]
            {
                new[] { "POST", "/api/movimenti", "{\"tipo\":\"spesa\",\"centesimi\":-100}" }, new[] { "POST", "/api/movimenti", "non json" },
                new[] { "POST", "/api/categorie", "{}" }, new[] { "POST", "/api/regole", "{}" },
                new[] { "POST", "/api/movimenti/x/ripristina", "" }, new[] { "POST", "/api/risparmi/x/ripristina", "" },
                new[] { "GET", "/api/mese?m=2026-12", "" },
            };
            foreach (var c in no) T.Vero(!Sicurezza.RichiedeConferma(c[0], c[1], c[2]), "non chiede il codice: " + c[0] + " " + c[1] + " " + c[2]);
        }

        public static void TestSaldiChiedonoIlCodice()
        {
            T.Vero(Sicurezza.RichiedeConferma("POST", "/api/saldi/partenza", "{}"), "saldi di partenza");
            T.Vero(Sicurezza.RichiedeConferma("POST", "/api/saldi/allinea", "{}"), "allinea");
            T.Vero(Sicurezza.RichiedeConferma("POST", "/api/movimenti", "{\"tipo\":\"allineamento\",\"centesimi\":100}"), "modifica di un allineamento");
            T.Vero(!Sicurezza.RichiedeConferma("POST", "/api/movimenti", "{\"tipo\":\"giroconto\",\"centesimi\":-100,\"altroConto\":\"nexi\"}"), "sposta soldi no");
            T.Vero(!Sicurezza.RichiedeConferma("GET", "/api/saldi", ""), "leggere i saldi no");
        }

        public static void TestIphoneChiedeIlCodice()
        {
            // Il collegamento mostra la chiave nel QR: collegare e scollegare chiedono il codice, guardare lo stato no.
            T.Vero(Sicurezza.RichiedeConferma("POST", "/api/iphone/collega", ""), "collega");
            T.Vero(Sicurezza.RichiedeConferma("POST", "/api/iphone/scollega", ""), "scollega");
            T.Vero(!Sicurezza.RichiedeConferma("GET", "/api/iphone", ""), "stato del collegamento");
        }

        public static void TestSenzaSessioneTuttoBloccato()
        {
            var s = Nuova();
            var richieste = new[]
            {
                new[] { "GET", "/api/mese?m=2026-12" }, new[] { "GET", "/api/movimenti?m=2026-12" }, new[] { "GET", "/api/risparmi" },
                new[] { "GET", "/api/titoli/cerca?q=nvidia" }, new[] { "POST", "/api/quotazioni/aggiorna" }, new[] { "POST", "/api/aggiorna" },
            };
            foreach (string token in new[] { null, "inventato" })
                foreach (var c in richieste) Bloccato(s.Controlla(c[0], c[1], "", token, T0), c[0] + " " + c[1] + " token " + (token ?? "null"));
            var r = Cod(s, "GET", "/api/codice", "", null, T0);
            T.Uguale(200, r.codice, "stato del codice");
            T.Uguale(false, Oggetto(r)["impostato"], "codice non impostato");
            T.Uguale(false, Oggetto(r)["sbloccato"], "non sbloccato");
        }

        public static void TestImpostaUnaVoltaSola()
        {
            var s = Nuova();
            string token = Apri(s, T0);
            T.Uguale(null, s.Controlla("GET", "/api/mese?m=2026-12", "", token, T0), "con la sessione si passa");
            var r = Cod(s, "GET", "/api/codice", "", token, T0);
            T.Uguale(true, Oggetto(r)["impostato"], "impostato");
            T.Uguale(true, Oggetto(r)["sbloccato"], "sbloccato");
            T.Uguale(409, Cod(s, "POST", "/api/codice/imposta", "{\"codice\":\"135790\"}", null, T0).codice, "secondo imposta");
            r = Cod(Nuova(), "POST", "/api/codice/imposta", "{\"codice\":\"123456\"}", null, T0);
            T.Uguale(400, r.codice, "codice facile");
            T.Vero(r.json.Contains("Codice troppo facile"), "messaggio codice facile: " + r.json);
        }

        public static void TestSbloccaETentativi()
        {
            var s = Nuova();
            T.Uguale(409, Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"246810\"}", null, T0).codice, "sblocca prima di scegliere");
            Apri(s, T0);
            var r = Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"111111\"}", null, T0);
            T.Uguale(400, r.codice, "sbagliato");
            T.Uguale("Codice sbagliato", Oggetto(r)["errore"], "messaggio sbagliato");
            for (int i = 0; i < 4; i++) Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"111111\"}", null, T0);
            r = Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"246810\"}", null, T0);
            T.Uguale(429, r.codice, "troppi tentativi");
            T.Vero(((string)Oggetto(r)["errore"]).StartsWith("Troppi tentativi: riprova tra"), "messaggio attesa: " + r.json);
            T.Uguale(60, Oggetto(Cod(s, "GET", "/api/codice", "", null, T0))["attesa"], "secondi di attesa");
            string token;
            r = Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"246810\"}", null, T0.AddSeconds(61), out token);
            T.Uguale(200, r.codice, "dopo l'attesa");
            T.Vero(!string.IsNullOrEmpty(token), "token dopo sblocca");
            T.Uguale(null, s.Controlla("GET", "/api/mese?m=2026-12", "", token, T0.AddSeconds(61)), "sbloccato");
        }

        public static void TestSessioneScadeAncheConLoStato()
        {
            var s = Nuova();
            string token = Apri(s, T0);
            T.Uguale(null, s.Controlla("GET", "/api/mese?m=2026-12", "", token, T0.AddMinutes(4)), "a 4 minuti");
            for (int m = 5; m <= 9; m++) T.Uguale(null, s.Controlla("GET", "/api/stato", "", token, T0.AddMinutes(m)), "stato al minuto " + m);
            T.Vero(s.Sbloccato(token, T0.AddMinutes(8)), "sbloccato a 8 minuti");
            T.Vero(!s.Sbloccato(token, T0.AddMinutes(9).AddSeconds(1)), "non più sbloccato a 9 minuti");
            Bloccato(s.Controlla("GET", "/api/mese?m=2026-12", "", token, T0.AddMinutes(9).AddSeconds(1)), "dopo 5 minuti senza usarla");
        }

        public static void TestConferma()
        {
            var s = Nuova();
            string token = Apri(s, T0);
            ServeCodice(s.Controlla("DELETE", "/api/movimenti/x", "", token, T0), "eliminazione senza conferma");
            T.Uguale(400, Cod(s, "POST", "/api/codice/conferma", "{\"codice\":\"111111\"}", token, T0).codice, "conferma sbagliata");
            T.Uguale(200, Cod(s, "POST", "/api/codice/conferma", "{\"codice\":\"246810\"}", token, T0).codice, "conferma giusta");
            T.Uguale(null, s.Controlla("DELETE", "/api/movimenti/x", "", token, T0.AddSeconds(5)), "eliminazione confermata");
            T.Uguale(null, s.Controlla("GET", "/api/mese?m=2026-12", "", token, T0.AddMinutes(4)), "uso a 4 minuti");
            ServeCodice(s.Controlla("DELETE", "/api/movimenti/x", "", token, T0.AddMinutes(5).AddSeconds(30)), "conferma scaduta");
            T.Uguale(401, Cod(s, "POST", "/api/codice/conferma", "{\"codice\":\"246810\"}", null, T0).codice, "conferma senza sessione");
        }

        public static void TestBloccaTutto()
        {
            var s = Nuova();
            string token = Apri(s, T0);
            s.BloccaTutto();
            Bloccato(s.Controlla("GET", "/api/mese?m=2026-12", "", token, T0), "dopo BloccaTutto");
            string altro;
            Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"246810\"}", null, T0, out altro);
            string nuovo;
            T.Uguale(200, Cod(s, "POST", "/api/codice/blocca", "", altro, T0, out nuovo).codice, "blocca");
            T.Uguale("", nuovo, "il cookie va cancellato");
            Bloccato(s.Controlla("GET", "/api/mese?m=2026-12", "", altro, T0), "dopo blocca");
        }

        public static void TestRiservaCambiaIlCodice()
        {
            var s = Nuova();
            string riserva;
            Apri(s, T0, out riserva);
            s.BloccaTutto();
            string token;
            var r = Cod(s, "POST", "/api/codice/riserva", "{\"riserva\":\"" + riserva.ToLowerInvariant() + "\",\"nuovo\":\"135790\"}", null, T0, out token);
            T.Uguale(200, r.codice, "riserva giusta: " + r.json);
            T.Vero(!string.IsNullOrEmpty(token), "token dopo la riserva");
            r = Cod(s, "POST", "/api/codice/riserva", "{\"riserva\":\"AAAA-AAAA-AAAA\",\"nuovo\":\"135790\"}", null, T0);
            T.Uguale(400, r.codice, "riserva sbagliata");
            T.Uguale("Codice di riserva sbagliato", Oggetto(r)["errore"], "messaggio riserva sbagliata");
            T.Uguale(200, Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"135790\"}", null, T0).codice, "codice nuovo");
            T.Uguale(400, Cod(s, "POST", "/api/codice/sblocca", "{\"codice\":\"246810\"}", null, T0).codice, "codice vecchio");
        }

        public static void TestCambiaEnuovaRiserva()
        {
            var s = Nuova();
            string riserva;
            string token = Apri(s, T0, out riserva);
            T.Uguale(401, Cod(s, "POST", "/api/codice/cambia", "{\"attuale\":\"246810\",\"nuovo\":\"135790\"}", null, T0).codice, "cambia senza sessione");
            T.Uguale(400, Cod(s, "POST", "/api/codice/cambia", "{\"attuale\":\"111111\",\"nuovo\":\"135790\"}", token, T0).codice, "attuale sbagliato");
            T.Uguale(200, Cod(s, "POST", "/api/codice/cambia", "{\"attuale\":\"246810\",\"nuovo\":\"135790\"}", token, T0).codice, "cambia");
            T.Uguale(EsitoCodice.Giusto, s.Codice.Prova("135790", T0).esito, "codice cambiato");
            var r = Cod(s, "POST", "/api/codice/nuova-riserva", "{\"codice\":\"135790\"}", token, T0);
            T.Uguale(200, r.codice, "nuova riserva: " + r.json);
            T.Vero((string)Oggetto(r)["riserva"] != riserva, "riserva diversa");
            T.Uguale(200, Cod(s, "POST", "/api/codice/attivo", "", token, T0).codice, "attivo");
            T.Uguale(401, Cod(s, "POST", "/api/codice/attivo", "", null, T0).codice, "attivo senza sessione");
        }
    }
}
