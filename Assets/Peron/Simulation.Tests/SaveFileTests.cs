using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class SaveFileTests
    {
        string _dir;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "peron-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown] public void TearDown()
        {
            SaveFile.StepsForTest = null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static SaveData Sample(int year = 2, string city = "istanbul", string at = "2026-11-22T10:00:00.0000000Z")
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(250, 1250));
            var b = n.AddStation(new Float2(2250, 1250));
            var t = new Treasury(1_000_000_000);
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, 2);
            var s = new SimulationState(TestCities.Uniform(1000, 1), n, t);
            for (int i = 0; i < 5; i++) s.AdvanceDay();
            var d = SaveState.Capture(n, t, s, new[] { new YearReport(1, 10, 5, 100, 900) });
            d.year = year; d.cityId = city; d.mode = "Today"; d.gameVersion = "0.1"; d.savedAtUtc = at;
            return d;
        }

        string P(string name) => Path.Combine(_dir, name + ".json");

        [Test]
        public void SaveFile_WriteRead_RoundTrip()
        {
            var d = Sample();
            Assert.AreEqual(SaveError.None, SaveFile.Write(P("slot-1"), d));
            Assert.AreEqual(SaveError.None, SaveFile.Read(P("slot-1"), out var r));
            Assert.AreEqual(UnityEngine.JsonUtility.ToJson(d), UnityEngine.JsonUtility.ToJson(r));
            Assert.AreEqual(d.lines[0].stops, r.lines[0].stops);
            Assert.AreEqual("istanbul", r.cityId);
        }

        [Test]
        public void SaveFile_RoundTrip_FutureMatches()
        {
            var grid = TestCities.Uniform(1000, 1);
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(251.123456789012, 1249.98765432101));
            var b = n.AddStation(new Float2(2233.33333333333, 1250.0000000001));
            var c = n.AddStation(new Float2(1234.5678901234, 271.828182845905));
            var t = new Treasury(Treasury.DefaultStartingBalance);
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b, c }, 4.123456789, 3);
            TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { c, a }, 1.0 / 3.0, 2);
            var s = new SimulationState(grid, n, t);
            for (int i = 0; i < 120; i++) s.AdvanceDay();

            var d = SaveState.Capture(n, t, s, null);
            Assert.AreEqual(SaveError.None, SaveFile.Write(P("slot-1"), d));
            Assert.AreEqual(SaveError.None, SaveFile.Read(P("slot-1"), out var r));
            Assert.AreEqual(SaveResult.Ok, SaveState.Restore(r, grid, out var n2, out var t2, out var s2, out _));
            Assert.AreEqual(n.Lines.First().LengthMeters, n2.Lines.First().LengthMeters);   // bit bit
            Assert.AreEqual(n.Lines.Last().TargetHeadwayMinutes, n2.Lines.Last().TargetHeadwayMinutes);

            var ya = new System.Collections.Generic.List<YearReport>();
            var yb = new System.Collections.Generic.List<YearReport>();
            s.YearEnded += ya.Add;
            s2.YearEnded += yb.Add;
            for (int i = 0; i < 400; i++) { s.AdvanceDay(); s2.AdvanceDay(); }
            Assert.AreEqual(t.Balance, t2.Balance);
            Assert.AreEqual(s.LastRiders.TotalDailyRiders, s2.LastRiders.TotalDailyRiders);
            CollectionAssert.AreEqual(ya, yb);
        }

        [Test]
        public void SaveFile_CorruptMain_FallsBackToBak()
        {
            SaveFile.Write(P("slot-1"), Sample(year: 3));
            SaveFile.Write(P("slot-1"), Sample(year: 4));
            Assert.IsTrue(File.Exists(P("slot-1") + ".bak"));
            File.WriteAllText(P("slot-1"), "{ yarım");
            Assert.AreEqual(SaveError.None, SaveFile.Read(P("slot-1"), out var r));
            Assert.AreEqual(3, r.year);
        }

        [Test]
        public void SaveFile_StaleTmp_Ignored()
        {
            SaveFile.Write(P("slot-1"), Sample(year: 3));
            File.WriteAllText(P("slot-1") + ".tmp", "çöp");
            Assert.AreEqual(SaveError.None, SaveFile.Read(P("slot-1"), out var r));
            Assert.AreEqual(3, r.year);
            Assert.AreEqual(SaveError.None, SaveFile.Write(P("slot-1"), Sample(year: 5)));
            SaveFile.Read(P("slot-1"), out r);
            Assert.AreEqual(5, r.year);
        }

        [Test]
        public void SaveFile_Garbage_Corrupt()
        {
            File.WriteAllText(P("slot-1"), "bu json değil");
            Assert.AreEqual(SaveError.Corrupt, SaveFile.Read(P("slot-1"), out var r));
            Assert.IsNull(r);
        }

        [Test]
        public void SaveFile_NewerFormat_NewerVersion()
        {
            var d = Sample();
            d.format = SaveData.CurrentFormat + 1;
            File.WriteAllText(P("slot-1"), UnityEngine.JsonUtility.ToJson(d));
            Assert.AreEqual(SaveError.NewerVersion, SaveFile.Read(P("slot-1"), out _));
        }

        [Test]
        public void SaveFile_Migrate_RunsChainInOrder()
        {
            // Sahte format 0: bütçe alanı "money" adındaydı; 0→1 adımı adını değiştirir.
            SaveFile.StepsForTest = new Func<string, string>[] { j => j.Replace("\"money\"", "\"balance\""), SaveFile.Format1To2, SaveFile.Format2To3 };
            var d = Sample();
            string json = UnityEngine.JsonUtility.ToJson(d).Replace("\"balance\"", "\"money\"").Replace($"\"format\":{SaveData.CurrentFormat}", "\"format\":0");
            File.WriteAllText(P("slot-1"), json);
            Assert.AreEqual(SaveError.None, SaveFile.Read(P("slot-1"), out var r));
            Assert.AreEqual(d.balance, r.balance);
            Assert.AreEqual(SaveData.CurrentFormat, r.format);
        }

        [Test]
        public void SaveFile_WriteFailed_KeepsOld()
        {
            SaveFile.Write(P("slot-1"), Sample(year: 3));
            Directory.CreateDirectory(P("slot-1") + ".tmp");   // tmp yazılamaz
            Assert.AreEqual(SaveError.WriteFailed, SaveFile.Write(P("slot-1"), Sample(year: 9)));
            Assert.AreEqual(SaveError.None, SaveFile.Read(P("slot-1"), out var r));
            Assert.AreEqual(3, r.year);
        }

        SaveSlots Slots(params string[] cities) => new SaveSlots(_dir, c => cities.Contains(c));

        [Test]
        public void SaveSlots_List_OrderAndEmpty()
        {
            var slots = Slots("istanbul");
            Assert.AreEqual(SaveError.None, slots.Save("slot-2", Sample(year: 7)));
            var list = slots.List();
            CollectionAssert.AreEqual(new[] { "auto", "slot-1", "slot-2", "slot-3", "slot-4", "slot-5" }, list.Select(i => i.Slot));
            Assert.IsTrue(list[0].IsAuto);
            Assert.IsFalse(list[0].Exists);
            Assert.IsFalse(list[1].Exists);
            var two = list[2];
            Assert.IsTrue(two.Exists);
            Assert.AreEqual(SaveError.None, two.Error);
            Assert.IsTrue(two.CityAvailable);
            Assert.AreEqual("istanbul", two.CityId);
            Assert.AreEqual("Today", two.Mode);
            Assert.AreEqual(7, two.Year);
            Assert.AreEqual(5, two.Day);
            Assert.AreEqual(Sample().balance, two.Balance);
        }

        [Test]
        public void SaveSlots_Latest_PicksNewest_SkipsCorruptAndMissingCity()
        {
            var slots = Slots("istanbul", "ankara");
            slots.Save("slot-1", Sample(year: 1, at: "2026-11-22T10:00:00.0000000Z"));
            slots.Save("auto", Sample(year: 2, at: "2026-11-22T12:00:00.0000000Z"));
            slots.Save("slot-3", Sample(year: 3, city: "izmir", at: "2026-11-22T13:00:00.0000000Z"));   // şehir yok
            File.WriteAllText(P("slot-4"), "bozuk");
            Assert.AreEqual("auto", slots.Latest().Slot);
            Assert.AreEqual(SaveError.Corrupt, slots.List().Single(i => i.Slot == "slot-4").Error);
            Assert.IsFalse(slots.List().Single(i => i.Slot == "slot-3").CityAvailable);
        }

        [Test]
        public void SaveSlots_Latest_NullWhenEmpty() => Assert.IsNull(Slots("istanbul").Latest());

        [Test]
        public void SaveSlots_Load_CityMissing()
        {
            var slots = Slots("istanbul");
            slots.Save("slot-1", Sample(city: "izmir"));
            Assert.AreEqual(SaveError.CityMissing, slots.Load("slot-1", out var d));
            Assert.IsNull(d);
            slots.Save("slot-2", Sample());
            Assert.AreEqual(SaveError.None, slots.Load("slot-2", out d));
            Assert.AreEqual("istanbul", d.cityId);
        }
    }
}
