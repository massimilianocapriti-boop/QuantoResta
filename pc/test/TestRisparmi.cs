using System.Collections.Generic;
using System.Linq;

namespace QuantoResta.Test
{
    public static class RisparmiTest
    {
        static Dati Nuovi() { var d = new Dati(); d.Completa(); return d; }

        static Risparmio Fondo(Dati d, string modo)
        {
            var r = new Risparmio { id = "ris-1", nome = "Fondo", tipo = "fondo", modo = modo, testoBusta = "FONDO PROVA" };
            d.risparmi.Add(r);
            return r;
        }

        static void Valore(Dati d, string data, long? valore, long? versato, decimal? quote = null)
        {
            d.valoriRisparmio.Add(new ValoreRisparmio { id = "vr-" + data, risparmio = "ris-1", data = data, valore = valore, versato = versato, quote = quote });
        }

        static void Contributo(Dati d, string mese, long totale, long azienda = 5000)
        {
            d.contributiBusta.Add(new ContributoBusta { id = "cb-" + mese, risparmio = "ris-1", mese = mese, busta = mese + ".pdf", lavoratore = totale - azienda - 15000, azienda = azienda, tfr = 15000 });
        }

        public static void TestVersatoConBaseEContributi()
        {
            var d = Nuovi(); var r = Fondo(d, "valore");
            Valore(d, "2026-06-30", 1000000, 1000000);
            Contributo(d, "2026-07", 30000); Contributo(d, "2026-08", 30000);
            T.Uguale(1060000L, Risparmi.VersatoAl(d, r, "2026-08-31"), "fino a fine agosto");
            T.Uguale(1000000L, Risparmi.VersatoAl(d, r, "2026-07-15"), "il contributo di luglio conta dal 31");
        }

        public static void TestSenzaTestoInBustaIContributiNonContano()
        {
            var d = Nuovi(); var r = Fondo(d, "valore");
            Valore(d, "2026-06-30", 1000000, 1000000);
            Contributo(d, "2026-07", 30000, 0);
            r.testoBusta = null;
            T.Uguale(1000000L, Risparmi.VersatoAl(d, r, "2026-08-31"), "tolto il testo in busta, i contributi letti prima non contano");
            var x = Risparmi.Calcola(d, r, "2026-08-20", null);
            T.Uguale(0L, x.versatoAnno, "né nel versato dell'anno");
            T.Vero(!x.senzaAzienda, "né nell'avviso sulla quota dell'azienda");
            r.testoBusta = "FONDO PROVA";
            T.Uguale(1030000L, Risparmi.VersatoAl(d, r, "2026-08-31"), "rimesso il testo, tornano");
        }

        public static void TestUnNuovoVersatoScrittoRiparte()
        {
            var d = Nuovi(); var r = Fondo(d, "valore");
            Valore(d, "2026-06-30", 1000000, 1000000);
            Contributo(d, "2026-07", 30000); Contributo(d, "2026-08", 30000);
            Valore(d, "2026-08-15", 1070000, 1050000);
            T.Uguale(1080000L, Risparmi.VersatoAl(d, r, "2026-08-31"), "riparte dal versato scritto il 15 agosto");
        }

        public static void TestGuadagnoAllaDataDelValore()
        {
            var d = Nuovi(); var r = Fondo(d, "valore");
            Valore(d, "2026-06-30", 1000000, 1000000);
            Valore(d, "2026-07-31", 1100000, null);
            Contributo(d, "2026-07", 30000); Contributo(d, "2026-08", 30000);
            var x = Risparmi.Calcola(d, r, "2026-09-10", null);
            T.Uguale(1100000L, x.valore, "valore");
            T.Uguale("2026-07-31", x.dataValore, "data del valore");
            T.Uguale(1030000L, x.versatoAllaData, "versato alla data del valore");
            T.Uguale(70000L, x.guadagno, "guadagno");
            T.Vero(x.percento.HasValue && System.Math.Abs(x.percento.Value - 6.796) < 0.001, "percento " + x.percento);
            T.Uguale(1060000L, x.versatoOggi, "versato oggi");
            T.Uguale(2, x.puntiValore.Count, "due valori");
            T.Uguale(4, x.puntiVersato.Count, "da giugno a settembre");
            T.Uguale("2026-09-10", x.puntiVersato.Last().data, "ultimo punto a oggi");
            T.Uguale(1060000L, x.puntiVersato.Last().centesimi, "ultimo punto = versato oggi");
        }

        public static void TestMovimentoSpostamentoContaComeVersamento()
        {
            var d = Nuovi(); var r = Fondo(d, "valore");
            Valore(d, "2026-06-30", 1000000, 1000000);
            var m = new Movimento { id = "m1", data = "2026-09-01", centesimi = -20000, tipo = "spostamento", conto = "bper", fonte = "bper", risparmio = "ris-1" };
            d.movimenti.Add(m);
            T.Uguale(1020000L, Risparmi.VersatoAl(d, r, "2026-09-30"), "versamento dal conto");
            m.eliminato = true;
            T.Uguale(1000000L, Risparmi.VersatoAl(d, r, "2026-09-30"), "movimento eliminato");
        }

        public static void TestVersatoAnno()
        {
            var d = Nuovi(); var r = Fondo(d, "valore");
            Valore(d, "2025-11-30", 500000, 500000);
            Contributo(d, "2025-12", 30000); Contributo(d, "2026-01", 30000);
            var x = Risparmi.Calcola(d, r, "2026-01-20", null);
            T.Uguale(30000L, x.versatoAnno, "solo gennaio");
            T.Uguale(560000L, x.versatoOggi, "la busta di gennaio è già arrivata");
        }

        public static void TestQuoteStimate()
        {
            var d = Nuovi(); var r = Fondo(d, "quote");
            Valore(d, "2026-06-30", null, 95000, 100m);
            Contributo(d, "2026-07", 30000);
            var q = new Dictionary<string, decimal> { { "2026-07", 10.00m }, { "2026-08", 10.50m } };
            var x = Risparmi.Calcola(d, r, "2026-09-05", q);
            T.Uguale(130m, x.quote, "quote stimate");
            T.Vero(x.quoteStimate, "segnate come stimate");
            T.Uguale(136500L, x.valore, "130 × 10,50");
            T.Uguale("2026-08-31", x.dataValore, "fine dell'ultimo mese pubblicato");
            T.Uguale("2026-08", x.meseQuota, "mese della quota");
            T.Uguale(10.50m, x.valoreQuota, "valore della quota");
            T.Uguale(11500L, x.guadagno, "guadagno");
        }

        public static void TestQuoteConMeseNonPubblicato()
        {
            var d = Nuovi(); var r = Fondo(d, "quote");
            Valore(d, "2026-06-30", null, 95000, 100m);
            Contributo(d, "2026-09", 31500);
            var q = new Dictionary<string, decimal> { { "2026-07", 10.00m }, { "2026-08", 10.50m } };
            var x = Risparmi.Calcola(d, r, "2026-10-05", q);
            T.Uguale(130m, x.quote, "settembre comprato al valore di agosto");
            T.Uguale("2026-08", x.meseQuota, "ultimo mese pubblicato");
            T.Uguale(105000L, x.valore, "a fine agosto le quote erano 100");
        }

        public static void TestQuoteSenzaValori()
        {
            var d = Nuovi(); var r = Fondo(d, "quote");
            Valore(d, "2026-06-30", null, 95000, 100m);
            Contributo(d, "2026-07", 30000);
            var x = Risparmi.Calcola(d, r, "2026-09-05", new Dictionary<string, decimal>());
            T.Vero(x.valore == null, "nessun valore senza quote pubblicate");
            T.Uguale(125000L, x.versatoOggi, "il versato c'è lo stesso");
        }

        // ---------- conti deposito con l'interesse annuo ----------

        static Risparmio Conto(Dati d, decimal? tasso)
        {
            var r = new Risparmio { id = "ris-1", nome = "Libretto", tipo = "conto", modo = "valore", tasso = tasso };
            d.risparmi.Add(r);
            return r;
        }

        static void Spostamento(Dati d, string data, long centesimi)
        {
            d.movimenti.Add(new Movimento { id = "m-" + data, data = data, centesimi = centesimi, tipo = "spostamento", conto = "bper", fonte = "manuale", risparmio = "ris-1" });
        }

        public static void TestContoCresceOgniGiorno()
        {
            var d = Nuovi(); var r = Conto(d, 3m);
            Valore(d, "2026-01-01", 1000000, 1000000);
            var x = Risparmi.Calcola(d, r, "2027-01-01", null);
            T.Uguale(1022200L, x.valore, "un anno al 3%, tolto il 26%");
            T.Uguale("2027-01-01", x.dataValore, "la stima è di oggi");
            T.Vero(x.stimato, "segnato come stimato");
            T.Uguale(1000000L, x.saldoBanca, "ultimo saldo copiato");
            T.Uguale("2026-01-01", x.dataSaldoBanca, "data dell'ultimo saldo copiato");
            T.Uguale(1000000L, x.versatoAllaData, "versato");
            T.Uguale(22200L, x.guadagno, "interessi");
            T.Uguale(3m, x.tasso, "tasso nel risultato");
            T.Uguale(22693L, x.interesseAnno, "circa un anno di interessi netti sul saldo stimato");
            T.Uguale("2027-01-01", x.puntiValore.Last().data, "il grafico arriva a oggi");
            T.Uguale(1022200L, x.puntiValore.Last().centesimi, "con la stima");
        }

        public static void TestContoCresceConIMovimenti()
        {
            var d = Nuovi(); var r = Conto(d, 2m);
            Valore(d, "2026-01-01", 1000000, 1000000);
            Spostamento(d, "2026-07-02", -500000);
            Spostamento(d, "2027-02-01", -100000);
            var x = Risparmi.Calcola(d, r, "2027-01-01", null);
            T.Uguale(1518510L, x.valore, "10.000 per un anno e 5.000 per 183 giorni, il movimento futuro non conta");
            T.Uguale(1500000L, x.versatoAllaData, "versato a oggi");
            T.Uguale(18510L, x.guadagno, "interessi");
        }

        public static void TestContoSottoZeroNonFrutta()
        {
            var d = Nuovi(); var r = Conto(d, 3m);
            Valore(d, "2026-01-01", 100000, 100000);
            Spostamento(d, "2026-07-02", 150000);
            var x = Risparmi.Calcola(d, r, "2027-01-01", null);
            T.Uguale(-48893L, x.valore, "sotto zero niente interessi negativi");
        }

        public static void TestContoSenzaTassoNonCresce()
        {
            var d = Nuovi(); var r = Conto(d, null);
            Valore(d, "2026-01-01", 1000000, 1000000);
            var x = Risparmi.Calcola(d, r, "2027-01-01", null);
            T.Uguale(1000000L, x.valore, "senza tasso resta il saldo copiato");
            T.Uguale("2026-01-01", x.dataValore, "con la sua data");
            T.Vero(!x.stimato, "non stimato");
            T.Vero(x.interesseAnno == null, "niente interesse annuo");
            r.tasso = 3m;
            Valore(d, "2027-01-01", 1010000, null);
            x = Risparmi.Calcola(d, r, "2027-01-01", null);
            T.Uguale(1010000L, x.valore, "saldo copiato oggi: niente da stimare");
            T.Vero(!x.stimato, "non stimato");
        }
    }
}
