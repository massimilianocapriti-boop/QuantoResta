// Trova ed esegue tutti i metodi public static void Test*() delle classi *Test.
using System;
using System.Linq;
using System.Reflection;

namespace QuantoResta.Test
{
    public static class Esegui
    {
        public static string CartellaFixture;

        public static int Main(string[] args)
        {
            CartellaFixture = args.Length > 0 ? args[0] : null;
            int ok = 0, falliti = 0;
            var classi = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.Name.EndsWith("Test") && t.IsClass)
                .OrderBy(t => t.Name);
            foreach (var c in classi)
            {
                var metodi = c.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Where(m => m.Name.StartsWith("Test") && m.ReturnType == typeof(void) && m.GetParameters().Length == 0)
                    .OrderBy(m => m.Name);
                foreach (var m in metodi)
                {
                    try
                    {
                        m.Invoke(null, null);
                        ok++;
                    }
                    catch (TargetInvocationException tie)
                    {
                        falliti++;
                        var e = tie.InnerException;
                        string dove = e is FallimentoTest ? "" : " (" + e.GetType().Name + ")";
                        Console.WriteLine("FALLITO: " + c.Name + "." + m.Name + " — " + e.Message + dove);
                        if (!(e is FallimentoTest)) Console.WriteLine(e.StackTrace);
                    }
                }
            }
            if (falliti > 0)
            {
                Console.WriteLine("FALLITI: " + falliti + " su " + (ok + falliti));
                return 1;
            }
            Console.WriteLine("OK: " + ok + " test");
            return 0;
        }
    }
}
