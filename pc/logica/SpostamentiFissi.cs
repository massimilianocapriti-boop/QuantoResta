// Spostamenti fissi ("Ripeti" in Sposta soldi): calendario, movimenti segnati da soli, quanto resta da spostare.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QuantoResta
{
    public static class SpostamentiFissi
    {
        /// <summary>Tutte le date del calendario, in ordine, fino alla fine (inclusa).</summary>
        static IEnumerable<string> TutteLeDate(SpostamentoFisso f)
        {
            if (f.frequenzaMesi < 1 || !Giorni.DataValida(f.inizio)) yield break;
            for (int k = 0; k < 2400; k++)
            {
                string data = Giorni.AggiungiMesi(f.inizio, k * f.frequenzaMesi);
                if (!string.IsNullOrEmpty(f.fine) && string.CompareOrdinal(data, f.fine) > 0) yield break;
                yield return data;
            }
        }

        /// <summary>Le date del calendario che cadono nel mese (aaaa-mm).</summary>
        public static List<string> Date(SpostamentoFisso f, string mese)
        {
            var l = new List<string>();
            foreach (var s in TutteLeDate(f))
            {
                int c = string.CompareOrdinal(Giorni.Mese(s), mese);
                if (c > 0) break;
                if (c == 0) l.Add(s);
            }
            return l;
        }

        /// <summary>La data prevista più alta tra i movimenti già segnati da questo fisso, eliminati compresi
        /// (uno eliminato a mano non deve tornare). Null se non ne ha ancora segnato nessuno.</summary>
        public static string UltimaSegnata(SpostamentoFisso f, List<Movimento> movimenti)
        {
            string ultima = null;
            foreach (var m in movimenti)
                if (m.spostamentoFisso == f.id && Giorni.DataValida(m.dataPrevista)
                    && (ultima == null || string.CompareOrdinal(m.dataPrevista, ultima) > 0))
                    ultima = m.dataPrevista;
            return ultima;
        }

        /// <summary>Vero se la data è ancora da segnare: il suo mese viene dopo quello dell'ultima segnata.
        /// Così spostare il giorno (dal 5 al 10) non rifà il mese già segnato.</summary>
        static bool DaSegnare(string data, string ultima)
        {
            return ultima == null || string.CompareOrdinal(Giorni.Mese(data), Giorni.Mese(ultima)) > 0;
        }

        /// <summary>La prossima data ancora da segnare, o null se il calendario è finito.</summary>
        public static string Prossima(SpostamentoFisso f, List<Movimento> movimenti)
        {
            string ultima = UltimaSegnata(f, movimenti);
            foreach (var s in TutteLeDate(f))
                if (DaSegnare(s, ultima)) return s;
            return null;
        }

        /// <summary>Vero se il fisso è da seguire: non fermato e, se va a un risparmio, con il risparmio non
        /// eliminato (finché è eliminato non si segna niente; se torna, si riparte).</summary>
        static bool Attivo(SpostamentoFisso f, Dati d)
        {
            if (f.eliminato || f.modello == null) return false;
            string r = f.modello.risparmio;
            return string.IsNullOrEmpty(r) || !d.risparmi.Any(x => x.id == r && x.eliminato);
        }

        /// <summary>Segna i movimenti dovuti fino a oggi (incluso). Restituisce quanti ne ha creati.</summary>
        public static int Genera(Archivio a, string oggi, long ms)
        {
            int n = 0;
            foreach (var f in a.Dati.spostamentiFissi.Where(x => Attivo(x, a.Dati)).ToList())
            {
                string ultima = UltimaSegnata(f, a.Dati.movimenti);
                foreach (var s in TutteLeDate(f))
                {
                    if (string.CompareOrdinal(s, oggi) > 0) break;
                    if (!DaSegnare(s, ultima)) continue;
                    var p = f.modello;
                    var m = new Movimento
                    {
                        id = "m-" + Guid.NewGuid().ToString("N"),
                        data = s,
                        tipo = p.tipo,
                        conto = p.conto,
                        centesimi = p.centesimi,
                        risparmio = p.risparmio,
                        altroConto = p.altroConto,
                        portafoglio = p.portafoglio,
                        descrizione = p.descrizione,
                        nota = p.nota,
                        fonte = "fisso",
                        spostamentoFisso = f.id,
                        dataPrevista = s
                    };
                    a.Salva(m, ms);
                    ultima = s;
                    n++;
                }
            }
            return n;
        }

        /// <summary>I versamenti verso un risparmio previsti nel mese e non ancora segnati, in centesimi positivi.</summary>
        public static long DaSpostare(Dati d, string mese)
        {
            long totale = 0;
            foreach (var f in d.spostamentiFissi.Where(x => Attivo(x, d)))
            {
                var p = f.modello;
                if (p.tipo != "spostamento" || string.IsNullOrEmpty(p.risparmio) || p.centesimi >= 0) continue;
                string ultima = UltimaSegnata(f, d.movimenti);
                foreach (var s in Date(f, mese))
                    if (DaSegnare(s, ultima)) totale += -p.centesimi;
            }
            return totale;
        }
    }
}
