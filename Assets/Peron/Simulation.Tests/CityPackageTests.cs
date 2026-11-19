using System.IO;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class CityPackageTests
    {
        static string GridPath(string city) =>
            Path.Combine(Application.dataPath, "StreamingAssets/Cities", city, "grid.bin");

        [TestCase("istanbul", 320, 330, 198, 204, 10_000_000, 18_000_000)]
        [TestCase("ankara", 160, 190, 125, 140, 3_500_000, 6_500_000)]
        [TestCase("izmir", 150, 170, 128, 142, 2_200_000, 4_200_000)]
        public void CityGrid_LoadsWithPlausiblePopulation(string city, int minW, int maxW, int minH, int maxH,
            double minPop, double maxPop)
        {
            CityGrid g;
            using (var f = File.OpenRead(GridPath(city))) g = GridFile.Read(f);
            Assert.That(g.Width, Is.InRange(minW, maxW));
            Assert.That(g.Height, Is.InRange(minH, maxH));
            Assert.AreEqual(250, g.CellSize);
            double total = 0;
            foreach (var p in g.Population) total += p;
            Assert.That(total, Is.InRange(minPop, maxPop));
        }

        [TestCase("istanbul")]
        [TestCase("ankara")]
        [TestCase("izmir")]
        public void CitySmoke_ProducesRiders(string city)
        {
            var report = SmokeTest.RunCity(GridPath(city));
            Assert.AreEqual(1, report.Year);
            Assert.Greater(report.AverageDailyRiders, 0);
        }
    }
}
