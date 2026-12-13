// Esegue i casi comuni di fixtures/calcolo (gli stessi che userà l'app per iPhone).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuantoResta.Test
{
    public static class FixtureTest
    {
        /// <summary>Un file di fixtures/iphone, la cartella accanto a fixtures/calcolo.</summary>
        public static string Iphone(string nome)
        {
            string calcolo = Esegui.CartellaFixture.TrimEnd('\\', '/');
            return Path.Combine(Path.GetDirectoryName(calcolo), "iphone", nome);
        }

        public static void TestTuttiICasi()
        {
            string cartella = Esegui.CartellaFixture;
            T.Vero(cartella != null && Directory.Exists(cartella), "cartella dei casi: " + cartella);
            var file = Directory.GetFiles(cartella, "*.json").OrderBy(f => f).ToList();
            T.Vero(file.Count >= 10, "almeno 10 casi, trovati " + file.Count);
            var errori = new List<string>();
            foreach (var f in file)
            {
                try { Controlla(f); }
                catch (FallimentoTest e) { errori.Add(Path.GetFileName(f) + ": " + e.Message); }
            }
            if (errori.Count > 0) throw new FallimentoTest(string.Join(" | ", errori));
        }

        static void Controlla(string file)
        {
            var js = new JavaScriptSerializer();
            var caso = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(file));
            var dati = Json.Leggi<Dati>(js.Serialize(caso["dati"]));
            dati.versione = 1; dati.dispositivo = "pc-fixture";
            dati.Completa();
            if (dati.categorie.Count == 0) dati.categorie = Categorie.Iniziali();
            var r = Calcolo.Mese(dati, (string)caso["mese"], (string)caso["oggi"]);
            var atteso = (Dictionary<string, object>)caso["atteso"];
            foreach (var kv in atteso)
            {
                if (kv.Key == "categorie")
                {
                    foreach (var c in (Dictionary<string, object>)kv.Value)
                    {
                        // "casa|variabile": quello dopo la barra è solo un'etichetta, serve quando una categoria compare in due gruppi.
                        string id = c.Key.Split('|')[0];
                        var campi = (Dictionary<string, object>)c.Value;
                        var voce = r.categorie.FirstOrDefault(x => x.categoria == id
                            && (!campi.ContainsKey("fissa") || (bool)campi["fissa"] == (bool)Proprieta(x, "fissa")));
                        if (voce == null) throw new FallimentoTest("manca la categoria " + c.Key);
                        foreach (var campo in (Dictionary<string, object>)c.Value)
                            Confronta(c.Key + "." + campo.Key, campo.Value, Proprieta(voce, campo.Key));
                    }
                }
                else if (kv.Key == "saldi")
                {
                    // Saldo di ogni conto a fine giornata di "oggi"; null = conto non seguito.
                    foreach (var c in (Dictionary<string, object>)kv.Value)
                    {
                        long? saldo = Saldi.Saldo(dati, c.Key, (string)caso["oggi"]);
                        if (c.Value == null) { if (saldo != null) throw new FallimentoTest("saldi." + c.Key + ": atteso non seguito, ottenuto " + saldo); }
                        else Confronta("saldi." + c.Key, c.Value, saldo.HasValue ? (object)saldo.Value : null);
                    }
                }
                else if (kv.Key == "categorieAssenti")
                {
                    foreach (var id in (IEnumerable)kv.Value)
                        if (r.categorie.Any(x => x.categoria == (string)id))
                            throw new FallimentoTest("la categoria " + id + " non doveva comparire");
                }
                else Confronta(kv.Key, kv.Value, Proprieta(r, kv.Key));
            }
        }

        static object Proprieta(object o, string nome)
        {
            var p = o.GetType().GetProperty(nome);
            if (p == null) throw new FallimentoTest("campo sconosciuto: " + nome);
            return p.GetValue(o, null);
        }

        static void Confronta(string cosa, object atteso, object reale)
        {
            if (atteso == null) { T.Vero(reale == null, cosa + ": atteso null, ottenuto " + reale); return; }
            if (atteso is bool) { T.Uguale(atteso, reale, cosa); return; }
            if (reale == null) throw new FallimentoTest(cosa + ": atteso " + atteso + ", ottenuto null");
            T.Uguale(Convert.ToInt64(atteso), Convert.ToInt64(reale), cosa);
        }
    }
}
