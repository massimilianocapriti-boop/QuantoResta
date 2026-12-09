// Mini libreria di test: niente pacchetti esterni, solo C# 5.
using System;
using System.Collections;
using System.IO;

namespace QuantoResta.Test
{
    public class FallimentoTest : Exception
    {
        public FallimentoTest(string m) : base(m) { }
    }

    public static class T
    {
        public static void Uguale(object atteso, object reale, string cosa)
        {
            if (atteso is IList && reale is IList)
            {
                var a = (IList)atteso; var r = (IList)reale;
                bool ok = a.Count == r.Count;
                for (int i = 0; ok && i < a.Count; i++) ok = Equals(a[i], r[i]);
                if (!ok) throw new FallimentoTest(cosa + ": atteso [" + Unisci(a) + "], ottenuto [" + Unisci(r) + "]");
                return;
            }
            if (atteso is long || atteso is int)
            {
                if (reale != null && (reale is long || reale is int) && Convert.ToInt64(atteso) == Convert.ToInt64(reale)) return;
            }
            else if (Equals(atteso, reale)) return;
            throw new FallimentoTest(cosa + ": atteso <" + Mostra(atteso) + ">, ottenuto <" + Mostra(reale) + ">");
        }

        public static void Vero(bool condizione, string cosa)
        {
            if (!condizione) throw new FallimentoTest(cosa);
        }

        public static void Lancia<E>(Action a, string cosa) where E : Exception
        {
            try { a(); }
            catch (E) { return; }
            catch (Exception ex) { throw new FallimentoTest(cosa + ": lanciata " + ex.GetType().Name + " invece di " + typeof(E).Name); }
            throw new FallimentoTest(cosa + ": nessuna eccezione, attesa " + typeof(E).Name);
        }

        public static string CartellaTemporanea()
        {
            string d = Path.Combine(Path.GetTempPath(), "qr-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        static string Mostra(object o) { return o == null ? "null" : o.ToString(); }

        static string Unisci(IList l)
        {
            var parti = new string[l.Count];
            for (int i = 0; i < l.Count; i++) parti[i] = Mostra(l[i]);
            return string.Join(", ", parti);
        }
    }
}
