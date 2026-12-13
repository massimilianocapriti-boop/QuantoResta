using System.Collections.Generic;
using System.Linq;

namespace QuantoResta.Test
{
    public static class CalcoloTest
    {
        static Dati Vuoti()
        {
            var d = new Dati(); d.versione = 1; d.dispositivo = "pc-test";
            d.Completa();
            d.categorie = Categorie.Iniziali();
            d.impostazioni = new Impostazioni { id = "impostazioni", quotaTipo = "euro" };
            return d;
        }

        static Movimento Spesa(string id, string data, long centesimi, string categoria)
        {
            return new Movimento { id = id, data = data, centesimi = centesimi, tipo = "spesa", conto = "bper", categoria = categoria };
        }

        public static void TestMovimentoUnitoEscluso()
        {
            var d = Vuoti();
            d.movimenti.Add(Spesa("a", "2026-12-02", -5000, "casa"));
            var unito = Spesa("b", "2026-12-02", -5000, "casa"); unito.unitoA = "a";
            d.movimenti.Add(unito);
            T.Uguale(5000L, Calcolo.Mese(d, "2026-12", "2026-12-08").spese, "solo una volta");
        }

        public static void TestMovimentoEliminatoEscluso()
        {
            var d = Vuoti();
            var m = Spesa("a", "2026-12-02", -5000, "casa"); m.eliminato = true;
            d.movimenti.Add(m);
            T.Uguale(0L, Calcolo.Mese(d, "2026-12", "2026-12-08").spese, "eliminato");
        }

        public static void TestRicorrenteEliminatoEscluso()
        {
            var d = Vuoti();
            d.ricorrenti.Add(new Ricorrente { id = "x", nome = "X", centesimi = 1000, frequenzaMesi = 1, inizio = "2026-12-20", eliminato = true });
            T.Uguale(0L, Calcolo.Mese(d, "2026-12", "2026-12-08").daPagare, "ricorrente eliminato");
        }

        public static void TestScadenzaPassataInRitardo()
        {
            var d = Vuoti();
            d.ricorrenti.Add(new Ricorrente { id = "x", nome = "X", centesimi = 1000, frequenzaMesi = 1, inizio = "2026-12-03" });
            var r = Calcolo.Mese(d, "2026-12", "2026-12-08");
            T.Uguale(1, r.daPagareVoci.Count, "una voce");
            T.Vero(r.daPagareVoci[0].inRitardo, "in ritardo");
            T.Uguale("X", r.daPagareVoci[0].nome, "nome");
        }

        public static void TestMenoDiDueMesiDiStoriaNessunConfronto()
        {
            var d = Vuoti();
            d.movimenti.Add(Spesa("a", "2026-11-05", -5000, "casa"));
            d.movimenti.Add(Spesa("b", "2026-12-05", -9000, "casa"));
            var c = Calcolo.Mese(d, "2026-12", "2026-12-08").categorie.Single(x => x.categoria == "casa");
            T.Uguale(null, c.solito, "solito");
            T.Uguale(null, c.variazionePercento, "variazione");
            T.Vero(!c.evidenzia, "non evidenziata");
        }

        public static void TestSpesaSenzaCategoriaDaSistemare()
        {
            var d = Vuoti();
            d.movimenti.Add(Spesa("a", "2026-12-02", -5000, null));
            var c = Calcolo.Mese(d, "2026-12", "2026-12-08").categorie;
            T.Uguale("Da sistemare", c.Single(x => x.categoria == "senza-categoria").nome, "nome");
        }

        public static void TestPrelievoNonAssegnatoResaDaDividere()
        {
            var d = Vuoti();
            d.movimenti.Add(new Movimento { id = "p", data = "2026-12-02", centesimi = -10000, tipo = "carico", portafoglio = "contanti", conto = "bper" });
            d.movimenti.Add(new Movimento { id = "c", data = "2026-12-04", centesimi = -2500, tipo = "portafoglio", portafoglio = "contanti", conto = "contanti", categoria = "ristoranti" });
            var r = Calcolo.Mese(d, "2026-12", "2026-12-08");
            T.Uguale(10000L, r.spese, "il prelievo conta per intero");
            T.Uguale(7500L, r.categorie.Single(x => x.categoria == "contanti-da-dividere").speso, "da dividere");
            T.Uguale(2500L, r.categorie.Single(x => x.categoria == "ristoranti").speso, "ristoranti");
        }

        public static void TestAnnoRisparmioVero()
        {
            var d = Vuoti();
            d.impostazioni.quotaCentesimi = 30000;
            d.movimenti.Add(new Movimento { id = "s", data = "2026-11-30", centesimi = 200000, tipo = "stipendio", conto = "bper", meseAssegnato = "2026-12", chiave = "2026-11 Novembre.pdf" });
            d.movimenti.Add(Spesa("a", "2026-12-05", -150000, "casa"));
            var anno = Calcolo.Anno(d, 2026, "2027-01-05");
            T.Uguale(12, anno.Count, "dodici mesi");
            var dic = anno[11];
            T.Uguale("2026-12", dic.mese, "dicembre");
            T.Uguale("chiuso", dic.stato, "dicembre chiuso");
            T.Uguale(50000L, dic.risparmioVero, "risparmio vero");
            T.Uguale(30000L, dic.quota, "quota");
        }

        // Revisione finale I3: il risparmio vero si conta solo a mese chiuso e dai mesi in cui si segnano le spese.
        public static void TestAnnoSoloMesiChiusiESeguiti()
        {
            var d = Vuoti();
            foreach (var m in new[] { "01", "02", "03", "10", "11", "12" })
                d.movimenti.Add(new Movimento { id = "s" + m, data = "2026-" + m + "-02", centesimi = 200000, tipo = "stipendio", conto = "bper", meseAssegnato = "2026-" + m, chiave = m + ".pdf" });
            d.movimenti.Add(Spesa("a", "2026-11-05", -150000, "casa"));
            d.movimenti.Add(Spesa("b", "2026-12-03", -20000, "casa"));
            var anno = Calcolo.Anno(d, 2026, "2026-12-08");
            T.Uguale("chiuso", anno[0].stato, "gennaio chiuso");
            T.Uguale(false, anno[0].seguito, "gennaio: spese non ancora segnate");
            T.Uguale(null, anno[0].risparmioVero, "gennaio senza risparmio inventato");
            T.Uguale(true, anno[3].entrateStimate, "aprile senza busta: stima");
            T.Uguale(null, anno[3].risparmioVero, "aprile senza risparmio");
            T.Uguale(true, anno[10].seguito, "novembre seguito");
            T.Uguale(50000L, anno[10].risparmioVero, "novembre: risparmio vero");
            T.Uguale("in-corso", anno[11].stato, "dicembre in corso");
            T.Uguale(null, anno[11].risparmioVero, "dicembre non ancora chiuso");
            var dopo = Calcolo.Anno(d, 2027, "2026-12-08");
            T.Uguale("futuro", dopo[0].stato, "gennaio 2027 futuro");
            T.Uguale(null, dopo[0].risparmioVero, "futuro senza risparmio");
        }

        // Spese fisse (progetto 2026-12-10): una spesa senza categoria e non collegata è di tutti i giorni.
        public static void TestFissaSenzaCategoriaResta()
        {
            var d = Vuoti();
            d.movimenti.Add(Spesa("a", "2026-12-02", -5000, null));
            var r = Calcolo.Mese(d, "2026-12", "2026-12-08");
            T.Uguale(0L, r.speseFisse, "niente fisse");
            T.Uguale(5000L, r.speseVariabili, "di tutti i giorni");
            T.Uguale(false, r.categorie.Single(x => x.categoria == "senza-categoria").fissa, "da sistemare non è fissa");
        }

        // Nel totale una spesa in contanti conta solo per la parte oltre i prelievi: è quella parte a essere fissa.
        public static void TestContantiFissiOltreIPrelievi()
        {
            var d = Vuoti();
            d.movimenti.Add(new Movimento { id = "p", data = "2026-12-02", centesimi = -5000, tipo = "carico", portafoglio = "contanti", conto = "bper" });
            d.movimenti.Add(new Movimento { id = "b", data = "2026-12-04", centesimi = -8000, tipo = "portafoglio", portafoglio = "contanti", conto = "contanti", categoria = "bollette" });
            var r = Calcolo.Mese(d, "2026-12", "2026-12-08");
            T.Uguale(8000L, r.spese, "prelievo più la parte scoperta");
            T.Uguale(3000L, r.speseFisse, "fissa la parte oltre il prelievo");
            T.Uguale(5000L, r.speseVariabili, "il prelievo resta di tutti i giorni");
            var b = r.categorie.Single(x => x.categoria == "bollette");
            T.Uguale(true, b.fissa, "bollette fisse");
            T.Uguale(8000L, b.speso, "nelle categorie la bolletta intera");
        }

        public static void TestAnnoSpeseFisse()
        {
            var d = Vuoti();
            d.movimenti.Add(Spesa("a", "2026-12-02", -5000, "bollette"));
            d.movimenti.Add(Spesa("b", "2026-12-03", -2000, "ristoranti"));
            var anno = Calcolo.Anno(d, 2026, "2026-12-08");
            T.Uguale(5000L, anno[11].speseFisse, "dicembre: fisse");
            T.Uguale(7000L, anno[11].spese, "dicembre: tutte");
        }
    }
}
