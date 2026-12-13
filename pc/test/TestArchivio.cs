using System.IO;
using System.Linq;

namespace QuantoResta.Test
{
    public static class ArchivioTest
    {
        static Archivio Nuovo(out string file)
        {
            file = Path.Combine(T.CartellaTemporanea(), "dati.json");
            var a = new Archivio(file);
            a.Carica();
            return a;
        }

        static Movimento Spesa(string id, long centesimi)
        {
            var m = new Movimento();
            m.id = id; m.data = "2026-12-08"; m.centesimi = centesimi; m.descrizione = "Prova";
            m.tipo = "spesa"; m.conto = "contanti"; m.fonte = "manuale";
            return m;
        }

        public static void TestFileMancanteCreaDatiNuovi()
        {
            string f;
            var a = Nuovo(out f);
            T.Uguale(1, a.Dati.versione, "versione");
            T.Vero(a.Dati.dispositivo != null && a.Dati.dispositivo.StartsWith("pc-"), "dispositivo pc-…");
            T.Uguale("impostazioni", a.Dati.impostazioni.id, "id impostazioni");
            T.Uguale("euro", a.Dati.impostazioni.quotaTipo, "quota in euro");
            T.Vero(a.Dati.impostazioni.backup, "backup acceso");
            T.Vero(a.Dati.movimenti != null && a.Dati.ricorrenti != null, "liste non null");
        }

        public static void TestSalvaERicarica()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(Spesa("m1", -1250), 1000);
            var b = new Archivio(f);
            b.Carica();
            var m = b.Dati.movimenti.Single(x => x.id == "m1");
            T.Uguale(-1250L, m.centesimi, "centesimi");
            T.Uguale("2026-12-08", m.data, "data");
            T.Uguale(1000L, m.modificato, "modificato");
            T.Uguale(a.Dati.dispositivo, m.dispositivo, "dispositivo");
        }

        public static void TestSalvaSostituisceStessoId()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(Spesa("m1", -1250), 1000);
            a.Salva(Spesa("m1", -900), 2000);
            T.Uguale(1, a.Dati.movimenti.Count(x => x.id == "m1"), "un solo movimento");
            T.Uguale(-900L, a.Dati.movimenti.Single(x => x.id == "m1").centesimi, "importo aggiornato");
        }

        public static void TestSeqCresce()
        {
            string f;
            var a = Nuovo(out f);
            long prima = a.Dati.seq;
            a.Salva(Spesa("m1", -100), 1000);
            a.Salva(Spesa("m2", -200), 1001);
            T.Uguale(prima + 1, a.Dati.movimenti.Single(x => x.id == "m1").seq, "seq primo");
            T.Uguale(prima + 2, a.Dati.movimenti.Single(x => x.id == "m2").seq, "seq secondo");
            T.Uguale(prima + 2, a.Dati.seq, "seq dei dati");
        }

        public static void TestEliminaLasciaLapide()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(Spesa("m1", -100), 1000);
            long seq = a.Dati.seq;
            a.Elimina("movimenti", "m1", 2000);
            var m = a.Dati.movimenti.Single(x => x.id == "m1");
            T.Vero(m.eliminato, "eliminato");
            T.Uguale(seq + 1, m.seq, "seq nuovo");
            T.Uguale(2000L, m.modificato, "modificato");
            a.Ripristina("movimenti", "m1", 3000);
            T.Vero(!a.Dati.movimenti.Single(x => x.id == "m1").eliminato, "ripristinato");
        }

        public static void TestBakDopoSecondoSalvataggio()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(Spesa("m1", -100), 1000);
            a.Salva(Spesa("m2", -200), 1001);
            T.Vero(File.Exists(f + ".bak"), "esiste dati.json.bak");
        }

        public static void TestFileRovinatoUsaBak()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(Spesa("m1", -100), 1000);
            a.Salva(Spesa("m2", -200), 1001);
            File.WriteAllText(f, "{ rovinato");
            var b = new Archivio(f);
            b.Carica();
            T.Vero(b.Dati.movimenti.Any(x => x.id == "m1"), "dati letti dal .bak");
            T.Uguale("{ rovinato", File.ReadAllText(f), "dati.json non toccato");
        }

        public static void TestEntrambiRovinatiLancia()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(Spesa("m1", -100), 1000);
            a.Salva(Spesa("m2", -200), 1001);
            File.WriteAllText(f, "{ rovinato");
            File.WriteAllText(f + ".bak", "anche questo");
            var b = new Archivio(f);
            T.Lancia<ArchivioIllegibile>(() => b.Carica(), "Carica con due file rovinati");
            T.Uguale("{ rovinato", File.ReadAllText(f), "dati.json non toccato");
            T.Uguale("anche questo", File.ReadAllText(f + ".bak"), ".bak non toccato");
        }

        public static void TestSalvaImpostazioni()
        {
            string f;
            var a = Nuovo(out f);
            var i = a.Dati.impostazioni;
            i.quotaCentesimi = 40000;
            a.Salva(i, 5000);
            var b = new Archivio(f);
            b.Carica();
            T.Uguale(40000L, b.Dati.impostazioni.quotaCentesimi, "quota salvata");
        }

        public static void TestSalvaERileggeIRisparmi()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(new Risparmio { id = "ris-1", nome = "Fondo di prova", tipo = "fondo", modo = "quote", paginaQuota = "https://esempio.it/quote" }, 1000);
            a.Salva(new ValoreRisparmio { id = "vr-1", risparmio = "ris-1", data = "2026-06-30", quote = 12.345678m, versato = 100000 }, 1001);
            a.Salva(new Titolo { id = "tit-1", sigla = "AAA", nome = "Azienda Prova" }, 1002);
            a.Salva(new Operazione { id = "op-1", titolo = "tit-1", data = "2026-06-01", quantita = 0.5m, centesimi = -5000 }, 1003);
            a.Salva(new ContributoBusta { id = "cb-1", risparmio = "ris-1", mese = "2026-07", busta = "2026-07 Luglio.pdf", lavoratore = 8000, azienda = 3000, tfr = 15025 }, 1004);
            var b = new Archivio(f);
            b.Carica();
            T.Uguale(1, b.Dati.risparmi.Count, "risparmi");
            T.Uguale(1, b.Dati.valoriRisparmio.Count, "valori");
            T.Uguale(1, b.Dati.titoli.Count, "titoli");
            T.Uguale(1, b.Dati.operazioni.Count, "operazioni");
            T.Uguale(1, b.Dati.contributiBusta.Count, "contributi");
            T.Uguale(12.345678m, b.Dati.valoriRisparmio[0].quote, "quote con 6 decimali");
            T.Vero(b.Dati.valoriRisparmio[0].valore == null, "valore resta vuoto");
            T.Uguale(0.5m, b.Dati.operazioni[0].quantita, "mezza azione");
            T.Uguale(15025L, b.Dati.contributiBusta[0].tfr, "tfr");
        }

        public static void TestDatiVecchiSenzaListeNuove()
        {
            string f = Path.Combine(T.CartellaTemporanea(), "dati.json");
            File.WriteAllText(f, "{\"versione\":1,\"dispositivo\":\"pc-x\",\"seq\":0,\"movimenti\":[],\"categorie\":[],\"regole\":[],\"ricorrenti\":[]}");
            var a = new Archivio(f);
            a.Carica();
            T.Vero(a.Dati.risparmi != null && a.Dati.valoriRisparmio != null && a.Dati.contributiBusta != null
                && a.Dati.titoli != null && a.Dati.operazioni != null, "liste nuove non null");
            T.Uguale(0, a.Dati.risparmi.Count, "nessun risparmio");
        }

        public static void TestEliminaERipristinaUnTitolo()
        {
            string f;
            var a = Nuovo(out f);
            a.Salva(new Titolo { id = "tit-1", sigla = "AAA", nome = "Azienda Prova" }, 1000);
            a.Elimina("titoli", "tit-1", 2000);
            T.Vero(a.Trova("titoli", "tit-1").eliminato, "eliminato");
            a.Ripristina("titoli", "tit-1", 3000);
            T.Vero(!a.Trova("titoli", "tit-1").eliminato, "ripristinato");
        }
    }
}
