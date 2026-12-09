using System;
using System.IO;
using System.Linq;

namespace QuantoResta.Test
{
    public static class BackupTest
    {
        public static void TestTieneGliUltimi30()
        {
            string c = Path.Combine(T.CartellaTemporanea(), "Backup");
            var giorno = new DateTime(2026, 11, 1);
            for (int i = 0; i < 32; i++) Backup.Esegui("{\"n\":" + i + "}", c, giorno.AddDays(i), 30);
            var file = Directory.GetFiles(c, "*.json").Select(Path.GetFileName).OrderBy(x => x).ToList();
            T.Uguale(30, file.Count, "30 copie");
            T.Uguale("2026-11-03.json", file[0], "la più vecchia rimasta");
            T.Uguale("2026-12-02.json", file[29], "la più recente");
        }

        public static void TestUnaVoltaAlGiorno()
        {
            string c = Path.Combine(T.CartellaTemporanea(), "Backup");
            var oggi = new DateTime(2026, 12, 8);
            T.Vero(Backup.Esegui("{}", c, oggi, 30), "prima copia");
            T.Vero(!Backup.Esegui("{\"altro\":1}", c, oggi, 30), "seconda copia nello stesso giorno");
            T.Uguale("{}", File.ReadAllText(Path.Combine(c, "2026-12-08.json")), "contenuto della prima");
        }

        public static void TestNonToccaAltriFile()
        {
            string c = Path.Combine(T.CartellaTemporanea(), "Backup");
            Directory.CreateDirectory(c);
            File.WriteAllText(Path.Combine(c, "note.txt"), "mie note");
            for (int i = 0; i < 3; i++) Backup.Esegui("{}", c, new DateTime(2026, 12, 1).AddDays(i), 2);
            T.Vero(File.Exists(Path.Combine(c, "note.txt")), "le note restano");
            T.Uguale(2, Directory.GetFiles(c, "*.json").Length, "due copie");
        }
    }
}
