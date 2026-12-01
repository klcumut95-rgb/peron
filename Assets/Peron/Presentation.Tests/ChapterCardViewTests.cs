using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    /// <summary>Kariyer arayüzünün ortak test kurulumu: küçük şehir, A ilçesi (25 hücre, 3'ü kapsanmış = %12).</summary>
    static class StoryFixture
    {
        public static VisualElement Tree(string name) =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"Assets/Peron/UI/{name}.uxml").Instantiate();

        public static readonly PromiseSpec District = new PromiseSpec("t.1.district", PromiseKind.District, 0.25, "A");
        public static readonly PromiseSpec Riders = new PromiseSpec("t.1.riders", PromiseKind.Riders, 1000);
        public static readonly PromiseSpec Profit = new PromiseSpec("t.1.profit", PromiseKind.Profit, 5_000_000);

        public static CityCareer City()
        {
            ChapterSpec Ch(int n) => new ChapterSpec(n, "career.istanbul." + n,
                new[] { District with { Id = "d" + n }, Riders with { Id = "r" + n }, Profit with { Id = "p" + n } },
                new TransitMode[0], new VehicleTier[0]);
            return new CityCareer("istanbul", new[] { Ch(1), Ch(2), Ch(3), Ch(4) }, "ankara");
        }

        public static (SimulationState s, StoryState story) State()
        {
            var g = new CityGrid(40, 40, 250);
            for (int i = 0; i < g.CellCount; i++) g.Population[i] = 1;
            var cells = Enumerable.Repeat(-1, g.CellCount).ToArray();
            for (int x = 0; x < 3; x++) cells[g.Index(x, 0)] = 0;          // durağa yakın 3 hücre
            for (int y = 0; y < 22; y++) cells[g.Index(39, y)] = 0;        // uzak 22 hücre
            var idx = new DistrictIndex(new[] { "A" }, cells);
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(125, 125));
            var b = n.AddStation(new Float2(125, 9000));
            n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 5);
            var s = new SimulationState(g, n, new Treasury(1_000_000_000))
            {
                Career = new CareerState(), Unlocks = Unlocks.CareerStart(),
            };
            s.Story = new StoryState(City(), idx, 0);
            return (s, s.Story);
        }
    }

    public class ChapterCardViewTests
    {
        readonly List<System.IDisposable> _views = new List<System.IDisposable>();

        [SetUp] public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [TearDown] public void TearDown()
        {
            foreach (var v in _views) v.Dispose();
            _views.Clear();
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
        }

        (ChapterCardView v, VisualElement r) View()
        {
            var r = StoryFixture.Tree("ChapterCard");
            var v = new ChapterCardView(r);
            _views.Add(v);
            return (v, r);
        }

        static string T(VisualElement r, string n) => r.Q<TextElement>(n).text;

        [Test]
        public void ChapterCard_ShowsHeadlineAdvisorPromises_TrEn()
        {
            var (v, r) = View();
            var (s, story) = StoryFixture.State();
            v.Show(story.Chapter, story, s);
            Assert.IsTrue(v.Visible);
            Assert.AreEqual(Loc.Get("career.chapter", 1, Loc.Get("career.city.istanbul")), T(r, "chapter-title"));
            StringAssert.StartsWith("1. bölüm", T(r, "chapter-title"));
            Assert.AreEqual(Loc.Get("career.istanbul.1.headline"), T(r, "chapter-headline"));
            Assert.AreEqual(Loc.Get("career.istanbul.1.advisor"), T(r, "chapter-advisor"));
            var rows = r.Q("chapter-promises").Children().ToList();
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual(PromiseListView.TextOf(StoryFixture.District), ((TextElement)rows[0]).text);
            Assert.AreEqual(Loc.Get("career.start"), T(r, "chapter-start"));

            Loc.SetLanguage("en");
            StringAssert.StartsWith("Chapter 1", T(r, "chapter-title"));
            Assert.AreEqual(Loc.Get("career.istanbul.1.headline"), T(r, "chapter-headline"));
            StringAssert.Contains("A", ((TextElement)r.Q("chapter-promises")[0]).text);
        }

        [Test]
        public void ChapterCard_CityEnd_ShowsEndSceneAndContinue()
        {
            var (v, r) = View();
            var (s, story) = StoryFixture.State();
            v.ShowCityEnd(story, s);
            Assert.AreEqual(Loc.Get("career.istanbul.end.headline"), T(r, "chapter-headline"));
            Assert.AreEqual(Loc.Get("career.continue"), T(r, "chapter-start"));
            Assert.AreEqual(0, r.Q("chapter-promises").childCount);
            int started = 0;
            v.StartRequested += () => started++;
            Assert.IsTrue(v.Press("chapter-start"));
            Assert.AreEqual(1, started);
        }
    }

    public class PromiseListViewTests
    {
        [SetUp] public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [Test]
        public void PromiseList_ShowsProgressAndChecks()
        {
            var root = StoryFixture.Tree("Hud");
            var v = new PromiseListView(root);
            var (s, story) = StoryFixture.State();
            story.Restore(1, 0, new[] { false, true, false }, 0, new TransitMode[0], null, false);
            v.Render(story, s, 30);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("promises").style.display.value);
            string row0 = root.Q<Label>("promise-0").text, row1 = root.Q<Label>("promise-1").text;
            StringAssert.Contains("%12 / %25", row0);
            StringAssert.StartsWith("✓", row1);
            Assert.IsFalse(row0.StartsWith("✓"));
            Assert.IsTrue(root.Q("promise-1").ClassListContains("promise--kept"));
            StringAssert.Contains(Loc.Get("career.progress.wait_year"), root.Q<Label>("promise-2").text);
            Assert.AreEqual(Loc.Get("career.days_left", 700), root.Q<Label>("promises-days").text);
            v.Press("promises-toggle");
            Assert.IsTrue(root.Q("promises").ClassListContains("promises--collapsed"));
        }

        [Test]
        public void PromiseList_AdvanceOnlyWhenTwoKept()
        {
            var root = StoryFixture.Tree("Hud");
            var v = new PromiseListView(root);
            var (s, story) = StoryFixture.State();
            int adv = 0;
            v.AdvanceRequested += () => adv++;
            v.Render(story, s, 0);
            Assert.AreEqual(DisplayStyle.None, root.Q("promises-advance").style.display.value);
            Assert.IsFalse(v.Press("promises-advance"));
            story.Restore(1, 0, new[] { true, true, false }, 0, new TransitMode[0], null, false);
            v.Render(story, s, 0);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("promises-advance").style.display.value);
            Assert.AreEqual(Loc.Get("career.advance"), root.Q<Button>("promises-advance").text);
            Assert.IsTrue(v.Press("promises-advance"));
            Assert.AreEqual(1, adv);
        }

        [Test]
        public void PromiseList_FreePlay_Hidden()
        {
            var root = StoryFixture.Tree("Hud");
            var v = new PromiseListView(root);
            v.Render(null, null, 0);
            Assert.AreEqual(DisplayStyle.None, root.Q("promises").style.display.value);
        }

        [Test]
        public void Hud_LockedModes_ButtonsMarked()
        {
            var root = StoryFixture.Tree("Hud");
            var hud = new HudView(root);
            try
            {
                var e = new LineEditor(new TransitNetwork(), new Treasury(1000), TerrainMask.AllLand(1000, 1000));
                hud.Render(HudState.Create(1000, 1, 0, 1, 0, e, 55, 0, new[] { TransitMode.Tram, TransitMode.Funicular }));
                Assert.IsTrue(root.Q("tool-mode-tram").ClassListContains("tool--locked"));
                Assert.IsTrue(root.Q("tool-mode-funicular").ClassListContains("tool--locked"));
                Assert.IsFalse(root.Q("tool-mode-metro").ClassListContains("tool--locked"));
                hud.Render(HudState.Create(1000, 1, 0, 1, 0, e));
                Assert.IsFalse(root.Q("tool-mode-tram").ClassListContains("tool--locked"));
            }
            finally { hud.Dispose(); }
        }

        [Test]
        public void Report_Career_ShowsPromisesLine()
        {
            var root = StoryFixture.Tree("YearReport");
            var view = new YearReportView(root);
            try
            {
                var (s, story) = StoryFixture.State();
                story.Restore(1, 0, new[] { true, false, true }, 0, new TransitMode[0], null, false);
                story.SnapshotYearEnd();
                story.Restore(2, 0, new[] { false, false, false }, 0, new TransitMode[0], null, false);
                view.Story = story;
                var r = new YearReport(2, 10, 5, 100, 1000, 0, new CareerYear(55, 60, 0, 0, 0));
                view.Show(r, new[] { r });
                view.Tick(2f);
                Assert.AreEqual(Loc.Get("report.promises", 2, 3), root.Q<Label>("report-promises").text);
                Assert.AreEqual("Vaatler: 2 / 3 tutuldu", root.Q<Label>("report-promises").text);
                view.Story = null;
                view.Show(r, new[] { r });
                Assert.AreEqual(DisplayStyle.None, root.Q("report-promises").style.display.value);
            }
            finally { view.Dispose(); }
        }

        [Test]
        public void Catalog_AllTextKeysExist()
        {
            var cat = StringCatalog.Parse(File.ReadAllText(Loc.CsvPath));
            var keys = new List<string> { "career.chapter", "career.days_left", "career.advance", "career.start",
                "career.continue", "career.promises", "career.kept", "career.progress.percent", "career.progress.count",
                "career.progress.wait_year", "report.promises" };
            foreach (PromiseKind k in System.Enum.GetValues(typeof(PromiseKind))) keys.Add("career.promise." + k.ToString().ToLowerInvariant());
            foreach (var city in CareerCatalog.CityOrder)
            {
                keys.Add("career.city." + city);
                keys.Add($"career.{city}.end.headline");
                keys.Add($"career.{city}.end.advisor");
                foreach (var ch in CareerCatalog.For(city).Chapters)
                {
                    keys.Add(ch.SceneKey + ".headline");
                    keys.Add(ch.SceneKey + ".advisor");
                }
            }
            foreach (var lang in new[] { "tr", "en" })
            {
                Loc.UseCatalog(cat, lang);
                foreach (var key in keys)
                    Assert.IsTrue(Loc.Has(key) && !string.IsNullOrWhiteSpace(Loc.Get(key)) && Loc.Get(key) != Loc.Missing(key),
                        lang + ": " + key);
            }
        }
    }

    public class StoryFlowTests
    {
        readonly List<System.IDisposable> _views = new List<System.IDisposable>();

        [SetUp] public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [TearDown] public void TearDown()
        {
            foreach (var v in _views) v.Dispose();
            _views.Clear();
        }

        (StoryFlow flow, ChapterCardView card, SimulationClock clock, ReportQueue reports, SimulationState s,
            List<string> toasts) Flow()
        {
            var card = new ChapterCardView(StoryFixture.Tree("ChapterCard"));
            _views.Add(card);
            var clock = new SimulationClock { Speed = 2 };
            var reports = new ReportQueue(clock);
            var (s, _) = StoryFixture.State();
            var toasts = new List<string>();
            var flow = new StoryFlow(card, reports, clock, s, (k, a) => toasts.Add(k));
            return (flow, card, clock, reports, s, toasts);
        }

        [Test]
        public void StoryFlow_Card_PausesAndRestoresSpeed()
        {
            var (flow, card, clock, _, s, _) = Flow();
            flow.ShowCurrent();
            Assert.IsTrue(card.Visible);
            Assert.AreEqual(0, clock.Speed);
            card.Press("chapter-start");
            Assert.IsFalse(card.Visible);
            Assert.AreEqual(2, clock.Speed);
        }

        [Test]
        public void Ui_ChapterCard_WaitsForReport()
        {
            var (flow, card, clock, reports, s, _) = Flow();
            reports.Enqueue(new YearReport(1, 1, 1, 1, 1));
            Assert.AreEqual(0, clock.Speed);
            s.Story.Restore(1, 0, new[] { true, true, false }, 0, new TransitMode[0], null, false);
            s.Story.Advance(s, 10);
            flow.Pump();
            Assert.IsFalse(card.Visible, "rapor açıkken kart beklemede");
            reports.Close();
            Assert.IsTrue(card.Visible, "rapor kapanır kapanmaz kart açılır (arada simülasyon karesi yok)");
            Assert.AreEqual(0, clock.Speed);
            Assert.AreEqual(Loc.Get("career.istanbul.2.headline"), card.Root.Q<Label>("chapter-headline").text);
            Assert.AreEqual(0, clock.Speed);
            card.Press("chapter-start");
            Assert.AreEqual(2, clock.Speed);
        }

        [Test]
        public void StoryFlow_Escape_ClosesCardAndRestoresSpeed()
        {
            var (flow, card, clock, _, _, _) = Flow();
            Assert.IsFalse(flow.HandleEscape(), "kart kapalıyken Esc'i yutmaz");
            flow.ShowCurrent();
            Assert.IsTrue(flow.HandleEscape());
            Assert.IsFalse(card.Visible);
            Assert.AreEqual(2, clock.Speed);
        }

        [Test]
        public void StoryFlow_Kept_Toast()
        {
            var (flow, _, _, _, s, toasts) = Flow();
            s.Career.Restore(100, 100, 0, 0, 0, new double[0], new KeyValuePair<string, int>[0]);
            var support = new PromiseSpec("sup", PromiseKind.Support, 50);
            var city = new CityCareer("istanbul", StoryFixture.City().Chapters.Select((c, i) => i == 0
                ? c with { Promises = new[] { support, StoryFixture.Riders, StoryFixture.Profit } } : c).ToList(), null);
            s.Story = new StoryState(city, DistrictIndex.Empty, 0);
            s.AdvanceDay();
            Assert.AreEqual(new[] { "career.kept" }, toasts.ToArray());
        }
    }
}
