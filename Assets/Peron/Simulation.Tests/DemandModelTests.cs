using System;
using System.Linq;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    internal static class TestCities
    {
        /// <summary>10x10 hücre, 250 m (2,5 km kare), her hücrede aynı nüfus ve cazibe.</summary>
        public static CityGrid Uniform(double population, double attraction)
        {
            var g = new CityGrid(10, 10, 250);
            for (int i = 0; i < g.CellCount; i++)
            {
                g.Population[i] = population;
                g.Attraction[i] = attraction;
            }
            return g;
        }

        /// <summary>Doğu-batı 2 km'lik iki duraklı ağ.</summary>
        public static (TransitNetwork n, StationId a, StationId b) TwoStations()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(250, 1250));
            var b = n.AddStation(new Float2(2250, 1250));
            return (n, a, b);
        }
    }

    public class DemandModelTests
    {
        [Test]
        public void NoLines_ZeroRiders()
        {
            var g = TestCities.Uniform(1000, 1);
            var (n, _, _) = TestCities.TwoStations();
            var r = DemandModel.Compute(g, n);
            Assert.AreEqual(0, r.TotalDailyRiders);
            Assert.AreEqual(0, r.RidersPerLine.Count);
        }

        [Test]
        public void ZeroPopulation_ZeroRiders()
        {
            var g = TestCities.Uniform(0, 0);
            var (n, a, b) = TestCities.TwoStations();
            var l = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, 2);
            var r = DemandModel.Compute(g, n);
            Assert.AreEqual(0, r.TotalDailyRiders);
            Assert.AreEqual(0, r.RidersPerLine[l]);
            Assert.AreEqual(0, r.OvercrowdedLines.Count);
        }

        [Test]
        public void SingleLine_PositiveRiders()
        {
            var g = TestCities.Uniform(1000, 1);
            var (n, a, b) = TestCities.TwoStations();
            var l = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, 2);
            var r = DemandModel.Compute(g, n);
            Assert.Greater(r.TotalDailyRiders, 0);
            Assert.AreEqual(r.TotalDailyRiders, r.RidersPerLine[l]);
        }

        [Test]
        public void FasterLine_MoreRiders()
        {
            var g = TestCities.Uniform(1000, 1);
            var (nm, am, bm) = TestCities.TwoStations();
            TestFleet.AddEquipped(nm, TransitMode.Metro, Elevation.Underground, new[] { am, bm }, 4, 2);
            var (nt, at, bt) = TestCities.TwoStations();
            TestFleet.AddEquipped(nt, TransitMode.Tram, Elevation.Surface, new[] { at, bt }, 4, 4);
            Assert.Greater(DemandModel.Compute(g, nm).TotalDailyRiders, DemandModel.Compute(g, nt).TotalDailyRiders);
        }

        [Test]
        public void Demand_LineWithoutVehicles_CarriesNoOne()
        {
            var g = TestCities.Uniform(1000, 1);
            var (n, a, b) = TestCities.TwoStations();
            var c = n.AddStation(new Float2(2250, 250));
            var bare = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4);
            var r0 = DemandModel.Compute(g, n);
            Assert.AreEqual(0, r0.TotalDailyRiders);
            Assert.AreEqual(0, r0.RidersPerLine[bare]);
            Assert.IsNull(new RoutePlanner(n).Plan(a, b));

            // Aktarma: A–B araçlı, B–C araçsız → C'ye giden yolcu yok, B–C hattı kimseyi taşımaz.
            TestFleet.Equip(n, bare, 2);
            var bc = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { b, c }, 4);
            var r1 = DemandModel.Compute(g, n);
            Assert.Greater(r1.TotalDailyRiders, 0);
            Assert.AreEqual(0, r1.RidersPerLine[bc]);
            Assert.IsNull(new RoutePlanner(n).Plan(a, c));
            Assert.IsFalse(new RoutePlanner(n).PlanFrom(a).ContainsKey(c));

            TestFleet.Equip(n, bc, 2);
            Assert.Greater(DemandModel.Compute(g, n).RidersPerLine[bc], 0);
        }

        [Test]
        public void Demand_LargeModel_RaisesCapacity()
        {
            var g = TestCities.Uniform(20_000_000, 1);
            long Riders(string model)
            {
                var (n, a, b) = TestCities.TwoStations();
                var l = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 60);
                TestFleet.Equip(n, l, 1, model);
                var r = DemandModel.Compute(g, n);
                Assert.IsTrue(r.OvercrowdedLines.Contains(l), model);
                return r.RidersPerLine[l];
            }
            double ratio = (double)Riders("metro.karayel") / Riders("metro.poyraz");
            Assert.AreEqual(2200.0 / 1500.0, ratio, 0.01 * 2200.0 / 1500.0);
        }

        [Test]
        public void OverCapacity_IsCappedAndFlagged()
        {
            var g = TestCities.Uniform(1_000_000, 1);
            var (n, a, b) = TestCities.TwoStations();
            var l = TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 60, 1);
            var r = DemandModel.Compute(g, n);
            Assert.LessOrEqual(r.RidersPerLine[l], 10_800);
            Assert.LessOrEqual(r.TotalDailyRiders, 10_800);
            Assert.Greater(r.TotalDailyRiders, 10_000);
            Assert.IsTrue(r.OvercrowdedLines.Contains(l));
        }

        [Test]
        public void Catchment_CellAssignedToNearestOnly()
        {
            var g = TestCities.Uniform(1, 1);
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(1000, 1250));
            var b = n.AddStation(new Float2(1500, 1250));
            var c = Catchment.Compute(g, n);
            double total = c[a].Population + c[b].Population;

            var single = new TransitNetwork();
            var only = single.AddStation(new Float2(1000, 1250));
            double alone = Catchment.Compute(g, single)[only].Population;

            Assert.LessOrEqual(total, g.Population.Sum());
            Assert.Greater(total, alone);           // ikinci istasyon yeni hücreler kazandırır
            Assert.Less(total, 2 * alone);          // ortak hücreler iki kez sayılmaz
        }

        [Test]
        public void Results_AreFinite()
        {
            var g = TestCities.Uniform(500, 0);     // cazibe yok → ağırlık toplamı 0
            var (n, a, b) = TestCities.TwoStations();
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, 2);
            var r = DemandModel.Compute(g, n);
            Assert.AreEqual(0, r.TotalDailyRiders);
        }

        [Test]
        public void PlanFrom_MatchesPlan()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(4000, 0));
            var s2 = n.AddStation(new Float2(4000, 2000));
            var s3 = n.AddStation(new Float2(9000, 9000));
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { s0, s1 }, 4, 4);
            TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { s1, s2 }, 6, 3);
            var p = new RoutePlanner(n);
            var all = p.PlanFrom(s0);
            Assert.AreEqual(p.Plan(s0, s1).Minutes, all[s1].Minutes, 1e-9);
            Assert.AreEqual(p.Plan(s0, s2).Minutes, all[s2].Minutes, 1e-9);
            CollectionAssert.AreEqual(p.Plan(s0, s2).LinesUsed, all[s2].LinesUsed);
            Assert.IsFalse(all.ContainsKey(s3));
            Assert.IsFalse(all.ContainsKey(s0));
        }
    }
}
