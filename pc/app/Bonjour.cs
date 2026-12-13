// L'annuncio del PC sulla rete di casa (spec app-iphone-compagna, "Trovarsi in rete"): servizio
// "Quanto Resta" di tipo _quantoresta._tcp, sulla porta per l'iPhone, con TXT id=<IdPc>.
// Usa DnsServiceRegister di Windows (dalla 10 1809). Un errore si scrive nel registro e basta:
// l'iPhone prova comunque l'ultimo indirizzo che ha funzionato e quelli del QR.
using System;
using System.Net;
using System.Runtime.InteropServices;

namespace QuantoResta.App
{
    static class Bonjour
    {
        const uint InAttesa = 9506; // DNS_REQUEST_PENDING: la registrazione continua in sottofondo
        static readonly object blocco = new object();
        static IntPtr richiesta = IntPtr.Zero;
        // Il richiamo deve restare vivo finché Windows può chiamarlo.
        static readonly Completato richiamo = Finito;

        public static void Registra(int porta, string idPc)
        {
            lock (blocco)
            {
                Togli();
                try
                {
                    string nome = "Quanto Resta._quantoresta._tcp.local";
                    string host = Dns.GetHostName() + ".local";
                    IntPtr istanza = DnsServiceConstructInstance(nome, host, IntPtr.Zero, IntPtr.Zero, (ushort)porta, 0, 0,
                        1, new[] { "id" }, new[] { idPc });
                    if (istanza == IntPtr.Zero) { Program.Registra("Bonjour: annuncio non preparato"); return; }
                    var r = new Richiesta
                    {
                        Version = 1,
                        InterfaceIndex = 0,
                        pServiceInstance = istanza,
                        pRegisterCompletionCallback = Marshal.GetFunctionPointerForDelegate(richiamo),
                        pQueryContext = IntPtr.Zero,
                        hCredentials = IntPtr.Zero,
                        unicastEnabled = 0
                    };
                    IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Richiesta)));
                    Marshal.StructureToPtr(r, p, false);
                    uint stato = DnsServiceRegister(p, IntPtr.Zero);
                    if (stato != InAttesa && stato != 0)
                    {
                        Program.Registra("Bonjour: annuncio non riuscito (" + stato + ")");
                        DnsServiceFreeInstance(istanza);
                        Marshal.FreeHGlobal(p);
                        return;
                    }
                    richiesta = p;
                }
                catch (Exception ex) // dnsapi troppo vecchia (EntryPointNotFound) o altro: niente annuncio
                {
                    Program.Registra("Bonjour non disponibile: " + ex.Message);
                }
            }
        }

        /// <summary>Toglie l'annuncio. La memoria della richiesta resta (pochi byte): Windows la usa ancora mentre finisce.</summary>
        public static void Togli()
        {
            lock (blocco)
            {
                if (richiesta == IntPtr.Zero) return;
                try { DnsServiceDeRegister(richiesta, IntPtr.Zero); }
                catch (Exception ex) { Program.Registra("Bonjour: annuncio non tolto: " + ex.Message); }
                richiesta = IntPtr.Zero;
            }
        }

        static void Finito(uint stato, IntPtr contesto, IntPtr istanza)
        {
            if (stato != 0) Program.Registra("Bonjour: Windows risponde " + stato);
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate void Completato(uint stato, IntPtr contesto, IntPtr istanza);

        [StructLayout(LayoutKind.Sequential)]
        struct Richiesta
        {
            public uint Version;
            public uint InterfaceIndex;
            public IntPtr pServiceInstance;
            public IntPtr pRegisterCompletionCallback;
            public IntPtr pQueryContext;
            public IntPtr hCredentials;
            public int unicastEnabled;
        }

        [DllImport("dnsapi.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr DnsServiceConstructInstance(string pServiceName, string pHostName, IntPtr pIp4, IntPtr pIp6,
            ushort wPort, ushort wPriority, ushort wWeight, uint dwPropertiesCount,
            [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] keys,
            [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] values);

        [DllImport("dnsapi.dll")]
        static extern void DnsServiceFreeInstance(IntPtr pInstance);

        [DllImport("dnsapi.dll")]
        static extern uint DnsServiceRegister(IntPtr pRequest, IntPtr pCancel);

        [DllImport("dnsapi.dll")]
        static extern uint DnsServiceDeRegister(IntPtr pRequest, IntPtr pCancel);
    }
}
