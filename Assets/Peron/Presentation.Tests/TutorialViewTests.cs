using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class TutorialViewTests
    {
        VisualElement _hud;
        TutorialState _state;
        TutorialView _view;
        GameSession _session;
        readonly List<System.IDisposable> _views = new List<System.IDisposable>();

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _hud = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/Hud.uxml").Instantiate();
            _state = new TutorialState();
            _view = new TutorialView(_hud, _state);
        }

        [TearDown]
        public void TearDown()
        {
            if (_session != null) Object.DestroyImmediate(_session.gameObject);
            foreach (var v in _views) v.Dispose();
            _views.Clear();
            LaunchRequest.CityId = null;
            LaunchRequest.Mode = StartMode.Empty;
        }

        bool Shown(string n) => _hud.Q(n).style.display != DisplayStyle.None;

        [Test]
        public void View_ShowsStepAndProgress()
        {
            _view.Render();
            Assert.IsTrue(Shown("tutorial"));
            Assert.AreEqual(Loc.Get("tutorial.welcome.title"), _hud.Q<Label>("tutorial-title").text);
            Assert.AreEqual(Loc.Get("tutorial.welcome.body"), _hud.Q<Label>("tutorial-body").text);
            Assert.AreEqual("Eğitim · 1/11", _hud.Q<Label>("tutorial-progress").text);
            Assert.AreEqual(Loc.Get("tutorial.skip"), _hud.Q<Button>("tutorial-skip").text);
        }

        [Test]
        public void View_ContinueOnlyOnInfoSteps()
        {
            _view.Render();
            Assert.IsTrue(Shown("tutorial-continue"));
            Assert.IsTrue(_view.Press("tutorial-continue"));
            Assert.AreEqual("camera", _state.Current.Key);
            _view.Press("tutorial-continue");
            _view.Render();
            Assert.AreEqual("heatmap", _state.Current.Key);
            Assert.IsFalse(Shown("tutorial-continue"));
            Assert.IsFalse(_view.Press("tutorial-continue"));
            Assert.AreEqual("Eğitim · 3/11", _hud.Q<Label>("tutorial-progress").text);
        }

        [Test]
        public void View_HighlightsByPattern_AndClears()
        {
            var root = new VisualElement();
            var plus = new Button { name = "depot-line-3-m1-plus" };
            var minus = new Button { name = "depot-line-3-m1-minus" };
            var heat = new Button { name = "heatmap-btn" };
            root.Add(plus); root.Add(minus); root.Add(heat);

            Assert.AreEqual(1, TutorialView.Highlight(root, "depot-line-*-plus"));
            Assert.IsTrue(plus.ClassListContains(TutorialView.HighlightClass));
            Assert.IsFalse(minus.ClassListContains(TutorialView.HighlightClass));

            Assert.AreEqual(1, TutorialView.Highlight(root, "heatmap-btn"));
            Assert.IsFalse(plus.ClassListContains(TutorialView.HighlightClass), "önceki vurgu temizlenir");
            Assert.IsTrue(heat.ClassListContains(TutorialView.HighlightClass));

            Assert.AreEqual(0, TutorialView.Highlight(root, null));
            Assert.IsFalse(heat.ClassListContains(TutorialView.HighlightClass));
        }

        [Test]
        public void View_FinishedStep_ShowsEndButtons()
        {
            bool menu = false, closed = false;
            _view.MenuRequested += () => menu = true;
            _view.Closed += () => closed = true;
            _view.Render();
            Assert.IsFalse(Shown("tutorial-free"));
            Assert.IsFalse(Shown("tutorial-menu"));

            var f = new TutorialFacts
            {
                HeatmapOn = true, Drawing = true, Mode = TransitMode.Metro, DraftStops = 3, Lines = 1, Depots = 1,
                Vehicles = 1, AssignedVehicles = 1, Speed = 4, Riders = 10,
            };
            _view.Press("tutorial-continue");
            _view.Press("tutorial-continue");
            _state.Update(f);
            _view.Render();
            Assert.AreEqual("done", _state.Current.Key);
            Assert.IsFalse(Shown("tutorial-continue"));
            Assert.IsFalse(Shown("tutorial-skip"));
            Assert.IsTrue(Shown("tutorial-free"));
            Assert.IsTrue(Shown("tutorial-menu"));

            Assert.IsTrue(_view.Press("tutorial-menu"));
            Assert.IsTrue(menu);
            Assert.IsTrue(_view.Press("tutorial-free"));
            Assert.IsTrue(_state.Finished);
            Assert.IsTrue(closed);
            _view.Render();
            Assert.IsFalse(Shown("tutorial"));
        }

        [Test]
        public void View_Skip_HidesPanel()
        {
            bool closed = false;
            _view.Closed += () => closed = true;
            _view.Render();
            Assert.IsTrue(_view.Press("tutorial-skip"));
            _view.Render();
            Assert.IsTrue(_state.Skipped);
            Assert.IsTrue(closed);
            Assert.IsFalse(Shown("tutorial"));
        }

        [Test]
        public void View_LanguageChange_Rerenders()
        {
            _view.Render();
            Loc.SetLanguage("en");
            _view.Render();
            Assert.AreEqual("Welcome to Peron", _hud.Q<Label>("tutorial-title").text);
            Assert.AreEqual("Tutorial · 1/11", _hud.Q<Label>("tutorial-progress").text);
        }

        [Test]
        public void Hud_TutorialPanel_BlocksPointer()
        {
            var hud = new HudView(_hud);
            _views.Add(hud);
            CollectionAssert.Contains(hud.PointerBlockers, _hud.Q("tutorial"));
        }

        [Test]
        public void Session_Tutorial_EmptyIstanbul_FactsFollowSession()
        {
            var s = _session = GameSession.Create("istanbul", StartMode.Tutorial);
            Assert.AreEqual(StartMode.Tutorial, s.Mode);
            Assert.AreEqual(0, s.Network.Lines.Count);
            Assert.IsNull(s.State.Career);
            Assert.IsNull(s.State.Story);
            var f = TutorialView.FactsOf(s);
            Assert.IsFalse(f.HeatmapOn);
            Assert.AreEqual(0, f.Lines);
            Assert.AreEqual(0, f.Vehicles);
            s.CycleHeatmap();
            Assert.IsTrue(TutorialView.FactsOf(s).HeatmapOn);
        }

        [Test]
        public void Session_Tutorial_SaveLoad_KeepsMode()
        {
            var a = _session = GameSession.Create("istanbul", StartMode.Tutorial);
            Assert.AreEqual(SaveError.None, GameSession.TryBuild(a.Capture(), out var p));
            var b = GameSession.Load(p);
            try
            {
                Assert.AreEqual(StartMode.Tutorial, b.Mode);
                Assert.IsNull(b.State.Career);
                Assert.AreEqual(a.Treasury.Balance, b.Treasury.Balance);
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void Menu_TutorialButton_LaunchesTutorial()
        {
            var r = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/MainMenu.uxml").Instantiate();
            var m = new MainMenuView(r, CityPackage.ListCities());
            _views.Add(m);
            Assert.AreEqual(Loc.Get("menu.tutorial"), r.Q<Button>("menu-tutorial").text);
            bool loaded = false;
            MenuUi.WireTutorial(m, () => loaded = true);
            Assert.IsTrue(m.Press("menu-tutorial"));
            Assert.IsTrue(loaded);
            Assert.AreEqual("istanbul", LaunchRequest.CityId);
            Assert.AreEqual(StartMode.Tutorial, LaunchRequest.Mode);
        }
    }
}
