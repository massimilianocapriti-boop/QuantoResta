// I dati salvati da Quanto Resta. Stessi nomi nel JSON del PC e dell'iPhone.
// Importi in centesimi (long): negativo = soldi che escono, positivo = soldi che entrano.
using System.Collections.Generic;

namespace QuantoResta
{
    public class Record
    {
        public string id { get; set; }
        public long modificato { get; set; }
        public string dispositivo { get; set; }
        public bool eliminato { get; set; }
        public long seq { get; set; }
    }

    public class Movimento : Record
    {
        public string data { get; set; }
        public long centesimi { get; set; }
        public string descrizione { get; set; }
        public string esercente { get; set; }
        public string categoria { get; set; }
        public string conto { get; set; }
        /// <summary>spesa | entrata | stipendio | giroconto | spostamento | carico | portafoglio</summary>
        public string tipo { get; set; }
        /// <summary>contanti | satispay, solo per tipo carico e portafoglio</summary>
        public string portafoglio { get; set; }
        public string meseAssegnato { get; set; }
        public string fonte { get; set; }
        public string chiave { get; set; }
        public bool provvisorio { get; set; }
        public string unitoA { get; set; }
        public string ricorrente { get; set; }
        public string scadenza { get; set; }
        public string nota { get; set; }
    }

    public class Categoria : Record
    {
        public string nome { get; set; }
        public int ordine { get; set; }
        public bool sistema { get; set; }
    }

    public class Regola : Record
    {
        public string testo { get; set; }
        public string categoria { get; set; }
    }

    public class Ricorrente : Record
    {
        public string nome { get; set; }
        public string categoria { get; set; }
        public long centesimi { get; set; }
        public bool variabile { get; set; }
        public int frequenzaMesi { get; set; }
        public string inizio { get; set; }
        public string fine { get; set; }
        /// <summary>0 = senza limite</summary>
        public int rate { get; set; }
        public string testo { get; set; }
        public string conto { get; set; }
        public int tolleranzaPercento { get; set; }
    }

    public class Impostazioni : Record
    {
        /// <summary>euro | percento</summary>
        public string quotaTipo { get; set; }
        public long quotaCentesimi { get; set; }
        public int quotaPercento { get; set; }
        public string cartellaBuste { get; set; }
        public bool backup { get; set; }
    }

    public class Dati
    {
        public int versione { get; set; }
        public string dispositivo { get; set; }
        public long seq { get; set; }
        public List<Movimento> movimenti { get; set; }
        public List<Categoria> categorie { get; set; }
        public List<Regola> regole { get; set; }
        public List<Ricorrente> ricorrenti { get; set; }
        public Impostazioni impostazioni { get; set; }

        /// <summary>Le liste mancanti nel JSON diventano vuote.</summary>
        public void Completa()
        {
            if (movimenti == null) movimenti = new List<Movimento>();
            if (categorie == null) categorie = new List<Categoria>();
            if (regole == null) regole = new List<Regola>();
            if (ricorrenti == null) ricorrenti = new List<Ricorrente>();
        }
    }

    public static class Elenchi
    {
        public static readonly string[] Tipi = { "spesa", "entrata", "stipendio", "giroconto", "spostamento", "carico", "portafoglio" };
        public static readonly string[] Conti = { "bper", "nexi", "paypal", "satispay", "contanti" };
        public static readonly string[] Portafogli = { "contanti", "satispay" };
        public static readonly string[] Fonti = { "manuale", "busta", "bper", "nexi", "paypal", "satispay" };
    }
}
