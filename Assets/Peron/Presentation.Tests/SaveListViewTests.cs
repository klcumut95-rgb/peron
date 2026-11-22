using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class SaveListViewTests
    {
        readonly List<System.IDisposable> _views = new List<System.IDisposable>();
        bool _dirty;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _dirty = false;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var v in _views) v.Dispose();
            _views.Clear();
        }

        static VisualElement Load(string name)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/" + name + ".uxml");
            Assert.IsNotNull(tree, name);
            return tree.Instantiate();
        }

        (SaveListView view, VisualElement root) View()
        {
            var root = Load("SaveList");
            var v = new SaveListView(root, CityPackage.ListCities(), () => _dirty);
            _views.Add(v);
            return (v, root);
        }

        static SaveSlotInfo Empty(string slot) => new SaveSlotInfo { Slot = slot, IsAuto = slot == SaveSlots.AutoSlot };

        static SaveSlotInfo Filled(string slot, int year = 3, long balance = 1_234_000) => new SaveSlotInfo
        {
            Slot = slot, IsAuto = slot == SaveSlots.AutoSlot, Exists = true, CityAvailable = true, CityId = "izmir",
            Mode = "Today", SavedAtUtc = "2026-11-22T10:30:00.0000000Z", Year = year, Day = 12, Balance = balance,
        };

        static List<SaveSlotInfo> Slots(params SaveSlotInfo[] filled) =>
            SaveSlots.All.Select(s => filled.FirstOrDefault(f => f.Slot == s) ?? Empty(s)).ToList();

        [Test]
        public void SaveList_SaveMode_NoAutoRow_FilledAsksConfirm()
        {
            var (v, root) = View();
            var chosen = new List<string>();
            v.SaveChosen += chosen.Add;
            v.Open(SaveListMode.Save, Slots(Filled("auto"), Filled("slot-2")));

            Assert.IsNull(root.Q<Button>("save-slot-auto"));
            Assert.IsNotNull(root.Q<Button>("save-slot-5"));
            Assert.IsTrue(v.Press("save-slot-1"));          // boş yer: doğrudan
            CollectionAssert.AreEqual(new[] { "slot-1" }, chosen);

            v.Open(SaveListMode.Save, Slots(Filled("slot-2")));
            v.Press("save-slot-2");                          // dolu: onay
            Assert.AreEqual(1, chosen.Count);
            Assert.IsTrue(v.ConfirmOpen);
            Assert.AreEqual(Loc.Get("save.confirm_overwrite"), root.Q<Label>("save-confirm-text").text);
            v.Press("save-confirm-no");
            Assert.IsFalse(v.ConfirmOpen);
            Assert.AreEqual(1, chosen.Count);
            v.Press("save-slot-2");
            v.Press("save-confirm-yes");
            CollectionAssert.AreEqual(new[] { "slot-1", "slot-2" }, chosen);
        }

        [Test]
        public void SaveList_LoadMode_DisabledRows()
        {
            var (v, root) = View();
            var chosen = new List<string>();
            v.LoadChosen += chosen.Add;
            var corrupt = new SaveSlotInfo { Slot = "slot-3", Exists = true, Error = SaveError.Corrupt };
            var missing = Filled("slot-4");
            missing.CityAvailable = false;
            v.Open(SaveListMode.Load, Slots(Filled("auto"), corrupt, missing));

            Assert.IsNotNull(root.Q<Button>("save-slot-auto"));
            foreach (var slot in new[] { "slot-1", "slot-3", "slot-4" })
            {
                Assert.IsTrue(root.Q<Button>("save-" + slot).ClassListContains("save-slot--disabled"), slot);
                Assert.IsFalse(v.Press("save-" + slot), slot);
            }
            Assert.AreEqual(Loc.Get("save.error.corrupt"), root.Q<Button>("save-slot-3").text);
            StringAssert.Contains(Loc.Get("save.error.city_missing"), root.Q<Button>("save-slot-4").text);
            Assert.IsTrue(v.Press("save-slot-auto"));
            CollectionAssert.AreEqual(new[] { "auto" }, chosen);
        }

        [Test]
        public void SaveList_LoadMode_DirtyAsksConfirm()
        {
            var (v, root) = View();
            var chosen = new List<string>();
            v.LoadChosen += chosen.Add;
            _dirty = true;
            v.Open(SaveListMode.Load, Slots(Filled("slot-1")));
            v.Press("save-slot-1");
            Assert.IsEmpty(chosen);
            Assert.AreEqual(Loc.Get("save.confirm_load_unsaved"), root.Q<Label>("save-confirm-text").text);
            v.Press("save-confirm-yes");
            CollectionAssert.AreEqual(new[] { "slot-1" }, chosen);
        }

        [Test]
        public void SaveList_RowText_UsesLoc()
        {
            var (v, root) = View();
            v.Open(SaveListMode.Load, Slots(Filled("auto", year: 4, balance: 2_500_000)));
            string tr = root.Q<Button>("save-slot-auto").text;
            StringAssert.Contains(Loc.Get("save.auto"), tr);
            StringAssert.Contains("İzmir", tr);
            StringAssert.Contains(Loc.Get("menu.mode_today"), tr);
            StringAssert.Contains(Fmt.Money(2_500_000, "tr"), tr);
            StringAssert.Contains("13. gün", tr);   // kayıttaki Day 12 (0 tabanlı) → HUD gibi 13. gün
            Assert.AreEqual(Loc.Get("save.empty"), root.Q<Button>("save-slot-1").text);
            Assert.AreEqual(Loc.Get("save.title_load"), root.Q<Label>("save-title").text);

            Loc.SetLanguage("en");
            string en = root.Q<Button>("save-slot-auto").text;
            StringAssert.Contains("Izmir", en);
            StringAssert.Contains(Loc.Get("menu.mode_today"), en);
            StringAssert.Contains(Fmt.Money(2_500_000, "en"), en);
            Assert.AreNotEqual(tr, en);
        }

        [Test]
        public void SaveList_ShowError_ThenOpenClears()
        {
            var (v, root) = View();
            v.Open(SaveListMode.Load, Slots());
            v.ShowError(SaveError.NewerVersion);
            var label = root.Q<Label>("save-error");
            Assert.AreEqual(Loc.Get("save.error.newer"), label.text);
            Assert.AreEqual(DisplayStyle.Flex, label.style.display.value);
            v.Open(SaveListMode.Load, Slots());
            Assert.AreEqual(DisplayStyle.None, label.style.display.value);
        }

        [Test]
        public void SaveList_Back_RaisesAndHides()
        {
            var (v, _) = View();
            int back = 0;
            v.Back += () => back++;
            v.Open(SaveListMode.Load, Slots());
            Assert.IsTrue(v.Visible);
            v.Press("save-back");
            Assert.AreEqual(1, back);
            Assert.IsFalse(v.Visible);
        }

        [Test]
        public void MainMenu_Continue_HiddenWithoutSaves()
        {
            var root = Load("MainMenu");
            var view = new MainMenuView(root, CityPackage.ListCities());
            _views.Add(view);
            view.SetContinueAvailable(false);
            Assert.AreEqual(DisplayStyle.None, root.Q<Button>("menu-continue").style.display.value);
            Assert.IsFalse(view.Press("menu-continue"));
        }

        [Test]
        public void MainMenu_Continue_VisibleWithSave()
        {
            var root = Load("MainMenu");
            var view = new MainMenuView(root, CityPackage.ListCities());
            _views.Add(view);
            int cont = 0, load = 0;
            view.ContinueRequested += () => cont++;
            view.LoadRequested += () => load++;
            view.SetContinueAvailable(true);
            Assert.AreEqual(DisplayStyle.Flex, root.Q<Button>("menu-continue").style.display.value);
            Assert.AreEqual(Loc.Get("menu.continue"), root.Q<Button>("menu-continue").text);
            Assert.IsTrue(view.Press("menu-continue"));
            Assert.IsTrue(view.Press("menu-load"));
            Assert.AreEqual(1, cont);
            Assert.AreEqual(1, load);
        }

        [Test]
        public void Pause_SaveAndLoad_RaiseRequests()
        {
            var root = Load("PauseMenu");
            var view = new PauseMenuView(root, new Peron.Simulation.SimulationClock());
            _views.Add(view);
            int save = 0, load = 0;
            view.SaveRequested += () => save++;
            view.LoadRequested += () => load++;
            view.Open();
            Assert.AreEqual(Loc.Get("pause.save"), root.Q<Button>("pause-save").text);
            view.Press("pause-save");
            view.Press("pause-load");
            Assert.AreEqual(1, save);
            Assert.AreEqual(1, load);
        }
    }
}
