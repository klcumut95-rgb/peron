using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class ProjectDeskTests
    {
        const double Snap = 200;
        TransitNetwork _net;
        Treasury _t;
        SimulationState _s;
        LineEditor _e;
        ProjectDesk _desk;
        CityGrid _grid;

        void Setup(double support, long balance = 100_000_000_000, double population = 2000)
        {
            _grid = TestCities.Uniform(population, 1);
            _net = new TransitNetwork();
            _t = new Treasury(balance);
            _s = new SimulationState(_grid, _net, _t) { Career = new CareerState() };
            _s.Career.Restore(support, support, 0, 0, 0, new double[0], new System.Collections.Generic.KeyValuePair<string, int>[0]);
            _e = new LineEditor(_net, _t, TerrainMask.AllLand(10_000, 10_000));
            _e.Begin(TransitMode.Tram, Elevation.Surface);
            _desk = new ProjectDesk(_s, _net, _t, _e, _grid, null);
        }

        void Draw(params (double x, double y)[] pts)
        {
            foreach (var p in pts) _e.Click(new Float2(p.x, p.y), Snap);
        }

        ProjectProposal Propose()
        {
            Assert.AreEqual(CommitResult.Built, _e.Propose(null, _grid, out var p));
            return p;
        }

        [Test]
        public void Propose_DoesNotTouchNetworkOrMoney()
        {
            Setup(55);
            Draw((250, 1250), (2250, 1250));
            int v = _net.Version;
            var p = Propose();
            Assert.AreEqual(v, _net.Version);
            Assert.AreEqual(0, _net.Stations.Count);
            Assert.AreEqual(100_000_000_000, _t.Balance);
            Assert.AreEqual(2, _e.Draft.Count);
            Assert.AreEqual(CostCalculator.LineCost(TransitMode.Tram, Elevation.Surface, 2000, 2), p.Cost);
            Assert.AreEqual(Construction.BuildDays(TransitMode.Tram, Elevation.Surface, 2000), p.BuildDays);
            Assert.Greater(p.ExpectedRiders, 0);
            Assert.AreEqual("project.name_none", p.NameKey);
        }

        [Test]
        public void Propose_IgnoresMoney()
        {
            Setup(55, balance: 0);
            Draw((250, 1250), (2250, 1250));
            Assert.AreEqual(CommitResult.Built, _e.Propose(null, _grid, out _));
        }

        [Test]
        public void Propose_TooFewStops()
        {
            Setup(55);
            Draw((250, 1250));
            Assert.AreEqual(CommitResult.TooFewStops, _e.Propose(null, _grid, out _));
        }

        [Test]
        public void Propose_GeographyIssue_Rejected()
        {
            _grid = TestCities.Uniform(10, 1);
            _net = new TransitNetwork();
            _t = new Treasury(1);
            var water = new TerrainMask(50, 80, 80, new byte[80 * 80 / 8]);   // her yer su
            _e = new LineEditor(_net, _t, water);
            _e.Begin(TransitMode.Tram, Elevation.Surface);
            _e.Click(new Float2(250, 1250), Snap);
            _e.Click(new Float2(2250, 1250), Snap);
            Assert.AreEqual(CommitResult.Geography, _e.Propose(null, _grid, out _));
        }

        [Test]
        public void Submit_Approved_StartsConstruction_NoCharge()
        {
            Setup(100);
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            Assert.AreEqual(SubmitOutcome.Approved, _desk.Submit(p, "Deneme Tramvayı", out var v, out var id));
            Assert.IsTrue(v.Passed);
            var l = _net.GetLine(id);
            Assert.AreEqual(LineStatus.Construction, l.Status);
            Assert.AreEqual("Deneme Tramvayı", l.ProjectName);
            Assert.AreEqual(100_000_000_000, _t.Balance);
            Assert.AreEqual(0, _e.Draft.Count);
            Assert.AreEqual(1, _s.Career.Approved);
        }

        [Test]
        public void Submit_Rejected_KeepsDraft_StartsCooldown()
        {
            Setup(0, population: 0);   // yolcu yok, destek yok → ret
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            Assert.AreEqual(SubmitOutcome.Rejected, _desk.Submit(p, "x", out var v, out _));
            Assert.IsFalse(v.Passed);
            Assert.AreEqual(2, _e.Draft.Count);
            Assert.IsTrue(_e.IsDrawing);
            Assert.AreEqual(0, _net.Lines.Count);
            Assert.AreEqual(1, _s.Career.Rejected);
            Assert.IsTrue(_desk.IsCoolingDown(p.Key, out int left));
            Assert.AreEqual(30, left);
        }

        [Test]
        public void Submit_CoolingDown_NoVote()
        {
            Setup(0, population: 0);
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            _desk.Submit(p, "x", out _, out _);
            Assert.AreEqual(SubmitOutcome.CoolingDown, _desk.Submit(p, "x", out _, out _));
            Assert.AreEqual(1, _s.Career.Rejected);
        }

        [Test]
        public void Projects_Cooldown_SpansYearBoundary()
        {
            Setup(0, population: 0);
            for (int i = 0; i < 350; i++) _s.AdvanceDay();
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            _desk.Submit(p, "x", out _, out _);
            while (!(_s.Year == 2 && _s.Day == 14)) _s.AdvanceDay();
            Assert.IsTrue(_desk.IsCoolingDown(p.Key, out int left));
            Assert.AreEqual(1, left);
            _s.AdvanceDay();
            Assert.IsFalse(_desk.IsCoolingDown(p.Key, out _));
        }

        [Test]
        public void Projects_ModifiedDraft_SubmitsImmediately()
        {
            Setup(0, population: 0);
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            _desk.Submit(p, "x", out _, out _);
            Draw((2250, 2250));
            var p2 = Propose();
            Assert.AreNotEqual(p.Key, p2.Key);
            Assert.AreEqual(SubmitOutcome.Rejected, _desk.Submit(p2, "x", out _, out _));
            Assert.AreEqual(2, _s.Career.Rejected);
        }

        [Test]
        public void Projects_Cancelled_NoCooldown()
        {
            Setup(100);
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            _desk.Submit(p, "x", out _, out var id);
            Construction.RemoveLine(_net, _t, id);
            _e.Begin(TransitMode.Tram, Elevation.Surface);
            Draw((250, 1250), (2250, 1250));
            var again = Propose();
            Assert.AreEqual(p.Key, again.Key);
            Assert.IsFalse(_desk.IsCoolingDown(again.Key, out _));
            Assert.AreEqual(SubmitOutcome.Approved, _desk.Submit(again, "x", out _, out _));
        }

        [Test]
        public void Preview_EqualsSubmitVerdict()
        {
            Setup(40);
            Draw((250, 1250), (2250, 1250));
            var p = Propose();
            var preview = _desk.Preview(p);
            _desk.Submit(p, "x", out var v, out _);
            Assert.AreEqual(preview.Yes, v.Yes);
            Assert.AreEqual(preview.Passed, v.Passed);
        }

        [Test]
        public void Preview_CountsRemainingCommitmentsAndLoad()
        {
            Setup(100);
            Draw((250, 1250), (2250, 1250));
            _desk.Submit(Propose(), "a", out _, out var first);
            _e.Begin(TransitMode.Tram, Elevation.Surface);
            Draw((250, 250), (2250, 250));
            var p = Propose();
            var l = _net.GetLine(first);
            var expected = Council.Evaluate(100, p.ExpectedRiders, p.Cost, _t.Balance, l.TotalCost - l.PaidCost, 2);
            Assert.AreEqual(expected.Ratio, _desk.Preview(p).Ratio, 1e-12);
        }

        [Test]
        public void Name_UsesDistricts()
        {
            Setup(55);
            var map = DistrictMap.Parse("{\"districts\":[" +
                "{\"name\":\"Batı\",\"polygons\":[[[[0,0],[1250,0],[1250,2500],[0,2500],[0,0]]]]}," +
                "{\"name\":\"Doğu\",\"polygons\":[[[[1250,0],[2500,0],[2500,2500],[1250,2500],[1250,0]]]]}]}");
            Draw((250, 1250), (2250, 1250));
            Assert.AreEqual(CommitResult.Built, _e.Propose(map, _grid, out var p));
            Assert.AreEqual("project.name_two", p.NameKey);
            Assert.AreEqual("Batı", p.NameArgs[0]);
            Assert.AreEqual("Doğu", p.NameArgs[1]);
            Assert.AreEqual(TransitMode.Tram, p.NameArgs[2]);
            CollectionAssert.AreEqual(new[] { "Batı", "Doğu" }, p.Districts);
        }
    }
}
