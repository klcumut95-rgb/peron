using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Object = UnityEngine.Object;

namespace Peron.Presentation.Tests
{
    public class GameSessionCareerTests
    {
        GameSession _a, _b;

        [TearDown] public void TearDown()
        {
            if (_a != null) Object.DestroyImmediate(_a.gameObject);
            if (_b != null) Object.DestroyImmediate(_b.gameObject);
        }

        [Test]
        public void Session_Career_StartsWithTodayNetworkAndSupport()
        {
            var c = _a = GameSession.Create("istanbul", StartMode.Career);
            var today = _b = GameSession.Create("istanbul", StartMode.Today);
            Assert.AreEqual(today.Network.Lines.Count, c.Network.Lines.Count);
            Assert.AreEqual(Treasury.TodayStartingBalance, c.Treasury.Balance);
            Assert.IsNotNull(c.State.Career);
            Assert.AreEqual(CareerState.StartSupport, c.State.Career.Support);
            Assert.IsNotNull(c.Desk);
            Assert.AreEqual(StartMode.Career, c.Mode);
        }

        [TestCase(StartMode.Empty)]
        [TestCase(StartMode.Today)]
        public void Session_FreePlay_NoCareer(StartMode mode)
        {
            var s = _a = GameSession.Create("istanbul", mode);
            Assert.IsNull(s.State.Career);
            Assert.IsNull(s.Desk);
        }

        [Test]
        public void Session_Career_SaveLoad_KeepsCareer()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Career);
            a.Clock.Speed = 1;
            a.Tick(5 * 60f);
            Assert.AreEqual(SaveError.None, GameSession.TryBuild(a.Capture(), out var p));
            var b = _b = GameSession.Load(p);
            Assert.AreEqual(StartMode.Career, b.Mode);
            Assert.IsNotNull(b.Desk);
            Assert.AreEqual(a.State.Career.Support, b.State.Career.Support, 1e-12);
        }

        [Test]
        public void Session_Career_HasStoryAndStartLocks()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Career);
            Assert.IsNotNull(s.State.Story);
            Assert.AreEqual(1, s.State.Story.ChapterNumber);
            Assert.AreEqual(0, s.State.Story.ChapterStartDay);
            Assert.Greater(s.State.Story.Districts.Names.Count, 0, "ilçe tablosu kurulu");
            Assert.IsNotNull(s.State.Unlocks);
            Assert.IsFalse(s.State.Unlocks.IsModeOpen(TransitMode.Tram));
            Assert.IsTrue(s.State.Unlocks.IsModeOpen(TransitMode.Metro));
        }

        [TestCase(StartMode.Empty)]
        [TestCase(StartMode.Today)]
        public void Session_FreePlay_NoStoryNoLocks(StartMode mode)
        {
            var s = _a = GameSession.Create("istanbul", mode);
            Assert.IsNull(s.State.Story);
            Assert.IsNull(s.State.Unlocks);
        }

        [Test]
        public void Session_Career_SaveLoad_KeepsStory()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Career);
            a.State.Unlocks.Grant(new[] { TransitMode.Tram }, new VehicleTier[0]);
            a.State.Story.OnApproved(TransitMode.Tram);
            Assert.AreEqual(SaveError.None, GameSession.TryBuild(a.Capture(), out var p));
            var b = _b = GameSession.Load(p);
            Assert.AreEqual(1, b.State.Story.ChapterNumber);
            Assert.AreEqual(1, b.State.Story.ApprovedCount);
            Assert.IsTrue(b.State.Unlocks.IsModeOpen(TransitMode.Tram));
            Assert.IsFalse(b.State.Unlocks.IsModeOpen(TransitMode.Funicular));
            Assert.AreEqual(a.State.Story.Districts.Names.Count, b.State.Story.Districts.Names.Count, "ilçeler yüklemede kurulur");
        }

        [Test]
        public void Session_Career_DistrictMapLoadedOnce()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Career);
            Assert.IsNotNull(a.Districts);
            Assert.AreSame(a.Districts, a.Desk.Districts, "masa oturumun haritasını kullanır");
            Assert.AreEqual(SaveError.None, GameSession.TryBuild(a.Capture(), out var p));
            var b = _b = GameSession.Load(p);
            Assert.AreSame(b.Districts, b.Desk.Districts);
            Assert.AreSame(p.Districts, b.Districts, "kayıttan açılışta harita bir kez yüklenir");
        }

        [Test]
        public void LaunchRequest_ParsesCareer()
        {
            Assert.AreEqual(StartMode.Career, LaunchRequest.ParseMode("career"));
        }
    }
}
