// Copia di sicurezza giornaliera (spec §10): AAAA-MM-GG.json, tenendo le ultime N.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace QuantoResta
{
    public static class Backup
    {
        static readonly Regex NomeCopia = new Regex(@"^\d{4}-\d{2}-\d{2}\.json$");

        public static bool Esegui(string json, string cartella, DateTime oggi, int tieni)
        {
            Directory.CreateDirectory(cartella);
            string file = Path.Combine(cartella, Giorni.Data(oggi) + ".json");
            if (File.Exists(file)) return false;
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            File.Move(tmp, file);
            var copie = Directory.GetFiles(cartella, "*.json")
                .Where(f => NomeCopia.IsMatch(Path.GetFileName(f)))
                .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
                .ToList();
            foreach (var vecchia in copie.Skip(tieni)) File.Delete(vecchia);
            return true;
        }
    }
}
