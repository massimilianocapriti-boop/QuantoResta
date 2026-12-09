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
    }
}
