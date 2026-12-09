using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QuantoResta.Test
{
    public static class BustePagaTest
    {
        static string BustaFinta()
        {
            return File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "dati", "busta-finta.txt"));
        }

        public static void TestLeggiNettoEValuta()
        {
            var b = BustePaga.Leggi(BustaFinta());
            T.Vero(b != null, "busta trovata");
            T.Uguale(246800L, b.centesimi, "netto");
            T.Uguale("2026-11-27", b.valuta, "valuta");
        }

        public static void TestLeggiTestoSenzaBusta()
        {
            T.Vero(BustePaga.Leggi("Certificazione Unica 2026") == null, "nessuna busta");
            T.Vero(BustePaga.Leggi(null) == null, "testo null");
        }

        public static void TestMeseAssegnato()
        {
            T.Uguale("2026-12", BustePaga.MeseAssegnato("2026-11-30"), "30 novembre → dicembre");
            T.Uguale("2027-01", BustePaga.MeseAssegnato("2026-12-31"), "31 dicembre → gennaio dell'anno dopo");
            T.Uguale("2027-01", BustePaga.MeseAssegnato("2026-12-25"), "il 25 va al mese dopo");
            T.Uguale("2025-12", BustePaga.MeseAssegnato("2025-12-18"), "tredicesima del 18 resta a dicembre");
        }

        public static void TestFileDaLeggere()
        {
            string c = T.CartellaTemporanea();
            Directory.CreateDirectory(Path.Combine(c, "2026"));
            Directory.CreateDirectory(Path.Combine(c, "2025"));
            File.WriteAllText(Path.Combine(c, "2026", "2026-11 Novembre.pdf"), "x");
            File.WriteAllText(Path.Combine(c, "2025", "CUD 2026 (redditi 2025).pdf"), "x");
            File.WriteAllText(Path.Combine(c, "2026", "appunti.pdf"), "x");
            File.WriteAllText(Path.Combine(c, "Registro archiviazione.txt"), "x");
            var f = BustePaga.FileDaLeggere(c);
            T.Uguale(1, f.Count, "un file");
            T.Uguale("2026-11 Novembre.pdf", Path.GetFileName(f[0]), "la busta");
        }

        public static void TestFileDaLeggereCartellaMancante()
        {
            T.Uguale(0, BustePaga.FileDaLeggere(Path.Combine(T.CartellaTemporanea(), "non-esiste")).Count, "cartella mancante");
        }

        static string CartellaConBusta(string nome)
        {
            string c = T.CartellaTemporanea();
            Directory.CreateDirectory(Path.Combine(c, nome.Substring(0, 4)));
            File.WriteAllText(Path.Combine(c, nome.Substring(0, 4), nome), "pdf finto");
            return c;
        }

        public static void TestAggiornaSalvaUnaVolta()
        {
            string c = CartellaConBusta("2026-11 Novembre.pdf");
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            string testo = BustaFinta();
            T.Uguale(1, BustePaga.Aggiorna(a, c, 1000, p => testo), "prima volta");
            T.Uguale(0, BustePaga.Aggiorna(a, c, 2000, p => testo), "seconda volta");
            var m = a.Dati.movimenti.Single(x => x.tipo == "stipendio");
            T.Uguale("busta-2026-11-Novembre", m.id, "id");
            T.Uguale("2026-12", m.meseAssegnato, "mese assegnato");
            T.Uguale(246800L, m.centesimi, "netto");
            T.Uguale("2026-11-27", m.data, "data = valuta");
            T.Uguale("busta", m.fonte, "fonte");
            T.Uguale("bper", m.conto, "conto");
            T.Uguale("2026-11 Novembre.pdf", m.chiave, "chiave");
            T.Uguale("Busta paga Novembre 2026", m.descrizione, "descrizione");
        }

        public static void TestAggiornaCorreggeImportoSenzaDuplicare()
        {
            string c = CartellaConBusta("2026-11 Novembre.pdf");
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            string testo = BustaFinta();
            BustePaga.Aggiorna(a, c, 1000, p => testo);
            T.Uguale(1, BustePaga.Aggiorna(a, c, 2000, p => testo.Replace("2.468,00", "2.700,00")), "importo cambiato");
            T.Uguale(1, a.Dati.movimenti.Count(x => x.tipo == "stipendio"), "un solo movimento");
            T.Uguale(270000L, a.Dati.movimenti.Single(x => x.tipo == "stipendio").centesimi, "importo nuovo");
        }

        public static void TestAggiornaPdfNonLeggibile()
        {
            string c = CartellaConBusta("2026-11 Novembre.pdf");
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            T.Uguale(0, BustePaga.Aggiorna(a, c, 1000, p => null), "PDF non leggibile");
            T.Uguale(0, a.Dati.movimenti.Count, "niente salvato");
        }

        public static void TestTredicesimaDescrizione()
        {
            string c = CartellaConBusta("2025-12 Dicembre - tredicesima.pdf");
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            string testo = BustaFinta().Replace("2.468,00", "1.987,00").Replace("27-11-2026", "18-12-2025");
            BustePaga.Aggiorna(a, c, 1000, p => testo);
            var m = a.Dati.movimenti.Single();
            T.Uguale("Busta paga Dicembre - tredicesima 2025", m.descrizione, "descrizione");
            T.Uguale("2025-12", m.meseAssegnato, "mese");
        }
    }
}
