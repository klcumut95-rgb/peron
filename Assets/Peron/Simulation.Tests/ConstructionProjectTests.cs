using System.Linq;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class ConstructionProjectTests
    {
        static (TransitNetwork n, StationId a, StationId b, StationId c) Three()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(250, 1250));
            var b = n.AddStation(new Float2(1250, 1250.5));
            var c = n.AddStation(new Float2(2250, 1250));
            return (n, a, b, c);
        }

        static Line Start(TransitNetwork n, params StationId[] stops)
        {
            Construction.StartProject(n, TransitMode.Metro, Elevation.Underground, stops, 2, "Test", out var id);
            return n.GetLine(id);
        }

        [Test]
        public void BuildDays_Formula()
        {
            Assert.AreEqual(174, Construction.BuildDays(TransitMode.Metro, Elevation.Underground, 21_700));
            Assert.AreEqual(30, Construction.BuildDays(TransitMode.Tram, Elevation.Surface, 4_000));
            Assert.AreEqual(50, Construction.BuildDays(TransitMode.Metro, Elevation.Viaduct, 10_000));
            Assert.AreEqual(30, Construction.BuildDays(TransitMode.Ferry, Elevation.Surface, 12_000));
        }

        [Test]
        public void StartProject_NoMoneyCharged_StatusConstruction()
        {
            var (n, a, b, _) = Three();
            var t = new Treasury(1000);
            var l = Start(n, a, b);
            Assert.AreEqual(1000, t.Balance);
            Assert.AreEqual(LineStatus.Construction, l.Status);
            Assert.AreEqual(0, l.PaidCost);
            Assert.AreEqual(CostCalculator.LineCost(TransitMode.Metro, Elevation.Underground, Float2.Distance(n.GetStation(a).Position, n.GetStation(b).Position), 2), l.TotalCost);
            Assert.AreEqual(Construction.BuildDays(TransitMode.Metro, Elevation.Underground, l.LengthMeters), l.BuildDaysTotal);
            Assert.AreEqual("Test", l.ProjectName);
        }

        [Test]
        public void Construction_LineCarriesNoRiders()
        {
            var (n, a, b, _) = Three();
            var l = Start(n, a, b);
            TestFleet.Equip(n, l.Id, 4);
            var r = DemandModel.Compute(TestCities.Uniform(1000, 1), n);
            Assert.AreEqual(0, r.TotalDailyRiders);
            Assert.IsFalse(r.RidersPerLine.ContainsKey(l.Id));
            Assert.IsFalse(r.OvercrowdedLines.Contains(l.Id));
        }

        [Test]
        public void Construction_SharedStation_StillServedByOpenLine()
        {
            var (n, a, b, c) = Three();
            var open = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2, 4);
            var build = Start(n, b, c);
            TestFleet.Equip(n, build.Id, 4);
            var grid = TestCities.Uniform(1000, 1);
            var catchment = Catchment.Compute(grid, n);
            Assert.IsTrue(catchment.ContainsKey(b));
            Assert.IsFalse(catchment.ContainsKey(c));
            Assert.IsTrue(n.IsServed(b));
            Assert.IsFalse(n.IsServed(c));
            var routes = new RoutePlanner(n).PlanFrom(a);
            Assert.IsTrue(routes.Values.All(r => !r.LinesUsed.Contains(build.Id)));
            var report = DemandModel.Compute(grid, n);
            Assert.Greater(report.TotalDailyRiders, 0);
            Assert.IsTrue(report.RidersPerLine.ContainsKey(open));
            Assert.IsFalse(report.RidersPerLine.ContainsKey(build.Id));
        }

        [Test]
        public void Instalments_SumExactlyToTotal_ThenOpens()
        {
            var (n, a, b, _) = Three();
            var t = new Treasury(0);
            var s = new SimulationState(new CityGrid(10, 10, 250), n, t);
            var l = Start(n, a, b);
            Assert.AreNotEqual(0, l.TotalCost % l.BuildDaysTotal, "maliyet gün sayısına tam bölünmemeli");
            int opened = 0;
            s.LineOpened += id => { Assert.AreEqual(l.Id, id); opened++; };
            for (int i = 0; i < l.BuildDaysTotal - 1; i++) s.AdvanceDay();
            Assert.AreEqual(LineStatus.Construction, l.Status);
            Assert.AreEqual(0, opened);
            s.AdvanceDay();
            Assert.AreEqual(LineStatus.Open, l.Status);
            Assert.AreEqual(1, opened);
            Assert.AreEqual(l.TotalCost, l.PaidCost);
            Assert.AreEqual(-l.TotalCost, t.Balance);
            s.AdvanceDay();
            Assert.AreEqual(-l.TotalCost, t.Balance, "açılıştan sonra taksit yok");
        }

        [Test]
        public void Construction_NegativeBalance_KeepsCharging()
        {
            var (n, a, b, _) = Three();
            var t = new Treasury(0);
            var s = new SimulationState(new CityGrid(10, 10, 250), n, t);
            var l = Start(n, a, b);
            s.AdvanceDay();
            Assert.Less(t.Balance, 0);
            for (int i = 1; i < l.BuildDaysTotal; i++) s.AdvanceDay();
            Assert.AreEqual(LineStatus.Open, l.Status);
        }

        [Test]
        public void YearReport_InvestmentSeparate()
        {
            var (n, a, b, _) = Three();
            var t = new Treasury(0);
            var s = new SimulationState(new CityGrid(10, 10, 250), n, t);
            var l = Start(n, a, b);
            YearReport report = null;
            s.YearEnded += r => report = r;
            for (int i = 0; i < SimulationState.DaysPerYear; i++) s.AdvanceDay();
            Assert.IsNotNull(report);
            Assert.AreEqual(l.TotalCost, report.Investment);
            Assert.AreEqual(0, report.Expenses);
        }

        [Test]
        public void Cancel_RefundsSeventyPercentOfPaid()
        {
            var (n, a, b, c) = Three();
            var t = new Treasury(0);
            var s = new SimulationState(new CityGrid(10, 10, 250), n, t);
            var l = Start(n, b, c);
            for (int i = 0; i < 10; i++) s.AdvanceDay();
            long paid = l.PaidCost;
            Assert.Greater(paid, 0);
            var refund = Construction.RemoveLine(n, t, l.Id);
            Assert.AreEqual(paid * 70 / 100, refund);
            Assert.AreEqual(-paid + paid * 70 / 100, t.Balance);
            Assert.IsFalse(n.HasStation(b));
            Assert.IsFalse(n.HasStation(c));
        }

        [Test]
        public void Construction_VehiclesAssigned_NotRunning()
        {
            var (n, a, b, _) = Three();
            var l = Start(n, a, b);
            TestFleet.Equip(n, l.Id, 4);
            Assert.IsFalse(n.Fleet.Service(l.Id).Running);
            Assert.Greater(n.Fleet.DailyCost(), 0);
        }

        [Test]
        public void OpenLine_Untouched_ByFreePlayAddLine()
        {
            var (n, a, b, _) = Three();
            var id = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            var l = n.GetLine(id);
            Assert.AreEqual(LineStatus.Open, l.Status);
            Assert.AreEqual(0, l.BuildDaysTotal);
            Assert.IsTrue(n.OpenLines.Contains(l));
        }
    }
}
