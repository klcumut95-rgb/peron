using NUnit.Framework;

namespace Peron.Presentation.Tests
{
    public class PaletteTests
    {
        [Test]
        public void LineColor_FirstLineIdGetsFirstColor()
        {
            // TransitNetwork hat id'leri 0'dan başlar
            Assert.AreEqual(Palette.LineColors[0], Palette.LineColor(0));
            Assert.AreEqual(Palette.LineColors[1], Palette.LineColor(1));
            Assert.AreEqual(Palette.LineColors[0], Palette.LineColor(Palette.LineColors.Length));
            Assert.AreEqual(Palette.LineColors[Palette.LineColors.Length - 1], Palette.LineColor(-1));
        }
    }
}
