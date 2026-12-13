// Rotte dei risparmi: /api/risparmi, /api/valori-risparmio, /api/azioni, /api/titoli, /api/operazioni.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuantoResta
{
    public static partial class Api
    {
        static readonly Regex SiglaValida = new Regex(@"^[A-Za-z0-9.\-=^]{1,20}$");

        static bool InstradaRisparmi(Archivio a, Quotazioni q, string metodo, string risorsa, string id, string azione,
            string corpo, long ms, string oggi, DateTime adesso, out object r)
        {
            var d = a.Dati;
            r = null;
            switch (risorsa + " " + metodo + " " + (id == null ? "-" : azione == null ? "id" : azione))
            {
                case "risparmi GET -": r = Riepilogo(d, q, oggi, adesso); break;
                case "risparmi GET id": r = Dettaglio(d, q, id, oggi); break;
                case "risparmi POST -": r = SalvaRisparmio(a, corpo, ms); break;
                case "risparmi DELETE id": a.Elimina("risparmi", id, ms); r = new Dictionary<string, object>(); break;
                case "risparmi POST ripristina": a.Ripristina("risparmi", id, ms); r = a.Trova("risparmi", id); break;

                case "valori-risparmio POST -": r = SalvaValore(a, corpo, ms); break;
                case "valori-risparmio DELETE id": r = EliminaValore(a, id, ms); break;
                case "valori-risparmio POST ripristina": a.Ripristina("valori-risparmio", id, ms); r = a.Trova("valori-risparmio", id); break;

                case "azioni GET -": r = Azioni.Calcola(d, q, adesso); break;

                case "titoli POST -": r = SalvaTitolo(a, corpo, ms); break;
                case "titoli DELETE id": a.Elimina("titoli", id, ms); r = new Dictionary<string, object>(); break;
                case "titoli POST ripristina": r = RipristinaTitolo(a, id, ms); break;
                case "titoli POST prezzo": r = PrezzoAMano(d, q, id, corpo, ms, oggi); break;

                case "operazioni POST -": r = SalvaOperazione(a, corpo, ms); break;
                case "operazioni DELETE id": r = EliminaOperazione(a, id, ms); break;
                case "operazioni POST ripristina": a.Ripristina("operazioni", id, ms); r = a.Trova("operazioni", id); break;

                default: return false;
            }
            return true;
        }

        // ---------- riepilogo e dettaglio ----------

        static RisultatoRisparmio CalcolaRisparmio(Dati d, Quotazioni q, Risparmio r, string oggi)
        {
            Dictionary<string, decimal> mesi = null;
            if (r.modo == "quote" && !string.IsNullOrEmpty(r.paginaQuota)) q.quote.TryGetValue(r.paginaQuota, out mesi);
            return Risparmi.Calcola(d, r, oggi, mesi);
        }

        static object Riepilogo(Dati d, Quotazioni q, string oggi, DateTime adesso)
        {
            var voci = d.risparmi.Where(r => !r.eliminato).OrderBy(r => r.ordine).ThenBy(r => r.nome, StringComparer.CurrentCulture)
                .Select(r => CalcolaRisparmio(d, q, r, oggi)).ToList();
            var azioni = Azioni.Calcola(d, q, adesso);
            azioni.puntiValore = new List<Punto>();
            azioni.puntiPagato = new List<Punto>();
            azioni.operazioni = new List<Operazione>();

            long? totale = null;
            var date = new List<string>();
            foreach (var v in voci.Where(v => v.valore.HasValue)) { totale = (totale ?? 0) + v.valore.Value; date.Add(v.dataValore); }
            var possedute = azioni.righe.Where(x => x.quantita != 0).ToList();
            if (azioni.valore.HasValue && possedute.Count > 0)
            {
                totale = (totale ?? 0) + azioni.valore.Value;
                date.AddRange(possedute.Select(x => x.dataPrezzo));
            }
            date = date.Where(x => Giorni.DataValida(x)).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            return new Dictionary<string, object>
            {
                { "voci", voci }, { "azioni", azioni }, { "totale", totale },
                // Solo quando le date sono diverse: serve per l'avviso sotto il totale.
                { "dataPiuVecchia", date.Count > 1 ? date[0] : null }
            };
        }

        static object Dettaglio(Dati d, Quotazioni q, string id, string oggi)
        {
            var r = d.risparmi.FirstOrDefault(x => x.id == id && !x.eliminato);
            if (r == null) throw new ErroreApi(404, "Risparmio sconosciuto");
            return new Dictionary<string, object>
            {
                { "risparmio", r },
                { "risultato", CalcolaRisparmio(d, q, r, oggi) },
                { "valori", d.valoriRisparmio.Where(v => !v.eliminato && v.risparmio == id)
                    .OrderByDescending(v => v.data, StringComparer.Ordinal).ThenByDescending(v => v.seq).ToList() },
                { "contributi", Risparmi.Contributi(d, r).OrderByDescending(c => c.mese, StringComparer.Ordinal).ToList() },
                { "movimenti", d.movimenti.Where(m => Valido(m) && m.tipo == "spostamento" && m.risparmio == id)
                    .OrderByDescending(m => m.data, StringComparer.Ordinal).ToList() }
            };
        }

        // ---------- risparmi e valori ----------

        static Risparmio SalvaRisparmio(Archivio a, string corpo, long ms)
        {
            var campi = Oggetto(corpo);
            var r = Json.Leggi<Risparmio>(corpo);
            var d = a.Dati;
            if (string.IsNullOrWhiteSpace(r.nome)) throw new ErroreApi(400, "Manca il nome");
            r.nome = r.nome.Trim();
            if (!Elenchi.TipiRisparmio.Contains(r.tipo)) throw new ErroreApi(400, "Tipo non valido");
            if (string.IsNullOrEmpty(r.modo)) r.modo = "valore";
            if (!Elenchi.ModiRisparmio.Contains(r.modo)) throw new ErroreApi(400, "Modo non valido");
            if (r.tipo == "conto" && r.modo == "quote") throw new ErroreApi(400, "Un conto deposito o un libretto non ha quote");
            r.sito = Indirizzo(r.sito, "Indirizzo del sito non valido");
            r.paginaQuota = r.modo == "quote" ? Indirizzo(r.paginaQuota, "Indirizzo della pagina della quota non valido") : null;
            if (r.modo == "quote" && r.paginaQuota == null) throw new ErroreApi(400, "Manca la pagina con i valori della quota");
            r.testoBusta = r.tipo == "fondo" && !string.IsNullOrWhiteSpace(r.testoBusta) ? r.testoBusta.Trim() : null;
            // Interesse annuo: solo per i conti; 0 vale come vuoto (il saldo non cresce da solo).
            if (r.tipo != "conto" || (r.tasso.HasValue && r.tasso.Value == 0)) r.tasso = null;
            if (r.tasso.HasValue && (r.tasso.Value < 0 || r.tasso.Value > 20 || decimal.Round(r.tasso.Value, 3) != r.tasso.Value))
                throw new ErroreApi(400, "L'interesse annuo deve essere tra 0 e 20%");

            var esistente = string.IsNullOrEmpty(r.id) ? null : d.risparmi.FirstOrDefault(x => x.id == r.id);
            if (!string.IsNullOrEmpty(r.id) && esistente == null) throw new ErroreApi(404, "Risparmio sconosciuto");
            ValoreRisparmio partenza = null;
            if (esistente != null)
            {
                if (!campi.ContainsKey("ordine")) r.ordine = esistente.ordine;
                r.eliminato = esistente.eliminato;
            }
            else
            {
                var p = Sotto(campi, "partenza");
                if (p == null) throw new ErroreApi(400, "Manca il punto di partenza");
                partenza = LeggiValore(p, r.modo, true);
                r.id = "ris-" + Guid.NewGuid().ToString("N");
                r.ordine = d.risparmi.Count == 0 ? 0 : d.risparmi.Max(x => x.ordine) + 1;
                r.eliminato = false;
                partenza.id = "vr-" + Guid.NewGuid().ToString("N");
                partenza.risparmio = r.id;
            }
            a.Salva(r, ms);
            if (partenza != null) a.Salva(partenza, ms);
            return r;
        }

        /// <summary>Vuoto → null; altrimenti deve essere un indirizzo http o https.</summary>
        static string Indirizzo(string s, string errore)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                throw new ErroreApi(400, errore);
            return s;
        }

        static ValoreRisparmio LeggiValore(Dictionary<string, object> o, string modo, bool serveVersato)
        {
            var v = new ValoreRisparmio { data = Testo(o, "data") };
            if (!Giorni.DataValida(v.data)) throw new ErroreApi(400, "Data non valida");
            if (modo == "quote")
            {
                v.quote = Numero(o, "quote");
                if (v.quote == null || v.quote.Value <= 0) throw new ErroreApi(400, "Il numero di quote deve essere maggiore di zero");
            }
            else
            {
                v.valore = Centesimi(o, "valore");
                if (v.valore == null || v.valore.Value < 0) throw new ErroreApi(400, "Manca il valore");
            }
            v.versato = Centesimi(o, "versato");
            if (v.versato.HasValue && v.versato.Value < 0) throw new ErroreApi(400, "Il versato non può essere negativo");
            if (serveVersato && v.versato == null) throw new ErroreApi(400, "Manca il versato totale");
            return v;
        }

        static ValoreRisparmio SalvaValore(Archivio a, string corpo, long ms)
        {
            var o = Oggetto(corpo);
            var d = a.Dati;
            string idRisparmio = Testo(o, "risparmio");
            var r = d.risparmi.FirstOrDefault(x => x.id == idRisparmio && !x.eliminato);
            if (r == null) throw new ErroreApi(400, "Risparmio sconosciuto");
            var v = LeggiValore(o, r.modo, false);
            v.risparmio = r.id;
            string id = Testo(o, "id");
            if (string.IsNullOrEmpty(id)) v.id = "vr-" + Guid.NewGuid().ToString("N");
            else
            {
                if (!d.valoriRisparmio.Any(x => x.id == id && x.risparmio == r.id && !x.eliminato)) throw new ErroreApi(404, "Valore sconosciuto");
                v.id = id;
            }
            // Un valore senza versato si confronta con un versato precedente: prima della partenza non ce n'è.
            if (v.versato == null && !d.valoriRisparmio.Any(x => !x.eliminato && x.risparmio == r.id && x.id != v.id
                    && x.versato.HasValue && string.CompareOrdinal(x.data, v.data) <= 0))
                throw new ErroreApi(400, "La data è prima del punto di partenza");
            a.Salva(v, ms);
            return v;
        }

        static object EliminaValore(Archivio a, string id, long ms)
        {
            var d = a.Dati;
            var v = d.valoriRisparmio.FirstOrDefault(x => x.id == id && !x.eliminato);
            if (v == null) throw new ErroreApi(404, "Valore sconosciuto");
            if (v.versato.HasValue && !d.valoriRisparmio.Any(x => !x.eliminato && x.risparmio == v.risparmio && x.id != v.id && x.versato.HasValue))
                throw new ErroreApi(409, "È il punto di partenza: non si può eliminare");
            a.Elimina("valori-risparmio", id, ms);
            return new Dictionary<string, object>();
        }

        // ---------- titoli e operazioni ----------

        static Titolo SalvaTitolo(Archivio a, string corpo, long ms)
        {
            var o = Oggetto(corpo);
            var d = a.Dati;
            string sigla = (Testo(o, "sigla") ?? "").Trim();
            if (!SiglaValida.IsMatch(sigla)) throw new ErroreApi(400, "Sigla non valida");
            sigla = sigla.ToUpperInvariant();
            string nome = (Testo(o, "nome") ?? "").Trim();
            if (nome.Length == 0) nome = sigla;
            string id = Testo(o, "id");
            var esistente = string.IsNullOrEmpty(id) ? null : d.titoli.FirstOrDefault(x => x.id == id);
            if (!string.IsNullOrEmpty(id) && esistente == null) throw new ErroreApi(404, "Titolo sconosciuto");
            if (d.titoli.Any(x => !x.eliminato && x.sigla == sigla && x.id != id)) throw new ErroreApi(409, "Questo titolo c'è già");

            var t = new Titolo { id = id, sigla = sigla, nome = nome };
            Operazione primo = null;
            if (esistente != null) { t.ordine = esistente.ordine; t.eliminato = esistente.eliminato; }
            else
            {
                var pa = Sotto(o, "primoAcquisto");
                if (pa == null) throw new ErroreApi(400, "Manca il primo acquisto");
                t.id = "tit-" + Guid.NewGuid().ToString("N");
                primo = LeggiOperazione(pa, t.id, "acquisto");
                t.ordine = d.titoli.Count == 0 ? 0 : d.titoli.Max(x => x.ordine) + 1;
            }
            a.Salva(t, ms);
            if (primo != null) a.Salva(primo, ms);
            return t;
        }

        static Record RipristinaTitolo(Archivio a, string id, long ms)
        {
            var t = a.Dati.titoli.FirstOrDefault(x => x.id == id);
            if (t == null) throw new ErroreApi(404, "Titolo sconosciuto");
            if (a.Dati.titoli.Any(x => !x.eliminato && x.sigla == t.sigla && x.id != id)) throw new ErroreApi(409, "Questo titolo c'è già");
            a.Ripristina("titoli", id, ms);
            return t;
        }

        static PrezzoSalvato PrezzoAMano(Dati d, Quotazioni q, string id, string corpo, long ms, string oggi)
        {
            var t = d.titoli.FirstOrDefault(x => x.id == id && !x.eliminato);
            if (t == null) throw new ErroreApi(404, "Titolo sconosciuto");
            var prezzo = Numero(Oggetto(corpo), "prezzo");
            if (prezzo == null || prezzo.Value <= 0) throw new ErroreApi(400, "Il prezzo deve essere maggiore di zero");
            PrezzoSalvato vecchio;
            q.prezzi.TryGetValue(t.sigla, out vecchio);
            var p = new PrezzoSalvato
            {
                prezzo = prezzo.Value,
                valuta = vecchio != null && !string.IsNullOrEmpty(vecchio.valuta) ? vecchio.valuta : "EUR",
                data = oggi, letto = ms, manuale = true
            };
            q.prezzi[t.sigla] = p;
            q.Salva();
            return p;
        }

        static Operazione LeggiOperazione(Dictionary<string, object> o, string titolo, string tipo)
        {
            string data = Testo(o, "data");
            if (!Giorni.DataValida(data)) throw new ErroreApi(400, "Data non valida");
            if (tipo != "acquisto" && tipo != "vendita") throw new ErroreApi(400, "Tipo di operazione non valido");
            var quantita = Numero(o, "quantita");
            if (quantita == null || quantita.Value <= 0) throw new ErroreApi(400, "La quantità deve essere maggiore di zero");
            var importo = Centesimi(o, "importo");
            if (importo == null || importo.Value <= 0) throw new ErroreApi(400, "L'importo deve essere maggiore di zero");
            bool vendita = tipo == "vendita";
            return new Operazione
            {
                id = "op-" + Guid.NewGuid().ToString("N"), titolo = titolo, data = data,
                quantita = vendita ? -quantita.Value : quantita.Value,
                centesimi = vendita ? importo.Value : -importo.Value
            };
        }

        static decimal Possedute(Dati d, string titolo, string senza)
        {
            return d.operazioni.Where(x => !x.eliminato && x.titolo == titolo && x.id != senza).Sum(x => x.quantita);
        }

        static Operazione SalvaOperazione(Archivio a, string corpo, long ms)
        {
            var o = Oggetto(corpo);
            var d = a.Dati;
            string idTitolo = Testo(o, "titolo");
            var t = d.titoli.FirstOrDefault(x => x.id == idTitolo && !x.eliminato);
            if (t == null) throw new ErroreApi(400, "Titolo sconosciuto");
            var op = LeggiOperazione(o, t.id, Testo(o, "tipo"));
            string id = Testo(o, "id");
            if (!string.IsNullOrEmpty(id))
            {
                if (!d.operazioni.Any(x => x.id == id && x.titolo == t.id && !x.eliminato)) throw new ErroreApi(404, "Operazione sconosciuta");
                op.id = id;
            }
            if (Possedute(d, t.id, op.id) + op.quantita < 0) throw new ErroreApi(400, "Non ne hai così tante");
            a.Salva(op, ms);
            return op;
        }

        static object EliminaOperazione(Archivio a, string id, long ms)
        {
            var op = a.Dati.operazioni.FirstOrDefault(x => x.id == id && !x.eliminato);
            if (op == null) throw new ErroreApi(404, "Operazione sconosciuta");
            if (Possedute(a.Dati, op.titolo, op.id) < 0) throw new ErroreApi(409, "Prima elimina le vendite");
            a.Elimina("operazioni", id, ms);
            return new Dictionary<string, object>();
        }

        // ---------- lettura del corpo ----------

        static string Testo(Dictionary<string, object> o, string k)
        {
            object v;
            return o != null && o.TryGetValue(k, out v) ? v as string : null;
        }

        static Dictionary<string, object> Sotto(Dictionary<string, object> o, string k)
        {
            object v;
            return o != null && o.TryGetValue(k, out v) ? v as Dictionary<string, object> : null;
        }

        /// <summary>Solo numeri JSON: un testo come "1,5" si rifiuta invece di leggerlo male.</summary>
        static decimal? Numero(Dictionary<string, object> o, string k)
        {
            object v;
            if (o == null || !o.TryGetValue(k, out v) || v == null) return null;
            if (!(v is int || v is long || v is decimal || v is double)) throw new ErroreApi(400, "Numero non valido: " + k);
            decimal n;
            try { n = Convert.ToDecimal(v, CultureInfo.InvariantCulture); }
            catch (OverflowException) { throw new ErroreApi(400, "Numero troppo grande: " + k); }
            if (Math.Abs(n) > 1000000000000000m) throw new ErroreApi(400, "Numero troppo grande: " + k);
            return n;
        }

        static long? Centesimi(Dictionary<string, object> o, string k)
        {
            var n = Numero(o, k);
            if (n == null) return null;
            if (n.Value != Math.Truncate(n.Value)) throw new ErroreApi(400, "Importo non valido: " + k);
            return (long)n.Value;
        }
    }
}
