// Il collegamento con l'iPhone (spec app-iphone-compagna, "Collegamento, la prima volta"): la chiave AES
// da 32 byte, l'identificativo del PC e l'ultimo contatore accettato per ogni dispositivo.
// In iphone.json la chiave è protetta da Windows (DPAPI, utente corrente), mai in chiaro.
// Non va nelle copie di sicurezza: dopo un ripristino si ricollega.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace QuantoResta
{
    public class FileCollegamento
    {
        public int versione { get; set; }
        public string idPc { get; set; }
        /// <summary>Chiave del collegamento protetta con DPAPI; null = nessun iPhone collegato.</summary>
        public string chiave { get; set; }
        public Dictionary<string, long> contatori { get; set; }
        /// <summary>Millisecondi dal 1970 dell'ultimo scambio accettato.</summary>
        public long? ultimoContatto { get; set; }
    }

    public class Collegamento
    {
        static readonly byte[] Entropia = Encoding.UTF8.GetBytes("QuantoResta-iphone");

        readonly string percorso;
        readonly object blocco = new object();
        readonly FileCollegamento f;
        byte[] chiave;

        public Collegamento(string percorsoFile)
        {
            percorso = percorsoFile;
            FileCollegamento letto = null;
            if (File.Exists(percorso))
            {
                try { letto = Json.Leggi<FileCollegamento>(File.ReadAllText(percorso)); }
                catch (Exception) { letto = null; }
            }
            if (letto == null || string.IsNullOrEmpty(letto.idPc))
                letto = new FileCollegamento { versione = 1, idPc = Guid.NewGuid().ToString("N") };
            if (letto.contatori == null) letto.contatori = new Dictionary<string, long>();
            f = letto;
            if (!string.IsNullOrEmpty(f.chiave))
            {
                try { chiave = ProtectedData.Unprotect(Convert.FromBase64String(f.chiave), Entropia, DataProtectionScope.CurrentUser); }
                catch (Exception) { chiave = null; }
                if (chiave != null && chiave.Length != 32) chiave = null;
            }
        }

        public bool Attivo { get { lock (blocco) return chiave != null; } }

        /// <summary>Una copia della chiave, o null se nessun iPhone è collegato.</summary>
        public byte[] Chiave { get { lock (blocco) return chiave == null ? null : (byte[])chiave.Clone(); } }

        public string IdPc { get { return f.idPc; } }

        public long? UltimoContatto { get { lock (blocco) return f.ultimoContatto; } }

        /// <summary>Crea una chiave nuova (quella vecchia smette di valere) e restituisce il testo del QR.</summary>
        public string Nuovo(string nomePc, string[] indirizzi, int porta)
        {
            lock (blocco)
            {
                byte[] k = Codice.Casuali(32);
                f.chiave = Convert.ToBase64String(ProtectedData.Protect(k, Entropia, DataProtectionScope.CurrentUser));
                f.contatori = new Dictionary<string, long>();
                f.ultimoContatto = null;
                Salva();
                chiave = k;
                var qr = new Dictionary<string, object>();
                qr["v"] = 1;
                qr["pc"] = nomePc ?? "";
                qr["id"] = f.idPc;
                qr["ip"] = indirizzi ?? new string[0];
                qr["porta"] = porta;
                qr["k"] = Convert.ToBase64String(k);
                return Json.Scrivi(qr);
            }
        }

        public void Scollega()
        {
            lock (blocco)
            {
                f.chiave = null;
                f.contatori = new Dictionary<string, long>();
                f.ultimoContatto = null;
                Salva();
                chiave = null;
            }
        }

        /// <summary>Vero solo se il contatore supera l'ultimo accettato per quel dispositivo; allora lo salva.</summary>
        public bool AccettaContatore(string dispositivo, long contatore, DateTime adesso)
        {
            lock (blocco)
            {
                if (chiave == null || string.IsNullOrEmpty(dispositivo)) return false;
                long ultimo;
                if (f.contatori.TryGetValue(dispositivo, out ultimo) && contatore <= ultimo) return false;
                f.contatori[dispositivo] = contatore;
                long ms = (long)(adesso.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                if (f.ultimoContatto == null || ms > f.ultimoContatto.Value) f.ultimoContatto = ms;
                Salva();
                return true;
            }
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
    }
}
