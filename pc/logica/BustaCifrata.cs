// La busta cifrata tra PC e iPhone (spec app-iphone-compagna, "Busta cifrata"): AES-256-GCM con la chiave
// del collegamento, nonce casuale da 12 byte, tag da 16 byte, dati associati "quantoresta-v1".
// Sul filo: nonce ‖ cifrato ‖ tag. Il .NET Framework non ha AesGcm: si usa BCrypt di Windows.
using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace QuantoResta
{
    public static class BustaCifrata
    {
        public const string Etichetta = "quantoresta-v1";
        const int Nonce = 12, Tag = 16, Chiave = 32;

        public static byte[] Chiudi(byte[] chiave, byte[] testo)
        {
            return Chiudi(chiave, Codice.Casuali(Nonce), testo);
        }

        public static byte[] Chiudi(byte[] chiave, byte[] nonce, byte[] testo)
        {
            if (chiave == null || chiave.Length != Chiave) throw new ArgumentException("La chiave deve avere 32 byte");
            if (nonce == null || nonce.Length != Nonce) throw new ArgumentException("Il nonce deve avere 12 byte");
            if (testo == null) throw new ArgumentException("Manca il testo");
            var cifrato = new byte[testo.Length];
            var tag = new byte[Tag];
            uint stato = Esegui(true, chiave, nonce, testo, cifrato, tag);
            if (stato != 0) throw new CryptographicException("Cifratura non riuscita (0x" + stato.ToString("X8") + ")");
            var busta = new byte[Nonce + cifrato.Length + Tag];
            Buffer.BlockCopy(nonce, 0, busta, 0, Nonce);
            Buffer.BlockCopy(cifrato, 0, busta, Nonce, cifrato.Length);
            Buffer.BlockCopy(tag, 0, busta, Nonce + cifrato.Length, Tag);
            return busta;
        }

        /// <summary>Il testo, oppure null se la busta è toccata, la chiave è sbagliata o la busta è troppo corta.</summary>
        public static byte[] Apri(byte[] chiave, byte[] busta)
        {
            if (chiave == null || chiave.Length != Chiave || busta == null || busta.Length < Nonce + Tag) return null;
            var nonce = new byte[Nonce];
            var cifrato = new byte[busta.Length - Nonce - Tag];
            var tag = new byte[Tag];
            Buffer.BlockCopy(busta, 0, nonce, 0, Nonce);
            Buffer.BlockCopy(busta, Nonce, cifrato, 0, cifrato.Length);
            Buffer.BlockCopy(busta, Nonce + cifrato.Length, tag, 0, Tag);
            var testo = new byte[cifrato.Length];
            uint stato = Esegui(false, chiave, nonce, cifrato, testo, tag);
            // Tag sbagliato (0xC000A002) o qualunque altro errore: la busta non si apre.
            return stato == 0 ? testo : null;
        }

        // ---------- BCrypt ----------

        static uint Esegui(bool cifra, byte[] chiave, byte[] nonce, byte[] ingresso, byte[] uscita, byte[] tag)
        {
            IntPtr alg = IntPtr.Zero, k = IntPtr.Zero;
            byte[] aad = Encoding.UTF8.GetBytes(Etichetta);
            GCHandle hNonce = GCHandle.Alloc(nonce, GCHandleType.Pinned);
            GCHandle hAad = GCHandle.Alloc(aad, GCHandleType.Pinned);
            GCHandle hTag = GCHandle.Alloc(tag, GCHandleType.Pinned);
            try
            {
                uint s = BCryptOpenAlgorithmProvider(out alg, "AES", null, 0);
                if (s != 0) return s;
                byte[] modo = Encoding.Unicode.GetBytes("ChainingModeGCM\0");
                s = BCryptSetProperty(alg, "ChainingMode", modo, modo.Length, 0);
                if (s != 0) return s;
                s = BCryptGenerateSymmetricKey(alg, out k, IntPtr.Zero, 0, chiave, chiave.Length, 0);
                if (s != 0) return s;
                var info = new InfoGcm
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(InfoGcm)),
                    dwInfoVersion = 1,
                    pbNonce = hNonce.AddrOfPinnedObject(), cbNonce = (uint)nonce.Length,
                    pbAuthData = hAad.AddrOfPinnedObject(), cbAuthData = (uint)aad.Length,
                    pbTag = hTag.AddrOfPinnedObject(), cbTag = (uint)tag.Length
                };
                int scritti;
                s = cifra
                    ? BCryptEncrypt(k, ingresso, ingresso.Length, ref info, null, 0, uscita, uscita.Length, out scritti, 0)
                    : BCryptDecrypt(k, ingresso, ingresso.Length, ref info, null, 0, uscita, uscita.Length, out scritti, 0);
                if (s == 0 && scritti != uscita.Length) return 0xFFFFFFFF;
                return s;
            }
            finally
            {
                if (k != IntPtr.Zero) BCryptDestroyKey(k);
                if (alg != IntPtr.Zero) BCryptCloseAlgorithmProvider(alg, 0);
                hNonce.Free(); hAad.Free(); hTag.Free();
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct InfoGcm
        {
            public uint cbSize;
            public uint dwInfoVersion;
            public IntPtr pbNonce;
            public uint cbNonce;
            public IntPtr pbAuthData;
            public uint cbAuthData;
            public IntPtr pbTag;
            public uint cbTag;
            public IntPtr pbMacContext;
            public uint cbMacContext;
            public uint cbAAD;
            public ulong cbData;
            public uint dwFlags;
        }

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        static extern uint BCryptOpenAlgorithmProvider(out IntPtr phAlgorithm, string pszAlgId, string pszImplementation, uint dwFlags);

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        static extern uint BCryptSetProperty(IntPtr hObject, string pszProperty, byte[] pbInput, int cbInput, int dwFlags);

        [DllImport("bcrypt.dll")]
        static extern uint BCryptGenerateSymmetricKey(IntPtr hAlgorithm, out IntPtr phKey, IntPtr pbKeyObject, int cbKeyObject,
            byte[] pbSecret, int cbSecret, int dwFlags);

        [DllImport("bcrypt.dll")]
        static extern uint BCryptEncrypt(IntPtr hKey, byte[] pbInput, int cbInput, ref InfoGcm pPaddingInfo, byte[] pbIV, int cbIV,
            byte[] pbOutput, int cbOutput, out int pcbResult, int dwFlags);

        [DllImport("bcrypt.dll")]
        static extern uint BCryptDecrypt(IntPtr hKey, byte[] pbInput, int cbInput, ref InfoGcm pPaddingInfo, byte[] pbIV, int cbIV,
            byte[] pbOutput, int cbOutput, out int pcbResult, int dwFlags);

        [DllImport("bcrypt.dll")]
        static extern uint BCryptDestroyKey(IntPtr hKey);

        [DllImport("bcrypt.dll")]
        static extern uint BCryptCloseAlgorithmProvider(IntPtr hAlgorithm, uint dwFlags);
    }
}
