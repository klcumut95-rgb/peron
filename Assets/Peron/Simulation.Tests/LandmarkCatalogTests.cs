using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class LandmarkCatalogTests
    {
        [Test]
        public void EveryCity_HasLandmarksInsideItsGrid()
        {
            foreach (var city in new[] { "istanbul", "ankara", "izmir" })
            {
                var list = LandmarkCatalog.For(city);
                Assert.IsNotEmpty(list, city);
                var grid = CityPackage.LoadGrid(city);
                double w = grid.Width * grid.CellSize, h = grid.Height * grid.CellSize;
                foreach (var l in list)
                    foreach (var p in l.B.HasValue ? new[] { l.A, l.B.Value } : new[] { l.A })
                    {
                        Assert.That(p.X, Is.InRange(0, w), city + "/" + l.Id);
                        Assert.That(p.Y, Is.InRange(0, h), city + "/" + l.Id);
                    }
                Assert.AreEqual(list.Count, list.Select(l => l.Id).Distinct().Count(), city + " kimlikleri benzersiz");
            }
        }

        [Test]
        public void Bridges_HaveBothTowers_OthersHaveOnePoint()
        {
            foreach (var city in LandmarkCatalog.CityIds)
                foreach (var l in LandmarkCatalog.For(city))
                    Assert.AreEqual(l.Kind == LandmarkKind.SuspensionBridge, l.B.HasValue, l.Id);
        }

        [Test]
        public void UnknownCity_IsEmpty()
        {
            Assert.IsEmpty(LandmarkCatalog.For("paris"));
            Assert.IsEmpty(LandmarkCatalog.For(null));
        }
    }
}
