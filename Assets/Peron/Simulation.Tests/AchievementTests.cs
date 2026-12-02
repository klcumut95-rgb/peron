using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;

namespace Peron.Simulation.Tests
{
    public class AchievementTests
    {
        static (AchievementTracker t, List<string> got) Make(bool scratch, params string[] already)
        {
            var t = new AchievementTracker(scratch, already);
            var got = new List<string>();
            t.Unlocked += got.Add;
            return (t, got);
        }

        [Test]
        public void Ids_AreUniqueSteamApiNames()
        {
            var all = AchievementIds.All.ToList();
            Assert.AreEqual(all.Count, all.Distinct().Count());
            foreach (var id in all) StringAssert.IsMatch("^[A-Z0-9_]+$", id);
            Assert.AreEqual("ISTANBUL_DONE", AchievementIds.CityDone("istanbul"));
            Assert.AreEqual("IZMIR_DONE", AchievementIds.CityDone("izmir"));
        }

        [Test]
        public void Network_Thresholds_OnlyFromScratch()
        {
            var (t, got) = Make(true);
            t.OnNetwork(9, 99_999);
            CollectionAssert.IsEmpty(got);
            t.OnNetwork(10, 100_000);
            CollectionAssert.AreEquivalent(new[] { AchievementIds.TenLines, AchievementIds.Riders100K }, got);
            t.OnNetwork(12, 1_000_000);
            Assert.AreEqual(AchievementIds.Riders1M, got.Last());
            Assert.AreEqual(3, got.Count, "her biri bir kez");
            Assert.IsFalse(t.WantsNetwork, "hepsi açıldı: her karede hat sayılmaz");
            Assert.IsFalse(new AchievementTracker(false).WantsNetwork);

            var (today, got2) = Make(false);
            today.OnNetwork(32, 950_000);
            CollectionAssert.IsEmpty(got2, "bugünkü ağ hazır gelir: eşik başarımı yok");
        }

        [Test]
        public void FirstLine_TutorialYear_Once()
        {
            var (t, got) = Make(false);
            t.OnLineOpenedByPlayer();
            t.OnLineOpenedByPlayer();
            t.OnTutorialFinished(skipped: true);
            t.OnTutorialFinished(skipped: false);
            t.OnYearEnded();
            CollectionAssert.AreEqual(new[] { AchievementIds.FirstLine, AchievementIds.TutorialDone, AchievementIds.FirstYear }, got);
        }

        [Test]
        public void Story_Promises_Chapters_Cities()
        {
            var (t, got) = Make(false);
            t.OnStory(new StoryEvent(StoryEventKind.PromiseKept, 1), "ankara");
            t.OnStory(new StoryEvent(StoryEventKind.ChapterClosed, 1, KeptCount: 2), "ankara");
            CollectionAssert.AreEqual(new[] { AchievementIds.FirstPromise }, got);
            t.OnStory(new StoryEvent(StoryEventKind.ChapterClosed, 2, KeptCount: 3), "ankara");
            t.OnStory(new StoryEvent(StoryEventKind.CityCompleted, 4), "ankara");
            CollectionAssert.AreEqual(new[] { AchievementIds.FirstPromise, AchievementIds.PerfectChapter,
                AchievementIds.TermDone, "ANKARA_DONE" }, got);
            t.OnStory(new StoryEvent(StoryEventKind.CityCompleted, 4), "bilinmeyen");
            Assert.AreEqual(4, got.Count, "katalog dışı şehir için başarım yok");
        }

        [Test]
        public void AlreadyUnlocked_IsNotReported()
        {
            var (t, got) = Make(true, AchievementIds.FirstLine);
            t.OnLineOpenedByPlayer();
            CollectionAssert.IsEmpty(got);
            Assert.IsTrue(t.IsUnlocked(AchievementIds.FirstLine));
        }

        [Test]
        public void OverlayPause_PausesAndRestoresPlayersSpeed()
        {
            var c = new SimulationClock();
            var o = new OverlayPause(c);
            c.Speed = 4;
            o.OnOverlay(true);
            Assert.AreEqual(0, c.Speed);
            o.OnOverlay(false);
            Assert.AreEqual(4, c.Speed);

            c.Speed = 0;   // oyuncu zaten duraklatmış: overlay kapanınca da duraklı kalır
            o.OnOverlay(true);
            o.OnOverlay(false);
            Assert.AreEqual(0, c.Speed);

            c.Speed = 2;
            o.OnOverlay(true);
            c.Speed = 1;   // overlay açıkken oyuncu hız seçti: ona dokunulmaz
            o.OnOverlay(false);
            Assert.AreEqual(1, c.Speed);
        }

        [Test]
        public void SteamConfig_ParsesAppId_FallsBackToTestApp()
        {
            Assert.AreEqual(123456u, SteamConfig.Parse("{\"appId\":123456}").appId);
            Assert.IsTrue(SteamConfig.Parse("").IsTestApp);
            Assert.IsTrue(SteamConfig.Parse("{bozuk").IsTestApp);
            Assert.IsTrue(SteamConfig.Parse("{\"appId\":0}").IsTestApp);
            Assert.AreEqual(SteamConfig.TestAppId, SteamConfig.Parse(null).appId);
        }
    }
}
