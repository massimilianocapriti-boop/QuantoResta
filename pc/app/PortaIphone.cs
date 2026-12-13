// La porta per l'iPhone (spec app-iphone-compagna, "Trovarsi in rete"): 47818 su tutte le schede di rete,
// in prova 47819 e solo su 127.0.0.1 (così le prove non fanno comparire il firewall).
// Risponde solo a POST /iphone con una busta cifrata; tutto il resto riceve "400" senza corpo.
// Non guarda la sessione della finestra: le spese passano anche con Windows bloccato.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace QuantoResta.App
{
    static class PortaIphone
    {
        const int CorpoMassimo = 1024 * 1024;
        static readonly object blocco = new object();
        static TcpListener ascolto;

        public static bool InAscolto { get { lock (blocco) return ascolto != null; } }

        /// <summary>Apre la porta; un errore si scrive nel registro e non ferma il programma.</summary>
        public static void Avvia(int porta, bool soloQuestoPc)
        {
            lock (blocco)
            {
                if (ascolto != null) return;
                try
                {
                    var l = new TcpListener(soloQuestoPc ? IPAddress.Loopback : IPAddress.Any, porta);
                    Server.NonEreditare(l.Server);
                    l.Start();
                    ascolto = l;
                }
                catch (SocketException ex)
                {
                    Program.Registra("Porta per l'iPhone " + porta + " non aperta: " + ex.Message);
                    return;
                }
                var questo = ascolto;
                var t = new Thread(delegate () { Accetta(questo); });
                t.IsBackground = true;
                t.Start();
            }
        }

        public static void Ferma()
        {
            lock (blocco)
            {
                try { if (ascolto != null) ascolto.Stop(); } catch (Exception) { }
                ascolto = null;
            }
        }

        static void Accetta(TcpListener l)
        {
            while (true)
            {
                TcpClient c;
                try { c = l.AcceptTcpClient(); } catch (Exception) { return; }
                ThreadPool.QueueUserWorkItem(delegate { Gestisci(c); });
            }
        }

        static void Gestisci(TcpClient c)
        {
            using (c)
            {
                try
                {
                    Server.NonEreditare(c.Client);
                    c.ReceiveTimeout = 10000;
                    c.SendTimeout = 10000;
                    var s = c.GetStream();
                    string metodo, percorso;
                    Dictionary<string, string> h;
                    byte[] corpo;
                    if (!Server.LeggiRichiesta(s, CorpoMassimo, out metodo, out percorso, out h, out corpo)) { Invia(s, null); return; }
                    if (metodo != "POST" || percorso != "/iphone") { Invia(s, null); return; }
                    byte[] risposta;
                    try
                    {
                        lock (Program.Blocco)
                        {
                            DateTime adesso = DateTime.Now;
                            risposta = ScambioCifrato.Gestisci(Program.Collegamento, delegate (string r)
                            {
                                return Api.ScambioIphone(Program.Archivio, Program.Sicurezza.Codice, Environment.MachineName, r, adesso);
                            }, corpo, adesso);
                        }
                    }
                    catch (Exception ex)
                    {
                        Program.Registra("Scambio con l'iPhone non riuscito: " + ex.Message);
                        risposta = null;
                    }
                    Invia(s, risposta);
                }
                catch (Exception ex) { Program.Registra("Richiesta dall'iPhone non riuscita: " + ex.Message); }
            }
        }

        /// <summary>200 con la busta cifrata, oppure 400 senza corpo.</summary>
        static void Invia(Stream s, byte[] busta)
        {
            int n = busta == null ? 0 : busta.Length;
            string testa = (busta == null ? "HTTP/1.1 400 Bad Request\r\n" : "HTTP/1.1 200 OK\r\n")
                + "Content-Type: application/octet-stream\r\n"
                + "Content-Length: " + n + "\r\n"
                + "Cache-Control: no-store\r\n"
                + "Connection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(testa);
            s.Write(hb, 0, hb.Length);
            if (n > 0) s.Write(busta, 0, n);
            s.Flush();
        }
    }
}
