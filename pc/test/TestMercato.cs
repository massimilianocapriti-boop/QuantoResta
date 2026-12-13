using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace QuantoResta.Test
{
    public static class MercatoTest
    {
        static long Unix(int a, int m, int g, int h = 0)
        {
            return (long)(new DateTime(a, m, g, h, 0, 0, DateTimeKind.Utc) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        // Stessa forma delle risposte vere, con sigla e cifre inventate.
        static string RispostaPrezzo(string prezzo)
        {
            return "{\"chart\":{\"result\":[{\"meta\":{\"currency\":\"USD\",\"symbol\":\"AAA\",\"exchangeName\":\"NMS\",\"regularMarketPrice\":" + prezzo
                + ",\"regularMarketTime\":" + Unix(2026, 12, 11, 21) + "},\"timestamp\":[],\"indicators\":{\"quote\":[{}]}}],\"error\":null}}";
        }

        const string Ricerca = "{\"quotes\":[{\"symbol\":\"AAA\",\"shortname\":\"Azienda A\",\"exchDisp\":\"NASDAQ\",\"quoteType\":\"EQUITY\"},"
            + "{\"symbol\":\"AAA=F\",\"shortname\":\"Future A\",\"exchange\":\"CME\",\"quoteType\":\"FUTURE\"},"
            + "{\"symbol\":\"AAAE\",\"longname\":\"Fondo A\",\"exchange\":\"PCX\",\"quoteType\":\"ETF\"}],\"news\":[]}";

        const string Bce = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><gesmes:Envelope xmlns:gesmes=\"http://www.gesmes.org/xml/2002-08-01\" xmlns=\"http://www.ecb.int/vocabulary/2002-08-01/eurofxref\">"
            + "<gesmes:subject>Reference rates</gesmes:subject><Cube><Cube time='2026-12-11'><Cube currency='USD' rate='1.0820'/><Cube currency='GBP' rate='0.8500'/></Cube></Cube></gesmes:Envelope>";

        const string Mensili = "KEY,FREQ,CURRENCY,CURRENCY_DENOM,EXR_TYPE,EXR_SUFFIX,TIME_PERIOD,OBS_VALUE,OBS_STATUS,TITLE_COMPL\n"
            + "EXR.M.USD.EUR.SP00.A,M,USD,EUR,SP00,A,2026-08,1.1593095238,A,\"ECB reference exchange rate, US dollar/Euro\"\n"
            + "EXR.M.USD.EUR.SP00.A,M,USD,EUR,SP00,A,2026-09,1.1513227272,A,\"ECB reference exchange rate, US dollar/Euro\"\n";

        const string Pagina = "<html><body><h2>Andamento</h2>"
            + "<table id=\"t1\"><thead><tr><th>DATA</th><th>QUOTA</th><th>ANDP</th></tr></thead><tbody>"
            + "<tr><td style=\"\">10/2026</td><td style=\"\">22,240</td><td>11.955.338.965</td></tr>"
            + "<tr><td style=\"\">11/2026</td><td style=\"\">22,197</td><td>11.869.647.035</td></tr></tbody></table>"
            + "<table id=\"t2\"><thead><tr><th>DATA</th><th>RENDIMENTO ANNUO</th><th>ANDP</th></tr></thead><tbody>"
            + "<tr><td>11/2026</td><td>3,90</td><td>1</td></tr></tbody></table></body></html>";

        public static void TestLeggiPrezzo()
        {
            var p = Mercato.LeggiPrezzo(RispostaPrezzo("123.45"));
            T.Vero(p != null, "letto");
            T.Uguale(123.45m, p.prezzo, "prezzo");
            T.Uguale("USD", p.valuta, "valuta");
            T.Uguale("2026-12-11", p.data, "data");
        }

        public static void TestLeggiPrezzoRispostaStrana()
        {
            T.Vero(Mercato.LeggiPrezzo("") == null, "vuota");
            T.Vero(Mercato.LeggiPrezzo(null) == null, "null");
            T.Vero(Mercato.LeggiPrezzo("<html>errore</html>") == null, "html");
            T.Vero(Mercato.LeggiPrezzo("{\"chart\":{\"result\":null,\"error\":{\"code\":\"Not Found\"}}}") == null, "sigla sconosciuta");
            T.Vero(Mercato.LeggiPrezzo(RispostaPrezzo("null")) == null, "prezzo mancante");
        }

        public static void TestLeggiStoricoSaltaINull()
        {
            string json = "{\"chart\":{\"result\":[{\"meta\":{\"currency\":\"USD\"},\"timestamp\":[" + Unix(2026, 7, 1) + "," + Unix(2026, 8, 1) + "," + Unix(2026, 9, 1)
                + "],\"indicators\":{\"quote\":[{\"close\":[100.5,null,110.25]}]}}],\"error\":null}}";
            var s = Mercato.LeggiStorico(json);
            T.Uguale(2, s.Count, "due mesi");
            T.Uguale(100.5m, s["2026-07"], "luglio");
            T.Uguale(110.25m, s["2026-09"], "settembre");
            T.Uguale(0, Mercato.LeggiStorico("<html>").Count, "risposta rotta");
        }

        // Borsa europea: il 1° del mese a mezzanotte di Milano è ancora il giorno prima in ora universale.
        public static void TestLeggiStoricoConOraDellaBorsa()
        {
            long ottobre = Unix(2026, 9, 30) + 22 * 3600, novembre = Unix(2026, 10, 31) + 23 * 3600;
            string json = "{\"chart\":{\"result\":[{\"meta\":{\"currency\":\"EUR\",\"gmtoffset\":3600},\"timestamp\":[" + ottobre + "," + novembre
                + "],\"indicators\":{\"quote\":[{\"close\":[10.5,11.25]}]}}],\"error\":null}}";
            var s = Mercato.LeggiStorico(json);
            T.Uguale(10.5m, s["2026-10"], "ottobre");
            T.Uguale(11.25m, s["2026-11"], "novembre");
            T.Vero(!s.ContainsKey("2026-09"), "niente settembre");
        }

        // Con range=max Yahoo dà un punto ogni tre mesi: servono period1/period2.
        public static void TestUrlStoricoMensile()
        {
            string u = Mercato.UrlStorico("ABC");
            T.Vero(u.Contains("interval=1mo") && u.Contains("period1=0"), u);
            T.Vero(!u.Contains("range="), "niente range: " + u);
        }

        public static void TestLeggiRicercaTieneSoloAzioniEdEtf()
        {
            var r = Mercato.LeggiRicerca(Ricerca);
            T.Uguale(2, r.Count, "azione ed ETF");
            T.Uguale("AAA", r[0]["sigla"], "sigla");
            T.Uguale("Azienda A", r[0]["nome"], "nome");
            T.Uguale("NASDAQ", r[0]["borsa"], "borsa");
            T.Uguale("Fondo A", r[1]["nome"], "nome lungo se manca il corto");
            T.Uguale("ETF", r[1]["tipo"], "tipo");
        }

        public static void TestLeggiCambiBce()
        {
            string data;
            var c = Mercato.LeggiCambiBce(Bce, out data);
            T.Uguale(1.0820m, c["USD"], "dollaro");
            T.Uguale("2026-12-11", data, "data");
            T.Uguale(0, Mercato.LeggiCambiBce("non xml", out data).Count, "risposta rotta");
        }

        public static void TestLeggiCambiMensili()
        {
            var c = Mercato.LeggiCambiMensili(Mensili);
            T.Uguale(2, c.Count, "due mesi");
            T.Uguale(1.1513227272m, c["2026-09"], "settembre");
        }

        public static void TestLeggiTabellaQuoteSceglieLaTabellaGiusta()
        {
            var q = Mercato.LeggiTabellaQuote(Pagina);
            T.Uguale(2, q.Count, "due mesi dalla tabella QUOTA");
            T.Uguale(22.197m, q["2026-11"], "novembre, non il rendimento");
            T.Uguale(22.240m, q["2026-10"], "ottobre");
            T.Uguale(0, Mercato.LeggiTabellaQuote("<html>niente</html>").Count, "pagina senza tabella");
        }

        public static void TestCulturaItaliana()
        {
            var prima = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("it-IT");
                T.Uguale(123.45m, Mercato.LeggiPrezzo(RispostaPrezzo("123.45")).prezzo, "prezzo col punto");
                string data;
                T.Uguale(1.0820m, Mercato.LeggiCambiBce(Bce, out data)["USD"], "cambio col punto");
                T.Uguale(22.197m, Mercato.LeggiTabellaQuote(Pagina)["2026-11"], "quota con la virgola");
            }
            finally { Thread.CurrentThread.CurrentCulture = prima; }
        }

        public static void TestUnitaPerEuroGbp()
        {
            var q = new Quotazioni();
            q.cambi["GBP"] = 0.85m; q.cambi["USD"] = 1.08m;
            T.Uguale(85m, Mercato.UnitaPerEuro("GBp", q), "pence");
            T.Uguale(1m, Mercato.UnitaPerEuro("EUR", q), "euro");
            T.Uguale(1.08m, Mercato.UnitaPerEuro("USD", q), "dollaro");
            T.Vero(Mercato.UnitaPerEuro("JPY", q) == null, "cambio mancante");
        }

        public static void TestQuotazioniSalvaERicarica()
        {
            string f = Path.Combine(T.CartellaTemporanea(), "quotazioni.json");
            var q = Quotazioni.Carica(f);
            q.prezzi["AAA"] = new PrezzoSalvato { prezzo = 123.45m, valuta = "USD", data = "2026-12-11", letto = 1000 };
            q.quote["https://esempio.it/q"] = new Dictionary<string, decimal> { { "2026-11", 22.197m } };
            q.Salva();
            var r = Quotazioni.Carica(f);
            T.Uguale(123.45m, r.prezzi["AAA"].prezzo, "prezzo");
            T.Uguale(22.197m, r.quote["https://esempio.it/q"]["2026-11"], "quota");
            T.Uguale(f, r.Percorso, "percorso");
        }

        public static void TestQuotazioniFileRotto()
        {
            string f = Path.Combine(T.CartellaTemporanea(), "quotazioni.json");
            File.WriteAllText(f, "{rotto");
            var q = Quotazioni.Carica(f);
            T.Vero(q.prezzi != null && q.storici != null && q.cambi != null && q.quote != null, "archivio vuoto ma pronto");
            T.Uguale(0, q.prezzi.Count, "nessun prezzo");
        }

        static readonly DateTime Adesso = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        static long Ms(DateTime t) { return (long)(t - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

        static Dati ConTitolo()
        {
            var d = new Dati(); d.Completa();
            d.titoli.Add(new Titolo { id = "tit-1", sigla = "AAA", nome = "Azienda A" });
            return d;
        }

        public static void TestRichiestePrezzoVecchio()
        {
            var d = ConTitolo(); var q = new Quotazioni();
            q.prezzi["AAA"] = new PrezzoSalvato { prezzo = 100m, valuta = "EUR", data = "2026-12-12", letto = Ms(Adesso.AddHours(-5)) };
            T.Vero(Mercato.Richieste(q, d, Adesso, false).Any(r => r.tipo == "prezzo" && r.chiave == "AAA" && r.url == Mercato.UrlPrezzo("AAA")), "letto 5 ore fa: si richiede");
            q.prezzi["AAA"].letto = Ms(Adesso.AddHours(-1));
            T.Vero(!Mercato.Richieste(q, d, Adesso, false).Any(r => r.tipo == "prezzo"), "letto 1 ora fa: no");
            T.Vero(Mercato.Richieste(q, d, Adesso, true).Any(r => r.tipo == "prezzo"), "con forza: sì");
        }

        public static void TestRichiesteNienteSeNonCiSonoTitoli()
        {
            var d = new Dati(); d.Completa();
            T.Uguale(0, Mercato.Richieste(new Quotazioni(), d, Adesso, true).Count, "nessuna richiesta");
        }

        public static void TestRichiesteCambiSoloSeServono()
        {
            var d = ConTitolo(); var q = new Quotazioni();
            q.prezzi["AAA"] = new PrezzoSalvato { prezzo = 100m, valuta = "EUR", data = "2026-12-12", letto = Ms(Adesso) };
            var l = Mercato.Richieste(q, d, Adesso, false);
            T.Vero(!l.Any(r => r.tipo == "cambi" || r.tipo == "cambiMensili"), "titolo in euro: niente cambi");
            q.prezzi["AAA"].valuta = "GBp";
            l = Mercato.Richieste(q, d, Adesso, false);
            T.Vero(l.Any(r => r.tipo == "cambi" && r.url == Mercato.UrlCambi()), "cambi di oggi");
            T.Vero(l.Any(r => r.tipo == "cambiMensili" && r.chiave == "GBP"), "cambi mensili della sterlina");
        }

        public static void TestRichiestePaginaQuota()
        {
            var d = new Dati(); d.Completa();
            d.risparmi.Add(new Risparmio { id = "ris-1", nome = "Fondo", tipo = "fondo", modo = "quote", paginaQuota = "https://esempio.it/q" });
            var q = new Quotazioni();
            T.Vero(Mercato.Richieste(q, d, Adesso, false).Any(r => r.tipo == "quote" && r.url == "https://esempio.it/q"), "pagina della quota");
            q.quoteLette["https://esempio.it/q"] = Ms(Adesso.AddHours(-2));
            T.Vero(!Mercato.Richieste(q, d, Adesso, false).Any(r => r.tipo == "quote"), "letta 2 ore fa: no");
            d.risparmi[0].eliminato = true;
            T.Uguale(0, Mercato.Richieste(q, d, Adesso, true).Count, "risparmio eliminato");
        }

        public static void TestApplicaAggiornaIlPrezzo()
        {
            var q = new Quotazioni();
            var r = new List<Richiesta> { new Richiesta { url = Mercato.UrlPrezzo("AAA"), tipo = "prezzo", chiave = "AAA" } };
            int n = Mercato.Applica(q, r, new Dictionary<string, string> { { Mercato.UrlPrezzo("AAA"), RispostaPrezzo("123.45") } }, Adesso);
            T.Uguale(1, n, "una voce");
            T.Uguale(123.45m, q.prezzi["AAA"].prezzo, "prezzo");
            T.Uguale(Ms(Adesso), q.prezzi["AAA"].letto, "letto adesso");
            T.Vero(!q.prezzi["AAA"].manuale, "non a mano");
        }

        public static void TestApplicaIgnoraRisposteRotte()
        {
            var q = new Quotazioni();
            q.prezzi["AAA"] = new PrezzoSalvato { prezzo = 100m, valuta = "USD", data = "2026-12-01", letto = 5 };
            var r = new List<Richiesta> { new Richiesta { url = Mercato.UrlPrezzo("AAA"), tipo = "prezzo", chiave = "AAA" },
                new Richiesta { url = Mercato.UrlCambi(), tipo = "cambi", chiave = "" } };
            int n = Mercato.Applica(q, r, new Dictionary<string, string> { { Mercato.UrlPrezzo("AAA"), "<html>errore</html>" } }, Adesso);
            T.Uguale(0, n, "niente aggiornato");
            T.Uguale(100m, q.prezzi["AAA"].prezzo, "resta il prezzo vecchio");
            T.Uguale(5L, q.prezzi["AAA"].letto, "e la sua ora");
        }
    }
}
