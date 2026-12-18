// Chi può leggere e cambiare i dati (spec codice-sblocco). Dopo il codice si apre una sessione (un token
// nel cookie qr-sessione) che scade dopo 5 minuti senza richieste. Le modifiche ai valori importanti
// chiedono di nuovo il codice: la conferma vale 5 minuti. Le sessioni stanno solo in memoria.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public class Sicurezza
    {
        public const int MinutiSessione = 5, MinutiConferma = 5;

        class Sessione { public long ultimoUso; public long confermatoFino; }

        readonly Codice codice;
        readonly Dictionary<string, Sessione> sessioni = new Dictionary<string, Sessione>(StringComparer.Ordinal);
        readonly object blocco = new object();

        public Sicurezza(Codice codice) { this.codice = codice; }

        public Codice Codice { get { return codice; } }

        /// <summary>Le modifiche che chiedono di nuovo il codice. Le spese di tutti i giorni no.</summary>
        public static bool RichiedeConferma(string metodo, string percorso, string corpo)
        {
            var p = SoloPercorso(percorso).Trim('/').Split('/');
            if (p.Length < 2 || p[0] != "api") return false;
            if (metodo == "DELETE") return true;
            if (metodo != "POST") return false;
            if (p.Length >= 4 && p[3] == "ripristina") return false; // "Annulla" dopo un'eliminazione
            switch (p[1])
            {
                case "ricorrenti":
                case "spostamenti-fissi":
                case "impostazioni":
                case "risparmi":
                case "valori-risparmio":
                case "titoli":
                case "operazioni":
                case "copie":
                case "saldi":
                case "iphone": // il QR mostra la chiave del collegamento
                    return true;
                case "movimenti":
                    if (p.Length != 2) return false;
                    try
                    {
                        var m = Json.Leggi<Movimento>(corpo);
                        return m != null && (m.tipo == "spostamento" || m.tipo == "allineamento");
                    }
                    catch (Exception) { return false; }
            }
            return false;
        }

        public bool Sbloccato(string token, DateTime adesso)
        {
            lock (blocco) return Trova(token, Ms(adesso)) != null;
        }

        /// <summary>null = la richiesta può andare avanti; altrimenti la risposta da dare (401 o 403).</summary>
        public Risposta Controlla(string metodo, string percorso, string corpo, string token, DateTime adesso)
        {
            string solo = SoloPercorso(percorso);
            if (metodo == "GET" && (solo == "/api/stato" || solo == "/api/apri")) return null;
            if (solo == "/api/codice" || solo.StartsWith("/api/codice/", StringComparison.Ordinal)) return null; // GestisciCodice
            long ms = Ms(adesso);
            lock (blocco)
            {
                var s = Trova(token, ms);
                if (s == null) return Bloccato();
                s.ultimoUso = ms;
                if (RichiedeConferma(metodo, percorso, corpo) && s.confermatoFino <= ms)
                    return Risposta(403, new Dictionary<string, object> { { "errore", "Per salvare questa modifica serve il codice" }, { "serveCodice", true } });
                return null;
            }
        }

        /// <summary>/api/codice e /api/codice/*. nuovoToken: null = cookie invariato, "" = da cancellare.</summary>
        public Risposta GestisciCodice(string metodo, string percorso, string corpo, string token, DateTime adesso, out string nuovoToken)
        {
            nuovoToken = null;
            string solo = SoloPercorso(percorso);
            string azione = solo == "/api/codice" ? "" : solo.StartsWith("/api/codice/", StringComparison.Ordinal) ? solo.Substring(12) : null;
            long ms = Ms(adesso);
            try
            {
                var c = Corpo(corpo);
                switch (metodo + " " + azione)
                {
                    case "GET ":
                        return Ok(new Dictionary<string, object>
                        {
                            { "impostato", codice.Impostato },
                            { "sbloccato", Sbloccato(token, adesso) },
                            { "attesa", codice.SecondiDiAttesa(adesso) }
                        });
                    case "POST imposta":
                        {
                            string riserva = codice.Imposta(Testo(c, "codice"));
                            nuovoToken = NuovaSessione(ms);
                            return Ok(new Dictionary<string, object> { { "riserva", riserva } });
                        }
                    case "POST sblocca":
                        Esito(codice.Prova(Testo(c, "codice"), adesso), "Codice sbagliato");
                        nuovoToken = NuovaSessione(ms);
                        return Ok(new Dictionary<string, object>());
                    case "POST riserva":
                        {
                            string nuovo = Testo(c, "nuovo");
                            ControllaNuovo(nuovo);
                            Esito(codice.ProvaRiserva(Testo(c, "riserva"), adesso), "Codice di riserva sbagliato");
                            codice.Cambia(nuovo);
                            nuovoToken = NuovaSessione(ms);
                            return Ok(new Dictionary<string, object>());
                        }
                    case "POST blocca":
                        lock (blocco) if (token != null) sessioni.Remove(token);
                        nuovoToken = "";
                        return Ok(new Dictionary<string, object>());
                    case "POST conferma":
                        {
                            if (Usa(token, ms) == null) return Bloccato();
                            Esito(codice.Prova(Testo(c, "codice"), adesso), "Codice sbagliato");
                            lock (blocco)
                            {
                                var s = Trova(token, ms);
                                if (s == null) return Bloccato();
                                s.confermatoFino = ms + MinutiConferma * 60000L;
                            }
                            return Ok(new Dictionary<string, object>());
                        }
                    case "POST cambia":
                        {
                            if (Usa(token, ms) == null) return Bloccato();
                            string nuovo = Testo(c, "nuovo");
                            ControllaNuovo(nuovo);
                            Esito(codice.Prova(Testo(c, "attuale"), adesso), "Codice sbagliato");
                            codice.Cambia(nuovo);
                            return Ok(new Dictionary<string, object>());
                        }
                    case "POST nuova-riserva":
                        if (Usa(token, ms) == null) return Bloccato();
                        Esito(codice.Prova(Testo(c, "codice"), adesso), "Codice sbagliato");
                        return Ok(new Dictionary<string, object> { { "riserva", codice.NuovaRiserva() } });
                    case "POST attivo":
                        if (Usa(token, ms) == null) return Bloccato();
                        return Ok(new Dictionary<string, object>());
                }
                return Risposta(404, new Dictionary<string, object> { { "errore", "Pagina sconosciuta" } });
            }
            catch (ErroreApi e) { return Risposta(e.Codice, new Dictionary<string, object> { { "errore", e.Message } }); }
        }

        /// <summary>Blocco di Windows, sospensione: tutte le finestre chiedono di nuovo il codice.</summary>
        public void BloccaTutto()
        {
            lock (blocco) sessioni.Clear();
        }

        // ---------- interno ----------

        Sessione Trova(string token, long ms)
        {
            foreach (var k in sessioni.Where(kv => ms - kv.Value.ultimoUso >= MinutiSessione * 60000L).Select(kv => kv.Key).ToList())
                sessioni.Remove(k);
            Sessione s;
            return token != null && sessioni.TryGetValue(token, out s) ? s : null;
        }

        Sessione Usa(string token, long ms)
        {
            lock (blocco)
            {
                var s = Trova(token, ms);
                if (s != null) s.ultimoUso = ms;
                return s;
            }
        }

        string NuovaSessione(long ms)
        {
            string token = Convert.ToBase64String(Codice.Casuali(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            lock (blocco) sessioni[token] = new Sessione { ultimoUso = ms };
            return token;
        }

        static void ControllaNuovo(string nuovo)
        {
            string motivo = Codice.Controlla(nuovo);
            if (motivo != null) throw new ErroreApi(400, motivo);
        }

        static void Esito(ProvaCodice p, string sbagliato)
        {
            if (p.esito == EsitoCodice.Attendi) throw new ErroreApi(429, "Troppi tentativi: riprova tra " + Codice.TestoAttesa(p.secondi));
            if (p.esito == EsitoCodice.Sbagliato) throw new ErroreApi(400, sbagliato);
        }

        static Dictionary<string, object> Corpo(string corpo)
        {
            if (string.IsNullOrWhiteSpace(corpo)) return new Dictionary<string, object>();
            try { return Json.Leggi<Dictionary<string, object>>(corpo) ?? new Dictionary<string, object>(); }
            catch (Exception) { throw new ErroreApi(400, "Dati non validi"); }
        }

        static string Testo(Dictionary<string, object> c, string chiave)
        {
            object v;
            return c.TryGetValue(chiave, out v) ? v as string : null;
        }

        static string SoloPercorso(string percorso)
        {
            int q = (percorso ?? "").IndexOf('?');
            return q >= 0 ? percorso.Substring(0, q) : (percorso ?? "");
        }

        static Risposta Bloccato()
        {
            return Risposta(401, new Dictionary<string, object> { { "errore", "Quanto Resta è bloccato" }, { "bloccato", true } });
        }

        static Risposta Ok(object o) { return Risposta(200, o); }

        static Risposta Risposta(int codice, object o) { return new Risposta { codice = codice, json = Json.Scrivi(o) }; }

        static long Ms(DateTime adesso)
        {
            return (long)(adesso.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }
    }
}
