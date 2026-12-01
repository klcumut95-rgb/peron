using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class HudCareerTests
    {
        HudView _view;
        VisualElement _root;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/Hud.uxml").Instantiate();
            _view = new HudView(_root);
        }

        [TearDown] public void TearDown() => _view.Dispose();

        static LineEditor Editor() => new LineEditor(new TransitNetwork(), new Treasury(1000), TerrainMask.AllLand(1000, 1000));

        bool Shown(string name) => _root.Q(name).style.display != DisplayStyle.None;

        [Test]
        public void Hud_Career_ShowsSupportAndTrend()
        {
            _view.Render(HudState.Create(1000, 1, 0, 1, 0, Editor(), 62.4, 1.2));
            Assert.AreEqual("Halk desteği %62", _root.Q<Label>("hud-support").text);
            Assert.IsTrue(Shown("hud-support-stat"));
            Assert.AreEqual("▲", _root.Q<Label>("hud-support-trend").text);

            _view.Render(HudState.Create(1000, 1, 0, 1, 0, Editor(), 40, -0.6));
            Assert.AreEqual("▼", _root.Q<Label>("hud-support-trend").text);
            _view.Render(HudState.Create(1000, 1, 0, 1, 0, Editor(), 40, 0.3));
            Assert.AreEqual("", _root.Q<Label>("hud-support-trend").text);

            Loc.SetLanguage("en");
            Assert.AreEqual("Public support 40%", _root.Q<Label>("hud-support").text);
        }

        [Test]
        public void Hud_FreePlay_HidesSupport()
        {
            _view.Render(HudState.Create(1000, 1, 0, 1, 0, Editor()));
            Assert.IsFalse(Shown("hud-support-stat"));
        }

        [Test]
        public void HudState_From_ReadsCareer()
        {
            var g = new CityGrid(4, 4, 250);
            var n = new TransitNetwork();
            var t = new Treasury(1000);
            var s = new SimulationState(g, n, t) { Career = new CareerState() };
            var e = new LineEditor(n, t, TerrainMask.AllLand(1000, 1000));
            var h = HudState.From(s, t, new SimulationClock(), e);
            Assert.AreEqual(CareerState.StartSupport, h.Support);
            Assert.AreEqual(0, h.SupportTrend);
            Assert.IsNull(HudState.From(new SimulationState(g, n, t), t, new SimulationClock(), e).Support);
        }
    }
}
