using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class SaveStateTests
    {
        sealed class Game
        {
            public CityGrid Grid;
            public TransitNetwork Net;
            public Treasury T;
            public SimulationState S;
            public readonly List<YearReport> Reports = new List<YearReport>();
            public LineId Metro, Tram;
            public DepotId Depot;

            public void Days(int n)
            {
                for (int i = 0; i < n; i++) S.AdvanceDay();
            }
        }

        /// <summary>3 istasyon, metro + tramvay hattı (adlı/renkli biri), bir devralınan depo, alınmış ve atanmış araçlar.</summary>
        static Game Build()
        {
            var g = new Game { Grid = TestCities.Uniform(1000, 1), Net = new TransitNetwork(), T = new Treasury(Treasury.DefaultStartingBalance) };
            var a = g.Net.AddStation(new Float2(250, 1250));
            var b = g.Net.AddStation(new Float2(2250, 1250));
            var c = g.Net.AddStation(new Float2(1250, 250));
            var unused = g.Net.AddLine(TransitMode.Metro, Elevation.Underground, new[] { b, c }, 6);
            g.Net.RemoveLine(unused);   // kimlik sayacı kaldırılan hattın ötesinde
            g.Metro = g.Net.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4);
            g.Net.SetLineIdentity(g.Metro, "M1", "#E30A17");
            g.Tram = g.Net.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, c }, 5);
            TestFleet.Equip(g.Net, g.T, g.Tram, 3);
            Assert.AreEqual(FleetResult.Ok, g.Net.Fleet.GrantDepot(a, TransitMode.Metro, out g.Depot));
            Assert.AreEqual(FleetResult.Ok, g.Net.Fleet.GrantUpgrade(g.Depot));
            Assert.AreEqual(FleetResult.Ok, g.Net.Fleet.GrantVehicles(g.Depot, "metro.poyraz", 4));
            Assert.AreEqual(FleetResult.Ok, g.Net.Fleet.Buy(g.Depot, "metro.lodos", 2, g.T));
            Assert.AreEqual(FleetResult.Ok, g.Net.Fleet.Assign(g.Depot, g.Metro, "metro.poyraz", 3));
            Assert.AreEqual(FleetResult.Ok, g.Net.Fleet.Assign(g.Depot, g.Metro, "metro.lodos", 1));
            g.S = new SimulationState(g.Grid, g.Net, g.T);
            g.S.YearEnded += g.Reports.Add;
            return g;
        }

        static Game RoundTrip(Game a)
        {
            var d = SaveState.Capture(a.Net, a.T, a.S, a.Reports);
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, a.Grid, out var net, out var t, out var s, out var reports));
            var b = new Game { Grid = a.Grid, Net = net, T = t, S = s, Metro = a.Metro, Tram = a.Tram, Depot = a.Depot };
            b.Reports.AddRange(reports);
            b.S.YearEnded += b.Reports.Add;
            return b;
        }

        [Test]
        public void Save_RoundTrip_NetworkEqual()
        {
            var a = Build();
            a.Days(10);
            var b = RoundTrip(a);

            CollectionAssert.AreEqual(a.Net.Stations.Select(s => (s.Id, s.Position)).OrderBy(x => x.Id.Value),
                b.Net.Stations.Select(s => (s.Id, s.Position)).OrderBy(x => x.Id.Value));
            Assert.AreEqual(a.Net.Lines.Count, b.Net.Lines.Count);
            foreach (var la in a.Net.Lines)
            {
                var lb = b.Net.GetLine(la.Id);
                Assert.AreEqual(la.Mode, lb.Mode);
                Assert.AreEqual(la.Elevation, lb.Elevation);
                CollectionAssert.AreEqual(la.Stops, lb.Stops);
                Assert.AreEqual(la.TargetHeadwayMinutes, lb.TargetHeadwayMinutes);
                Assert.AreEqual(la.PaidCost, lb.PaidCost);
                Assert.AreEqual(la.Name, lb.Name);
                Assert.AreEqual(la.ColorHex, lb.ColorHex);
                Assert.AreEqual(la.LengthMeters, lb.LengthMeters, 1e-9);
            }
            Assert.AreEqual(a.Net.Fleet.Depots.Count, b.Net.Fleet.Depots.Count);
            foreach (var da in a.Net.Fleet.Depots)
            {
                var db = b.Net.Fleet.GetDepot(da.Id);
                Assert.AreEqual(da.Station, db.Station);
                Assert.AreEqual(da.Mode, db.Mode);
                Assert.AreEqual(da.Level, db.Level);
                Assert.AreEqual(da.Inherited, db.Inherited);
                foreach (var model in VehicleCatalog.All.Select(m => m.Id))
                {
                    Assert.AreEqual(a.Net.Fleet.Idle(da.Id, model), b.Net.Fleet.Idle(da.Id, model), model);
                    Assert.AreEqual(a.Net.Fleet.Inherited(da.Id, model), b.Net.Fleet.Inherited(da.Id, model), model);
                    foreach (var l in a.Net.Lines)
                        Assert.AreEqual(a.Net.Fleet.OnLine(da.Id, l.Id, model), b.Net.Fleet.OnLine(da.Id, l.Id, model), model);
                }
            }
            Assert.AreEqual(a.T.Balance, b.T.Balance);
            Assert.AreEqual(a.S.Year, b.S.Year);
            Assert.AreEqual(a.S.Day, b.S.Day);
        }

        [Test]
        public void Save_RoundTrip_FutureMatches()
        {
            var a = Build();
            a.Days(200);
            var b = RoundTrip(a);
            int before = a.Reports.Count;

            a.Days(400);
            b.Days(400);

            Assert.AreEqual(a.T.Balance, b.T.Balance);
            Assert.AreEqual(a.S.Year, b.S.Year);
            Assert.AreEqual(a.S.Day, b.S.Day);
            Assert.AreEqual(before + 1, a.Reports.Count);
            CollectionAssert.AreEqual(a.Reports, b.Reports);   // YearReport record: alan alan eşitlik
        }

        [Test]
        public void Save_RoundTrip_PreservesIdCounters()
        {
            var a = Build();
            var b = RoundTrip(a);
            var sa = a.Net.AddStation(new Float2(100, 100));
            var sb = b.Net.AddStation(new Float2(100, 100));
            Assert.AreEqual(sa, sb);
            var la = a.Net.AddLine(TransitMode.Tram, Elevation.Surface, new[] { sa, a.Net.GetLine(a.Tram).Stops[1] }, 5);
            var lb = b.Net.AddLine(TransitMode.Tram, Elevation.Surface, new[] { sb, b.Net.GetLine(b.Tram).Stops[1] }, 5);
            Assert.AreEqual(la, lb);
            Assert.AreEqual(FleetResult.Ok, a.Net.Fleet.BuildDepot(sa, TransitMode.Tram, a.T, out var da));
            Assert.AreEqual(FleetResult.Ok, b.Net.Fleet.BuildDepot(sb, TransitMode.Tram, b.T, out var db));
            Assert.AreEqual(da, db);
        }

        [Test]
        public void Save_RoundTrip_InheritedStaysFree()
        {
            var b = RoundTrip(Build());
            Assert.AreEqual(0, b.Net.Fleet.SellRefund(b.Depot, "metro.poyraz", 1));
            Assert.AreEqual(FleetResult.Ok, b.Net.Fleet.Sell(b.Depot, "metro.poyraz", 1, b.T));   // 1 boşta
            Assert.AreEqual(3, b.Net.Fleet.Inherited(b.Depot, "metro.poyraz"));
            long balance = b.T.Balance;
            b.Net.RemoveLine(b.Metro);   // devralınan araçlar depoya döner, para değişmez
            Assert.AreEqual(balance, b.T.Balance);
            Assert.AreEqual(3, b.Net.Fleet.Idle(b.Depot, "metro.poyraz"));
        }

        [Test]
        public void Save_NegativeBalance_Ok()
        {
            var a = Build();
            var d = SaveState.Capture(a.Net, a.T, a.S, a.Reports);
            d.balance = -5_000_000;
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, a.Grid, out _, out var t, out _, out _));
            Assert.AreEqual(-5_000_000, t.Balance);
        }

        public static IEnumerable<TestCaseData> CorruptCases()
        {
            yield return new TestCaseData((System.Action<SaveData>)(d => d.lines[0].stops = new[] { 0, 99 })).SetName("Corrupt_UnknownStop");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.onLine[0].line = 77)).SetName("Corrupt_OnLineUnknownLine");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.idle[0].model = "metro.yok")).SetName("Corrupt_UnknownModel");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.idle[0].count = -1)).SetName("Corrupt_NegativeCount");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.depots[0].level = DepotSpec.MaxLevel + 1)).SetName("Corrupt_LevelOutOfRange");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.lines[0].mode = "Teleferik")).SetName("Corrupt_UnknownMode");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.day = SimulationState.DaysPerYear)).SetName("Corrupt_DayOutOfRange");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.stations = null)).SetName("Corrupt_NullStations");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.nextLine = 0)).SetName("Corrupt_CounterBelowIds");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.depots[0].station = 99)).SetName("Corrupt_DepotUnknownStation");
            yield return new TestCaseData((System.Action<SaveData>)(d =>
            {
                var metroDepot = d.idle.First(x => x.model.StartsWith("metro.")).depot;
                d.idle = d.idle.Concat(new[]
                {
                    new CountDto { depot = metroDepot, model = "metro.karayel", count = int.MaxValue },
                }).ToArray();
            })).SetName("Corrupt_CountOverflow");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.stations[0].x = double.NaN)).SetName("Corrupt_NaNPosition");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.stations[1].y = double.PositiveInfinity)).SetName("Corrupt_InfinitePosition");
            yield return new TestCaseData((System.Action<SaveData>)(d => d.lines[0].targetHeadwayMinutes = double.PositiveInfinity)).SetName("Corrupt_InfiniteHeadway");
        }

        [TestCaseSource(nameof(CorruptCases))]
        public void Save_Restore_Corrupt(System.Action<SaveData> damage)
        {
            var a = Build();
            var d = SaveState.Capture(a.Net, a.T, a.S, a.Reports);
            damage(d);
            Assert.AreEqual(SaveResult.Corrupt, SaveState.Restore(d, a.Grid, out var net, out var t, out var s, out var r));
            Assert.IsNull(net); Assert.IsNull(t); Assert.IsNull(s); Assert.IsNull(r);
        }

        [Test]
        public void Save_Reports_RoundTrip()
        {
            var a = Build();
            a.Days(3 * SimulationState.DaysPerYear);
            Assert.AreEqual(3, a.Reports.Count);
            var b = RoundTrip(a);
            CollectionAssert.AreEqual(a.Reports, b.Reports);
        }
    }
}
