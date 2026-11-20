using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class VehicleCatalogTests
    {
        static TransitMode[] Modes => (TransitMode[])Enum.GetValues(typeof(TransitMode));

        [Test]
        public void Catalog_ThreeModelsPerMode()
        {
            foreach (var m in Modes)
            {
                var list = VehicleCatalog.ForMode(m);
                Assert.AreEqual(3, list.Count, m.ToString());
                var third = m == TransitMode.CommuterRail ? VehicleTier.Fast : VehicleTier.Large;
                CollectionAssert.AreEqual(new[] { VehicleTier.Economy, VehicleTier.Standard, third },
                    list.Select(v => v.Tier).ToArray(), m.ToString());
                Assert.IsTrue(list.All(v => v.Mode == m));
            }
        }

        [Test]
        public void Catalog_StandardMatchesFormerModeValues()
        {
            // Plan 5 öncesi ModeCatalog'daki araç değerleri: (hız, kapasite, fiyat, günlük gider)
            var former = new (TransitMode m, double speed, int cap, long price, long op)[]
            {
                (TransitMode.Metro, 40, 1500, 120_000_000, 60_000),
                (TransitMode.Tram, 20, 300, 40_000_000, 15_000),
                (TransitMode.Metrobus, 35, 150, 8_000_000, 6_000),
                (TransitMode.CommuterRail, 50, 2000, 150_000_000, 70_000),
                (TransitMode.Funicular, 15, 200, 30_000_000, 10_000),
                (TransitMode.Ferry, 25, 1000, 60_000_000, 25_000),
            };
            foreach (var f in former)
            {
                var s = VehicleCatalog.Standard(f.m);
                Assert.AreEqual(f.cap, s.Capacity, f.m.ToString());
                Assert.AreEqual(f.speed, s.SpeedKmh, 1e-9, f.m.ToString());
                Assert.AreEqual(f.price, s.Price, f.m.ToString());
                Assert.AreEqual(f.op, s.OperatingCostPerDay, f.m.ToString());
            }
        }

        [Test]
        public void Catalog_TradeoffsHold()
        {
            foreach (var m in Modes)
            {
                var l = VehicleCatalog.ForMode(m);
                Assert.Less(l[0].Price, l[1].Price, m.ToString());
                Assert.Less(l[1].Price, l[2].Price, m.ToString());
                Assert.Less(l[0].Capacity, l[1].Capacity, m.ToString());
                if (l[2].Tier == VehicleTier.Large) Assert.Greater(l[2].Capacity, l[1].Capacity, m.ToString());
            }
            Assert.Greater(VehicleCatalog.Get("rail.dogan").SpeedKmh, VehicleCatalog.Get("rail.kartal").SpeedKmh);
        }

        [Test]
        public void Catalog_IdsUnique_AndNamesInStrings()
        {
            var ids = VehicleCatalog.All.Select(v => v.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            Assert.AreEqual(18, ids.Count);
            var csv = StringCatalog.Parse(File.ReadAllText("Assets/Peron/Localization/strings.csv"));
            foreach (var v in VehicleCatalog.All)
            {
                Assert.AreEqual("vehicle." + v.Id, v.NameKey);
                Assert.IsNotEmpty(csv.Get("tr", v.NameKey) ?? "", v.NameKey);
                Assert.IsNotEmpty(csv.Get("en", v.NameKey) ?? "", v.NameKey);
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => VehicleCatalog.Get("yok"));
        }

        [Test]
        public void Depot_CapacityAndCosts()
        {
            var metro = DepotCatalog.Get(TransitMode.Metro);
            Assert.AreEqual(180_000_000, metro.BuildCost);
            Assert.AreEqual(90_000_000, metro.UpgradeCost);
            Assert.AreEqual(30_000, metro.UpkeepPerLevelPerDay);
            Assert.AreEqual(new[] { 20, 30, 45 }, new[] { metro.CapacityAt(1), metro.CapacityAt(2), metro.CapacityAt(3) });
            var ferry = DepotCatalog.Get(TransitMode.Ferry);
            Assert.AreEqual(new[] { 8, 12, 18 }, new[] { ferry.CapacityAt(1), ferry.CapacityAt(2), ferry.CapacityAt(3) });
            Assert.AreEqual(3, DepotSpec.MaxLevel);
            Assert.Throws<ArgumentOutOfRangeException>(() => metro.CapacityAt(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => metro.CapacityAt(4));
        }
    }
}
