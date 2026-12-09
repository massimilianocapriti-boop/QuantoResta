using System.Collections.Generic;
using System.Linq;

namespace QuantoResta.Test
{
    public static class RicorrentiTest
    {
        static Ricorrente Mensile(string id, string inizio)
        {
            var r = new Ricorrente();
            r.id = id; r.nome = id; r.categoria = "bollette"; r.centesimi = 10000;
            r.frequenzaMesi = 1; r.inizio = inizio; r.testo = "";
            return r;
        }

        static Movimento Spesa(string id, string data, long centesimi, string descrizione)
        {
            var m = new Movimento();
            m.id = id; m.data = data; m.centesimi = centesimi; m.descrizione = descrizione;
            m.tipo = "spesa"; m.conto = "bper"; m.fonte = "bper";
            return m;
        }

        static Dati DatiCon(List<Ricorrente> ricorrenti, List<Movimento> movimenti)
        {
            var d = new Dati(); d.versione = 1; d.dispositivo = "pc-test";
            d.Completa();
            d.ricorrenti = ricorrenti; d.movimenti = movimenti;
            return d;
        }

        public static void TestScadenzaDel31NeiMesiCorti()
        {
            var r = Mensile("rata", "2027-01-31");
            T.Uguale(new List<string> { "2027-02-28" }, Ricorrenti.Scadenze(r, "2027-02"), "febbraio");
            T.Uguale(new List<string> { "2027-03-31" }, Ricorrenti.Scadenze(r, "2027-03"), "marzo");
            T.Uguale(new List<string>(), Ricorrenti.Scadenze(r, "2026-12"), "prima dell'inizio");
        }

        public static void TestBimestrale()
        {
            var r = Mensile("acqua", "2026-11-15"); r.frequenzaMesi = 2;
            T.Uguale(new List<string>(), Ricorrenti.Scadenze(r, "2026-12"), "dicembre");
            T.Uguale(new List<string> { "2027-01-15" }, Ricorrenti.Scadenze(r, "2027-01"), "gennaio");
        }

        public static void TestNumeroDiRate()
        {
            var r = Mensile("paga-in-3", "2026-12-05"); r.rate = 3;
            T.Uguale(new List<string> { "2027-02-05" }, Ricorrenti.Scadenze(r, "2027-02"), "terza rata");
            T.Uguale(new List<string>(), Ricorrenti.Scadenze(r, "2027-03"), "dopo l'ultima rata");
        }

        public static void TestDataDiFine()
        {
            var r = Mensile("palestra", "2026-10-10"); r.fine = "2026-12-31";
            T.Uguale(new List<string> { "2026-12-10" }, Ricorrenti.Scadenze(r, "2026-12"), "ultimo mese");
            T.Uguale(new List<string>(), Ricorrenti.Scadenze(r, "2027-01"), "dopo la fine");
        }

        public static void TestImportoPrevistoVariabile()
        {
            var r = Mensile("luce", "2026-08-20"); r.variabile = true;
            var mov = new List<Movimento>();
            string[] date = { "2026-08-20", "2026-09-20", "2026-10-20", "2026-11-20" };
            long[] importi = { -9000, -11000, -10000, -30000 };
            for (int i = 0; i < 4; i++)
            {
                var m = Spesa("m" + i, date[i], importi[i], "ENEL"); m.ricorrente = "luce"; m.scadenza = date[i];
                mov.Add(m);
            }
            T.Uguale(17000L, Ricorrenti.ImportoPrevisto(r, mov), "media degli ultimi 3");
            r.variabile = false;
            T.Uguale(10000L, Ricorrenti.ImportoPrevisto(r, mov), "fisso");
        }

        public static void TestImportoPrevistoSenzaPagamenti()
        {
            var r = Mensile("luce", "2026-08-20"); r.variabile = true;
            T.Uguale(10000L, Ricorrenti.ImportoPrevisto(r, new List<Movimento>()), "senza pagamenti");
        }

        static Ricorrente Luce()
        {
            var r = Mensile("luce", "2026-11-20");
            r.testo = "ENEL"; r.tolleranzaPercento = 20; r.centesimi = 10000;
            return r;
        }

        public static void TestRiconosciEntroTolleranza()
        {
            var d = DatiCon(new List<Ricorrente> { Luce() }, new List<Movimento>());
            var a = Ricorrenti.Riconosci(Spesa("x", "2026-12-18", -11500, "SDD ENEL ENERGIA"), d);
            T.Vero(a != null, "abbinato");
            T.Uguale("luce", a.ricorrente, "ricorrente");
            T.Uguale("2026-12-20", a.scadenza, "scadenza");
        }

        public static void TestRiconosciFuoriTolleranza()
        {
            var d = DatiCon(new List<Ricorrente> { Luce() }, new List<Movimento>());
            T.Vero(Ricorrenti.Riconosci(Spesa("x", "2026-12-18", -13000, "SDD ENEL ENERGIA"), d) == null, "fuori tolleranza");
        }

        public static void TestRiconosciNonUsaScadenzaPagata()
        {
            var pagata = Spesa("p", "2026-12-19", -10000, "SDD ENEL ENERGIA");
            pagata.ricorrente = "luce"; pagata.scadenza = "2026-12-20";
            var d = DatiCon(new List<Ricorrente> { Luce() }, new List<Movimento> { pagata });
            T.Vero(Ricorrenti.Riconosci(Spesa("x", "2026-12-18", -10000, "SDD ENEL ENERGIA"), d) == null, "scadenza già pagata");
        }

        public static void TestRiconosciScegliScadenzaPiuVicina()
        {
            var d = DatiCon(new List<Ricorrente> { Luce() }, new List<Movimento>());
            var a = Ricorrenti.Riconosci(Spesa("x", "2026-11-24", -10000, "ENEL"), d);
            T.Uguale("2026-11-20", a.scadenza, "novembre, non dicembre");
        }

        public static void TestRiconosciIgnoraEntrateEGiaCollegati()
        {
            var d = DatiCon(new List<Ricorrente> { Luce() }, new List<Movimento>());
            var entrata = Spesa("x", "2026-12-18", 10000, "ENEL RIMBORSO");
            T.Vero(Ricorrenti.Riconosci(entrata, d) == null, "importo positivo");
            var collegato = Spesa("y", "2026-12-18", -10000, "ENEL"); collegato.ricorrente = "altro";
            T.Vero(Ricorrenti.Riconosci(collegato, d) == null, "già collegato");
        }

        public static void TestProssimaScadenza()
        {
            var r = Luce();
            var pagata = Spesa("p", "2026-11-20", -10000, "ENEL"); pagata.ricorrente = "luce"; pagata.scadenza = "2026-11-20";
            T.Uguale("2026-12-20", Ricorrenti.ProssimaScadenza(r, new List<Movimento> { pagata }, "2026-11-25"), "dopo quella pagata");
            T.Uguale("2026-11-20", Ricorrenti.ProssimaScadenza(r, new List<Movimento>(), "2026-11-25"), "in ritardo da 5 giorni");
            var finita = Luce(); finita.rate = 1;
            T.Uguale(null, Ricorrenti.ProssimaScadenza(finita, new List<Movimento> { pagata }, "2026-11-25"), "finita");
        }

        public static void TestSuggerimentoMensile()
        {
            var mov = new List<Movimento>
            {
                Spesa("a", "2026-09-03", -1399, "NETFLIX.COM"),
                Spesa("b", "2026-10-03", -1399, "NETFLIX.COM"),
                Spesa("c", "2026-11-04", -1399, "NETFLIX.COM"),
            };
            var s = Ricorrenti.Suggerimenti(DatiCon(new List<Ricorrente>(), mov));
            T.Uguale(1, s.Count, "un suggerimento");
            T.Uguale("NETFLIX COM", s[0].testo, "testo");
            T.Uguale("2026-11-04", s[0].inizio, "inizio = ultima data");
            T.Uguale(1399L, s[0].centesimi, "importo");
            T.Uguale(1, s[0].frequenzaMesi, "mensile");
        }

        public static void TestNessunSuggerimentoSeIrregolare()
        {
            var mov = new List<Movimento>
            {
                Spesa("a", "2026-09-03", -1399, "NETFLIX.COM"),
                Spesa("b", "2026-09-20", -1399, "NETFLIX.COM"),
                Spesa("c", "2026-10-03", -1399, "NETFLIX.COM"),
            };
            T.Uguale(0, Ricorrenti.Suggerimenti(DatiCon(new List<Ricorrente>(), mov)).Count, "irregolare");
        }

        public static void TestNessunSuggerimentoSeGiaRicorrente()
        {
            var mov = new List<Movimento>
            {
                Spesa("a", "2026-09-03", -1399, "NETFLIX.COM"),
                Spesa("b", "2026-10-03", -1399, "NETFLIX.COM"),
                Spesa("c", "2026-11-04", -1399, "NETFLIX.COM"),
            };
            var r = Mensile("netflix", "2026-09-03"); r.testo = "NETFLIX";
            T.Uguale(0, Ricorrenti.Suggerimenti(DatiCon(new List<Ricorrente> { r }, mov)).Count, "già presente");
        }
    }
}
