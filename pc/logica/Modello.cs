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
        /// <summary>spesa | entrata | stipendio | giroconto | spostamento | carico | portafoglio | allineamento</summary>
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
        /// <summary>Id del risparmio in cui va uno spostamento (fondo, polizza, conto deposito). Solo per tipo spostamento.</summary>
        public string risparmio { get; set; }
        /// <summary>L'altro conto dell'utente in un giroconto (per esempio la carta pagata dal conto). Solo per tipo giroconto.</summary>
        public string altroConto { get; set; }
        /// <summary>Id dello spostamento fisso che ha creato il movimento (solo per quelli segnati da soli).</summary>
        public string spostamentoFisso { get; set; }
        /// <summary>Data del calendario dello spostamento fisso a cui corrisponde il movimento.</summary>
        public string dataPrevista { get; set; }
    }

    public class Categoria : Record
    {
        public string nome { get; set; }
        public int ordine { get; set; }
        public bool sistema { get; set; }
        /// <summary>Spese fisse (bollette, abbonamenti…). Se manca vale il valore iniziale: vedi Categorie.Fissa.</summary>
        public bool? fissa { get; set; }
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

    /// <summary>Uno spostamento che si ripete da solo ("Ripeti" in Sposta soldi): il programma segna il
    /// movimento modello nelle date del calendario (inizio, ogni frequenzaMesi mesi, fino a fine).</summary>
    public class SpostamentoFisso : Record
    {
        /// <summary>Solo tipo, conto, centesimi, risparmio, altroConto, portafoglio, descrizione e nota.</summary>
        public Movimento modello { get; set; }
        public int frequenzaMesi { get; set; }
        public string inizio { get; set; }
        public string fine { get; set; }
    }

    /// <summary>Un fondo pensione, una polizza o un conto deposito da tenere sotto controllo.</summary>
    public class Risparmio : Record
    {
        public string nome { get; set; }
        /// <summary>fondo | polizza | conto (conto deposito o libretto: sempre modo valore)</summary>
        public string tipo { get; set; }
        public string sito { get; set; }
        public int ordine { get; set; }
        /// <summary>Testo con cui il fondo compare nella busta paga (vuoto = niente contributi in busta).</summary>
        public string testoBusta { get; set; }
        /// <summary>valore (lo scrive l'utente) | quote (quote × valore pubblico della quota)</summary>
        public string modo { get; set; }
        /// <summary>Pagina pubblica con i valori mensili della quota (solo per modo quote).</summary>
        public string paginaQuota { get; set; }
        /// <summary>Interesse annuo lordo in percentuale (solo per i conti; vuoto = il saldo non cresce da solo).</summary>
        public decimal? tasso { get; set; }
    }

    /// <summary>Valore (o numero di quote) e, se l'utente lo scrive, versato totale a una data. Il primo è la partenza.</summary>
    public class ValoreRisparmio : Record
    {
        public string risparmio { get; set; }
        public string data { get; set; }
        public long? valore { get; set; }
        public decimal? quote { get; set; }
        public long? versato { get; set; }
    }

    /// <summary>Contributi di un mese al fondo, letti dalla busta paga.</summary>
    public class ContributoBusta : Record
    {
        public string risparmio { get; set; }
        /// <summary>AAAA-MM della busta</summary>
        public string mese { get; set; }
        /// <summary>Nome del file della busta</summary>
        public string busta { get; set; }
        public long lavoratore { get; set; }
        public long azienda { get; set; }
        public long tfr { get; set; }
        /// <summary>Il testo in busta del fondo con cui è stato letto: se l'utente lo cambia, la busta si rilegge.</summary>
        public string testo { get; set; }
    }

    /// <summary>Un'azione o un ETF. La valuta arriva con il prezzo e sta in quotazioni.json.</summary>
    public class Titolo : Record
    {
        public string sigla { get; set; }
        public string nome { get; set; }
        public int ordine { get; set; }
    }

    /// <summary>Acquisto (quantita +, centesimi −) o vendita (quantita −, centesimi +) di un titolo, in euro.</summary>
    public class Operazione : Record
    {
        public string titolo { get; set; }
        public string data { get; set; }
        public decimal quantita { get; set; }
        public long centesimi { get; set; }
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
        public List<Risparmio> risparmi { get; set; }
        public List<ValoreRisparmio> valoriRisparmio { get; set; }
        public List<ContributoBusta> contributiBusta { get; set; }
        public List<Titolo> titoli { get; set; }
        public List<Operazione> operazioni { get; set; }
        public List<SpostamentoFisso> spostamentiFissi { get; set; }
        public Impostazioni impostazioni { get; set; }

        /// <summary>Le liste mancanti nel JSON diventano vuote.</summary>
        public void Completa()
        {
            if (movimenti == null) movimenti = new List<Movimento>();
            if (categorie == null) categorie = new List<Categoria>();
            if (regole == null) regole = new List<Regola>();
            if (ricorrenti == null) ricorrenti = new List<Ricorrente>();
            if (risparmi == null) risparmi = new List<Risparmio>();
            if (valoriRisparmio == null) valoriRisparmio = new List<ValoreRisparmio>();
            if (contributiBusta == null) contributiBusta = new List<ContributoBusta>();
            if (titoli == null) titoli = new List<Titolo>();
            if (operazioni == null) operazioni = new List<Operazione>();
            if (spostamentiFissi == null) spostamentiFissi = new List<SpostamentoFisso>();
        }
    }

    public static class Elenchi
    {
        public static readonly string[] Tipi = { "spesa", "entrata", "stipendio", "giroconto", "spostamento", "carico", "portafoglio", "allineamento" };
        /// <summary>Nell'ordine del riquadro "Nei tuoi conti".</summary>
        public static readonly string[] Conti = { "bper", "revolut", "nexi", "bpercredito", "paypal", "satispay", "contanti" };
        public static readonly string[] Portafogli = { "contanti", "satispay" };
        public static readonly string[] Fonti = { "manuale", "busta", "bper", "nexi", "paypal", "satispay", "iphone", "sms", "fisso" };
        public static readonly string[] TipiRisparmio = { "fondo", "polizza", "conto" };
        public static readonly string[] ModiRisparmio = { "valore", "quote" };
    }
}
