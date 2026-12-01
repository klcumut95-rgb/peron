using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;

namespace Peron.Simulation.Tests
{
    public class SaveStateStoryTests
    {
        string _dir;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "peron-story-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown] public void TearDown()
        {
            SaveFile.StepsForTest = null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static (SimulationState s, TransitNetwork n, Treasury t) Career(bool story)
        {
            var g = TestCities.Uniform(10, 1);
            var n = new TransitNetwork();
            var t = new Treasury(1_000_000);
            var s = new SimulationState(g, n, t) { Career = new CareerState() };
            if (story)
            {
                s.Unlocks = Unlocks.CareerStart();
                s.Unlocks.Grant(new[] { TransitMode.Tram }, new VehicleTier[0]);
                s.Story = new StoryState(CareerCatalog.For("istanbul"), DistrictIndex.Empty, 0);
                s.Story.Restore(2, 400, new[] { true, false, true }, 1, new[] { TransitMode.Tram }, 5_000, false);
            }
            return (s, n, t);
        }

        static SaveData Capture(SimulationState s, TransitNetwork n, Treasury t)
        {
            var d = SaveState.Capture(n, t, s, new YearReport[0]);
            d.cityId = "istanbul";
            d.mode = "Career";
            d.year = 3; d.day = 0;   // bölüm başlangıcı (400. gün) geçmişte kalsın
            return d;
        }

        [Test]
        public void Save_Story_RoundTrip()
        {
            var (s, n, t) = Career(true);
            var d = Capture(s, n, t);
            Assert.AreEqual(3, SaveData.CurrentFormat);
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, TestCities.Uniform(10, 1), out _, out _, out var r, out _));
            Assert.AreEqual(2, r.Story.ChapterNumber);
            Assert.AreEqual(400, r.Story.ChapterStartDay);
            Assert.AreEqual(new[] { true, false, true }, r.Story.Kept.ToArray());
            Assert.AreEqual(1, r.Story.ApprovedCount);
            Assert.AreEqual(new[] { TransitMode.Tram }, r.Story.ApprovedModes.ToArray());
            Assert.AreEqual(5_000, r.Story.BestProfit);
            Assert.IsFalse(r.Story.Complete);
            Assert.IsTrue(r.Unlocks.IsModeOpen(TransitMode.Tram));
            Assert.IsFalse(r.Unlocks.IsModeOpen(TransitMode.Funicular));
            Assert.IsFalse(r.Unlocks.IsModelOpen("metro.karayel"));
        }

        [Test]
        public void Save_Story_CompleteAtLastChapter_Ok()
        {
            var (s, n, t) = Career(true);
            var d = Capture(s, n, t);
            d.storyChapter = 4;
            d.storyComplete = true;
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, TestCities.Uniform(10, 1), out _, out _, out var r, out _));
            Assert.IsTrue(r.Story.Complete);
        }

        [Test]
        public void Save_Story_NoProfitYet_RoundTripsAsNull()
        {
            var (s, n, t) = Career(true);
            s.Story.Restore(1, 0, new bool[3], 0, new TransitMode[0], null, false);
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(Capture(s, n, t), TestCities.Uniform(10, 1), out _, out _, out var r, out _));
            Assert.IsNull(r.Story.BestProfit);
        }

        static IEnumerable<TestCaseData> CorruptCases()
        {
            yield return new TestCaseData((Action<SaveData>)(d => d.storyChapter = 5)).SetName("Save_Story_Corrupt_Chapter5");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyChapter = -1)).SetName("Save_Story_Corrupt_ChapterNegative");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyKept = new[] { true, false })).SetName("Save_Story_Corrupt_KeptLength");
            yield return new TestCaseData((Action<SaveData>)(d => d.unlockedModes = new[] { "Hover" })).SetName("Save_Story_Corrupt_UnknownMode");
            yield return new TestCaseData((Action<SaveData>)(d => d.unlockedTiers = new[] { "Mega" })).SetName("Save_Story_Corrupt_UnknownTier");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyApproved = -1)).SetName("Save_Story_Corrupt_NegativeApproved");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyChapterStart = -1)).SetName("Save_Story_Corrupt_NegativeStart");
            yield return new TestCaseData((Action<SaveData>)(d => d.cityId = "bursa")).SetName("Save_Story_Corrupt_NoCatalog");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyComplete = true)).SetName("Save_Story_Corrupt_CompleteBeforeLastChapter");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyChapterStart = CareerState.AbsoluteDay(d.year, d.day) + 1))
                .SetName("Save_Story_Corrupt_StartInFuture");
            yield return new TestCaseData((Action<SaveData>)(d => d.unlockedModes = new[] { "Tram" })).SetName("Save_Story_Corrupt_StartModesMissing");
            yield return new TestCaseData((Action<SaveData>)(d => d.unlockedTiers = new[] { "Large" })).SetName("Save_Story_Corrupt_StartTiersMissing");
            yield return new TestCaseData((Action<SaveData>)(d => d.storyChapter = 0)).SetName("Save_Story_Corrupt_CareerCatalogCityWithoutStory");
        }

        [TestCaseSource(nameof(CorruptCases))]
        public void Save_Story_Corrupt(Action<SaveData> breakIt)
        {
            var (s, n, t) = Career(true);
            var d = Capture(s, n, t);
            breakIt(d);
            Assert.AreEqual(SaveResult.Corrupt, SaveState.Restore(d, TestCities.Uniform(10, 1), out _, out _, out _, out _));
        }

        SaveData MigrateFrom2(bool career)
        {
            var (s, n, t) = Career(false);
            if (!career) s.Career = null;
            s.Career?.StartCooldown("k", 999);
            var d = Capture(s, n, t);
            d.mode = career ? "Career" : "Today";
            d.year = 2; d.day = 10;
            d.format = 2;
            string p = Path.Combine(_dir, "slot-1.json");
            File.WriteAllText(p, UnityEngine.JsonUtility.ToJson(d));
            Assert.AreEqual(SaveError.None, SaveFile.Read(p, out var r));
            return r;
        }

        [Test]
        public void Migrate_Format2Career_AllUnlockedChapter1()
        {
            var d = MigrateFrom2(true);
            Assert.AreEqual(3, d.format);
            Assert.AreEqual(1, d.storyChapter);
            Assert.AreEqual(CareerState.AbsoluteDay(2, 10), d.storyChapterStart);
            Assert.AreEqual(6, d.unlockedModes.Length);
            Assert.AreEqual(4, d.unlockedTiers.Length);
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, TestCities.Uniform(10, 1), out _, out _, out var s, out _));
            Assert.AreEqual(1, s.Story.ChapterNumber);
            Assert.IsTrue(s.Unlocks.IsModeOpen(TransitMode.Funicular));
            Assert.IsTrue(s.Unlocks.IsModelOpen("rail.dogan"));
            Assert.AreEqual(1, s.Career.Cooldowns.Count, "bekleme listesi korunur");
            Assert.AreEqual(CareerState.StartSupport, s.Career.Support, 1e-9);
        }

        [Test]
        public void Migrate_Format2Free_NoStory()
        {
            var d = MigrateFrom2(false);
            Assert.AreEqual(0, d.storyChapter);
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(d, TestCities.Uniform(10, 1), out _, out _, out var s, out _));
            Assert.IsNull(s.Story);
            Assert.IsNull(s.Unlocks);
            Assert.IsNull(s.Career);
        }
    }
}
