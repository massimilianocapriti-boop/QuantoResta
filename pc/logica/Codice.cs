// Il codice di sblocco (spec codice-sblocco): verifiche PBKDF2 del codice e del codice di riserva,
// tentativi sbagliati e chiave delle copie di sicurezza. Il codice non viene mai scritto da nessuna parte:
// in codice.json ci sono solo sali e verifiche. La chiave delle copie è protetta da Windows (DPAPI)
// e, chiusa con il codice e con il codice di riserva, viaggia dentro ogni copia.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace QuantoResta
{
    public enum EsitoCodice { Giusto, Sbagliato, Attendi }

    public class ProvaCodice
    {
        public EsitoCodice esito { get; set; }
        /// <summary>Secondi da aspettare, solo con Attendi.</summary>
        public int secondi { get; set; }
    }

    public class ChiaveAvvolta
    {
        /// <summary>codice | riserva</summary>
        public string chi { get; set; }
        public string sale { get; set; }
        public int iterazioni { get; set; }
        public string iv { get; set; }
        public string avvolta { get; set; }
    }

    public class FileCodice
    {
        public int versione { get; set; }
        public string sale { get; set; }
        public int iterazioni { get; set; }
        public string verifica { get; set; }
        public string saleRiserva { get; set; }
        public int iterazioniRiserva { get; set; }
        public string verificaRiserva { get; set; }
        /// <summary>Chiave delle copie, protetta con DPAPI dell'utente.</summary>
        public string chiave { get; set; }
        public List<ChiaveAvvolta> avvolte { get; set; }
        public int sbagliati { get; set; }
        /// <summary>Millisecondi dal 1970 fino a quando non si può riprovare.</summary>
        public long attesaFino { get; set; }
    }

    public class Codice
    {
        public const int IterazioniNormali = 100000;
        const string Alfabeto = "ACDEFHJKLMNPQRTUVWXY3479";
        const int ErroriPrimaDellAttesa = 5, AttesaIniziale = 60, AttesaMassima = 1800;
        static readonly byte[] Entropia = Encoding.UTF8.GetBytes("QuantoResta-copie");

        readonly string percorso;
        readonly int iterazioniNuove;
        readonly object blocco = new object();
        FileCodice f;

        public Codice(string percorsoFile, int iterazioni)
        {
            percorso = percorsoFile;
            iterazioniNuove = iterazioni;
            if (File.Exists(percorso))
            {
                try { f = Json.Leggi<FileCodice>(File.ReadAllText(percorso)); }
                catch (Exception) { f = null; }
                if (f == null || string.IsNullOrEmpty(f.verifica) || f.avvolte == null)
                    throw new InvalidDataException("Non riesco a leggere " + percorso + ". Non l'ho toccato.");
            }
        }

        public bool Impostato { get { lock (blocco) return f != null; } }

        /// <summary>null se il codice va bene, altrimenti il motivo.</summary>
        public static string Controlla(string codice)
        {
            if (codice == null || codice.Length != 6 || !codice.All(c => c >= '0' && c <= '9')) return "Il codice deve avere 6 cifre";
            bool uguali = true, su = true, giu = true;
            for (int i = 1; i < 6; i++)
            {
                uguali &= codice[i] == codice[0];
                su &= codice[i] == codice[i - 1] + 1;
                giu &= codice[i] == codice[i - 1] - 1;
            }
            if (uguali || su || giu) return "Codice troppo facile da indovinare: scegline un altro";
            return null;
        }

        /// <summary>Sceglie il codice la prima volta; restituisce il codice di riserva da scrivere su un foglio.</summary>
        public string Imposta(string codice)
        {
            lock (blocco)
            {
                if (f != null) throw new ErroreApi(409, "Il codice c'è già");
                string motivo = Controlla(codice);
                if (motivo != null) throw new ErroreApi(400, motivo);
                var nuovo = new FileCodice { versione = 1, avvolte = new List<ChiaveAvvolta>() };
                byte[] k = Casuali(32);
                nuovo.chiave = Convert.ToBase64String(ProtectedData.Protect(k, Entropia, DataProtectionScope.CurrentUser));
                string riserva = GeneraRiserva();
                ImpostaSegreto(nuovo, "codice", codice, k);
                ImpostaSegreto(nuovo, "riserva", NormalizzaRiserva(riserva), k);
                f = nuovo;
                Salva();
                return riserva;
            }
        }

        public ProvaCodice Prova(string codice, DateTime adesso) { return ProvaSegreto("codice", codice, adesso); }

        public ProvaCodice ProvaRiserva(string riserva, DateTime adesso) { return ProvaSegreto("riserva", NormalizzaRiserva(riserva), adesso); }

        /// <summary>Cambia il codice (chi chiama ha già controllato quello attuale o la riserva).</summary>
        public void Cambia(string nuovo)
        {
            lock (blocco)
            {
                if (f == null) throw new ErroreApi(409, "Il codice non è ancora stato scelto");
                string motivo = Controlla(nuovo);
                if (motivo != null) throw new ErroreApi(400, motivo);
                ImpostaSegreto(f, "codice", nuovo, ChiaveCopie());
                Salva();
            }
        }

        public string NuovaRiserva()
        {
            lock (blocco)
            {
                if (f == null) throw new ErroreApi(409, "Il codice non è ancora stato scelto");
                string riserva = GeneraRiserva();
                ImpostaSegreto(f, "riserva", NormalizzaRiserva(riserva), ChiaveCopie());
                Salva();
                return riserva;
            }
        }

        /// <summary>Quello che serve all'iPhone per controllare lo stesso codice: {sale, iterazioni, verifica}; null se il codice non c'è.</summary>
        public Dictionary<string, object> PerIphone()
        {
            lock (blocco)
            {
                if (f == null) return null;
                var d = new Dictionary<string, object>();
                d["sale"] = f.sale;
                d["iterazioni"] = f.iterazioni;
                d["verifica"] = f.verifica;
                return d;
            }
        }

        public int SecondiDiAttesa(DateTime adesso)
        {
            lock (blocco) return f == null ? 0 : Attesa(adesso);
        }

        public byte[] ChiaveCopie()
        {
            lock (blocco)
            {
                if (f == null) throw new ErroreApi(409, "Il codice non è ancora stato scelto");
                return ProtectedData.Unprotect(Convert.FromBase64String(f.chiave), Entropia, DataProtectionScope.CurrentUser);
            }
        }

        public List<ChiaveAvvolta> Avvolte()
        {
            lock (blocco)
            {
                if (f == null) throw new ErroreApi(409, "Il codice non è ancora stato scelto");
                return f.avvolte.OrderBy(a => a.chi == "codice" ? 0 : 1).Select(a => new ChiaveAvvolta
                { chi = a.chi, sale = a.sale, iterazioni = a.iterazioni, iv = a.iv, avvolta = a.avvolta }).ToList();
            }
        }

        public static string NormalizzaRiserva(string riserva)
        {
            if (riserva == null) return "";
            return new string(riserva.ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        }

        public static string TestoAttesa(int secondi)
        {
            if (secondi < 60) return secondi + " secondi";
            int minuti = (secondi + 59) / 60;
            return minuti == 1 ? "1 minuto" : minuti + " minuti";
        }

        // ---------- interno ----------

        ProvaCodice ProvaSegreto(string chi, string segreto, DateTime adesso)
        {
            lock (blocco)
            {
                if (f == null) throw new ErroreApi(409, "Il codice non è ancora stato scelto");
                int attesa = Attesa(adesso);
                if (attesa > 0) return new ProvaCodice { esito = EsitoCodice.Attendi, secondi = attesa };
                bool giusto = chi == "codice"
                    ? Verifica(segreto, f.sale, f.iterazioni, f.verifica)
                    : Verifica(segreto, f.saleRiserva, f.iterazioniRiserva, f.verificaRiserva);
                if (giusto)
                {
                    if (f.sbagliati != 0 || f.attesaFino != 0) { f.sbagliati = 0; f.attesaFino = 0; Salva(); }
                    return new ProvaCodice { esito = EsitoCodice.Giusto };
                }
                f.sbagliati++;
                if (f.sbagliati >= ErroriPrimaDellAttesa)
                {
                    long secondi = Math.Min(AttesaMassima, (long)AttesaIniziale << Math.Min(f.sbagliati - ErroriPrimaDellAttesa, 10));
                    f.attesaFino = Ms(adesso) + secondi * 1000;
                }
                Salva();
                return new ProvaCodice { esito = EsitoCodice.Sbagliato };
            }
        }

        int Attesa(DateTime adesso)
        {
            long resto = f.attesaFino - Ms(adesso);
            return resto <= 0 ? 0 : (int)((resto + 999) / 1000);
        }

        static bool Verifica(string segreto, string sale, int iterazioni, string verifica)
        {
            if (string.IsNullOrEmpty(segreto)) return false;
            byte[] m = Deriva(segreto, Convert.FromBase64String(sale), iterazioni);
            byte[] calcolata = Hmac(m, "verifica"), attesa = Convert.FromBase64String(verifica);
            if (calcolata.Length != attesa.Length) return false;
            int diversi = 0;
            for (int i = 0; i < attesa.Length; i++) diversi |= calcolata[i] ^ attesa[i];
            return diversi == 0;
        }

        void ImpostaSegreto(FileCodice x, string chi, string segreto, byte[] k)
        {
            byte[] sale = Casuali(16);
            byte[] m = Deriva(segreto, sale, iterazioniNuove);
            string verifica = Convert.ToBase64String(Hmac(m, "verifica"));
            if (chi == "codice") { x.sale = Convert.ToBase64String(sale); x.iterazioni = iterazioniNuove; x.verifica = verifica; }
            else { x.saleRiserva = Convert.ToBase64String(sale); x.iterazioniRiserva = iterazioniNuove; x.verificaRiserva = verifica; }
            byte[] iv = Casuali(16);
            x.avvolte.RemoveAll(a => a.chi == chi);
            x.avvolte.Add(new ChiaveAvvolta
            {
                chi = chi, sale = Convert.ToBase64String(sale), iterazioni = iterazioniNuove,
                iv = Convert.ToBase64String(iv), avvolta = Convert.ToBase64String(AesCifra(Hmac(m, "copie"), iv, k))
            });
        }

        void Salva()
        {
            string cartella = Path.GetDirectoryName(percorso);
            if (!string.IsNullOrEmpty(cartella)) Directory.CreateDirectory(cartella);
            string tmp = percorso + ".tmp";
            File.WriteAllText(tmp, Json.Scrivi(f), new UTF8Encoding(false));
            if (File.Exists(percorso)) File.Replace(tmp, percorso, null);
            else File.Move(tmp, percorso);
        }

        static string GeneraRiserva()
        {
            var sb = new StringBuilder();
            using (var rng = new RNGCryptoServiceProvider())
            {
                var b = new byte[1];
                while (sb.Length < 14)
                {
                    if (sb.Length == 4 || sb.Length == 9) { sb.Append('-'); continue; }
                    rng.GetBytes(b);
                    if (b[0] >= 240) continue; // 240 = 24 × 10: ogni lettera ha la stessa probabilità
                    sb.Append(Alfabeto[b[0] % Alfabeto.Length]);
                }
            }
            return sb.ToString();
        }

        static long Ms(DateTime adesso)
        {
            return (long)(adesso.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        // ---------- crittografia, usata anche da CopiaCifrata ----------

        public static byte[] Deriva(string segreto, byte[] sale, int iterazioni)
        {
            using (var k = new Rfc2898DeriveBytes(segreto, sale, iterazioni, HashAlgorithmName.SHA256)) return k.GetBytes(32);
        }

        internal static byte[] Hmac(byte[] chiave, string etichetta) { return Hmac(chiave, Encoding.UTF8.GetBytes(etichetta)); }

        internal static byte[] Hmac(byte[] chiave, byte[] dati)
        {
            using (var h = new HMACSHA256(chiave)) return h.ComputeHash(dati);
        }

        internal static byte[] Casuali(int n)
        {
            var b = new byte[n];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(b);
            return b;
        }

        static Aes NuovoAes(byte[] chiave, byte[] iv)
        {
            var a = Aes.Create();
            a.KeySize = 256; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7;
            a.Key = chiave; a.IV = iv;
            return a;
        }

        internal static byte[] AesCifra(byte[] chiave, byte[] iv, byte[] dati)
        {
            using (var a = NuovoAes(chiave, iv))
            using (var c = a.CreateEncryptor()) return c.TransformFinalBlock(dati, 0, dati.Length);
        }

        /// <summary>Con una chiave sbagliata di solito lancia CryptographicException; chi chiama controlla comunque la firma.</summary>
        internal static byte[] AesApri(byte[] chiave, byte[] iv, byte[] dati)
        {
            using (var a = NuovoAes(chiave, iv))
            using (var c = a.CreateDecryptor()) return c.TransformFinalBlock(dati, 0, dati.Length);
        }
    }
}
