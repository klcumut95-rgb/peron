using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class FmtTests
    {
        [Test]
        public void Fmt_Money_TrAndEn()
        {
            Assert.AreEqual("1.234.567 ₺", Fmt.Money(1234567, "tr"));
            Assert.AreEqual("₺1,234,567", Fmt.Money(1234567, "en"));
            Assert.AreEqual("0 ₺", Fmt.Money(0, "tr"));
        }

        [Test]
        public void Fmt_Money_NegativeAndHuge()
        {
            Assert.AreEqual("-12.345.678.901 ₺", Fmt.Money(-12345678901, "tr"));
            Assert.AreEqual("-₺12,345,678,901", Fmt.Money(-12345678901, "en"));
            Assert.DoesNotThrow(() => Fmt.Money(long.MinValue, "tr"));
        }

        [Test]
        public void Fmt_Count_AndUnknownLanguageFallsBackToEn()
        {
            Assert.AreEqual("1.234.567", Fmt.Count(1234567, "tr"));
            Assert.AreEqual("1,234,567", Fmt.Count(1234567, "en"));
            Assert.AreEqual("₺5", Fmt.Money(5, "de"));
            Assert.AreEqual("₺5", Fmt.Money(5, null));
        }

        [Test]
        public void Fmt_Decimal_OneDigit()
        {
            Assert.AreEqual("12,5", Fmt.Decimal(12.46, "tr"));
            Assert.AreEqual("12.5", Fmt.Decimal(12.46, "en"));
        }
    }
}
