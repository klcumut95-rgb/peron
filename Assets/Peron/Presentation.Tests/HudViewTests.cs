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
    public class HudViewTests
    {
        HudView _view;
        VisualElement _root;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/Hud.uxml");
            Assert.IsNotNull(tree);
            _root = tree.Instantiate();
            _view = new HudView(_root);
        }

        [TearDown]
        public void TearDown() => _view.Dispose();

        static HudState State(long balance = 1234567, int speed = 0)
        {
            var editor = new LineEditor(new TransitNetwork(), new Treasury(balance), TerrainMask.AllLand(1000, 1000));
            return HudState.Create(balance, 3, 11, speed, 4321, editor);
        }

        string Text(string name) => _root.Q<TextElement>(name).text;

        [Test]
        public void HudView_ButtonsAreNotFocusable()
        {
            var focusable = _root.Query<Button>().ToList().Where(b => b.focusable).Select(b => b.name).ToList();
            Assert.IsEmpty(focusable, "Enter odaklı düğmeyi yeniden tetikler: " + string.Join(",", focusable));
        }

        [Test]
        public void HudView_ToastsMoveBesideOpenLinePanel()
        {
            _view.SetLinePanelOpen(true);
            Assert.IsTrue(_root.Q("toasts").ClassListContains("toasts--beside-panel"));
            _view.SetLinePanelOpen(false);
            Assert.IsFalse(_root.Q("toasts").ClassListContains("toasts--beside-panel"));
        }

        [Test]
        public void HudView_DraftStops_OneStopReadsNaturallyInEnglish()
        {
            Loc.SetLanguage("en");
            var editor = new LineEditor(new TransitNetwork(), new Treasury(1_000_000), TerrainMask.AllLand(1000, 1000));
            editor.Click(new Float2(100, 100), 10);
            _view.Render(HudState.Create(1_000_000, 1, 0, 1, 0, editor));
            Assert.AreNotEqual("1 stops", Text("draft-stops"));
        }

        [Test]
        public void HudView_RendersBudgetAndDate_Tr()
        {
            _view.Render(State());
            StringAssert.Contains("1.234.567 ₺", Text("hud-budget"));
            Assert.AreEqual("3. yıl · 12. gün", Text("hud-date"));
            StringAssert.Contains("4.321", Text("hud-riders"));
            Assert.IsTrue(_root.Q("hud-speed-0").ClassListContains("btn--active"));
            Assert.IsFalse(_root.Q("hud-speed-1").ClassListContains("btn--active"));
        }

        [Test]
        public void HudView_RerendersOnLanguageChange()
        {
            _view.Render(State());
            Loc.SetLanguage("en");
            StringAssert.Contains("₺1,234,567", Text("hud-budget"));
            Assert.AreEqual("Year 3 · Day 12", Text("hud-date"));
            Assert.AreEqual("Tram", Text("tool-mode-tram"));
        }

        [Test]
        public void HudView_ModeButton_RaisesModeClicked()
        {
            _view.Render(State());
            TransitMode? got = null;
            _view.ModeClicked += m => got = m;
            Assert.IsTrue(_view.Press("tool-mode-tram"));
            Assert.AreEqual(TransitMode.Tram, got);
        }

        [Test]
        public void HudView_SpeedButton_RaisesSpeedClicked()
        {
            _view.Render(State());
            int got = -1;
            _view.SpeedClicked += s => got = s;
            Assert.IsTrue(_view.Press("hud-speed-4"));
            Assert.AreEqual(4, got);
        }

        [Test]
        public void HudView_DisallowedElevation_NotPressable()
        {
            _view.Render(State());                                    // Metro: yüzey izinli değil mi? ModeCatalog'a göre
            var allowed = ModeCatalog.Get(TransitMode.Metro).AllowedElevations;
            foreach (Elevation e in System.Enum.GetValues(typeof(Elevation)))
            {
                int fired = 0;
                System.Action<Elevation> h = _ => fired++;
                _view.ElevationClicked += h;
                _view.Press("tool-elev-" + TextKeys.Snake(e.ToString()));
                _view.ElevationClicked -= h;
                Assert.AreEqual(System.Linq.Enumerable.Contains(allowed, e) ? 1 : 0, fired, e.ToString());
            }
        }

        [Test]
        public void HudView_DraftPanel_HiddenWhenNotDrawing()
        {
            _view.Render(State());
            Assert.AreEqual(DisplayStyle.None, _root.Q("draft-panel").style.display.value);
        }

        [Test]
        public void HudView_ShowsToastsInCurrentLanguage()
        {
            var q = new ToastQueue();
            q.Push(TextKeys.LineRemoved, new object[] { "1.000" }, 0);
            _view.RenderToasts(q.Visible(0));
            Assert.AreEqual(1, _root.Q("toasts").childCount);
            Assert.AreEqual("Hat kaldırıldı · +1.000 ₺", ((TextElement)_root.Q("toasts")[0]).text);
        }
    }
}
