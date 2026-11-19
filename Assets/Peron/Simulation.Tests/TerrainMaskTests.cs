using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class TerrainMaskTests
    {
        // 4x2 maske, hücre 50 m; bit 1 (x=1,y=0) ve bit 7 (x=3,y=1) kara → bayt 0b10000010
        static TerrainMask Tiny() => new TerrainMask(50, 4, 2, new byte[] { 0b10000010 });

        [Test]
        public void IsLand_ReadsBitsLsbFirst()
        {
            var m = Tiny();
            Assert.IsTrue(m.IsLand(new Float2(75, 25)));
            Assert.IsTrue(m.IsLand(new Float2(175, 75)));
            Assert.IsFalse(m.IsLand(new Float2(25, 25)));
            Assert.IsFalse(m.IsLand(new Float2(125, 75)));
        }

        [Test]
        public void OutsideBox_IsWater()
        {
            var m = Tiny();
            Assert.IsFalse(m.IsLand(new Float2(-1, 25)));
            Assert.IsFalse(m.IsLand(new Float2(75, -0.1)));
            Assert.IsFalse(m.IsLand(new Float2(200, 25)));
            Assert.IsFalse(m.IsLand(new Float2(75, 100)));
            Assert.IsFalse(m.IsLand(new Float2(double.NaN, 25)));
        }

        [Test]
        public void AllLand_EverywhereInside()
        {
            var m = TerrainMask.AllLand(1000, 500);
            Assert.IsTrue(m.IsLand(new Float2(0, 0)));
            Assert.IsTrue(m.IsLand(new Float2(999, 499)));
            Assert.IsFalse(m.IsLand(new Float2(1001, 10)));
        }

        [Test]
        public void Ctor_TooFewBytes_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => new TerrainMask(50, 4, 3, new byte[] { 0 }));
        }
    }
}
