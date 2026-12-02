using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class MenuCareerTests
    {
        readonly List<IDisposable> _views = new List<IDisposable>();
        string _dir;

        [SetUp] public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _dir = Path.Combine(Path.GetTempPath(), "peron-menu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown] public void TearDown()
        {
            foreach (var v in _views) v.Dispose();
            _views.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
            LaunchRequest.CityId = null;
            LaunchRequest.Mode = StartMode.Empty;
        }

        static VisualElement Tree(string n) =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"Assets/Peron/UI/{n}.uxml").Instantiate();

        (MainMenuView m, VisualElement r) Menu(params string[] completed)
        {
            var r = Tree("MainMenu");
            var m = new MainMenuView(r, CityPackage.ListCities());
            _views.Add(m);
            var p = CareerProfile.Load(Path.Combine(_dir, "career-profile.json"));
            foreach (var c in completed) p.MarkCompleted(c);
            m.SetProfile(p);
            return (m, r);
        }

        static bool Shown(VisualElement r, string n) => r.Q(n).resolvedStyle.display != DisplayStyle.None
                                                         && r.Q(n).style.display != DisplayStyle.None;

        [Test]
        public void Menu_Career_LockedCityNotPlayable()
        {
            var (m, r) = Menu();
            Assert.IsTrue(m.Press("menu-kind-career"));
            Assert.AreEqual(MenuKind.Career, m.Kind);
            Assert.IsTrue(r.Q<Button>("menu-kind-career").ClassListContains("btn--active"));
            Assert.IsTrue(m.Press("city-ankara"));
            Assert.IsTrue(r.Q("city-ankara").ClassListContains("city--locked"));
            Assert.IsFalse(r.Q<Button>("menu-play").enabledSelf);
            Assert.AreEqual(Loc.Get("menu.city_locked", Loc.Get("career.city.istanbul")), r.Q<Label>("menu-city-status").text);
            string chosen = null;
            m.CityChosen += c => chosen = c;
            m.Press("menu-play");
            Assert.IsNull(chosen);
            m.Press("city-istanbul");
            Assert.IsTrue(r.Q<Button>("menu-play").enabledSelf);
            m.Press("menu-play");
            Assert.AreEqual("istanbul", chosen);
        }

        [Test]
        public void Menu_Career_CompletedCityMarked()
        {
            var (m, r) = Menu("istanbul");
            m.Press("menu-kind-career");
            Assert.IsTrue(r.Q("city-istanbul").ClassListContains("city--done"));
            StringAssert.Contains("✓", r.Q<Button>("city-istanbul").text);
            Assert.IsFalse(r.Q("city-ankara").ClassListContains("city--locked"));
            Assert.IsTrue(r.Q("city-izmir").ClassListContains("city--locked"));
            m.Press("city-ankara");
            Assert.IsTrue(r.Q<Button>("menu-play").enabledSelf);
        }

        [Test]
        public void Menu_ShowsVersion()
        {
            var (_, r) = Menu();
            StringAssert.Contains(UnityEngine.Application.version, r.Q<Label>("menu-version").text);
            StringAssert.IsMatch(@"^\d+\.\d+\.\d+$", UnityEngine.Application.version, "sürüm a.b.c");
        }

        [Test]
        public void Menu_Free_AllCitiesAndBothModes()
        {
            var (m, r) = Menu();
            Assert.IsNull(r.Q("menu-mode-career"), "Plan 9'un geçici mod düğmesi kalktı");
            m.Press("menu-kind-free");
            Assert.AreEqual(MenuKind.Free, m.Kind);
            Assert.AreNotEqual(DisplayStyle.None, r.Q("mode-list").style.display.value);
            m.Press("city-izmir");
            Assert.IsFalse(r.Q("city-izmir").ClassListContains("city--locked"));
            Assert.IsTrue(r.Q<Button>("menu-play").enabledSelf);
            m.Press("menu-mode-empty");
            Assert.AreEqual(StartMode.Empty, m.Mode);
            m.Press("menu-mode-today");
            Assert.AreEqual(StartMode.Today, m.Mode);
            m.Press("menu-kind-career");
            Assert.AreEqual(DisplayStyle.None, r.Q("mode-list").style.display.value);
            Assert.AreEqual(Loc.Get("menu.kind_career"), r.Q<Button>("menu-kind-career").text);
            Assert.AreEqual(Loc.Get("menu.kind_free"), r.Q<Button>("menu-kind-free").text);
        }

        [Test]
        public void Menu_Career_StartsCareerMode()
        {
            var (m, _) = Menu();
            m.Press("menu-kind-career");
            m.Press("city-istanbul");
            Assert.AreEqual(StartMode.Career, m.Mode);
            bool loaded = false;
            MenuUi.Launch(m, "istanbul", () => loaded = true);
            Assert.IsTrue(loaded);
            Assert.AreEqual(StartMode.Career, LaunchRequest.Mode);
            Assert.AreEqual("istanbul", LaunchRequest.CityId);
        }

        [Test]
        public void SaveList_Career_ShowsChapter()
        {
            var r = Tree("SaveList");
            var v = new SaveListView(r, CityPackage.ListCities(), () => false);
            _views.Add(v);
            var career = new SaveSlotInfo
            {
                Slot = "slot-1", Exists = true, CityAvailable = true, CityId = "istanbul", Mode = "Career",
                SavedAtUtc = "2026-11-22T10:30:00.0000000Z", Year = 3, Day = 4, Balance = 1000, StoryChapter = 2,
            };
            var slots = SaveSlots.All.Select(s => s == "slot-1" ? career : new SaveSlotInfo { Slot = s, IsAuto = s == SaveSlots.AutoSlot }).ToList();
            v.Open(SaveListMode.Load, slots);
            string text = r.Query<Button>().ToList().Select(b => b.text).First(t => t.Contains("İstanbul") || t.Contains("Istanbul"));
            StringAssert.Contains(Loc.Get("career.save_mode", 2), text);
            Assert.AreEqual("Kariyer · 2. bölüm", Loc.Get("career.save_mode", 2));
        }

        [Test]
        public void SaveSlots_Info_ReadsStoryChapter()
        {
            var slots = new SaveSlots(_dir, id => true);
            var d = new SaveData { format = SaveData.CurrentFormat, cityId = "istanbul", mode = "Career", year = 1, day = 2,
                career = true, storyChapter = 3, storyKept = new bool[3] };
            Assert.AreEqual(SaveError.None, slots.Save("slot-2", d));
            Assert.AreEqual(3, slots.List().First(s => s.Slot == "slot-2").StoryChapter);
        }
    }
}
