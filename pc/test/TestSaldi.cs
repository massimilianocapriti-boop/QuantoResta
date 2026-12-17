// Saldi dei conti (spec saldi-conti): somma degli effetti dei movimenti dal giorno di partenza.
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta.Test
{
    public static class SaldiTest
    {
        static int n;

        static Movimento M(string data, string tipo, string conto, long c)
        {
            return new Movimento { id = "m" + (++n), data = data, tipo = tipo, conto = conto, centesimi = c, fonte = "manuale" };
        }

        static Dati Dati(params Movimento[] movimenti)
        {
            var d = new Dati { versione = 1, dispositivo = "prova" };
            d.Completa();
            d.movimenti.AddRange(movimenti);
            return d;
        }

        static SaldoConto Riga(RisultatoSaldi r, string conto) { return r.conti.First(c => c.conto == conto); }

        public static void TestContoSenzaPartenzaNonESeguito()
        {
            var d = Dati(M("2027-01-02", "spesa", "bper", -500));
            T.Vero(Saldi.Saldo(d, "bper", "2027-01-05") == null, "senza partenza il saldo è null");
            var r = Saldi.Elenco(d, "2027-01-05");
            T.Uguale(7, r.conti.Count, "sette conti");
            T.Uguale("bper,revolut,nexi,bpercredito,paypal,satispay,contanti", string.Join(",", r.conti.Select(c => c.conto)), "ordine dei conti");
            // Revolut (18/12/2026): il conto principale per pagare con la carta, separato dal conto deposito.
            T.Uguale("Revolut", Riga(r, "revolut").nome, "nome di Revolut");
            T.Uguale("conto", Riga(r, "revolut").tipo, "Revolut è un conto");
            T.Vero(!Riga(r, "revolut").seguito, "Revolut non seguito");
            T.Vero(!Riga(r, "bper").seguito, "bper non seguito");
            T.Uguale(0L, r.totale, "totale");
            T.Vero(!r.qualcunoSeguito, "nessun conto seguito");
            T.Uguale("Conto BPER", Riga(r, "bper").nome, "nome");
            T.Uguale("carta", Riga(r, "nexi").tipo, "tipo della carta");
            T.Uguale("portafoglio", Riga(r, "contanti").tipo, "tipo dei contanti");
        }

        public static void TestEffettiDiOgniTipo()
        {
            var carico = M("2027-01-03", "carico", "bper", -5000); carico.portafoglio = "contanti";
            var spesaContanti = M("2027-01-03", "portafoglio", "contanti", -1200); spesaContanti.portafoglio = "contanti";
            var giro = M("2027-01-04", "giroconto", "bper", -20000); giro.altroConto = "nexi";
            var d = Dati(
                M("2027-01-01", "allineamento", "bper", 100000),
                M("2027-01-01", "allineamento", "nexi", -20000),
                M("2027-01-01", "allineamento", "contanti", 5000),
                M("2027-01-02", "spesa", "bper", -1250),
                M("2027-01-02", "entrata", "bper", 3000),
                M("2027-01-02", "stipendio", "bper", 250000),
                M("2027-01-02", "spostamento", "bper", -10000),
                carico, spesaContanti, giro,
                M("2027-01-04", "spesa", "nexi", -4500));
            var r = Saldi.Elenco(d, "2027-01-05");
            T.Uguale(316750L, Riga(r, "bper").centesimi, "bper");
            T.Uguale(-4500L, Riga(r, "nexi").centesimi, "nexi");
            T.Uguale(8800L, Riga(r, "contanti").centesimi, "contanti");
            T.Uguale(321050L, r.totale, "totale dei seguiti");
            T.Vero(r.qualcunoSeguito, "qualcuno seguito");
            T.Vero(!Riga(r, "paypal").seguito, "paypal non seguito");
        }

        public static void TestSaldoIgnoraIMovimentiPrimaDellaPartenza()
        {
            var d = Dati(M("2026-12-28", "spesa", "bper", -7000), M("2027-01-01", "allineamento", "bper", 100000));
            T.Uguale((long?)100000, Saldi.Saldo(d, "bper", "2027-01-05"), "la spesa di dicembre non conta");
        }

        public static void TestSpesaDopoLaPartenzaNelloStessoGiorno()
        {
            var d = Dati(M("2027-01-01", "allineamento", "bper", 100000), M("2027-01-01", "spesa", "bper", -500));
            T.Uguale((long?)99500, Saldi.Saldo(d, "bper", "2027-01-01"), "stesso giorno");
        }

        public static void TestMovimentiFuturiEliminatiEUnitiNonContano()
        {
            var eliminata = M("2027-01-02", "spesa", "bper", -100); eliminata.eliminato = true;
            var unita = M("2027-01-02", "spesa", "bper", -200); unita.unitoA = "altro";
            var d = Dati(M("2027-01-01", "allineamento", "bper", 100000), eliminata, unita, M("2027-01-09", "spesa", "bper", -300));
            T.Uguale((long?)100000, Saldi.Saldo(d, "bper", "2027-01-05"), "solo l'allineamento");
            T.Uguale((long?)99700, Saldi.Saldo(d, "bper", "2027-01-09"), "la spesa del 9 conta dal 9");
        }

        public static void TestGirocontoSenzaAltroConto()
        {
            var d = Dati(M("2027-01-01", "allineamento", "bper", 100000), M("2027-01-01", "allineamento", "nexi", -5000),
                M("2027-01-02", "giroconto", "bper", -1000));
            T.Uguale((long?)99000, Saldi.Saldo(d, "bper", "2027-01-05"), "bper");
            T.Uguale((long?)(-5000), Saldi.Saldo(d, "nexi", "2027-01-05"), "nexi invariato");
        }

        public static void TestPartenzaEUltimoAllineamento()
        {
            var d = Dati(M("2027-01-10", "allineamento", "bper", -300), M("2027-01-01", "allineamento", "bper", 100000));
            T.Uguale("2027-01-01", Saldi.Partenza(d, "bper"), "partenza");
            var r = Saldi.Elenco(d, "2027-01-12");
            T.Uguale("2027-01-01", Riga(r, "bper").partenza, "partenza nell'elenco");
            T.Uguale("2027-01-10", Riga(r, "bper").ultimoAllineamento, "ultimo allineamento");
            T.Uguale(99700L, Riga(r, "bper").centesimi, "saldo");
            T.Uguale(0L, Saldi.SommaDelGiorno(d, "bper", "2027-01-11"), "giorno senza movimenti");
            T.Uguale(-300L, Saldi.SommaDelGiorno(d, "bper", "2027-01-10"), "somma del giorno");
        }
    }
}
