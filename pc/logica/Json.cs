using System.Web.Script.Serialization;

namespace QuantoResta
{
    public static class Json
    {
        static JavaScriptSerializer Nuovo()
        {
            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            return js;
        }

        public static string Scrivi(object o) { return Nuovo().Serialize(o); }

        public static T Leggi<T>(string s) { return Nuovo().Deserialize<T>(s); }
    }
}
