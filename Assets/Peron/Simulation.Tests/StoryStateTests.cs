using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;

namespace Peron.Simulation.Tests
{
    public class StoryStateTests
    {
        static readonly PromiseSpec Never = new PromiseSpec("never", PromiseKind.Projects, 99);
        static PromiseSpec SupportAtLeast(double v, string id = "sup") => new PromiseSpec(id, PromiseKind.Support, v);
        static PromiseSpec RidersAtLeast(double v, string id = "rid") => new PromiseSpec(id, PromiseKind.Riders, v);

        static ChapterSpec Ch(int n, PromiseSpec a, PromiseSpec b, PromiseSpec c, TransitMode[] modes = null) =>
            new ChapterSpec(n, "career.test." + n, new[] { a, b, c }, modes ?? new TransitMode[0], new VehicleTier[0]);

        static CityCareer City(params ChapterSpec[] chapters) => new CityCareer("test", chapters, null);

        static CityCareer HardRest(ChapterSpec first) => City(first,
            Ch(2, Never with { Id = "n2a" }, Never with { Id = "n2b" }, Never with { Id = "n2c" }),
            Ch(3, Never with { Id = "n3a" }, Never with { Id = "n3b" }, Never with { Id = "n3c" }),
            Ch(4, Never with { Id = "n4a" }, Never with { Id = "n4b" }, Never with { Id = "n4c" }));

        SimulationState _s, _twin;
        Treasury _t;
        TransitNetwork _n;
        readonly List<(int day, StoryEvent e)> _events = new List<(int, StoryEvent)>();

        int Today => CareerState.AbsoluteDay(_s.Year, _s.Day);

        void Setup(CityCareer city, int start = 0, double population = 0)
        {
            var g = TestCities.Uniform(population, population);
            _n = new TransitNetwork();
            _t = new Treasury(1_000_000_000_000);
            _s = new SimulationState(g, _n, _t) { Career = new CareerState(), Unlocks = Unlocks.CareerStart() };
            _twin = new SimulationState(g, new TransitNetwork(), new Treasury(1_000_000_000_000)) { Career = new CareerState() };
            _s.Story = new StoryState(city, DistrictIndex.Empty, start);
            _events.Clear();
            _s.StoryChanged += e => _events.Add((Today, e));
        }

        void Days(int k)
        {
            for (int i = 0; i < k; i++) { _s.AdvanceDay(); _twin.AdvanceDay(); }
        }

        int Count(StoryEventKind k) => _events.Count(x => x.e.Kind == k);

        [Test]
        public void Story_PromiseKept_SupportPlusFiveOnce()
        {
            Setup(HardRest(Ch(1, SupportAtLeast(50), Never with { Id = "a" }, Never with { Id = "b" })));
            Days(1);
            Assert.AreEqual(5, _s.Career.Support - _twin.Career.Support, 1e-9);
            Assert.IsTrue(_s.Story.Kept[0]);
            Assert.AreEqual(1, _s.Story.KeptCount);
            Days(1);
            Assert.AreEqual(5 * (59.0 / 60.0), _s.Career.Support - _twin.Career.Support, 1e-9, "ikinci gün yeniden +5 yok");
            Assert.AreEqual(1, Count(StoryEventKind.PromiseKept));
            Assert.AreEqual("sup", _events[0].e.Promise.Id);
            Assert.AreEqual(1, _events[0].e.Chapter);
        }

        [Test]
        public void Story_TwoKept_CanAdvance_AdvanceGrantsAndStartsNext()
        {
            Setup(HardRest(Ch(1, SupportAtLeast(0), RidersAtLeast(0), Never, new[] { TransitMode.Tram })));
            Days(3);
            Assert.AreEqual(2, _s.Story.KeptCount);
            Assert.IsTrue(_s.Story.CanAdvance);
            Assert.AreEqual(1, _s.Story.ChapterNumber, "2/3 ile kendiliğinden kapanmaz");
            Assert.IsFalse(_s.Unlocks.IsModeOpen(TransitMode.Tram));
            double before = _s.Career.Support;
            var ev = _s.Story.Advance(_s, Today);
            Assert.AreEqual(before - 3, _s.Career.Support, 1e-9, "tutulmamış vaat −3");
            Assert.IsTrue(_s.Unlocks.IsModeOpen(TransitMode.Tram));
            Assert.AreEqual(2, _s.Story.ChapterNumber);
            Assert.AreEqual(Today, _s.Story.ChapterStartDay);
            Assert.IsTrue(_s.Story.Kept.All(k => !k));
            Assert.IsFalse(_s.Story.CanAdvance);
            Assert.AreEqual(StoryEventKind.ChapterClosed, ev.Single().Kind);
            Assert.AreEqual(2, ev.Single().KeptCount);
            Assert.AreEqual(1, Count(StoryEventKind.ChapterClosed), "olay StoryChanged ile de yayılır");
        }

        [Test]
        public void Story_AllThreeKept_ClosesAutomatically()
        {
            Setup(HardRest(Ch(1, SupportAtLeast(0), RidersAtLeast(0), SupportAtLeast(1, "s2"))));
            Days(1);
            Assert.AreEqual(2, _s.Story.ChapterNumber);
            var closed = _events.Single(x => x.e.Kind == StoryEventKind.ChapterClosed);
            Assert.AreEqual(3, closed.e.KeptCount);
            Assert.AreEqual(1, closed.e.Chapter);
        }

        [Test]
        public void Story_Deadline_ClosesWithRewardsAnyway()
        {
            Setup(HardRest(Ch(1, Never with { Id = "x" }, Never with { Id = "y" }, Never with { Id = "z" }, new[] { TransitMode.Tram })));
            Days(CareerCatalog.ChapterDays - 1);
            Assert.AreEqual(1, _s.Story.ChapterNumber);
            Assert.AreEqual(1, _s.Story.DaysLeft(Today));
            Days(1);
            Assert.AreEqual(2, _s.Story.ChapterNumber);
            Assert.AreEqual(CareerCatalog.ChapterDays, _events.Single(x => x.e.Kind == StoryEventKind.ChapterClosed).day);
            Assert.IsTrue(_s.Unlocks.IsModeOpen(TransitMode.Tram), "ödül her durumda");
            Assert.AreEqual(-9, _s.Career.Support - _twin.Career.Support, 1e-9);
        }

        [Test]
        public void Story_YearEndOnDeadline_ProfitCountsBeforeClose()
        {
            Setup(HardRest(Ch(1, Never with { Id = "x" }, Never with { Id = "y" }, new PromiseSpec("p", PromiseKind.Profit, 0))));
            _s.Story = null;
            var a = _n.AddStation(new Float2(250, 250));
            Assert.AreEqual(FleetResult.Ok, _n.Fleet.BuildDepot(a, TransitMode.Metro, _t, out var depot));
            Days(365);                                   // 1. yıl (hikâye yok)
            _s.Story = new StoryState(HardRest(Ch(1, Never with { Id = "x" }, Never with { Id = "y" },
                new PromiseSpec("p", PromiseKind.Profit, 0))), DistrictIndex.Empty, 365);
            Days(365);                                   // 2. yıl: depo gideri → zarar
            Assert.IsFalse(_s.Story.Kept[2], "zararlı yıl sayılmaz");
            Assert.AreEqual(FleetResult.Ok, _n.Fleet.RemoveDepot(depot, _t));
            Days(365);                                   // 3. yıl: gider 0 → kâr 0 ≥ 0; son gün = bölüm sonu
            Assert.AreEqual(1095, Today);
            var kept = _events.Single(x => x.e.Kind == StoryEventKind.PromiseKept);
            Assert.AreEqual(1095, kept.day);
            var closed = _events.Single(x => x.e.Kind == StoryEventKind.ChapterClosed);
            Assert.AreEqual(1, closed.e.KeptCount, "yıl, bölüm kapanmadan önce değerlendirilir");
            Assert.AreEqual(0, _s.Story.KeptCount, "yeni bölüm başladı");
            Assert.AreEqual(1, _s.Story.YearEndKept, "yıl sonu raporu kapanan bölümün sayısını görür");
            Assert.AreEqual(1, _s.Story.YearEndChapter);
        }

        [Test]
        public void Story_FourthChapterClose_CityCompleted_NoMorePromises()
        {
            PromiseSpec T(string id) => SupportAtLeast(0, id);
            Setup(City(Ch(1, T("1a"), T("1b"), T("1c")), Ch(2, T("2a"), T("2b"), T("2c")),
                Ch(3, T("3a"), T("3b"), T("3c")), Ch(4, T("4a"), T("4b"), T("4c"))));
            Days(10);
            Assert.IsTrue(_s.Story.Complete);
            Assert.AreEqual(1, Count(StoryEventKind.CityCompleted));
            Assert.AreEqual(12, Count(StoryEventKind.PromiseKept));
            Assert.AreEqual(4, Count(StoryEventKind.ChapterClosed));
            Assert.IsFalse(_s.Story.CanAdvance);
            Assert.IsEmpty(_s.Story.Advance(_s, Today));
        }

        [Test]
        public void Story_DistrictProgress_RefreshedOncePerDay()
        {
            var g = TestCities.Uniform(100, 1);
            var idx = new DistrictIndex(new[] { "A" }, new int[g.CellCount]);
            var n = new TransitNetwork();
            var s = new SimulationState(g, n, new Treasury(1_000_000_000)) { Career = new CareerState() };
            var d = new PromiseSpec("d", PromiseKind.District, 0.99, "A");
            s.Story = new StoryState(HardRest(Ch(1, d, Never with { Id = "a" }, Never with { Id = "b" })), idx, 0);
            Assert.AreEqual(0, s.Story.Progress(d, s).current);
            var a = n.AddStation(new Float2(1250, 1250));
            var b = n.AddStation(new Float2(1250, 1500));
            n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5);
            Assert.AreEqual(0, s.Story.Progress(d, s).current, "ağ değişikliği kareler arasında yeniden taranmaz");
            s.AdvanceDay();
            Assert.Greater(s.Story.Progress(d, s).current, 0, "gün sonunda güncellenir");
        }

        [Test]
        public void Story_FreePlay_NullStory_NoEvents()
        {
            var s = new SimulationState(TestCities.Uniform(1, 1), new TransitNetwork(), new Treasury(1000));
            int events = 0;
            s.StoryChanged += _ => events++;
            for (int i = 0; i < 800; i++) s.AdvanceDay();
            Assert.AreEqual(0, events);
            Assert.IsNull(s.Story);
            Assert.IsNull(s.Unlocks);
        }

        [Test]
        public void Story_ApprovalCounts_ModeAndProjects()
        {
            var grid = TestCities.Uniform(1000, 1);
            var net = new TransitNetwork();
            var t = new Treasury(100_000_000_000);
            var s = new SimulationState(grid, net, t) { Career = new CareerState(), Unlocks = Unlocks.All() };
            s.Career.Restore(100, 100, 0, 0, 0, new double[0], new KeyValuePair<string, int>[0]);
            var mode = new PromiseSpec("m", PromiseKind.Mode, 1, null, TransitMode.Tram);
            var projects = new PromiseSpec("p", PromiseKind.Projects, 1);
            s.Story = new StoryState(HardRest(Ch(1, mode, projects, Never)), DistrictIndex.Empty, 0);
            var e = new LineEditor(net, t, TerrainMask.AllLand(10_000, 10_000));
            var desk = new ProjectDesk(s, net, t, e, grid, null);
            Assert.AreEqual(0, s.Story.Progress(mode, s).current);
            e.Begin(TransitMode.Tram, Elevation.Surface);
            e.Click(new Float2(250, 1250), 50);
            e.Click(new Float2(2250, 1250), 50);
            Assert.AreEqual(CommitResult.Built, desk.Propose(out var p));
            Assert.AreEqual(SubmitOutcome.Approved, desk.Submit(p, "Test", out _, out _));
            Assert.AreEqual(1, s.Story.Progress(mode, s).current);
            Assert.AreEqual(1, s.Story.Progress(projects, s).current);
            s.AdvanceDay();
            Assert.IsTrue(s.Story.Kept[0]);
            Assert.IsTrue(s.Story.Kept[1]);
        }
    }
}
