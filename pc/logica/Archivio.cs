// Legge e salva dati.json. Ogni salvataggio scrive un file temporaneo e lo sostituisce,
// tenendo la versione precedente in dati.json.bak. Un file illeggibile non viene mai sovrascritto.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QuantoResta
{
    public class ArchivioIllegibile : Exception
    {
        public ArchivioIllegibile(string m) : base(m) { }
    }

    public class Archivio
    {
        readonly string percorso;
        bool rovinatoDaSpostare;

        public Archivio(string percorsoFile) { percorso = percorsoFile; }

        public Dati Dati { get; private set; }

        public string Percorso { get { return percorso; } }

        public void Carica()
        {
            string bak = percorso + ".bak";
            rovinatoDaSpostare = false;
            if (!File.Exists(percorso) && !File.Exists(bak))
            {
                Dati = DatiNuovi();
                long adesso = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                foreach (var c in Categorie.Iniziali()) { Timbra(c, adesso); Dati.categorie.Add(c); }
                foreach (var r in Categorie.RegoleIniziali()) { Timbra(r, adesso); Dati.regole.Add(r); }
                Timbra(Dati.impostazioni, adesso);
                Scrivi();
                return;
            }
            Dati d = File.Exists(percorso) ? Prova(percorso) : null;
            if (d == null)
            {
                d = File.Exists(bak) ? Prova(bak) : null;
                if (d == null)
                    throw new ArchivioIllegibile("Non riesco a leggere né " + percorso + " né la copia " + bak + ". Non ho toccato nessuno dei due file.");
                rovinatoDaSpostare = File.Exists(percorso);
            }
            Dati = d;
        }

        static Dati Prova(string file)
        {
            try
            {
                var d = Json.Leggi<Dati>(File.ReadAllText(file));
                if (d == null || d.versione < 1 || string.IsNullOrEmpty(d.dispositivo)) return null;
                d.Completa();
                if (d.impostazioni == null) d.impostazioni = ImpostazioniNuove();
                return d;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static Dati DatiNuovi()
        {
            var d = new Dati();
            d.versione = 1;
            d.dispositivo = "pc-" + Guid.NewGuid().ToString("N");
            d.Completa();
            d.impostazioni = ImpostazioniNuove();
            return d;
        }

        static Impostazioni ImpostazioniNuove()
        {
            var i = new Impostazioni();
            i.id = "impostazioni";
            i.quotaTipo = "euro";
            i.backup = true;
            string onedrive = Environment.GetEnvironmentVariable("OneDrive");
            if (string.IsNullOrEmpty(onedrive))
                onedrive = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive");
            i.cartellaBuste = Path.Combine(onedrive, "Documenti", "Buste paga");
            return i;
        }

        public void Salva(Record r, long adessoMs)
        {
            if (r == null || string.IsNullOrEmpty(r.id)) throw new ArgumentException("Record senza id");
            Timbra(r, adessoMs);
            if (r is Movimento) Sostituisci(Dati.movimenti, (Movimento)r);
            else if (r is Categoria) Sostituisci(Dati.categorie, (Categoria)r);
            else if (r is Regola) Sostituisci(Dati.regole, (Regola)r);
            else if (r is Ricorrente) Sostituisci(Dati.ricorrenti, (Ricorrente)r);
            else if (r is Impostazioni) Dati.impostazioni = (Impostazioni)r;
            else throw new ArgumentException("Tipo di record sconosciuto: " + r.GetType().Name);
            Scrivi();
        }

        public void Elimina(string collezione, string id, long adessoMs) { CambiaLapide(collezione, id, true, adessoMs); }

        public void Ripristina(string collezione, string id, long adessoMs) { CambiaLapide(collezione, id, false, adessoMs); }

        public Record Trova(string collezione, string id)
        {
            return Collezione(collezione).FirstOrDefault(x => x.id == id);
        }

        public IEnumerable<Record> Collezione(string collezione)
        {
            switch (collezione)
            {
                case "movimenti": return Dati.movimenti.Cast<Record>();
                case "categorie": return Dati.categorie.Cast<Record>();
                case "regole": return Dati.regole.Cast<Record>();
                case "ricorrenti": return Dati.ricorrenti.Cast<Record>();
                default: throw new ArgumentException("Collezione sconosciuta: " + collezione);
            }
        }

        void CambiaLapide(string collezione, string id, bool eliminato, long adessoMs)
        {
            var r = Trova(collezione, id);
            if (r == null) throw new KeyNotFoundException("Non trovo " + collezione + "/" + id);
            r.eliminato = eliminato;
            Timbra(r, adessoMs);
            Scrivi();
        }

        void Timbra(Record r, long adessoMs)
        {
            r.modificato = adessoMs;
            r.dispositivo = Dati.dispositivo;
            r.seq = ++Dati.seq;
        }

        static void Sostituisci<T>(List<T> lista, T r) where T : Record
        {
            int i = lista.FindIndex(x => x.id == r.id);
            if (i >= 0) lista[i] = r; else lista.Add(r);
        }

        public string JsonCompleto() { return Json.Scrivi(Dati); }

        void Scrivi()
        {
            string cartella = Path.GetDirectoryName(percorso);
            if (!string.IsNullOrEmpty(cartella)) Directory.CreateDirectory(cartella);
            if (rovinatoDaSpostare)
            {
                // Il file rovinato resta da parte per controllo; il .bak buono non va perso.
                File.Move(percorso, percorso + ".rovinato-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                rovinatoDaSpostare = false;
            }
            string tmp = percorso + ".tmp";
            File.WriteAllText(tmp, JsonCompleto(), new System.Text.UTF8Encoding(false));
            if (File.Exists(percorso)) File.Replace(tmp, percorso, percorso + ".bak");
            else File.Move(tmp, percorso);
        }
    }
}
