using System.IO;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class CityPackageTests
    {
        static string IstanbulGrid =>
            Path.Combine(Application.dataPath, "StreamingAssets/Cities/istanbul/grid.bin");

        [Test]
        public void IstanbulGrid_LoadsWithPlausiblePopulation()
        {
            CityGrid g;
            using (var f = File.OpenRead(IstanbulGrid)) g = GridFile.Read(f);
            Assert.That(g.Width, Is.InRange(320, 330));
            Assert.That(g.Height, Is.InRange(198, 204));
            Assert.AreEqual(250, g.CellSize);
            double total = 0;
            foreach (var p in g.Population) total += p;
            Assert.That(total, Is.InRange(10_000_000, 18_000_000));
        }

        [Test]
        public void IstanbulSmoke_ProducesRiders()
        {
            var report = SmokeTest.RunCity(IstanbulGrid);
            Assert.AreEqual(1, report.Year);
            Assert.Greater(report.AverageDailyRiders, 0);
        }
    }
}
