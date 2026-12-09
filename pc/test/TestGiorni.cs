namespace QuantoResta.Test
{
    public static class GiorniTest
    {
        public static void TestAggiungiMesiRiduceAFineFebbraio()
        {
            T.Uguale("2027-02-28", Giorni.AggiungiMesi("2027-01-31", 1), "31 gennaio + 1 mese");
        }

        public static void TestAggiungiMesiAnnoBisestile()
        {
            T.Uguale("2028-02-29", Giorni.AggiungiMesi("2028-01-31", 1), "31 gennaio 2028 + 1 mese");
        }

        public static void TestAggiungiMesiTornaAl31()
        {
            T.Uguale("2027-03-31", Giorni.AggiungiMesi("2027-01-31", 2), "31 gennaio + 2 mesi");
        }

        public static void TestMeseDopoCambiaAnno()
        {
            T.Uguale("2027-01", Giorni.MeseDopo("2026-12", 1), "dicembre + 1");
            T.Uguale("2026-12", Giorni.MeseDopo("2027-01", -1), "gennaio - 1");
        }

        public static void TestGiorniNelMese()
        {
            T.Uguale(31, Giorni.GiorniNelMese("2026-12"), "giorni di dicembre");
            T.Uguale(28, Giorni.GiorniNelMese("2027-02"), "giorni di febbraio 2027");
        }

        public static void TestDataValida()
        {
            T.Vero(!Giorni.DataValida("2026-02-30"), "30 febbraio non valida");
            T.Vero(!Giorni.DataValida("2026-2-3"), "formato corto non valido");
            T.Vero(!Giorni.DataValida(null), "null non valida");
            T.Vero(Giorni.DataValida("2026-12-08"), "8 dicembre valida");
        }

        public static void TestMeseDiUnaData()
        {
            T.Uguale("2026-12", Giorni.Mese("2026-12-08"), "mese della data");
        }
    }
}
