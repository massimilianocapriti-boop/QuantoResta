// Prezzi, cambi e valori della quota presi da internet: stanno in quotazioni.json, fuori da dati.json.
// Si possono rifare in ogni momento: un file mancante o rotto diventa un archivio vuoto.
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace QuantoResta
{
    public class PrezzoSalvato
    {
        public decimal prezzo { get; set; }
        public string valuta { get; set; }
        /// <summary>AAAA-MM-GG del prezzo</summary>
        public string data { get; set; }
        /// <summary>Quando è stato letto (ms dal 1970)</summary>
        public long letto { get; set; }
        public bool manuale { get; set; }
    }

    public class Quotazioni
    {
        public Dictionary<string, PrezzoSalvato> prezzi { get; set; }
        /// <summary>sigla → mese → chiusura</summary>
        public Dictionary<string, Dictionary<string, decimal>> storici { get; set; }
        public Dictionary<string, long> storiciLetti { get; set; }
        /// <summary>valuta → unità per 1 €</summary>
        public Dictionary<string, decimal> cambi { get; set; }
        public string dataCambi { get; set; }
        public long cambiLetti { get; set; }
        /// <summary>valuta → mese → unità per 1 €</summary>
        public Dictionary<string, Dictionary<string, decimal>> cambiMensili { get; set; }
        public Dictionary<string, long> cambiMensiliLetti { get; set; }
        /// <summary>indirizzo della pagina → mese → valore della quota</summary>
        public Dictionary<string, Dictionary<string, decimal>> quote { get; set; }
        public Dictionary<string, long> quoteLette { get; set; }

        [ScriptIgnore]
        public string Percorso { get; set; }

        public Quotazioni() { Completa(); }

        public void Completa()
        {
            if (prezzi == null) prezzi = new Dictionary<string, PrezzoSalvato>();
            if (storici == null) storici = new Dictionary<string, Dictionary<string, decimal>>();
            if (storiciLetti == null) storiciLetti = new Dictionary<string, long>();
            if (cambi == null) cambi = new Dictionary<string, decimal>();
            if (cambiMensili == null) cambiMensili = new Dictionary<string, Dictionary<string, decimal>>();
            if (cambiMensiliLetti == null) cambiMensiliLetti = new Dictionary<string, long>();
            if (quote == null) quote = new Dictionary<string, Dictionary<string, decimal>>();
            if (quoteLette == null) quoteLette = new Dictionary<string, long>();
        }

        public static Quotazioni Carica(string file)
        {
            Quotazioni q = null;
            try { if (File.Exists(file)) q = Json.Leggi<Quotazioni>(File.ReadAllText(file)); }
            catch (Exception) { q = null; }
            if (q == null) q = new Quotazioni();
            q.Completa();
            q.Percorso = file;
            return q;
        }

        public void Salva()
        {
            if (string.IsNullOrEmpty(Percorso)) return;
            string cartella = Path.GetDirectoryName(Percorso);
            if (!string.IsNullOrEmpty(cartella)) Directory.CreateDirectory(cartella);
            string tmp = Percorso + ".tmp";
            File.WriteAllText(tmp, Json.Scrivi(this), new System.Text.UTF8Encoding(false));
            if (File.Exists(Percorso)) File.Replace(tmp, Percorso, null);
            else File.Move(tmp, Percorso);
        }
    }
}
