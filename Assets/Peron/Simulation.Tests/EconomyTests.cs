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
    }
}
