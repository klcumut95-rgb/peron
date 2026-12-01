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
    public class MenuViewTests
    {
        readonly List<System.IDisposable> _views = new List<System.IDisposable>();

        [SetUp]
        public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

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

        T Keep<T>(T v) where T : System.IDisposable { _views.Add(v); return v; }

        [Test]
        public void Cities_ReadFromStreamingAssets()
        {
            var cities = CityPackage.ListCities();
            CollectionAssert.IsSubsetOf(new[] { "ankara", "istanbul", "izmir" }, cities.Select(c => c.Id).ToList());
            var izmir = cities.First(c => c.Id == "izmir");
            Assert.AreEqual("İzmir", izmir.Name("tr"));
            Assert.AreEqual("Izmir", izmir.Name("en"));
            Assert.IsTrue(izmir.Attribution.Any(a => a.Contains("OpenStreetMap")));
        }

        [Test]
        public void MainMenu_ListsCitiesInCurrentLanguage()
        {
            var root = Load("MainMenu");
            var view = Keep(new MainMenuView(root, CityPackage.ListCities()));
            Assert.AreEqual("İzmir", root.Q<Button>("city-izmir").text);
            Loc.SetLanguage("en");
            Assert.AreEqual("Izmir", root.Q<Button>("city-izmir").text);
            Assert.AreEqual("Play", root.Q<Button>("menu-play").text);
        }

        [Test]
        public void MainMenu_SelectThenPlay_RaisesCityChosen()
        {
            var root = Load("MainMenu");
            var view = Keep(new MainMenuView(root, CityPackage.ListCities()));
            string chosen = null;
            view.CityChosen += c => chosen = c;
            Assert.AreEqual("istanbul", view.Selected);           // varsayılan İstanbul
            view.Press("city-izmir");
            Assert.IsNull(chosen);
            Assert.IsTrue(root.Q("city-izmir").ClassListContains("btn--active"));
            view.Press("menu-play");
            Assert.AreEqual("izmir", chosen);
        }

        [Test]
        public void MenuViews_ModeButtons_Select()
        {
            var root = Load("MainMenu");
            var view = Keep(new MainMenuView(root, CityPackage.ListCities()));
            var today = root.Q<Button>("menu-mode-today");
            var empty = root.Q<Button>("menu-mode-empty");
            Assert.AreEqual(StartMode.Today, view.Mode);              // varsayılan bugünkü ağ
            Assert.IsTrue(today.ClassListContains("btn--active"));
            Assert.IsFalse(empty.ClassListContains("btn--active"));
            Assert.AreEqual("Bugünkü ağ", today.text);
            Assert.AreEqual("Boş şehir", empty.text);
            Assert.IsTrue(view.Press("menu-mode-empty"));
            Assert.AreEqual(StartMode.Empty, view.Mode);
            Assert.IsFalse(today.ClassListContains("btn--active"));
            Assert.IsTrue(empty.ClassListContains("btn--active"));
            Loc.SetLanguage("en");
            Assert.AreEqual("Today's network", today.text);
            Assert.AreEqual("Empty city", empty.text);
            view.Press("menu-mode-today");
            Assert.AreEqual(StartMode.Today, view.Mode);
            Assert.IsTrue(today.ClassListContains("btn--active"));
        }

        [Test]
        public void MenuUi_Play_PassesChosenModeToLaunchRequest()
        {
            var root = Load("MainMenu");
            var view = Keep(new MainMenuView(root, CityPackage.ListCities()));
            string city = LaunchRequest.CityId;
            var mode = LaunchRequest.Mode;
            int loads = 0;
            MenuUi.WirePlay(view, () => loads++);
            try
            {
                view.Press("menu-mode-empty");
                view.Press("city-izmir");
                view.Press("menu-play");
                Assert.AreEqual(1, loads);
                Assert.AreEqual("izmir", LaunchRequest.CityId);
                Assert.AreEqual(StartMode.Empty, LaunchRequest.Mode);
                view.Press("menu-mode-today");
                view.Press("menu-play");
                Assert.AreEqual(2, loads);
                Assert.AreEqual(StartMode.Today, LaunchRequest.Mode);
            }
            finally
            {
                LaunchRequest.CityId = city;
                LaunchRequest.Mode = mode;
            }
        }

        [Test]
        public void PauseMenu_RestoresSpeed()
        {
            var clock = new SimulationClock { Speed = 2 };
            var view = Keep(new PauseMenuView(Load("PauseMenu"), clock));
            view.Open();
            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual(0, clock.Speed);
            view.Press("pause-resume");
            Assert.IsFalse(view.IsOpen);
            Assert.AreEqual(2, clock.Speed);
        }

        [Test]
        public void PauseMenu_ButtonsRaiseRequests()
        {
            var view = Keep(new PauseMenuView(Load("PauseMenu"), new SimulationClock()));
            int settings = 0, menu = 0;
            view.SettingsRequested += () => settings++;
            view.MainMenuRequested += () => menu++;
            view.Open();
            view.Press("pause-settings");
            view.Press("pause-main-menu");
            Assert.AreEqual(1, settings);
            Assert.AreEqual(1, menu);
        }

        [Test]
        public void SettingsView_ScaleDrag_AppliesOnRelease()
        {
            var settings = new GameSettings();
            float before = settings.UiScale;
            var root = Load("Settings");
            var view = Keep(new SettingsView(root, settings));
            view.Show();
            view.PreviewScalePercent(110);              // sürükleme sırasında: yalnız etiket
            Assert.AreEqual(before, settings.UiScale, 1e-4);
            StringAssert.Contains("110", root.Q<Label>("settings-scale-value").text);
            view.CommitScale();                         // bırakınca uygulanır
            Assert.AreEqual(1.1f, settings.UiScale, 1e-4);
            view.PreviewScalePercent(90);
            view.Hide();                                // kapatırken bekleyen değer kaybolmaz
            Assert.AreEqual(0.9f, settings.UiScale, 1e-4);
        }

        [Test]
        public void SettingsView_VolumeSliders_EditAndSaveOnRelease()
        {
            var volume = new VolumeSettings();
            int saved = 0;
            volume.Changed += () => saved++;
            var root = Load("Settings");
            var view = Keep(new SettingsView(root, new GameSettings(), volume));
            view.Show();
            foreach (var (id, key, value) in new[] { ("master", "settings.vol.master", 80), ("music", "settings.vol.music", 60),
                         ("ambient", "settings.vol.ambient", 70), ("effects", "settings.vol.effects", 80) })
            {
                Assert.AreEqual(Loc.Get(key), root.Q<Label>($"settings-vol-{id}-label").text);
                Assert.AreEqual(value, root.Q<Slider>($"settings-vol-{id}").value, 1e-3);
                Assert.AreEqual(Loc.Get("settings.percent", value), root.Q<Label>($"settings-vol-{id}-value").text);
            }
            view.PreviewVolume("music", 25);   // sürgü sürükleme (ChangeEvent panelsiz gönderilmez)
            Assert.AreEqual(25f, volume.Music);
            Assert.AreEqual(Loc.Get("settings.percent", 25), root.Q<Label>("settings-vol-music-value").text);
            Assert.AreEqual(0, saved, "sürüklerken kaydedilmez");
            view.Hide();
            Assert.AreEqual(1, saved, "kapanınca kaydedilir");
        }

        [Test]
        public void SettingsView_NoVolume_HidesAudioRows()
        {
            var root = Load("Settings");
            Keep(new SettingsView(root, new GameSettings()));
            Assert.AreEqual(DisplayStyle.None, root.Q("settings-audio").style.display.value);
        }

        [Test]
        public void SettingsView_ChangesApplyToModel()
        {
            var settings = new GameSettings();
            var root = Load("Settings");
            var view = Keep(new SettingsView(root, settings));
            view.Press("settings-lang-en");
            Assert.AreEqual("en", settings.Language);
            view.Press("settings-fullscreen");
            Assert.IsFalse(settings.Fullscreen);
            Assert.IsTrue(settings.DayNight);
            view.Press("settings-daynight");
            Assert.IsFalse(settings.DayNight);
            Assert.AreEqual(Loc.Get("settings.off"), root.Q<Button>("settings-daynight").text);
            Assert.IsFalse(string.IsNullOrEmpty(root.Q<Label>("settings-daynight-label").text));
            view.SetScalePercent(120);
            Assert.AreEqual(1.2f, settings.UiScale, 1e-4);
            Assert.AreEqual("Türkçe", root.Q<Button>("settings-lang-tr").text);   // dil adları kendi dilinde
            Assert.AreEqual("English", root.Q<Button>("settings-lang-en").text);
        }

        [Test]
        public void Credits_ContainsOsmAndOfl()
        {
            var root = Load("Credits");
            var view = Keep(new CreditsView(root, CityPackage.ListCities()));
            string all = string.Join("\n", root.Query<TextElement>().ToList().Select(t => t.text));
            StringAssert.Contains("OpenStreetMap", all);
            StringAssert.Contains("SIL Open Font License", all);
            StringAssert.Contains("GHSL", all);
        }
    }
}
