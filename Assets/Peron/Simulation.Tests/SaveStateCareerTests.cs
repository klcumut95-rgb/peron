using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class SaveStateCareerTests
    {
        string _dir;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "peron-career-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown] public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static (CityGrid g, TransitNetwork n, Treasury t, SimulationState s, LineId building) Career()
        {
            var g = TestCities.Uniform(500, 1);
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(250, 1250));
            var b = n.AddStation(new Float2(1250, 1250.5));
            var c = n.AddStation(new Float2(2250, 1250));
            var t = new Treasury(5_000_000_000);
            TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5, 3);
            Construction.StartProject(n, TransitMode.Tram, Elevation.Surface, new[] { b, c }, 5, "Doğu Tramvayı", out var id);
            var s = new SimulationState(g, n, t) { Career = new CareerState() };
            s.Career.OnApproved();
            s.Career.StartCooldown("Tram|Surface|1,2", 77);
            return (g, n, t, s, id);
        }

        SaveData RoundTrip(SaveData d)
        {
            string p = Path.Combine(_dir, "slot-1.json");
            Assert.AreEqual(SaveError.None, SaveFile.Write(p, d));
            Assert.AreEqual(SaveError.None, SaveFile.Read(p, out var r));
            return r;
        }

        [Test]
        public void Save_MidConstruction_ResumesAndPaysExactTotal()
        {
            var (g, n, t, s, id) = Career();
            for (int i = 0; i < 3; i++) s.AdvanceDay();
            var d = RoundTrip(SaveState.Capture(n, t, s, null));
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, g, out var n2, out var t2, out var s2, out _));
            var l = n.GetLine(id);
            var l2 = n2.GetLine(id);
            Assert.AreEqual(LineStatus.Construction, l2.Status);
            Assert.AreEqual(l.BuildDaysDone, l2.BuildDaysDone);
            Assert.AreEqual(l.PaidCost, l2.PaidCost);
            for (int i = 3; i < l.BuildDaysTotal; i++) { s.AdvanceDay(); s2.AdvanceDay(); }
            Assert.AreEqual(LineStatus.Open, l.Status);
            Assert.AreEqual(LineStatus.Open, l2.Status);
            Assert.AreEqual(l2.TotalCost, l2.PaidCost);
            Assert.AreEqual(t.Balance, t2.Balance);
            Assert.AreEqual(s.Career.Support, s2.Career.Support, 1e-12);
            for (int i = 0; i < 400; i++) { s.AdvanceDay(); s2.AdvanceDay(); }
            Assert.AreEqual(t.Balance, t2.Balance);
            Assert.AreEqual(s.Career.Support, s2.Career.Support, 1e-12);
        }

        [Test]
        public void Save_Career_RoundTrip()
        {
            var (g, n, t, s, id) = Career();
            for (int i = 0; i < 40; i++) s.AdvanceDay();
            var d = RoundTrip(SaveState.Capture(n, t, s, null));
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, g, out var n2, out _, out var s2, out _));
            Assert.IsNotNull(s2.Career);
            Assert.AreEqual(s.Career.Support, s2.Career.Support, 1e-12);
            Assert.AreEqual(s.Career.SupportTrend30, s2.Career.SupportTrend30, 1e-12);
            Assert.AreEqual(1, s2.Career.Approved);
            Assert.AreEqual(77, s2.Career.Cooldowns["Tram|Surface|1,2"]);
            Assert.AreEqual("Doğu Tramvayı", n2.GetLine(id).ProjectName);
            Assert.AreEqual(n.GetLine(id).TotalCost, n2.GetLine(id).TotalCost);
        }

        [Test]
        public void Save_YearInvestmentAndLastYear_Kept()
        {
            var (g, n, t, s, _) = Career();
            var reports = new List<YearReport>();
            s.YearEnded += reports.Add;
            for (int i = 0; i < SimulationState.DaysPerYear + 5; i++) s.AdvanceDay();
            var d = RoundTrip(SaveState.Capture(n, t, s, reports));
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, g, out _, out _, out var s2, out var r2));
            Assert.AreEqual(s.YearInvestment, s2.YearInvestment);
            Assert.AreEqual(reports[0], r2[0]);
            Assert.AreEqual(reports[0], s2.LastYear);
        }

        [Test]
        public void Migrate_Format1_IsFreePlay()
        {
            // Plan 8 formatında (alan yok) bir kayıt: bir açık hat, ödenmiş bedel.
            string json = "{\"format\":1,\"gameVersion\":\"0.1\",\"savedAtUtc\":\"2026-11-22T10:00:00Z\",\"cityId\":\"istanbul\"," +
                "\"mode\":\"Empty\",\"year\":1,\"day\":3,\"yearRevenue\":0,\"yearExpenses\":0,\"yearRiders\":0,\"balance\":1000," +
                "\"nextStation\":2,\"nextLine\":1,\"nextDepot\":0," +
                "\"stations\":[{\"id\":0,\"x\":250.0,\"y\":1250.0},{\"id\":1,\"x\":2250.0,\"y\":1250.0}]," +
                "\"lines\":[{\"id\":0,\"mode\":\"Tram\",\"elevation\":\"Surface\",\"stops\":[0,1],\"targetHeadwayMinutes\":5.0," +
                "\"paidCost\":340000000,\"name\":\"\",\"colorHex\":\"\"}]," +
                "\"depots\":[],\"idle\":[],\"inherited\":[],\"onLine\":[]," +
                "\"reports\":[{\"year\":0,\"revenue\":1,\"expenses\":2,\"averageDailyRiders\":3,\"endBalance\":4}]}";
            string p = Path.Combine(_dir, "slot-1.json");
            File.WriteAllText(p, json);
            Assert.AreEqual(SaveError.None, SaveFile.Read(p, out var d));
            Assert.AreEqual(SaveData.CurrentFormat, d.format);
            Assert.IsFalse(d.career);
            Assert.AreEqual(55, d.support);
            Assert.AreEqual("Open", d.lines[0].status);
            Assert.AreEqual(340000000, d.lines[0].totalCost);
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, TestCities.Uniform(10, 1), out var n, out _, out var s, out var r));
            Assert.IsNull(s.Career);
            Assert.AreEqual(LineStatus.Open, n.Lines.Single().Status);
            Assert.AreEqual(0, r[0].Investment);
            Assert.IsNull(r[0].Career);
        }

        static IEnumerable<TestCaseData> Broken()
        {
            yield return new TestCaseData((Action<SaveData>)(d => d.lines[1].buildDaysDone = d.lines[1].buildDaysTotal)).SetName("Corrupt_BuildDaysDoneAtTotal");
            yield return new TestCaseData((Action<SaveData>)(d => d.lines[1].buildDaysDone = -1)).SetName("Corrupt_BuildDaysNegative");
            yield return new TestCaseData((Action<SaveData>)(d => d.lines[1].paidCost = d.lines[1].totalCost + 1)).SetName("Corrupt_PaidOverTotal");
            yield return new TestCaseData((Action<SaveData>)(d => d.lines[1].status = "Planned")).SetName("Corrupt_UnknownStatus");
            yield return new TestCaseData((Action<SaveData>)(d => d.lines[0].buildDaysTotal = 5)).SetName("Corrupt_OpenWithBuildDays");
            yield return new TestCaseData((Action<SaveData>)(d => d.support = double.NaN)).SetName("Corrupt_SupportNaN");
            yield return new TestCaseData((Action<SaveData>)(d => d.support = 101)).SetName("Corrupt_SupportAbove100");
            yield return new TestCaseData((Action<SaveData>)(d => d.yearInvestment = -1)).SetName("Corrupt_NegativeInvestment");
        }

        [TestCaseSource(nameof(Broken))]
        public void Restore_ConstructionInconsistent_Corrupt(Action<SaveData> breakIt)
        {
            var (g, n, t, s, _) = Career();
            s.AdvanceDay();
            var d = SaveState.Capture(n, t, s, null);
            breakIt(d);
            Assert.AreEqual(SaveResult.Corrupt, SaveState.Restore(d, g, out _, out _, out _, out _));
        }
    }
}
