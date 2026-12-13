using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QuantoResta.Test
{
    public static class CategorieTest
    {
        static Regola R(string testo, string categoria)
        {
            var r = new Regola(); r.id = "r-" + testo; r.testo = testo; r.categoria = categoria;
            return r;
        }

        public static void TestNormalizzaTogliePrefissiENumeri()
        {
            T.Uguale("ESSELUNGA SPA MILANO", Categorie.Normalizza("PAGAMENTO POS 05/12 ESSELUNGA SPA MILANO carta 1234"), "descrizione bancaria");
        }

        public static void TestNormalizzaToglieAccentiESpazi()
        {
            T.Uguale("CAFFE CITTA", Categorie.Normalizza("Caffè   Città"), "accenti e spazi");
            T.Uguale("", Categorie.Normalizza(null), "null");
        }

        public static void TestSuggerisciConRegoleIniziali()
        {
            T.Uguale("spesa-alimentare", Categorie.Suggerisci("PAG. POS ESSELUNGA 123", Categorie.RegoleIniziali()), "Esselunga");
        }

        public static void TestSuggerisciVinceIlTestoPiuLungo()
        {
            var regole = new List<Regola> { R("AMAZON", "altro"), R("AMAZON PRIME", "abbonamenti") };
            T.Uguale("abbonamenti", Categorie.Suggerisci("AMAZON PRIME*AB12", regole), "testo più lungo");
        }

        public static void TestSuggerisciSenzaRegolaDaNull()
        {
            T.Uguale(null, Categorie.Suggerisci("NEGOZIO SCONOSCIUTO", Categorie.RegoleIniziali()), "nessuna regola");
        }

        public static void TestRegolaEliminataNonUsata()
        {
            var r = R("BAR SPORT", "ristoranti"); r.eliminato = true;
            T.Uguale(null, Categorie.Suggerisci("BAR SPORT", new List<Regola> { r }), "regola eliminata");
        }

        public static void TestImparaRiusaLaStessaRegola()
        {
            var regole = new List<Regola>();
            var prima = Categorie.Impara("Bar Sport", "ristoranti", regole);
            regole.Add(prima);
            var seconda = Categorie.Impara("BAR  SPORT", "svago", regole);
            T.Uguale(prima.id, seconda.id, "stesso id");
            T.Uguale("svago", seconda.categoria, "categoria aggiornata");
            T.Uguale("BAR SPORT", seconda.testo, "testo normalizzato");
        }

        public static void TestCategorieIniziali()
        {
            var c = Categorie.Iniziali();
            T.Uguale(18, c.Count, "numero categorie");
            T.Uguale(4, c.Count(x => x.sistema), "categorie di sistema");
            T.Uguale("spesa-alimentare", c[0].id, "prima categoria");
            T.Vero(c.Any(x => x.id == "contanti-da-dividere" && x.sistema), "contanti da dividere");
            T.Vero(c.Any(x => x.id == "spese-non-segnate" && x.sistema && x.nome == "Spese non segnate"), "spese non segnate");
            T.Vero(c.All(x => !string.IsNullOrEmpty(x.nome)), "tutte con nome");
        }

        public static void TestRegoleInizialiAlmeno30()
        {
            var r = Categorie.RegoleIniziali();
            T.Vero(r.Count >= 30, "almeno 30 regole");
            var ids = new HashSet<string>(Categorie.Iniziali().Select(x => x.id));
            T.Vero(r.All(x => ids.Contains(x.categoria)), "categorie esistenti");
            T.Uguale(r.Count, r.Select(x => x.id).Distinct().Count(), "id unici");
        }

        public static void TestArchivioNuovoHaCategorieERegole()
        {
            var a = new Archivio(Path.Combine(T.CartellaTemporanea(), "dati.json"));
            a.Carica();
            T.Uguale(18, a.Dati.categorie.Count, "categorie nel file nuovo");
            T.Vero(a.Dati.regole.Count >= 30, "regole nel file nuovo");
        }
    }
}
