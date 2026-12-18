// Instradamento di /api/*: (metodo, percorso, corpo) → (codice, json). Nessuna rete qui dentro.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta
{
    public class Risposta
    {
        public int codice { get; set; }
        public string json { get; set; }
    }

    class ErroreApi : Exception
    {
        public readonly int Codice;
        public ErroreApi(int codice, string messaggio) : base(messaggio) { Codice = codice; }
    }

    public static partial class Api
    {
        static readonly int[] Frequenze = { 1, 2, 3, 6, 12 };

        public static Risposta Gestisci(Archivio a, string metodo, string percorso, string corpo, DateTime adesso)
        {
            return Gestisci(a, new Quotazioni(), metodo, percorso, corpo, adesso);
        }

        public static Risposta Gestisci(Archivio a, Quotazioni quotazioni, string metodo, string percorso, string corpo, DateTime adesso)
        {
            try
            {
                string q = "";
                int iq = percorso.IndexOf('?');
                if (iq >= 0) { q = percorso.Substring(iq + 1); percorso = percorso.Substring(0, iq); }
                var query = LeggiQuery(q);
                long ms = (long)(adesso.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                string oggi = Giorni.Data(adesso.Date);
                var parti = percorso.Trim('/').Split('/');
                if (parti.Length < 2 || parti[0] != "api") throw new ErroreApi(404, "Pagina sconosciuta");
                return Ok(Instrada(a, quotazioni, metodo, parti, query, corpo, ms, oggi, adesso));
            }
            catch (ErroreApi e) { return Errore(e.Codice, e.Message); }
            catch (ArgumentException e) { return Errore(400, "Dati non validi: " + e.Message); }
            catch (InvalidOperationException e) { return Errore(400, "Dati non validi: " + e.Message); }
            catch (FormatException e) { return Errore(400, "Dati non validi: " + e.Message); }
            catch (KeyNotFoundException e) { return Errore(404, e.Message); }
        }

        static object Instrada(Archivio a, Quotazioni q, string metodo, string[] p, Dictionary<string, string> query, string corpo, long ms, string oggi, DateTime adesso)
        {
            var d = a.Dati;
            string risorsa = p[1];
            string id = p.Length > 2 ? Uri.UnescapeDataString(p[2]) : null;
            string azione = p.Length > 3 ? p[3] : null;
            if (p.Length > 4) throw new ErroreApi(404, "Pagina sconosciuta");

            switch (risorsa + " " + metodo + " " + (id == null ? "-" : azione == null ? "id" : azione))
            {
                case "mese GET -":
                    {
                        string m = Valore(query, "m");
                        if (!Giorni.MeseValido(m)) throw new ErroreApi(400, "Mese non valido");
                        return Calcolo.Mese(d, m, oggi);
                    }
                case "anno GET -":
                    {
                        int anno;
                        if (!int.TryParse(Valore(query, "a"), NumberStyles.None, CultureInfo.InvariantCulture, out anno) || anno < 2000 || anno > 2200)
                            throw new ErroreApi(400, "Anno non valido");
                        return Anno(d, anno, oggi);
                    }
                case "movimenti GET -": return Movimenti(d, query);
                case "da-sistemare GET -":
                    return d.movimenti.Where(m => Valido(m) && (m.tipo == "spesa" || m.tipo == "portafoglio") && m.categoria == null)
                        .OrderByDescending(m => m.data, StringComparer.Ordinal).ToList();
                case "movimenti POST -": return SalvaMovimento(a, corpo, ms);
                case "movimenti DELETE id": a.Elimina("movimenti", id, ms); return new Dictionary<string, object>();
                case "movimenti POST ripristina": a.Ripristina("movimenti", id, ms); return a.Trova("movimenti", id);

                case "categorie GET -": return d.categorie.Where(c => !c.eliminato).OrderBy(c => c.ordine).Select(c => ConFissa(d, c)).ToList();
                case "categorie POST -": return SalvaCategoria(a, corpo, ms);
                case "categorie DELETE id": return EliminaCategoria(a, id, ms);

                case "regole GET -": return d.regole.Where(r => !r.eliminato).OrderBy(r => r.testo, StringComparer.Ordinal).ToList();
                case "regole POST -": return SalvaRegola(a, corpo, ms);
                case "regole DELETE id": a.Elimina("regole", id, ms); return new Dictionary<string, object>();

                case "ricorrenti GET -": return ElencoRicorrenti(d, oggi);
                case "ricorrenti GET id":
                    if (id == "suggerimenti") return Ricorrenti.Suggerimenti(d);
                    throw new ErroreApi(404, "Pagina sconosciuta");
                case "ricorrenti POST -": return SalvaRicorrente(a, corpo, ms);
                case "ricorrenti DELETE id": a.Elimina("ricorrenti", id, ms); return new Dictionary<string, object>();

                case "spostamenti-fissi GET -": return ElencoSpostamentiFissi(d);
                case "spostamenti-fissi POST -": return SalvaSpostamentoFisso(a, corpo, ms, oggi);
                case "spostamenti-fissi DELETE id":
                    if (!d.spostamentiFissi.Any(x => x.id == id && !x.eliminato)) throw new ErroreApi(404, "Spostamento fisso sconosciuto");
                    a.Elimina("spostamenti-fissi", id, ms);
                    return new Dictionary<string, object>();

                case "impostazioni GET -": return d.impostazioni;
                case "impostazioni POST -": return SalvaImpostazioni(a, corpo, ms);

                case "saldi GET -": return ElencoSaldi(d, query, oggi);
                case "saldi POST id":
                    if (id == "partenza") return PartenzaSaldi(a, corpo, ms, oggi);
                    if (id == "allinea") return AllineaSaldo(a, corpo, ms, oggi);
                    throw new ErroreApi(404, "Pagina sconosciuta");

                case "copie POST id":
                    if (id == "ripristina") return RipristinaCopia(a, corpo, adesso);
                    throw new ErroreApi(404, "Pagina sconosciuta");
            }
            object altra;
            if (InstradaRisparmi(a, q, metodo, risorsa, id, azione, corpo, ms, oggi, adesso, out altra)) return altra;
            throw new ErroreApi(404, "Pagina sconosciuta");
        }

        // ---------- movimenti ----------

        static bool Valido(Movimento m) { return !m.eliminato && m.unitoA == null; }

        static object Movimenti(Dati d, Dictionary<string, string> query)
        {
            string m = Valore(query, "m"), testo = Valore(query, "q");
            if (!string.IsNullOrEmpty(testo))
            {
                string cerca = Categorie.Normalizza(testo);
                if (cerca.Length == 0) return new List<Movimento>();
                return d.movimenti.Where(x => Valido(x) && Categorie.Normalizza((x.descrizione ?? "") + " " + (x.nota ?? "")).Contains(cerca))
                    .OrderByDescending(x => x.data, StringComparer.Ordinal).ThenByDescending(x => x.modificato).Take(200).ToList();
            }
            if (!Giorni.MeseValido(m)) throw new ErroreApi(400, "Mese non valido");
            return d.movimenti.Where(x => Valido(x) && x.data != null && x.data.StartsWith(m + "-", StringComparison.Ordinal))
                .OrderByDescending(x => x.data, StringComparer.Ordinal).ThenByDescending(x => x.modificato).ToList();
        }

        static Movimento SalvaMovimento(Archivio a, string corpo, long ms)
        {
            var campi = Oggetto(corpo);
            var m = Json.Leggi<Movimento>(corpo);
            if (!Giorni.DataValida(m.data)) throw new ErroreApi(400, "Data non valida");
            if (m.centesimi == 0) throw new ErroreApi(400, "L'importo non può essere zero");
            if (!Elenchi.Tipi.Contains(m.tipo)) throw new ErroreApi(400, "Tipo di movimento non valido");
            if (!Elenchi.Conti.Contains(m.conto)) throw new ErroreApi(400, "Conto non valido");
            bool serveP = m.tipo == "carico" || m.tipo == "portafoglio";
            if (serveP && !Elenchi.Portafogli.Contains(m.portafoglio)) throw new ErroreApi(400, "Manca il portafoglio (contanti o Satispay)");
            if (!serveP) m.portafoglio = null;
            // Il giroconto sposta soldi tra due conti dell'utente (per esempio l'addebito della carta sul conto).
            if (m.tipo != "giroconto" || string.IsNullOrEmpty(m.altroConto)) m.altroConto = null;
            else if (!Elenchi.Conti.Contains(m.altroConto)) throw new ErroreApi(400, "Conto non valido");
            else if (m.altroConto == m.conto) throw new ErroreApi(400, "Scegli due conti diversi");
            if (string.IsNullOrEmpty(m.fonte)) m.fonte = "manuale";
            if (!Elenchi.Fonti.Contains(m.fonte)) throw new ErroreApi(400, "Fonte non valida");
            if (string.IsNullOrEmpty(m.id)) m.id = "m-" + Guid.NewGuid().ToString("N");
            if (m.tipo == "stipendio" && !Giorni.MeseValido(m.meseAssegnato)) m.meseAssegnato = BustePaga.MeseAssegnato(m.data);

            var d = a.Dati;
            // Il collegamento a uno spostamento fisso lo mette solo il programma quando lo segna da solo:
            // modificando il movimento a mano si tiene quello salvato, così quella data non si rifà.
            var salvato = d.movimenti.FirstOrDefault(x => x.id == m.id);
            m.spostamentoFisso = salvato == null ? null : salvato.spostamentoFisso;
            m.dataPrevista = salvato == null ? null : salvato.dataPrevista;
            // Solo uno spostamento può andare a un risparmio (versamento) o tornarne (riscatto).
            if (m.tipo != "spostamento" || string.IsNullOrEmpty(m.risparmio)) m.risparmio = null;
            else if (!d.risparmi.Any(x => x.id == m.risparmio && !x.eliminato)) throw new ErroreApi(400, "Risparmio sconosciuto");
            if (m.categoria == null && (m.tipo == "spesa" || m.tipo == "portafoglio"))
                m.categoria = Suggerisci(d, m.descrizione);
            if (m.categoria != null && !CategoriaEsiste(d, m.categoria)) throw new ErroreApi(400, "Categoria sconosciuta");
            if (!string.IsNullOrEmpty(m.ricorrente))
            {
                // Collegato a mano a un pagamento fisso ("È il pagamento di…").
                var r = d.ricorrenti.FirstOrDefault(x => x.id == m.ricorrente && !x.eliminato);
                if (r == null) throw new ErroreApi(400, "Pagamento fisso sconosciuto");
                if (!Ricorrenti.EScadenza(r, m.scadenza)) m.scadenza = Ricorrenti.ScadenzaPiuVicina(r, m.data, d.movimenti, m.id);
                if (m.scadenza == null) throw new ErroreApi(400, "«" + r.nome + "» non ha scadenze vicine a questa data");
            }
            else
            {
                m.ricorrente = null; m.scadenza = null;
                if (m.tipo == "spesa" || m.tipo == "portafoglio")
                {
                    var ab = Ricorrenti.Riconosci(m, d);
                    if (ab != null) { m.ricorrente = ab.ricorrente; m.scadenza = ab.scadenza; }
                }
            }
            string impara = campi.ContainsKey("imparaRegola") ? campi["imparaRegola"] as string : null;
            if (!string.IsNullOrWhiteSpace(impara) && m.categoria != null && Categorie.Normalizza(impara).Length > 0)
                a.Salva(Categorie.Impara(impara, m.categoria, d.regole), ms);
            a.Salva(m, ms);
            return m;
        }

        static string Suggerisci(Dati d, string descrizione)
        {
            string c = Categorie.Suggerisci(descrizione, d.regole);
            return c != null && CategoriaEsiste(d, c) ? c : null;
        }

        static bool CategoriaEsiste(Dati d, string id) { return d.categorie.Any(c => c.id == id && !c.eliminato); }

        // ---------- categorie e regole ----------

        static Categoria SalvaCategoria(Archivio a, string corpo, long ms)
        {
            var c = Json.Leggi<Categoria>(corpo);
            if (string.IsNullOrWhiteSpace(c.nome)) throw new ErroreApi(400, "Manca il nome della categoria");
            c.nome = c.nome.Trim();
            var d = a.Dati;
            var esistente = string.IsNullOrEmpty(c.id) ? null : d.categorie.FirstOrDefault(x => x.id == c.id);
            if (esistente != null)
            {
                c.sistema = esistente.sistema;
                if (c.fissa == null) c.fissa = esistente.fissa;
            }
            else
            {
                c.sistema = false;
                string base_ = Categorie.Normalizza(c.nome).ToLowerInvariant().Replace(' ', '-');
                if (base_.Length == 0) base_ = "categoria";
                string id = base_;
                for (int n = 2; d.categorie.Any(x => x.id == id); n++) id = base_ + "-" + n;
                c.id = id;
                c.ordine = d.categorie.Count == 0 ? 0 : d.categorie.Max(x => x.ordine) + 1;
            }
            if (c.sistema) c.fissa = false;
            a.Salva(c, ms);
            return ConFissa(d, c);
        }

        /// <summary>Copia della categoria con "fissa" già deciso (anche quando l'utente non l'ha mai scelto).</summary>
        static Categoria ConFissa(Dati d, Categoria c)
        {
            return new Categoria
            {
                id = c.id, nome = c.nome, ordine = c.ordine, sistema = c.sistema, fissa = Categorie.Fissa(d, c.id),
                modificato = c.modificato, dispositivo = c.dispositivo, eliminato = c.eliminato, seq = c.seq
            };
        }

        static object EliminaCategoria(Archivio a, string id, long ms)
        {
            var d = a.Dati;
            var c = d.categorie.FirstOrDefault(x => x.id == id && !x.eliminato);
            if (c == null) throw new ErroreApi(404, "Categoria sconosciuta");
            if (c.sistema) throw new ErroreApi(409, "Questa categoria non si può eliminare");
            if (d.movimenti.Any(m => Valido(m) && m.categoria == id) || d.ricorrenti.Any(r => !r.eliminato && r.categoria == id))
                throw new ErroreApi(409, "Categoria in uso");
            foreach (var r in d.regole.Where(r => !r.eliminato && r.categoria == id).ToList()) a.Elimina("regole", r.id, ms);
            a.Elimina("categorie", id, ms);
            return new Dictionary<string, object>();
        }

        static Regola SalvaRegola(Archivio a, string corpo, long ms)
        {
            var r = Json.Leggi<Regola>(corpo);
            string testo = Categorie.Normalizza(r.testo);
            if (testo.Length == 0) throw new ErroreApi(400, "Manca il testo della regola");
            if (!CategoriaEsiste(a.Dati, r.categoria)) throw new ErroreApi(400, "Categoria sconosciuta");
            Regola salvata;
            if (string.IsNullOrEmpty(r.id)) salvata = Categorie.Impara(testo, r.categoria, a.Dati.regole);
            else { salvata = r; salvata.testo = testo; }
            a.Salva(salvata, ms);
            return salvata;
        }

        // ---------- spostamenti fissi ----------

        static Dictionary<string, object> ConProssima(SpostamentoFisso f, Dati d)
        {
            var js = new JavaScriptSerializer();
            var o = js.Deserialize<Dictionary<string, object>>(js.Serialize(f));
            o["prossima"] = SpostamentiFissi.Prossima(f, d.movimenti);
            return o;
        }

        static object ElencoSpostamentiFissi(Dati d)
        {
            return d.spostamentiFissi.Where(x => !x.eliminato && x.modello != null)
                .Select(x => ConProssima(x, d))
                .OrderBy(o => (string)o["prossima"] ?? "9999", StringComparer.Ordinal)
                .ToList();
        }

        static object SalvaSpostamentoFisso(Archivio a, string corpo, long ms, string oggi)
        {
            var f = Json.Leggi<SpostamentoFisso>(corpo);
            var d = a.Dati;
            var p = f == null ? null : f.modello;
            if (p == null) throw new ErroreApi(400, "Manca lo spostamento da ripetere");
            if (p.tipo != "spostamento" && p.tipo != "giroconto" && p.tipo != "carico")
                throw new ErroreApi(400, "Si ripetono solo gli spostamenti di soldi");
            if (!Elenchi.Conti.Contains(p.conto)) throw new ErroreApi(400, "Conto non valido");
            if (p.centesimi == 0) throw new ErroreApi(400, "L'importo non può essere zero");
            if (p.tipo == "spostamento" && !d.risparmi.Any(x => x.id == p.risparmio && !x.eliminato))
                throw new ErroreApi(400, "Risparmio sconosciuto");
            if (p.tipo == "giroconto" && !Elenchi.Conti.Contains(p.altroConto)) throw new ErroreApi(400, "Conto non valido");
            if (p.tipo == "giroconto" && p.altroConto == p.conto) throw new ErroreApi(400, "Scegli due conti diversi");
            if (p.tipo == "carico" && !Elenchi.Portafogli.Contains(p.portafoglio))
                throw new ErroreApi(400, "Manca il portafoglio (contanti o Satispay)");
            if (!Frequenze.Contains(f.frequenzaMesi)) throw new ErroreApi(400, "Frequenza non valida");
            if (!Giorni.DataValida(f.inizio)) throw new ErroreApi(400, "Data non valida");
            if (string.IsNullOrEmpty(f.fine)) f.fine = null;
            else if (!Giorni.DataValida(f.fine) || string.CompareOrdinal(f.fine, f.inizio) < 0)
                throw new ErroreApi(400, "Data di fine non valida");
            if (string.IsNullOrEmpty(f.id)) f.id = "sf-" + Guid.NewGuid().ToString("N");
            else if (d.spostamentiFissi.Any(x => x.id == f.id && x.eliminato)) throw new ErroreApi(404, "Spostamento fisso sconosciuto");
            // Del modello si tengono solo i campi che servono a rifare lo spostamento.
            f.modello = new Movimento
            {
                tipo = p.tipo,
                conto = p.conto,
                centesimi = p.centesimi,
                risparmio = p.tipo == "spostamento" ? p.risparmio : null,
                altroConto = p.tipo == "giroconto" ? p.altroConto : null,
                portafoglio = p.tipo == "carico" ? p.portafoglio : null,
                descrizione = string.IsNullOrWhiteSpace(p.descrizione) ? null : p.descrizione.Trim(),
                nota = string.IsNullOrWhiteSpace(p.nota) ? null : p.nota.Trim()
            };
            f.eliminato = false;
            a.Salva(f, ms);
            int segnati = SpostamentiFissi.Genera(a, oggi, ms);
            var o = ConProssima(f, d);
            o["segnati"] = segnati;
            return o;
        }

        // ---------- ricorrenti ----------

        static object ElencoRicorrenti(Dati d, string oggi)
        {
            var js = new JavaScriptSerializer();
            var l = new List<Dictionary<string, object>>();
            foreach (var r in d.ricorrenti.Where(x => !x.eliminato).OrderBy(x => x.nome, StringComparer.CurrentCulture))
            {
                var o = js.Deserialize<Dictionary<string, object>>(js.Serialize(r));
                o["prossimaScadenza"] = Ricorrenti.ProssimaScadenza(r, d.movimenti, oggi);
                o["importoPrevisto"] = Ricorrenti.ImportoPrevisto(r, d.movimenti);
                l.Add(o);
            }
            return l;
        }

        static Ricorrente SalvaRicorrente(Archivio a, string corpo, long ms)
        {
            var r = Json.Leggi<Ricorrente>(corpo);
            var d = a.Dati;
            if (string.IsNullOrWhiteSpace(r.nome)) throw new ErroreApi(400, "Manca il nome");
            if (r.centesimi <= 0) throw new ErroreApi(400, "L'importo deve essere maggiore di zero");
            if (!Frequenze.Contains(r.frequenzaMesi)) throw new ErroreApi(400, "Frequenza non valida");
            if (!Giorni.DataValida(r.inizio)) throw new ErroreApi(400, "Data del primo pagamento non valida");
            if (!string.IsNullOrEmpty(r.fine) && !Giorni.DataValida(r.fine)) throw new ErroreApi(400, "Data di fine non valida");
            if (r.rate < 0) throw new ErroreApi(400, "Numero di rate non valido");
            if (r.tolleranzaPercento < 0 || r.tolleranzaPercento > 100) throw new ErroreApi(400, "Tolleranza non valida");
            if (r.categoria != null && !CategoriaEsiste(d, r.categoria)) throw new ErroreApi(400, "Categoria sconosciuta");
            if (string.IsNullOrEmpty(r.conto)) r.conto = null;
            else if (!Elenchi.Conti.Contains(r.conto)) throw new ErroreApi(400, "Conto non valido");
            if (string.IsNullOrEmpty(r.fine)) r.fine = null;
            r.nome = r.nome.Trim();
            if (string.IsNullOrEmpty(r.id)) r.id = "ric-" + Guid.NewGuid().ToString("N");
            a.Salva(r, ms);

            // Se è cambiato il calendario, i pagamenti già collegati passano alla nuova scadenza più vicina
            // (altrimenti la bolletta pagata risulterebbe ancora da pagare e verrebbe contata due volte).
            foreach (var m in d.movimenti.Where(x => Valido(x) && x.ricorrente == r.id && !Ricorrenti.EScadenza(r, x.scadenza))
                     .OrderBy(x => x.data, StringComparer.Ordinal).ToList())
            {
                m.scadenza = Ricorrenti.ScadenzaPiuVicina(r, m.data, d.movimenti, m.id);
                if (m.scadenza == null) m.ricorrente = null;
                a.Salva(m, ms);
            }

            // Le spese già fatte che corrispondono contano come pagate.
            string da = Giorni.Data(Giorni.Leggi(r.inizio).AddDays(-10));
            foreach (var m in d.movimenti.Where(x => Valido(x) && (x.tipo == "spesa" || x.tipo == "portafoglio") && x.ricorrente == null
                         && x.data != null && string.CompareOrdinal(x.data, da) >= 0)
                     .OrderBy(x => x.data, StringComparer.Ordinal).ToList())
            {
                var ab = Ricorrenti.Riconosci(m, d);
                if (ab == null || ab.ricorrente != r.id) continue;
                m.ricorrente = ab.ricorrente; m.scadenza = ab.scadenza;
                a.Salva(m, ms);
            }
            return r;
        }

        // ---------- impostazioni e anno ----------

        static Impostazioni SalvaImpostazioni(Archivio a, string corpo, long ms)
        {
            var i = Json.Leggi<Impostazioni>(corpo);
            if (i.quotaTipo != "euro" && i.quotaTipo != "percento") throw new ErroreApi(400, "Tipo di quota non valido");
            if (i.quotaCentesimi < 0) throw new ErroreApi(400, "Quota non valida");
            if (i.quotaPercento < 0 || i.quotaPercento > 100) throw new ErroreApi(400, "Percentuale non valida");
            i.id = "impostazioni";
            if (string.IsNullOrWhiteSpace(i.cartellaBuste)) i.cartellaBuste = a.Dati.impostazioni.cartellaBuste;
            a.Salva(i, ms);
            return i;
        }

        static object Anno(Dati d, int anno, string oggi)
        {
            string prefisso = anno.ToString("0000") + "-";
            var categorie = Calcolo.VociSpesa(d)
                .Where(v => v.inCategorie && v.data.StartsWith(prefisso, StringComparison.Ordinal))
                .GroupBy(v => new { v.categoria, v.fissa })
                .Select(g => new Dictionary<string, object>
                {
                    { "categoria", g.Key.categoria },
                    { "nome", NomeCategoria(d, g.Key.categoria) },
                    { "fissa", g.Key.fissa },
                    { "speso", g.Sum(v => v.importo) }
                })
                .Where(x => (long)x["speso"] != 0)
                .OrderByDescending(x => (long)x["speso"])
                .ToList();
            return new Dictionary<string, object> { { "mesi", Calcolo.Anno(d, anno, oggi) }, { "categorie", categorie } };
        }

        static string NomeCategoria(Dati d, string id)
        {
            var c = d.categorie.FirstOrDefault(x => x.id == id) ?? Categorie.Iniziali().FirstOrDefault(x => x.id == id);
            return c == null ? id : c.nome;
        }

        // ---------- utilità ----------

        static Dictionary<string, object> Oggetto(string corpo)
        {
            if (string.IsNullOrWhiteSpace(corpo)) throw new ErroreApi(400, "Corpo della richiesta vuoto");
            var o = new JavaScriptSerializer().DeserializeObject(corpo) as Dictionary<string, object>;
            if (o == null) throw new ErroreApi(400, "Serve un oggetto JSON");
            return o;
        }

        static Dictionary<string, string> LeggiQuery(string q)
        {
            var d = new Dictionary<string, string>();
            foreach (var coppia in q.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = coppia.IndexOf('=');
                string k = i < 0 ? coppia : coppia.Substring(0, i);
                string v = i < 0 ? "" : coppia.Substring(i + 1);
                d[Uri.UnescapeDataString(k.Replace('+', ' '))] = Uri.UnescapeDataString(v.Replace('+', ' '));
            }
            return d;
        }

        static string Valore(Dictionary<string, string> q, string k)
        {
            string v;
            return q.TryGetValue(k, out v) ? v : null;
        }

        static Risposta Ok(object o) { return new Risposta { codice = 200, json = Json.Scrivi(o) }; }

        static Risposta Errore(int codice, string messaggio)
        {
            return new Risposta { codice = codice, json = Json.Scrivi(new Dictionary<string, object> { { "errore", messaggio } }) };
        }
    }
}
