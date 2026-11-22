using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class CareerStateTests
    {
        [Test]
        public void Career_Target_Formula()
        {
            var profit = new YearReport(1, 100, 50, 0, 0);
            var loss = new YearReport(1, 50, 100, 0, 0);
            Assert.AreEqual(57, CareerState.Target(0.5, 0.2, profit), 1e-9);
            Assert.AreEqual(37, CareerState.Target(0.5, 0.2, loss), 1e-9);
            Assert.AreEqual(47, CareerState.Target(0.5, 0.2, null), 1e-9);
            Assert.AreEqual(0, CareerState.Target(0, 1, loss), 1e-9);
            Assert.AreEqual(90, CareerState.Target(1, 0, profit), 1e-9);
            Assert.AreEqual(100, CareerState.Target(1.5, 0, profit), 1e-9);
        }

        [Test]
        public void Career_Target_InvestmentNotALoss()
        {
            var y = new YearReport(1, 100, 50, 0, 0, Investment: 1_000_000);
            Assert.AreEqual(CareerState.Target(0, 0, new YearReport(1, 100, 50, 0, 0)), CareerState.Target(0, 0, y));
        }

        [Test]
        public void Career_Drift_TowardTarget()
        {
            // Kapsama 0,5 → hedef 50 (+0 kalabalık, ilk yıl) — 55'ten bir gün sonra 55 + (50 − 55)/60.
            var g = new CityGrid(2, 1, 2000);   // hücre merkezleri 2 km arayla: durak yalnız birini kapsar
            g.Population[0] = 100; g.Population[1] = 100;
            var n = new TransitNetwork();
            var a = n.AddStation(g.CellCenter(0));
            var b = n.AddStation(new Float2(g.CellCenter(0).X, 6000));
            n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5);
            Assert.AreEqual(0.5, CareerState.Coverage(g, n), 1e-9);
            var c = new CareerState();
            c.AdvanceDay(g, n, RiderReport.Empty, null);
            Assert.AreEqual(55 + (50 - 55) / 60.0, c.Support, 1e-9);
        }

        [Test]
        public void Career_Coverage_IgnoresConstructionOnlyStations()
        {
            var g = new CityGrid(2, 1, 250);
            g.Population[0] = 100; g.Population[1] = 100;
            var n = new TransitNetwork();
            var a = n.AddStation(g.CellCenter(0));
            var b = n.AddStation(g.CellCenter(1));
            Construction.StartProject(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5, null, out _);
            Assert.AreEqual(0, CareerState.Coverage(g, n), 1e-9);
        }

        [Test]
        public void Career_OpeningBonus_Capped()
        {
            var c = new CareerState();
            for (int i = 0; i < 20; i++) c.OnLineOpened();
            Assert.AreEqual(100, c.Support);
            Assert.AreEqual(20, c.Opened);
        }

        [Test]
        public void Career_Trend_ComparesThirtyDaysBack()
        {
            var g = new CityGrid(1, 1, 250);
            var n = new TransitNetwork();
            var c = new CareerState();
            for (int i = 0; i < 40; i++) c.AdvanceDay(g, n, RiderReport.Empty, null);   // hedef 20 → düşüş
            Assert.Less(c.SupportTrend30, 0);
        }

        [Test]
        public void Career_YearReport_HasSummary()
        {
            var (n, a, b) = TestCities.TwoStations();
            var t = new Treasury(0);
            var s = new SimulationState(TestCities.Uniform(10, 1), n, t) { Career = new CareerState() };
            Construction.StartProject(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5, null, out _);
            s.Career.OnApproved();
            var reports = new System.Collections.Generic.List<YearReport>();
            s.YearEnded += reports.Add;
            for (int i = 0; i < 2 * SimulationState.DaysPerYear; i++) s.AdvanceDay();
            Assert.AreEqual(2, reports.Count);
            Assert.IsNotNull(reports[0].Career);
            Assert.AreEqual(1, reports[0].Career.Approved);
            Assert.AreEqual(1, reports[0].Career.Opened);
            Assert.AreEqual(CareerState.StartSupport, reports[0].Career.SupportStart);
            Assert.AreEqual(0, reports[1].Career.Approved);
            Assert.AreEqual(reports[0].Career.SupportEnd, reports[1].Career.SupportStart);
        }

        [Test]
        public void FreePlay_YearReport_NoCareer()
        {
            var (n, _, _) = TestCities.TwoStations();
            var s = new SimulationState(TestCities.Uniform(10, 1), n, new Treasury(0));
            YearReport r = null;
            s.YearEnded += x => r = x;
            for (int i = 0; i < SimulationState.DaysPerYear; i++) s.AdvanceDay();
            Assert.IsNull(s.Career);
            Assert.IsNull(r.Career);
        }

        [Test]
        public void Cooldown_Absolute_AndExpires()
        {
            var c = new CareerState();
            int today = CareerState.AbsoluteDay(1, 350);
            c.StartCooldown("k", today + 30);
            Assert.AreEqual(1, c.CooldownLeft("k", CareerState.AbsoluteDay(2, 14)));
            Assert.AreEqual(0, c.CooldownLeft("k", CareerState.AbsoluteDay(2, 15)));
            Assert.IsFalse(c.Cooldowns.ContainsKey("k"));
        }
    }
}
