// Lo scambio con l'iPhone (spec app-iphone-compagna, "Scambio"): il telefono manda le spese segnate da lui,
// il PC le salva con le regole di sempre e risponde con quelle ricevute, quelle rifiutate e il riepilogo
// del mese. Una spesa sbagliata non blocca le altre. Qui non c'è rete né cifratura: vedi ScambioCifrato.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta
{
    public static partial class Api
    {
        static readonly string[] TipiDalTelefono = { "spesa", "entrata", "portafoglio" };
        static readonly string[] FontiDalTelefono = { "iphone", "sms" };
        /// <summary>I soli campi di una spesa che il telefono può scrivere.</summary>
        static readonly string[] CampiDalTelefono =
            { "id", "data", "centesimi", "descrizione", "esercente", "categoria", "conto", "tipo", "portafoglio", "provvisorio", "fonte", "chiave", "nota" };
        static readonly string[] TipiUltime = { "spesa", "portafoglio", "entrata", "stipendio", "carico" };
        const int UltimeAlMassimo = 30;

        public static string ScambioIphone(Archivio a, Codice codice, string nomePc, string richiestaJson, DateTime adesso)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var richiesta = (Dictionary<string, object>)js.DeserializeObject(richiestaJson);
            long ms = (long)(adesso.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            var ricevuti = new List<string>();
            var rifiutati = new List<Dictionary<string, object>>();
            object elenco;
            if (richiesta.TryGetValue("movimenti", out elenco) && elenco is IEnumerable)
            {
                foreach (var voce in (IEnumerable)elenco)
                {
                    var campi = voce as Dictionary<string, object>;
                    string id = campi != null && campi.ContainsKey("id") ? campi["id"] as string : null;
                    try
                    {
                        if (campi == null) throw new ErroreApi(400, "Dati non validi");
                        RiceviDalTelefono(a, js, campi, ms);
                        ricevuti.Add(id);
                    }
                    catch (Exception e)
                    {
                        if (!(e is ErroreApi || e is ArgumentException || e is InvalidOperationException || e is FormatException || e is InvalidCastException))
                            throw;
                        var r = new Dictionary<string, object>();
                        r["id"] = id ?? "";
                        r["errore"] = e is ErroreApi ? e.Message : "Dati non validi: " + e.Message;
                        rifiutati.Add(r);
                    }
                }
            }
            var risposta = new Dictionary<string, object>();
            risposta["ricevuti"] = ricevuti;
            risposta["rifiutati"] = rifiutati;
            object vuole;
            if (richiesta.TryGetValue("riepilogo", out vuole) && vuole is bool && (bool)vuole)
                risposta["riepilogo"] = Riepilogo(a.Dati, codice, nomePc, adesso, ms);
            return js.Serialize(risposta);
        }

        static void RiceviDalTelefono(Archivio a, JavaScriptSerializer js, Dictionary<string, object> campi, long ms)
        {
            string id = campi.ContainsKey("id") ? campi["id"] as string : null;
            if (string.IsNullOrEmpty(id) || id.Length > 64) throw new ErroreApi(400, "Manca l'identificativo");
            string tipo = campi.ContainsKey("tipo") ? campi["tipo"] as string : null;
            if (!TipiDalTelefono.Contains(tipo)) throw new ErroreApi(400, "Dal telefono si segnano solo spese ed entrate");

            var pulita = new Dictionary<string, object>();
            foreach (var c in CampiDalTelefono) if (campi.ContainsKey(c)) pulita[c] = campi[c];
            string fonte = pulita.ContainsKey("fonte") ? pulita["fonte"] as string : null;
            if (!FontiDalTelefono.Contains(fonte)) pulita["fonte"] = fonte = "iphone";
            bool eliminato = campi.ContainsKey("eliminato") && campi["eliminato"] is bool && (bool)campi["eliminato"];
            long modificato = campi.ContainsKey("modificato") && campi["modificato"] != null ? Convert.ToInt64(campi["modificato"]) : 0;
            string chiave = pulita.ContainsKey("chiave") ? pulita["chiave"] as string : null;
            var d = a.Dati;

            var esistente = d.movimenti.FirstOrDefault(m => m.id == id);
            if (esistente != null)
            {
                // Ricevuta comunque: il telefono la segna come "sul PC" (spec §7.3, vince il modificato più recente).
                if (!FontiDalTelefono.Contains(esistente.fonte)) throw new ErroreApi(409, "Questa spesa si cambia solo dal PC");
                if (modificato <= esistente.modificato) return;
                if (eliminato) { if (!esistente.eliminato) a.Elimina("movimenti", id, ms); return; }
                var nuova = Json.Leggi<Movimento>(js.Serialize(pulita));
                if (!esistente.eliminato && UgualeDalTelefono(esistente, nuova)) return;
                SalvaMovimento(a, js.Serialize(pulita), ms);
                return;
            }
            if (eliminato) return;
            if (fonte == "sms" && !string.IsNullOrEmpty(chiave)
                && d.movimenti.Any(m => !m.eliminato && m.fonte == "sms" && m.chiave == chiave)) return;
            SalvaMovimento(a, js.Serialize(pulita), ms);
        }

        static bool UgualeDalTelefono(Movimento x, Movimento y)
        {
            return x.data == y.data && x.centesimi == y.centesimi && x.descrizione == y.descrizione && x.esercente == y.esercente
                && (y.categoria == null || x.categoria == y.categoria) && x.conto == y.conto && x.tipo == y.tipo
                && x.portafoglio == y.portafoglio && x.provvisorio == y.provvisorio && x.nota == y.nota;
        }

        /// <summary>Solo il mese in corso: niente risparmi, buste, pagamenti fissi o regole.</summary>
        static Dictionary<string, object> Riepilogo(Dati d, Codice codice, string nomePc, DateTime adesso, long ms)
        {
            string oggi = Giorni.Data(adesso.Date);
            string mese = oggi.Substring(0, 7);
            var calcolo = Calcolo.Mese(d, mese, oggi);
            var m = new Dictionary<string, object>();
            m["mese"] = calcolo.mese;
            m["entrate"] = calcolo.entrate;
            m["entrateStimate"] = calcolo.entrateStimate;
            m["messiDaParte"] = calcolo.messiDaParte;
            m["spese"] = calcolo.spese;
            m["speseFisse"] = calcolo.speseFisse;
            m["speseVariabili"] = calcolo.speseVariabili;
            m["daPagare"] = calcolo.daPagare;
            m["tiRestano"] = calcolo.tiRestano;
            m["giorniRimasti"] = calcolo.giorniRimasti;
            m["alGiorno"] = calcolo.alGiorno;

            var elenco = Saldi.Elenco(d, oggi);
            var saldi = new Dictionary<string, object>();
            saldi["conti"] = elenco.conti.Select(c =>
            {
                var x = new Dictionary<string, object>();
                x["conto"] = c.conto; x["nome"] = c.nome; x["tipo"] = c.tipo; x["seguito"] = c.seguito; x["centesimi"] = c.centesimi;
                return x;
            }).ToList();
            saldi["totale"] = elenco.totale;
            saldi["qualcunoSeguito"] = elenco.qualcunoSeguito;

            var daDividere = new Dictionary<string, object>();
            foreach (var p in Elenchi.Portafogli) daDividere[p] = Portafogli.DaDividere(d.movimenti, p);

            var ultime = d.movimenti
                .Where(x => Valido(x) && TipiUltime.Contains(x.tipo) && x.data != null && x.data.StartsWith(mese + "-", StringComparison.Ordinal))
                .OrderByDescending(x => x.data, StringComparer.Ordinal).ThenByDescending(x => x.modificato)
                .Take(UltimeAlMassimo)
                .Select(x =>
                {
                    var u = new Dictionary<string, object>();
                    u["id"] = x.id; u["data"] = x.data; u["centesimi"] = x.centesimi; u["descrizione"] = x.descrizione;
                    u["categoria"] = x.categoria; u["conto"] = x.conto; u["tipo"] = x.tipo; u["portafoglio"] = x.portafoglio;
                    u["provvisorio"] = x.provvisorio; u["fonte"] = x.fonte;
                    return u;
                }).ToList();

            var categorie = d.categorie.Where(c => !c.eliminato && !c.sistema).OrderBy(c => c.ordine).Select(c =>
            {
                var x = new Dictionary<string, object>();
                x["id"] = c.id; x["nome"] = c.nome;
                return x;
            }).ToList();

            var r = new Dictionary<string, object>();
            r["versione"] = 1;
            r["pc"] = nomePc ?? "";
            r["ora"] = ms;
            r["oggi"] = oggi;
            r["mese"] = m;
            r["saldi"] = saldi;
            r["daDividere"] = daDividere;
            r["ultime"] = ultime;
            r["categorie"] = categorie;
            r["codice"] = codice == null ? null : codice.PerIphone();
            return r;
        }
    }
}
