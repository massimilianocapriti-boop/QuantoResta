using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QuantoResta.Test
{
    public static class SpostamentiFissiTest
    {
        const long Ms = 1797000000000;

        static Archivio Nuovo()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            return a;
        }

        /// <summary>Versamento mensile inventato: 123,45 € dal conto BPER al "Fondo di prova".</summary>
        static SpostamentoFisso Fondo(string inizio)
        {
            var f = new SpostamentoFisso();
            f.id = "sf-prova"; f.frequenzaMesi = 1; f.inizio = inizio;
            f.modello = new Movimento();
            f.modello.tipo = "spostamento"; f.modello.conto = "bper"; f.modello.centesimi = -12345;
            f.modello.risparmio = "r-prova"; f.modello.descrizione = "Messo da parte · Fondo di prova";
            return f;
        }

        static List<Movimento> Creati(Archivio a, bool ancheEliminati)
        {
            return a.Dati.movimenti.Where(m => m.spostamentoFisso == "sf-prova" && (ancheEliminati || !m.eliminato))
                .OrderBy(m => m.data, System.StringComparer.Ordinal).ToList();
        }

        public static void TestDateDel31NeiMesiCorti()
        {
            var f = Fondo("2027-01-31");
            T.Uguale(new List<string> { "2027-02-28" }, SpostamentiFissi.Date(f, "2027-02"), "febbraio");
            T.Uguale(new List<string> { "2027-03-31" }, SpostamentiFissi.Date(f, "2027-03"), "marzo");
            T.Uguale(new List<string>(), SpostamentiFissi.Date(f, "2026-12"), "prima dell'inizio");
        }

        public static void TestGeneraSegnaLeDateFinoAOggi()
        {
            var a = Nuovo();
            a.Salva(Fondo("2027-01-05"), Ms);
            T.Uguale(3, SpostamentiFissi.Genera(a, "2027-03-10", Ms), "segnati");
            var l = Creati(a, false);
            T.Uguale(new List<string> { "2027-01-05", "2027-02-05", "2027-03-05" }, l.Select(m => m.data).ToList(), "date");
            foreach (var m in l)
            {
                T.Uguale("fisso", m.fonte, "fonte");
                T.Uguale(m.data, m.dataPrevista, "data prevista");
                T.Uguale(-12345L, m.centesimi, "importo");
                T.Uguale("spostamento", m.tipo, "tipo");
                T.Uguale("bper", m.conto, "conto");
                T.Uguale("r-prova", m.risparmio, "risparmio");
                T.Uguale("Messo da parte · Fondo di prova", m.descrizione, "descrizione");
                T.Vero(!m.provvisorio, "non provvisorio");
                T.Vero(m.id.StartsWith("m-"), "id");
            }
            T.Uguale(0, SpostamentiFissi.Genera(a, "2027-03-10", Ms), "secondo giro");
            T.Uguale("2027-04-05", SpostamentiFissi.Prossima(a.Dati.spostamentiFissi[0], a.Dati.movimenti), "prossima");
        }

        public static void TestEliminatoNonTorna()
        {
            var a = Nuovo();
            a.Salva(Fondo("2027-01-05"), Ms);
            SpostamentiFissi.Genera(a, "2027-02-10", Ms);
            var feb = Creati(a, false).First(m => m.data == "2027-02-05");
            a.Elimina("movimenti", feb.id, Ms);
            T.Uguale(0, SpostamentiFissi.Genera(a, "2027-02-10", Ms), "non ricrea");
            T.Uguale(1, Creati(a, false).Count, "resta solo gennaio");
            T.Vero(a.Dati.movimenti.First(m => m.id == feb.id).eliminato, "febbraio resta eliminato");
        }

        public static void TestCambioDiCalendarioSenzaDoppioni()
        {
            var a = Nuovo();
            a.Salva(Fondo("2027-01-05"), Ms);
            SpostamentiFissi.Genera(a, "2027-02-20", Ms);
            var f = Fondo("2027-01-10");
            a.Salva(f, Ms);
            T.Uguale(1, SpostamentiFissi.Genera(a, "2027-03-15", Ms), "solo marzo");
            T.Uguale(new List<string> { "2027-01-05", "2027-02-05", "2027-03-10" },
                Creati(a, false).Select(m => m.data).ToList(), "niente 2027-02-10");
        }

        public static void TestFineEFermato()
        {
            var a = Nuovo();
            var f = Fondo("2027-01-05"); f.fine = "2027-02-01";
            a.Salva(f, Ms);
            T.Uguale(1, SpostamentiFissi.Genera(a, "2027-06-01", Ms), "solo gennaio");
            T.Uguale(null, SpostamentiFissi.Prossima(f, a.Dati.movimenti), "finito");

            var b = Nuovo();
            var g = Fondo("2027-01-05"); g.eliminato = true;
            b.Salva(g, Ms);
            T.Uguale(0, SpostamentiFissi.Genera(b, "2027-06-01", Ms), "fermato");
            T.Uguale(0, b.Dati.movimenti.Count, "nessun movimento");
        }

        public static void TestDaSpostare()
        {
            var a = Nuovo();
            a.Salva(Fondo("2027-01-05"), Ms);
            SpostamentiFissi.Genera(a, "2027-01-10", Ms);
            T.Uguale(0L, SpostamentiFissi.DaSpostare(a.Dati, "2027-01"), "gennaio già segnato");
            T.Uguale(12345L, SpostamentiFissi.DaSpostare(a.Dati, "2027-02"), "febbraio da spostare");

            var giro = new SpostamentoFisso();
            giro.id = "sf-giro"; giro.frequenzaMesi = 1; giro.inizio = "2027-01-20";
            giro.modello = new Movimento();
            giro.modello.tipo = "giroconto"; giro.modello.conto = "bper"; giro.modello.altroConto = "revolut";
            giro.modello.centesimi = -5000; giro.modello.descrizione = "Conto BPER → Revolut";
            a.Salva(giro, Ms);
            var spento = Fondo("2027-02-01"); spento.id = "sf-spento"; spento.eliminato = true;
            a.Salva(spento, Ms);
            T.Uguale(12345L, SpostamentiFissi.DaSpostare(a.Dati, "2027-02"), "giroconto e fermato non contano");
        }

        /// <summary>Febbraio 2027 con 2.000,00 € di entrate inventate e il versamento fisso del 5.</summary>
        static Archivio FebbraioConFondo()
        {
            var a = Nuovo();
            a.Salva(new Movimento { id = "e1", data = "2027-02-01", centesimi = 200000, tipo = "entrata", conto = "bper", fonte = "manuale" }, Ms);
            a.Salva(Fondo("2027-02-05"), Ms);
            return a;
        }

        public static void TestTiRestanoContaIlVersamentoDalPrimoDelMese()
        {
            var a = FebbraioConFondo();
            var r = Calcolo.Mese(a.Dati, "2027-02", "2027-02-01");
            T.Uguale(12345L, r.daSpostare, "da spostare");
            T.Uguale(12345L, r.messiDaParte, "messi da parte");
            T.Uguale(187655L, r.tiRestano, "ti restano");
        }

        public static void TestNessunDoppioDopoLoSpostamento()
        {
            var a = FebbraioConFondo();
            SpostamentiFissi.Genera(a, "2027-02-06", Ms);
            var r = Calcolo.Mese(a.Dati, "2027-02", "2027-02-06");
            T.Uguale(0L, r.daSpostare, "già spostato");
            T.Uguale(12345L, r.messiDaParte, "messi da parte una volta sola");
            T.Uguale(187655L, r.tiRestano, "ti restano");
        }

        public static void TestQuotaENonSomma()
        {
            var a = FebbraioConFondo();
            if (a.Dati.impostazioni == null) a.Dati.impostazioni = new Impostazioni();
            a.Dati.impostazioni.quotaTipo = "euro";
            a.Dati.impostazioni.quotaCentesimi = 30000;
            var r = Calcolo.Mese(a.Dati, "2027-02", "2027-02-01");
            T.Uguale(30000L, r.messiDaParte, "il più alto tra quota e versamenti, non la somma");
        }

        /// <summary>Revisione finale (18/12/2026): con il risparmio eliminato i versamenti non si segnano
        /// più e non contano in "Ti restano"; se il risparmio torna, ripartono.</summary>
        public static void TestRisparmioEliminatoFermaIVersamenti()
        {
            var a = Nuovo();
            a.Salva(new Risparmio { id = "r-prova", nome = "Fondo di prova", tipo = "fondo" }, Ms);
            a.Salva(Fondo("2027-01-05"), Ms);
            a.Elimina("risparmi", "r-prova", Ms);
            T.Uguale(0, SpostamentiFissi.Genera(a, "2027-03-10", Ms), "niente verso un risparmio eliminato");
            T.Uguale(0L, SpostamentiFissi.DaSpostare(a.Dati, "2027-04"), "niente da spostare");
            a.Ripristina("risparmi", "r-prova", Ms);
            T.Uguale(3, SpostamentiFissi.Genera(a, "2027-03-10", Ms), "risparmio ripristinato: ripartono");
        }
    }
}
