using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Peron.Presentation.Tests
{
    public class GameSessionSaveTests
    {
        GameSession _a, _b;
        string _dir;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "peron-session-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown] public void TearDown()
        {
            if (_a != null) Object.DestroyImmediate(_a.gameObject);
            if (_b != null) Object.DestroyImmediate(_b.gameObject);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        SaveSlots Slots() => new SaveSlots(_dir, c => c == "istanbul");

        static void Days(GameSession s, int days)
        {
            s.Clock.Speed = 1;
            s.Tick(days * 60f);
        }

        GameSession Reload(GameSession a)
        {
            var d = a.Capture();
            Assert.AreEqual(SaveError.None, GameSession.TryBuild(d, out var p));
            return _b = GameSession.Load(p);
        }

        [Test]
        public void Session_SaveLoad_Today_Equal()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Today);
            Days(a, 10);
            var b = Reload(a);

            Assert.AreEqual("istanbul", b.CityId);
            Assert.AreEqual(StartMode.Today, b.Mode);
            Assert.AreEqual(a.Network.Lines.Count, b.Network.Lines.Count);
            CollectionAssert.AreEqual(a.Network.Lines.Select(l => (l.Id, l.Name, l.ColorHex)),
                b.Network.Lines.Select(l => (l.Id, l.Name, l.ColorHex)));
            CollectionAssert.AreEqual(a.Network.Lines.Select(l => a.Network.Fleet.Service(l.Id).Vehicles),
                b.Network.Lines.Select(l => b.Network.Fleet.Service(l.Id).Vehicles));
            Assert.AreEqual(a.Treasury.Balance, b.Treasury.Balance);
            Assert.AreEqual(a.State.Year, b.State.Year);
            Assert.AreEqual(a.State.Day, b.State.Day);
            Assert.AreEqual(0, b.Clock.Speed);
            Assert.IsFalse(b.IsDirty);
            b.SyncVisuals();
            Assert.AreEqual(b.Network.Lines.Count, b.GetComponentsInChildren<LineVisual>().Length);
        }

        [Test]
        public void Session_Load_RidersComputedWhilePaused()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Today);
            Days(a, 3);
            Assert.Greater(a.State.LastRiders.TotalDailyRiders, 0);
            var b = Reload(a);
            Assert.AreEqual(0, b.Clock.Speed);
            Assert.AreEqual(a.State.LastRiders.TotalDailyRiders, b.State.LastRiders.TotalDailyRiders);
        }

        [Test]
        public void LeaveToMenu_SaveFails_WarnsOnceThenAllows()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            var svc = new SaveService(Slots(), s);
            Directory.CreateDirectory(Slots().PathOf("auto") + ".tmp");   // otomatik kayıt yazılamaz
            Days(s, 2);
            Assert.IsFalse(svc.TryLeaveToMenu());
            Assert.IsTrue(s.Toasts.Visible(Time.unscaledTimeAsDouble).Any(t => t.Key == SaveService.FailedLeaveKey));
            Assert.IsTrue(svc.TryLeaveToMenu());   // ikinci basış: kayıtsız çıkmayı kabul
        }

        [Test]
        public void LeaveToMenu_CleanOrSaved_LeavesAtOnce()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            var svc = new SaveService(Slots(), s);
            Assert.IsTrue(svc.TryLeaveToMenu());           // temiz: kayıt yok
            Assert.IsFalse(Slots().List()[0].Exists);
            Days(s, 1);
            Assert.IsTrue(svc.TryLeaveToMenu());           // kirli: otomatik kayıt yazılır
            Assert.IsTrue(Slots().List()[0].Exists);
        }

        [Test]
        public void Session_Capture_FillsHeader()
        {
            var d = (_a = GameSession.Create("istanbul", StartMode.Empty)).Capture();
            Assert.AreEqual("istanbul", d.cityId);
            Assert.AreEqual("Empty", d.mode);
            Assert.AreEqual(Application.version, d.gameVersion);
            Assert.IsTrue(DateTime.TryParse(d.savedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out _));
        }

        [Test]
        public void Session_Load_RestoresTimeOfDay()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Empty);
            a.Clock.SetDayFraction(0.7);
            var b = Reload(a);
            Assert.AreEqual(0.7, b.Clock.DayFraction, 1e-9, "gece kaydedilen oyun gece açılır");
            Assert.AreEqual(0, b.Clock.Speed);
            var json = JsonUtility.ToJson(a.Capture());
            Assert.AreEqual(0.7, JsonUtility.FromJson<SaveData>(json).dayFraction, 1e-9);
        }

        [Test]
        public void Session_Load_ReportsHistoryRestored()
        {
            var a = _a = GameSession.Create("istanbul", StartMode.Empty);
            Days(a, SimulationState.DaysPerYear);
            a.Reports.Close();
            Assert.AreEqual(1, a.Reports.History.Count);
            var b = Reload(a);
            CollectionAssert.AreEqual(a.Reports.History, b.Reports.History);
            Assert.IsNull(b.Reports.Current);
        }

        [Test]
        public void Session_TryBuild_CityMissing()
        {
            var d = (_a = GameSession.Create("istanbul")).Capture();
            d.cityId = "yok";
            int before = Object.FindObjectsByType<GameSession>(FindObjectsSortMode.None).Length;
            Assert.AreEqual(SaveError.CityMissing, GameSession.TryBuild(d, out var p));
            Assert.IsNull(p);
            Assert.AreEqual(before, Object.FindObjectsByType<GameSession>(FindObjectsSortMode.None).Length);
        }

        [Test]
        public void Session_TryBuild_Corrupt()
        {
            var d = (_a = GameSession.Create("istanbul")).Capture();
            d.mode = "Yarın";
            Assert.AreEqual(SaveError.Corrupt, GameSession.TryBuild(d, out var p));
            Assert.IsNull(p);
        }

        [Test]
        public void Dirty_AfterDayOrEdit()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Today);
            Assert.IsFalse(s.IsDirty);
            Days(s, 1);
            Assert.IsTrue(s.IsDirty);
            s.MarkSaved();
            Assert.IsFalse(s.IsDirty);
            s.Network.SetHeadway(s.Network.Lines.First().Id, 7);
            Assert.IsTrue(s.IsDirty);
        }

        [Test]
        public void Autosave_YearEnd_WritesAuto()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            var svc = new SaveService(Slots(), s);
            int fired = 0;
            s.YearEndedAfterTick += () => fired++;
            Days(s, SimulationState.DaysPerYear + 3);
            Assert.AreEqual(1, fired);
            Assert.AreEqual(SaveError.None, Slots().Load("auto", out var d));
            Assert.AreEqual(2, d.year);
            Assert.IsFalse(s.IsDirty);
            GC.KeepAlive(svc);
        }

        [Test]
        public void Autosave_CleanSession_DoesNotOverwrite()
        {
            var old = (_a = GameSession.Create("istanbul", StartMode.Empty)).Capture();
            old.year = 3;
            Slots().Save("auto", old);
            Object.DestroyImmediate(_a.gameObject);

            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            new SaveService(Slots(), s).AutosaveIfDirty();
            Slots().Load("auto", out var d);
            Assert.AreEqual(3, d.year);

            Days(s, 1);
            new SaveService(Slots(), s).AutosaveIfDirty();
            Slots().Load("auto", out d);
            Assert.AreEqual(1, d.year);
        }

        [Test]
        public void Save_ManualSlot_ToastAndClean()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            Days(s, 2);
            Assert.AreEqual(SaveError.None, new SaveService(Slots(), s).SaveTo("slot-2"));
            Assert.IsFalse(s.IsDirty);
            Assert.IsTrue(s.Toasts.Visible(Time.unscaledTimeAsDouble).Any(t => t.Key == "save.saved"));
        }

        [Test]
        public void Save_WriteFailed_ToastAndOldKept()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            var svc = new SaveService(Slots(), s);
            svc.SaveTo("slot-1");
            Directory.CreateDirectory(Slots().PathOf("slot-1") + ".tmp");
            Days(s, 2);
            Assert.AreEqual(SaveError.WriteFailed, svc.SaveTo("slot-1"));
            Assert.IsTrue(s.IsDirty);
            Assert.IsTrue(s.Toasts.Visible(Time.unscaledTimeAsDouble).Any(t => t.Key == "save.failed"));
            Assert.AreEqual(SaveError.None, Slots().Load("slot-1", out var d));
            Assert.AreEqual(0, d.day);
        }

        [Test]
        public void LoadAndSwitch_ValidSave_SetsLaunchRequest()
        {
            var s = _a = GameSession.Create("istanbul", StartMode.Empty);
            new SaveService(Slots(), s).SaveTo("slot-1");
            bool loaded = false;
            SaveError? error = null;
            try
            {
                SaveService.LoadAndSwitch(Slots(), "slot-1", e => error = e, () => loaded = true);
                Assert.IsTrue(loaded);
                Assert.IsNull(error);
                Assert.IsNotNull(LaunchRequest.Save);
                Assert.AreEqual("istanbul", LaunchRequest.Save.cityId);
            }
            finally { LaunchRequest.Save = null; }
        }

        [Test]
        public void LoadAndSwitch_Broken_ReportsAndStays()
        {
            File.WriteAllText(Slots().PathOf("slot-1"), "bozuk");
            bool loaded = false;
            SaveError? error = null;
            SaveService.LoadAndSwitch(Slots(), "slot-1", e => error = e, () => loaded = true);
            Assert.IsFalse(loaded);
            Assert.AreEqual(SaveError.Corrupt, error);
            Assert.IsNull(LaunchRequest.Save);
        }
    }
}
