using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class CouncilTests
    {
        const long Cost = 10_000_000_000;
        static long Riders(double perBillion) => (long)Math.Round(perBillion * (Cost / 1e9));

        [Test]
        public void Council_WorthlessProject_FailsAtStartSupport()
        {
            var v = Council.Evaluate(55, 0, Cost, 100_000_000_000, 0, 1);
            Assert.AreEqual(13, v.Yes);
            Assert.AreEqual(18, v.No);
            Assert.IsFalse(v.Passed);
            Assert.AreEqual(CouncilFactor.Value, v.Objections[0]);
        }

        [Test]
        public void Council_ValuableProject_PassesAtZeroSupport()
        {
            var v = Council.Evaluate(0, Riders(Council.ValueAnchor), Cost, 100_000_000_000, 0, 1);
            Assert.AreEqual(20, v.Yes);
            Assert.IsTrue(v.Passed);
        }

        [Test]
        public void Council_DebtAfterCommitments_Penalised()
        {
            long riders = Riders(Council.ValueAnchor);
            var free = Council.Evaluate(50, riders, Cost, 2 * Cost, 0, 1);
            var half = Council.Evaluate(50, riders, Cost, Cost, 5_000_000_000, 1);       // after = −5 mr
            var floor = Council.Evaluate(50, riders, Cost, 0, 20_000_000_000, 1);        // after = −30 mr
            Assert.AreEqual(0.15, free.Ratio - half.Ratio, 1e-9);
            Assert.AreEqual(0.30, free.Ratio - floor.Ratio, 1e-9);
            Assert.Contains(CouncilFactor.Debt, floor.Objections.ToList());
        }

        [Test]
        public void Council_Load_ThirdProjectOnward()
        {
            double r(int n) => Council.Evaluate(20, 0, Cost, 2 * Cost, 0, n).Ratio;
            Assert.AreEqual(r(1), r(2), 1e-12);
            Assert.AreEqual(0.04, r(2) - r(3), 1e-9);
            Assert.AreEqual(0.08, r(2) - r(4), 1e-9);
        }

        [Test]
        public void Council_StrongSupport_NoObjections()
        {
            var v = Council.Evaluate(80, Riders(Council.ValueAnchor), Cost, 2 * Cost, 0, 1);
            Assert.GreaterOrEqual(v.Ratio, 0.7);
            Assert.IsTrue(v.StrongSupport);
            Assert.IsEmpty(v.Objections);
        }

        [Test]
        public void Council_Deterministic()
        {
            var a = Council.Evaluate(42.5, 12345, Cost, -3_000_000_000, 1_000_000_000, 3);
            var b = Council.Evaluate(42.5, 12345, Cost, -3_000_000_000, 1_000_000_000, 3);
            Assert.AreEqual(a.Yes, b.Yes);
            Assert.AreEqual(a.Ratio, b.Ratio);
            CollectionAssert.AreEqual(a.Objections, b.Objections);
        }

        // --- İstanbul bugünkü ağıyla denge ---

        static (CityGrid g, TransitNetwork n) Istanbul()
        {
            string dir = Path.Combine(Application.dataPath, "StreamingAssets", "Cities", "istanbul");
            if (!File.Exists(Path.Combine(dir, "network.json"))) Assert.Ignore("istanbul paketi yok");
            var n = new TransitNetwork();
            NetworkSeeder.Seed(n, CityPackage.LoadNetwork("istanbul"), CityPackage.LoadWorld("istanbul").Land);
            return (CityPackage.LoadGrid("istanbul"), n);
        }

        [Test]
        public void Council_ValueAnchor_MatchesIstanbulMedian()
        {
            var (g, n) = Istanbul();
            var r = DemandModel.Compute(g, n);
            var values = n.OpenLines
                .Select(l => r.RidersPerLine.TryGetValue(l.Id, out var v) ? v
                    / (CostCalculator.LineCost(l.Mode, l.Elevation, l.LengthMeters, l.Stops.Count) / 1e9) : 0)
                .OrderBy(x => x).ToList();
            double median = values.Count % 2 == 1 ? values[values.Count / 2]
                : (values[values.Count / 2 - 1] + values[values.Count / 2]) / 2;
            Assert.AreEqual(median, Council.ValueAnchor, median * 0.10, "medyan = " + median.ToString("F0"));
        }

        /// <summary>Yoğun ama hizmet almayan bölgeye en yakın mevcut duraktan başlayan 5 duraklı yüzey tramvayı.</summary>
        static (List<Float2> pos, List<StationId?> ex) ShortTram(CityGrid g, TransitNetwork n)
        {
            int best = -1;
            double bestPop = 0;
            var stations = n.Stations.ToList();
            for (int c = 0; c < g.CellCount; c++)
            {
                if (g.Population[c] <= bestPop) continue;
                var center = g.CellCenter(c);
                if (stations.Any(s => Float2.Distance(s.Position, center) < 1600)) continue;
                best = c; bestPop = g.Population[c];
            }
            Assert.GreaterOrEqual(best, 0);
            var target = g.CellCenter(best);
            var start = stations.OrderBy(s => Float2.Distance(s.Position, target)).ThenBy(s => s.Id.Value).First();
            var pos = new List<Float2> { start.Position };
            var ex = new List<StationId?> { start.Id };
            for (int i = 1; i <= 4; i++)
            {
                double t = i / 4.0;
                pos.Add(new Float2(start.Position.X + (target.X - start.Position.X) * t,
                    start.Position.Y + (target.Y - start.Position.Y) * t));
                ex.Add(null);
            }
            return (pos, ex);
        }

        [Test]
        public void Council_RealShortEfficientLine_PassesAtZeroSupport()
        {
            var (g, n) = Istanbul();
            var (pos, ex) = ShortTram(g, n);
            long riders = ProjectForecast.ExtraRiders(g, n, TransitMode.Tram, Elevation.Surface, pos, ex);
            double len = 0;
            for (int i = 1; i < pos.Count; i++) len += Float2.Distance(pos[i - 1], pos[i]);
            long cost = CostCalculator.LineCost(TransitMode.Tram, Elevation.Surface, len, pos.Count);
            var v = Council.Evaluate(0, riders, cost, Treasury.TodayStartingBalance, 0, 1);
            Assert.IsTrue(v.Passed, $"riders={riders} cost={cost} perBn={riders / (cost / 1e9):F0} yes={v.Yes}");
        }

        [Test]
        public void Forecast_DoesNotMutateNetwork()
        {
            var g = TestCities.Uniform(1000, 1);
            var (n, a, b) = TestCities.TwoStations();
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2, 4);
            int version = n.Version, stations = n.Stations.Count, lines = n.Lines.Count;
            long extra = ProjectForecast.ExtraRiders(g, n, TransitMode.Tram, Elevation.Surface,
                new[] { n.GetStation(b).Position, new Float2(2250, 250) }, new StationId?[] { b, null });
            Assert.Greater(extra, 0);
            Assert.AreEqual(version, n.Version);
            Assert.AreEqual(stations, n.Stations.Count);
            Assert.AreEqual(lines, n.Lines.Count);
        }

        [Test]
        public void Forecast_IgnoresConstructionLines()
        {
            var g = TestCities.Uniform(1000, 1);
            var (n, a, b) = TestCities.TwoStations();
            Construction.StartProject(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2, null, out _);
            long withConstruction = ProjectForecast.ExtraRiders(g, n, TransitMode.Metro, Elevation.Underground,
                new[] { n.GetStation(a).Position, n.GetStation(b).Position }, new StationId?[] { a, b });
            var (n2, a2, b2) = TestCities.TwoStations();
            long empty = ProjectForecast.ExtraRiders(g, n2, TransitMode.Metro, Elevation.Underground,
                new[] { n2.GetStation(a2).Position, n2.GetStation(b2).Position }, new StationId?[] { a2, b2 });
            Assert.AreEqual(empty, withConstruction);
        }
    }
}
