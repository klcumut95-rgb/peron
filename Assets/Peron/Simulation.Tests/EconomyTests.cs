using System.IO;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class EconomyTests
    {
        /// <summary>İstanbul'da depolu, makul filolu ilk metro hattı ilk yılı ağır zararla kapatmamalı.</summary>
        [Test]
        public void Economy_IstanbulFirstMetroLine_FirstYearNotDeepLoss()
        {
            var path = Path.Combine(Application.dataPath, "StreamingAssets/Cities/istanbul/grid.bin");
            if (!File.Exists(path)) Assert.Ignore("istanbul grid.bin yok");
            var r = SmokeTest.RunCity(path);
            TestContext.WriteLine($"gelir={r.Revenue} gider={r.Expenses} yolcu={r.AverageDailyRiders}");
            Assert.GreaterOrEqual(r.Revenue - r.Expenses, -0.05 * r.Expenses,
                $"gelir {r.Revenue}, gider {r.Expenses}");
        }

        /// <summary>Bugünkü ağ, 70 milyarla: ilk yıl yolcu taşır ve bütçe hiç eksiye düşmez (zarar serbest).</summary>
        [TestCase("istanbul")]
        [TestCase("ankara")]
        [TestCase("izmir")]
        public void Economy_Today_FirstYearNeverNegative(string city)
        {
            var dir = Path.Combine(Application.dataPath, "StreamingAssets/Cities", city);
            if (!File.Exists(Path.Combine(dir, "network.json")) || !File.Exists(Path.Combine(dir, "grid.bin")))
                Assert.Ignore(city + " paketi yok");
            var (r, minBalance) = SmokeTest.RunToday(city);
            TestContext.WriteLine($"ECONOMY {city} gelir={r.Revenue} gider={r.Expenses} yolcu={r.AverageDailyRiders} " +
                                  $"min={minBalance} son={r.EndBalance}");
            Assert.Greater(r.AverageDailyRiders, 0);
            Assert.GreaterOrEqual(minBalance, 0, $"gelir {r.Revenue}, gider {r.Expenses}");
        }
    }
}
