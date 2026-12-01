using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    /// <summary>Tasarım §2 "bedava tik": taze kariyerde hiç eylem yapmadan bir bölüm boyu (730 gün) beklemek hiçbir
    /// bölümün hiçbir vaadini tutmamalı.</summary>
    public class StoryFreeTickTests
    {
        [TestCase("istanbul")]
        [TestCase("ankara")]
        [TestCase("izmir")]
        public void StoryFreeTick_EachCity_WaitingKeepsNothing(string city)
        {
            string dir = Path.Combine(Application.dataPath, "StreamingAssets", "Cities", city);
            if (!File.Exists(Path.Combine(dir, "network.json"))) Assert.Ignore(city + " paketi yok");
            var g = CityPackage.LoadGrid(city);
            var n = new TransitNetwork();
            NetworkSeeder.Seed(n, CityPackage.LoadNetwork(city), CityPackage.LoadWorld(city).Land);
            var t = new Treasury(Treasury.TodayStartingBalance);
            var idx = DistrictMap.Load(city).BuildIndex(g);
            var career = CareerCatalog.For(city);
            var s = new SimulationState(g, n, t)
            {
                Career = new CareerState(), Unlocks = Unlocks.CareerStart(), Story = new StoryState(career, idx, 0),
            };
            int kept = 0;
            s.StoryChanged += e => { if (e.Kind == StoryEventKind.PromiseKept) kept++; };
            double maxSupport = 0, maxRiders = 0, bestProfit = double.MinValue;
            s.YearEnded += r => bestProfit = Math.Max(bestProfit, r.Revenue - r.Expenses);
            for (int d = 0; d < CareerCatalog.ChapterDays - 1; d++)
            {
                s.AdvanceDay();
                maxSupport = Math.Max(maxSupport, s.Career.Support);
                maxRiders = Math.Max(maxRiders, s.LastRiders.TotalDailyRiders);
            }
            Assert.AreEqual(0, kept, city + ": bekleyerek tutulan vaat");
            var shares = DistrictCoverage.ShareAll(g, n, idx);
            foreach (var p in career.Chapters.SelectMany(c => c.Promises))
            {
                double current = p.Kind switch
                {
                    PromiseKind.District => shares[idx.IndexOf(p.District)],
                    PromiseKind.Riders => maxRiders,
                    PromiseKind.Profit => bestProfit,
                    PromiseKind.Support => maxSupport,
                    _ => 0,
                };
                Assert.Less(current, p.Target, $"{city} {p.Id}: bekleyerek {current} ≥ {p.Target}");
            }
        }
    }
}
