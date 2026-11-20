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
    public class DepotPanelViewTests
    {
        VisualElement _root;
        DepotPanelView _view;
        TransitNetwork _net;
        Treasury _t;
        DepotId _depot;
        LineId _line;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/DepotPanel.uxml");
            Assert.IsNotNull(tree);
            _root = tree.Instantiate();
            _view = new DepotPanelView(_root);
            _net = new TransitNetwork();
            _t = new Treasury(100_000_000_000);
            var a = _net.AddStation(new Float2(0, 0));
            var b = _net.AddStation(new Float2(3000, 0));
            _line = _net.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            _net.Fleet.BuildDepot(a, TransitMode.Metro, _t, out _depot);
            _net.Fleet.Buy(_depot, "metro.poyraz", 3, _t);
            _net.Fleet.Assign(_depot, _line, "metro.poyraz", 1);
        }

        [TearDown]
        public void TearDown() => _view.Dispose();

        DepotPanelModel Model() => DepotPanelModel.From(_net.Fleet, _net, _depot);
        string Text(string name) => _root.Q<TextElement>(name).text;

        [Test]
        public void DepotPanelView_ShowsCountsAndModels_TrEn()
        {
            _view.Show(Model());
            Assert.IsTrue(_view.IsOpen);
            Assert.AreEqual("Metro deposu 1", Text("depot-title"));
            Assert.AreEqual("3/20 araç", Text("depot-count"));
            var names = _root.Query<Label>(className: "depot-model-name").ToList().Select(l => l.text).ToList();
            CollectionAssert.AreEqual(new[] { "Lodos", "Poyraz", "Karayel" }, names);
            Assert.AreEqual("Boşta: 2", Text("depot-idle-metro.poyraz"));
            Loc.SetLanguage("en");
            Assert.AreEqual("Metro depot 1", Text("depot-title"));
            Assert.AreEqual("3/20 vehicles", Text("depot-count"));
            var missing = _root.Query<TextElement>().ToList().Where(t => t.text != null && t.text.Contains(Loc.MissingMarker))
                .Select(t => t.name).ToList();
            Assert.IsEmpty(missing, string.Join(",", missing));
        }

        [Test]
        public void DepotPanelView_BuyAndAssignRaiseEvents()
        {
            _view.Show(Model());
            (string model, int count)? bought = null;
            (LineId line, string model, int delta)? assigned = null;
            string sold = null;
            int upgrades = 0, removes = 0, closed = 0;
            _view.Buy += (m, c) => bought = (m, c);
            _view.Assign += (l, m, d) => assigned = (l, m, d);
            _view.Sell += m => sold = m;
            _view.Upgrade += () => upgrades++;
            _view.Remove += () => removes++;
            _view.Closed += () => closed++;

            Assert.IsTrue(_view.Press("depot-buy-metro.poyraz"));
            Assert.AreEqual(("metro.poyraz", 1), bought.Value);
            Assert.IsTrue(_view.Press($"depot-line-{_line.Value}-metro.poyraz-plus"));
            Assert.AreEqual((_line, "metro.poyraz", 1), assigned.Value);
            Assert.IsTrue(_view.Press($"depot-line-{_line.Value}-metro.poyraz-minus"));
            Assert.AreEqual((_line, "metro.poyraz", -1), assigned.Value);
            Assert.IsTrue(_view.Press("depot-sell-metro.poyraz"));
            Assert.AreEqual("metro.poyraz", sold);
            Assert.IsTrue(_view.Press("depot-upgrade"));
            Assert.AreEqual(1, upgrades);
            Assert.IsTrue(_view.Press("depot-close"));
            Assert.AreEqual(1, closed);
            Assert.IsFalse(_view.IsOpen);
        }

        [Test]
        public void DepotPanelView_RemoveOnlyWhenEmpty()
        {
            _view.Show(Model());
            Assert.AreEqual(DisplayStyle.None, _root.Q("depot-remove").style.display.value);
            var empty = new TransitNetwork();
            var s = empty.AddStation(new Float2(0, 0));
            empty.Fleet.BuildDepot(s, TransitMode.Tram, _t, out var d);
            _view.Show(DepotPanelModel.From(empty.Fleet, empty, d));
            Assert.AreEqual(DisplayStyle.Flex, _root.Q("depot-remove").style.display.value);
            int removes = 0;
            _view.Remove += () => removes++;
            _view.Press("depot-remove");
            Assert.AreEqual(1, removes);
        }

        [Test]
        public void DepotPanelView_ButtonsNotFocusable()
        {
            _view.Show(Model());
            var focusable = _root.Query<Button>().ToList().Where(b => b.focusable).Select(b => b.name).ToList();
            Assert.IsEmpty(focusable, string.Join(",", focusable));
        }
    }
}
