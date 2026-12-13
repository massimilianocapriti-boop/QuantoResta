using System;
using System.Linq;

namespace QuantoResta.Test
{
    public static class AzioniTest
    {
        static readonly DateTime Adesso = new DateTime(2026, 12, 12, 12, 0, 0);

        static Dati Con(params Operazione[] op)
        {
            var d = new Dati(); d.Completa();
            d.titoli.Add(new Titolo { id = "tit-1", sigla = "AAA", nome = "Azienda A" });
            d.operazioni.AddRange(op);
            return d;
        }

        static Operazione Op(string data, decimal quantita, long centesimi)
        {
            return new Operazione { id = "op-" + data + quantita, titolo = "tit-1", data = data, quantita = quantita, centesimi = centesimi };
        }

        static Quotazioni Prezzo(decimal prezzo, string valuta, string data)
        {
            var q = new Quotazioni();
            q.prezzi["AAA"] = new PrezzoSalvato { prezzo = prezzo, valuta = valuta, data = data };
            q.cambi["USD"] = 1.0820m;
            return q;
        }

        public static void TestAzioniValoreInEuro()
        {
            var x = Azioni.Calcola(Con(Op("2026-01-10", 10m, -100000)), Prezzo(123.45m, "USD", "2026-12-11"), Adesso);
            var r = x.righe.Single();
            T.Uguale(10m, r.quantita, "quantità");
            T.Uguale(100000L, r.pagatoNetto, "pagato");
            T.Uguale(114094L, r.valore, "10 × 123,45 $ in euro");
            T.Uguale(14094L, r.guadagno, "guadagno");
            T.Uguale("USD", r.valuta, "valuta");
            T.Uguale(114094L, x.valore, "totale");
            T.Uguale(14094L, x.guadagno, "guadagno totale");
        }

        public static void TestVenditaParziale()
        {
            var x = Azioni.Calcola(Con(Op("2026-01-10", 10m, -100000), Op("2026-06-10", -4m, 60000)), Prezzo(100m, "EUR", "2026-12-11"), Adesso);
            var r = x.righe.Single();
            T.Uguale(6m, r.quantita, "ne restano 6");
            T.Uguale(40000L, r.pagatoNetto, "pagato netto");
            T.Uguale(60000L, r.valore, "6 × 100 €");
        }

        public static void TestPrezzoVecchioNonAggiornato()
        {
            var d = Con(Op("2026-01-10", 1m, -10000));
            T.Vero(Azioni.Calcola(d, Prezzo(100m, "EUR", "2026-12-01"), Adesso).righe[0].nonAggiornato, "di 11 giorni fa");
            T.Vero(!Azioni.Calcola(d, Prezzo(100m, "EUR", "2026-12-10"), Adesso).righe[0].nonAggiornato, "di 2 giorni fa");
        }

        public static void TestTitoloEliminatoNonConta()
        {
            var d = Con(Op("2026-01-10", 1m, -10000));
            d.titoli[0].eliminato = true;
            var x = Azioni.Calcola(d, Prezzo(100m, "EUR", "2026-12-11"), Adesso);
            T.Uguale(0, x.righe.Count, "nessuna riga");
            T.Uguale(0L, x.pagatoNetto, "niente pagato");
        }

        // La BCE pubblica la media del mese solo alla fine: il mese in corso usa il prezzo e il cambio di oggi.
        public static void TestGraficoFinisceOggi()
        {
            var q = Prezzo(123.45m, "USD", "2026-12-11");
            q.storici["AAA"] = new System.Collections.Generic.Dictionary<string, decimal> { { "2026-10", 100m }, { "2026-11", 110m }, { "2026-12", 120m } };
            q.cambiMensili["USD"] = new System.Collections.Generic.Dictionary<string, decimal> { { "2026-10", 1.25m }, { "2026-11", 1.10m } };
            var x = Azioni.Calcola(Con(Op("2026-10-10", 10m, -100000)), q, Adesso);
            T.Uguale(3, x.puntiValore.Count, "ottobre, novembre e oggi");
            T.Uguale("2026-10-31", x.puntiValore[0].data, "fine ottobre");
            T.Uguale(80000L, x.puntiValore[0].centesimi, "10 × 100 $ / 1,25");
            T.Uguale(100000L, x.puntiValore[1].centesimi, "10 × 110 $ / 1,10");
            T.Uguale("2026-12-12", x.puntiValore[2].data, "oggi");
            T.Uguale(114094L, x.puntiValore[2].centesimi, "il valore di oggi");
            T.Uguale(3, x.puntiPagato.Count, "pagato negli stessi giorni");
        }

        public static void TestElencoDelleOperazioni()
        {
            var d = Con(Op("2026-01-10", 10m, -100000), Op("2026-06-10", -4m, 60000), Op("2026-03-01", 1m, -9000));
            d.operazioni[2].eliminato = true;
            d.titoli.Add(new Titolo { id = "tit-2", sigla = "BBB", nome = "Azienda B", eliminato = true });
            d.operazioni.Add(new Operazione { id = "op-b", titolo = "tit-2", data = "2026-02-01", quantita = 1m, centesimi = -500 });
            var x = Azioni.Calcola(d, new Quotazioni(), Adesso);
            T.Uguale(2, x.operazioni.Count, "senza l'eliminata e senza il titolo eliminato");
            T.Uguale("2026-06-10", x.operazioni[0].data, "la più recente per prima");
        }

        public static void TestTotaleSenzaPrezzo()
        {
            var d = Con(Op("2026-01-10", 1m, -10000));
            var x = Azioni.Calcola(d, new Quotazioni(), Adesso);
            T.Vero(x.righe[0].valore == null, "riga senza valore");
            T.Vero(x.valore == null, "totale senza valore");
            T.Uguale(10000L, x.pagatoNetto, "il pagato c'è");
        }
    }
}
