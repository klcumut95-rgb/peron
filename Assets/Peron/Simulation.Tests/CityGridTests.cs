using System;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class CityGridTests
    {
        [Test]
        public void CellCenter_IsMiddleOfCell()
        {
            var g = new CityGrid(4, 3, 250);
            var c = g.CellCenter(g.Index(2, 1));
            Assert.AreEqual(625, c.X, 1e-9);
            Assert.AreEqual(375, c.Y, 1e-9);
        }

        [Test]
        public void CellAt_OutsideGrid_ReturnsNull()
        {
            var g = new CityGrid(4, 3, 250);
            Assert.IsNull(g.CellAt(new Float2(-1, 10)));
            Assert.IsNull(g.CellAt(new Float2(1000, 10)));
            Assert.AreEqual(g.Index(3, 2), g.CellAt(new Float2(999, 749)));
        }

        [Test]
        public void InvalidSize_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityGrid(0, 3, 250));
        }

        [Test]
        public void Distance_IsEuclidean()
        {
            Assert.AreEqual(5, Float2.Distance(new Float2(0, 0), new Float2(3, 4)), 1e-9);
        }
    }
}
