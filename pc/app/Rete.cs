// L'unico posto dove il programma scarica qualcosa da internet (prezzi, cambi BCE, valori della quota).
using System;
using System.IO;
using System.Net;
using System.Text;

namespace QuantoResta.App
{
    static class Rete
    {
        /// <summary>GET semplice; null per un errore o una risposta diversa da 200.</summary>
        public static string Scarica(string url)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                req.UserAgent = "QuantoResta";
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var r = (HttpWebResponse)req.GetResponse())
                {
                    if (r.StatusCode != HttpStatusCode.OK) return null;
                    using (var s = r.GetResponseStream())
                    using (var lettore = new StreamReader(s, Encoding.UTF8)) return lettore.ReadToEnd();
                }
            }
            catch (WebException) { return null; }
            catch (IOException) { return null; }
            catch (UriFormatException) { return null; }
            catch (NotSupportedException) { return null; }
        }
    }
}
