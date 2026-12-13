// Categorie iniziali, normalizzazione delle descrizioni e regole "testo → categoria" che imparano.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace QuantoResta
{
    public static class Categorie
    {
        static readonly string[,] Elenco =
        {
            { "spesa-alimentare", "Spesa alimentare" },
            { "ristoranti", "Ristoranti e bar" },
            { "bollette", "Bollette" },
            { "casa", "Casa" },
            { "auto", "Auto e carburante" },
            { "trasporti", "Trasporti" },
            { "salute", "Salute" },
            { "abbigliamento", "Abbigliamento" },
            { "tecnologia", "Tecnologia" },
            { "abbonamenti", "Abbonamenti" },
            { "svago", "Svago e viaggi" },
            { "regali", "Regali" },
            { "tasse", "Tasse e commissioni" },
            { "altro", "Altro" },
        };

        static readonly string[,] Sistema =
        {
            { "senza-categoria", "Da sistemare" },
            { "contanti-da-dividere", "Contanti (da dividere)" },
            { "satispay-da-dividere", "Satispay (da dividere)" },
            { "spese-non-segnate", "Spese non segnate" },
        };

        // Negozi comuni: testo (già normalizzato) → categoria.
        static readonly string[,] Iniziale =
        {
            { "ESSELUNGA", "spesa-alimentare" }, { "CONAD", "spesa-alimentare" }, { "COOP", "spesa-alimentare" },
            { "IPERCOOP", "spesa-alimentare" }, { "LIDL", "spesa-alimentare" }, { "CARREFOUR", "spesa-alimentare" },
            { "EUROSPIN", "spesa-alimentare" }, { "DESPAR", "spesa-alimentare" }, { "ALDI", "spesa-alimentare" },
            { "PENNY", "spesa-alimentare" }, { "BENNET", "spesa-alimentare" }, { "CRAI", "spesa-alimentare" },
            { "ENI", "auto" }, { "ENILIVE", "auto" }, { "Q8", "auto" }, { "TAMOIL", "auto" }, { "ESSO", "auto" },
            { "IP", "auto" }, { "SHELL", "auto" },
            { "ENEL", "bollette" }, { "HERA", "bollette" }, { "IREN", "bollette" }, { "A2A", "bollette" },
            { "EDISON", "bollette" }, { "PLENITUDE", "bollette" }, { "SORGENIA", "bollette" }, { "TIM", "bollette" },
            { "VODAFONE", "bollette" }, { "WINDTRE", "bollette" }, { "ILIAD", "bollette" }, { "FASTWEB", "bollette" },
            { "NETFLIX", "abbonamenti" }, { "SPOTIFY", "abbonamenti" }, { "DISNEY", "abbonamenti" }, { "DAZN", "abbonamenti" },
            { "APPLE COM BILL", "abbonamenti" }, { "PRIME VIDEO", "abbonamenti" }, { "AMAZON PRIME", "abbonamenti" },
            { "FARMACIA", "salute" }, { "PARAFARMACIA", "salute" },
            { "MCDONALD", "ristoranti" }, { "BURGER KING", "ristoranti" }, { "AUTOGRILL", "ristoranti" },
            { "RISTORANTE", "ristoranti" }, { "PIZZERIA", "ristoranti" }, { "TRATTORIA", "ristoranti" },
            { "OSTERIA", "ristoranti" }, { "BAR", "ristoranti" },
            { "TRENITALIA", "trasporti" }, { "ITALO", "trasporti" }, { "TELEPASS", "trasporti" }, { "AUTOSTRADE", "trasporti" },
            { "MEDIAWORLD", "tecnologia" }, { "UNIEURO", "tecnologia" }, { "EURONICS", "tecnologia" },
            { "IKEA", "casa" }, { "LEROY MERLIN", "casa" }, { "BRICOMAN", "casa" },
            { "ZARA", "abbigliamento" }, { "OVS", "abbigliamento" }, { "PRIMARK", "abbigliamento" }, { "DECATHLON", "abbigliamento" },
            { "AGENZIA ENTRATE", "tasse" }, { "F24", "tasse" }, { "COMMISSIONI", "tasse" },
        };

        static readonly HashSet<string> ParoleVuote = new HashSet<string>
        {
            "PAGAMENTO", "POS", "PAG", "ACQUISTO", "CARTA", "OPERAZIONE", "ADDEBITO", "SDD", "PRESSO"
        };

        /// <summary>Categorie che all'inizio contano come spese fisse.</summary>
        static readonly HashSet<string> FisseIniziali = new HashSet<string> { "bollette", "abbonamenti" };

        /// <summary>La categoria conta come spesa fissa? Quelle di sistema mai; se l'utente non ha scelto, vale il valore iniziale.</summary>
        public static bool Fissa(Dati d, string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < Sistema.GetLength(0); i++) if (Sistema[i, 0] == id) return false;
            var c = d.categorie.FirstOrDefault(x => x.id == id);
            if (c != null && c.sistema) return false;
            if (c != null && c.fissa.HasValue) return c.fissa.Value;
            return FisseIniziali.Contains(id);
        }

        public static List<Categoria> Iniziali()
        {
            var l = new List<Categoria>();
            for (int i = 0; i < Elenco.GetLength(0); i++) l.Add(Nuova(Elenco[i, 0], Elenco[i, 1], l.Count, false));
            for (int i = 0; i < Sistema.GetLength(0); i++) l.Add(Nuova(Sistema[i, 0], Sistema[i, 1], l.Count, true));
            return l;
        }

        static Categoria Nuova(string id, string nome, int ordine, bool sistema)
        {
            var c = new Categoria();
            c.id = id; c.nome = nome; c.ordine = ordine; c.sistema = sistema;
            return c;
        }

        public static List<Regola> RegoleIniziali()
        {
            var l = new List<Regola>();
            for (int i = 0; i < Iniziale.GetLength(0); i++)
            {
                var r = new Regola();
                r.testo = Iniziale[i, 0];
                r.categoria = Iniziale[i, 1];
                r.id = "regola-" + r.testo.ToLowerInvariant().Replace(' ', '-');
                l.Add(r);
            }
            return l;
        }

        public static string Normalizza(string descrizione)
        {
            if (string.IsNullOrEmpty(descrizione)) return "";
            string s = descrizione.ToUpperInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.IsLetterOrDigit(ch) || ch == '*' ? ch : ' ');
            }
            var parole = sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(p => !p.All(char.IsDigit) && !ParoleVuote.Contains(p));
            return string.Join(" ", parole);
        }

        /// <summary>
        /// Vero se le parole di <paramref name="testo"/> compaiono di seguito nella descrizione.
        /// Entrambi già normalizzati; '*' conta come separatore.
        /// </summary>
        public static bool Contiene(string descrizioneNormalizzata, string testoNormalizzato)
        {
            if (string.IsNullOrEmpty(testoNormalizzato)) return false;
            return Parole(descrizioneNormalizzata).Contains(Parole(testoNormalizzato));
        }

        static string Parole(string s)
        {
            return " " + string.Join(" ", (s ?? "").Replace('*', ' ').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) + " ";
        }

        public static string Suggerisci(string descrizione, List<Regola> regole)
        {
            string d = Normalizza(descrizione);
            Regola migliore = null;
            int lunghezza = -1;
            foreach (var r in regole)
            {
                if (r.eliminato) continue;
                string t = Normalizza(r.testo);
                if (t.Length > lunghezza && Contiene(d, t)) { migliore = r; lunghezza = t.Length; }
            }
            return migliore == null ? null : migliore.categoria;
        }

        public static Regola Impara(string testo, string categoriaId, List<Regola> regole)
        {
            string t = Normalizza(testo);
            if (t.Length == 0) throw new ArgumentException("Testo della regola vuoto");
            var r = regole.FirstOrDefault(x => Normalizza(x.testo) == t);
            if (r == null)
            {
                r = new Regola();
                r.id = "regola-" + Guid.NewGuid().ToString("N");
            }
            r.testo = t;
            r.categoria = categoriaId;
            r.eliminato = false;
            return r;
        }
    }
}
