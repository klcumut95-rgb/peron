using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class CareerCatalogTests
    {
        [Test]
        public void Catalog_EveryCity_FourChaptersThreePromises()
        {
            foreach (var city in CareerCatalog.CityOrder)
            {
                var c = CareerCatalog.For(city);
                Assert.IsNotNull(c, city);
                Assert.AreEqual(city, c.CityId);
                Assert.AreEqual(new[] { 1, 2, 3, 4 }, c.Chapters.Select(x => x.Number).ToArray(), city);
                foreach (var ch in c.Chapters) Assert.AreEqual(3, ch.Promises.Count, city + " " + ch.Number);
                var ids = c.Chapters.SelectMany(x => x.Promises).Select(p => p.Id).ToList();
                Assert.AreEqual(ids.Count, ids.Distinct().Count(), city);
            }
            Assert.AreEqual("ankara", CareerCatalog.For("istanbul").NextCity);
            Assert.AreEqual("izmir", CareerCatalog.For("ankara").NextCity);
            Assert.IsNull(CareerCatalog.For("izmir").NextCity);
            Assert.IsNull(CareerCatalog.For("bursa"));
        }

        [Test]
        public void Catalog_Districts_ExistInCityPackage()
        {
            foreach (var city in CareerCatalog.CityOrder)
            {
                string dir = Path.Combine(Application.dataPath, "StreamingAssets", "Cities", city);
                if (!File.Exists(Path.Combine(dir, "geometry.json"))) Assert.Ignore(city + " paketi yok");
                var idx = DistrictMap.Load(city).BuildIndex(CityPackage.LoadGrid(city));
                foreach (var p in CareerCatalog.For(city).Chapters.SelectMany(c => c.Promises).Where(p => p.Kind == PromiseKind.District))
                    Assert.GreaterOrEqual(idx.IndexOf(p.District), 0, city + ": " + p.District);
            }
        }

        /// <summary>İlçe vaadi tutulabilir olmalı: ilçenin şehir ızgarasında anlamlı nüfusu (en az 5000) olmalı.</summary>
        [Test]
        public void Catalog_Districts_HavePopulation()
        {
            foreach (var city in CareerCatalog.CityOrder)
            {
                string dir = Path.Combine(Application.dataPath, "StreamingAssets", "Cities", city);
                if (!File.Exists(Path.Combine(dir, "geometry.json"))) Assert.Ignore(city + " paketi yok");
                var g = CityPackage.LoadGrid(city);
                var idx = DistrictMap.Load(city).BuildIndex(g);
                var pop = new double[idx.Names.Count];
                for (int c = 0; c < g.CellCount; c++) { int k = idx.DistrictOf(c); if (k >= 0) pop[k] += g.Population[c]; }
                foreach (var p in CareerCatalog.For(city).Chapters.SelectMany(c => c.Promises).Where(p => p.Kind == PromiseKind.District))
                    Assert.GreaterOrEqual(pop[idx.IndexOf(p.District)], 5000, city + ": " + p.District);
            }
        }

        static void AssertPromise(PromiseSpec p, PromiseKind kind, double target, string district = null)
        {
            Assert.AreEqual(kind, p.Kind, p.Id);
            Assert.AreEqual(target, p.Target, 1e-9, p.Id);
            if (district != null) Assert.AreEqual(district, p.District, p.Id);
        }

        [Test]
        public void Catalog_Istanbul_MatchesSpec()
        {
            var c = CareerCatalog.For("istanbul").Chapters;
            AssertPromise(c[0].Promises[0], PromiseKind.District, 0.25, "Beykoz");
            AssertPromise(c[0].Promises[1], PromiseKind.Riders, 1_000_000);
            AssertPromise(c[0].Promises[2], PromiseKind.Profit, 3_000_000_000);
            Assert.AreEqual(new[] { TransitMode.Tram }, c[0].UnlockModes.ToArray());
            Assert.IsEmpty(c[0].UnlockTiers);

            AssertPromise(c[1].Promises[0], PromiseKind.Mode, 1);
            Assert.AreEqual(TransitMode.Tram, c[1].Promises[0].Mode);
            AssertPromise(c[1].Promises[1], PromiseKind.District, 0.20, "Gebze");
            AssertPromise(c[1].Promises[2], PromiseKind.Support, 65);
            Assert.AreEqual(new[] { VehicleTier.Large }, c[1].UnlockTiers.ToArray());

            AssertPromise(c[2].Promises[0], PromiseKind.District, 0.20, "Şile");
            AssertPromise(c[2].Promises[1], PromiseKind.Riders, 1_300_000);
            AssertPromise(c[2].Promises[2], PromiseKind.Support, 70);
            Assert.AreEqual(new[] { TransitMode.Funicular }, c[2].UnlockModes.ToArray());
            Assert.AreEqual(new[] { VehicleTier.Fast }, c[2].UnlockTiers.ToArray());

            AssertPromise(c[3].Promises[0], PromiseKind.District, 0.20, "Çatalca");
            AssertPromise(c[3].Promises[1], PromiseKind.Projects, 3);
            AssertPromise(c[3].Promises[2], PromiseKind.Riders, 1_600_000);
            Assert.AreEqual("career.istanbul.1", c[0].SceneKey);
        }

        [Test]
        public void Catalog_UnlockingChapters()
        {
            Assert.AreEqual(1, CareerCatalog.ChapterUnlocking("istanbul", TransitMode.Tram));
            Assert.AreEqual(3, CareerCatalog.ChapterUnlocking("istanbul", TransitMode.Funicular));
            Assert.AreEqual(0, CareerCatalog.ChapterUnlocking("istanbul", TransitMode.Metro));
            Assert.AreEqual(2, CareerCatalog.ChapterUnlocking("istanbul", VehicleTier.Large));
            Assert.AreEqual(3, CareerCatalog.ChapterUnlocking("istanbul", VehicleTier.Fast));
            Assert.AreEqual(0, CareerCatalog.ChapterUnlocking("istanbul", VehicleTier.Standard));
        }
    }

    public class UnlocksTests
    {
        [Test]
        public void Unlocks_CareerStart_OnlyStartSet()
        {
            var u = Unlocks.CareerStart();
            foreach (var m in new[] { TransitMode.Metro, TransitMode.Metrobus, TransitMode.CommuterRail, TransitMode.Ferry })
                Assert.IsTrue(u.IsModeOpen(m), m.ToString());
            Assert.IsFalse(u.IsModeOpen(TransitMode.Tram));
            Assert.IsFalse(u.IsModeOpen(TransitMode.Funicular));
            Assert.IsTrue(u.IsModelOpen("metro.lodos"));
            Assert.IsTrue(u.IsModelOpen("metro.poyraz"));
            Assert.IsFalse(u.IsModelOpen("metro.karayel"));
            Assert.IsFalse(u.IsModelOpen("rail.dogan"));
        }

        [Test]
        public void Unlocks_All_Everything()
        {
            var u = Unlocks.All();
            foreach (TransitMode m in System.Enum.GetValues(typeof(TransitMode))) Assert.IsTrue(u.IsModeOpen(m));
            foreach (var s in VehicleCatalog.All) Assert.IsTrue(u.IsModelOpen(s.Id), s.Id);
        }

        [Test]
        public void Unlocks_Grant_Opens()
        {
            var u = Unlocks.CareerStart();
            u.Grant(new[] { TransitMode.Tram }, new[] { VehicleTier.Large });
            Assert.IsTrue(u.IsModeOpen(TransitMode.Tram));
            Assert.IsTrue(u.IsModelOpen("tram.leylek"));
            Assert.IsFalse(u.IsModelOpen("rail.dogan"));
            Assert.IsFalse(u.IsModelOpen("nonsense"));
        }
    }

    public class DistrictCoverageTests
    {
        [Test]
        public void Coverage_DistrictShare_CountsOpenLinesOnly()
        {
            var g = TestCities.Uniform(100, 1);   // 10x10, 250 m
            var cells = new int[g.CellCount];
            for (int i = 0; i < cells.Length; i++) cells[i] = (i % 10) < 5 ? 0 : 1;   // batı yarısı A, doğu yarısı B
            var idx = new DistrictIndex(new[] { "A", "B" }, cells);
            Assert.AreEqual(1, idx.IndexOf("B"));
            Assert.AreEqual(-1, idx.IndexOf("C"));

            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(250, 1250));
            var b = n.AddStation(new Float2(250, 2250));
            Assert.AreEqual(0, DistrictCoverage.Share(g, n, idx, 0));
            Construction.StartProject(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5, null, out _);
            Assert.AreEqual(0, DistrictCoverage.Share(g, n, idx, 0), "inşaattaki hat sayılmaz");

            var n2 = new TransitNetwork();
            var a2 = n2.AddStation(new Float2(250, 1250));
            var b2 = n2.AddStation(new Float2(250, 2250));
            n2.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a2, b2 }, 5);
            double sa = DistrictCoverage.Share(g, n2, idx, 0), sb = DistrictCoverage.Share(g, n2, idx, 1);
            Assert.Greater(sa, 0);
            Assert.LessOrEqual(sa, 1);
            Assert.AreEqual(0, sb, "800 m dışındaki doğu yarısı");
        }
    }
}
