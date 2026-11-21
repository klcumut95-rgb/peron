using System.Globalization;

namespace Peron.Game
{
    /// <summary>Dile göre sayı/para biçimi. tr: "1.234.567 ₺", en: "₺1,234,567". Bilinmeyen dil en gibi.</summary>
    public static class Fmt
    {
        const string Lira = "₺";
        static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

        static bool IsTr(string lang) => lang == "tr";
        static CultureInfo Culture(string lang) => IsTr(lang) ? Tr : En;

        public static string Count(long n, string lang) => n.ToString("N0", Culture(lang));

        public static string Decimal(double v, string lang) => v.ToString("0.0", Culture(lang));

        /// <summary>Kısa tarih + saat (tr: 22.11.2026 13:30, en: 11/22/2026 1:30 PM).</summary>
        public static string DateTime(System.DateTime t, string lang) => t.ToString("g", Culture(lang));

        public static string Money(long amount, string lang)
        {
            bool negative = amount < 0;
            // long.MinValue'nun mutlak değeri long'a sığmaz; decimal ile biçimlenir.
            string digits = negative ? (-(decimal)amount).ToString("N0", Culture(lang)) : amount.ToString("N0", Culture(lang));
            string sign = negative ? "-" : "";
            return IsTr(lang) ? sign + digits + " " + Lira : sign + Lira + digits;
        }
    }
}
