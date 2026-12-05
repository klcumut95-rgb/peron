using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class LinePanelViewTests
    {

        static LineId AddEquipped(TransitNetwork n, TransitMode mode, Elevation e, IReadOnlyList<StationId> stops,
            double headway, int vehicles)
        {
            var id = n.AddLine(mode, e, stops, headway);
            SmokeTest.Equip(n, new Treasury(long.MaxValue / 4), id, vehicles);
            return id;
        }
        LinePanelView _view;
        VisualElement _root;
        double _now;
        TransitNetwork _net;
        LineId _line;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/LinePanel.uxml");
            Assert.IsNotNull(tree);
            _root = tree.Instantiate();
            _view = new LinePanelView(_root) { Clock = () => _now };
            _net = new TransitNetwork();
            var a = _net.AddStation(new Float2(0, 0));
            var b = _net.AddStation(new Float2(2500, 0));
            _line = AddEquipped(_net, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 5, 4);
        }

        [TearDown]
        public void TearDown() => _view.Dispose();

        LinePanelModel Model() => LinePanelModel.From(_net.GetLine(_line), _net);
        string Text(string name) => _root.Q<TextElement>(name).text;

        [Test]
        public void LinePanelView_ShowsHeadwayInMinutes_TrAndEn()
        {
            _view.Show(Model(), Color.red);
            Assert.IsTrue(_view.IsOpen);
            Assert.AreEqual("5 dk", Text("line-headway"));
            Assert.AreEqual("Metro hattı", Text("line-title"));
            Assert.AreEqual("2,5 km", Text("line-length"));
            Loc.SetLanguage("en");
            Assert.AreEqual("5 min", Text("line-headway"));
            Assert.AreEqual("2.5 km", Text("line-length"));
        }

        [Test]
        public void LinePanelView_DeleteNeedsTwoClicks()
        {
            _view.Show(Model(), Color.red);
            int deleted = 0;
            _view.DeleteConfirmed += () => deleted++;
            _now = 10;
            Assert.IsTrue(_view.Press("line-delete"));
            Assert.AreEqual(0, deleted);
            Assert.AreEqual(Loc.Get("line.delete_confirm"), Text("line-delete"));
            _now = 11;
            _view.Press("line-delete");
            Assert.AreEqual(1, deleted);
        }

        [Test]
        public void LinePanelView_ArmedDeleteRevertsOnTickAfter3s()
        {
            _view.Show(Model(), Color.red);
            _now = 10;
            _view.Press("line-delete");
            Assert.AreEqual(Loc.Get("line.delete_confirm"), Text("line-delete"));
            _now = 13.5;
            _view.Tick();                               // süre doldu: buton kendiliğinden "Sil"e döner
            Assert.AreEqual(Loc.Get("line.delete", "0"), Text("line-delete"));
        }

        [Test]
        public void LinePanelView_ButtonsAreNotFocusable()
        {
            _view.RenderList(new[] { new LineChip(_line, TransitMode.Metro, Color.red) });
            _view.Show(Model(), Color.red);
            var focusable = _root.Query<Button>().ToList().Where(b => b.focusable).Select(b => b.name).ToList();
            Assert.IsEmpty(focusable, "Enter odaklı düğmeyi yeniden tetikler: " + string.Join(",", focusable));
        }

        [Test]
        public void LinePanelView_DeleteConfirmExpiresAfter3s()
        {
            _view.Show(Model(), Color.red);
            int deleted = 0;
            _view.DeleteConfirmed += () => deleted++;
            _now = 10;
            _view.Press("line-delete");
            _now = 13.5;
            _view.Press("line-delete");                 // süre doldu: yeniden onay ister
            Assert.AreEqual(0, deleted);
            Assert.AreEqual(Loc.Get("line.delete_confirm"), Text("line-delete"));
        }

        [Test]
        public void LinePanelView_HeadwayButtons_RaiseStep()
        {
            _view.Show(Model(), Color.red);
            int got = 0;
            _view.HeadwayStepped += d => got += d;
            _view.Press("line-headway-plus");
            _view.Press("line-headway-minus");
            _view.Press("line-headway-minus");
            Assert.AreEqual(-1, got);
        }

        [Test]
        public void LineList_ChipSelectsLine()
        {
            _view.RenderList(new[] { new LineChip(_line, TransitMode.Metro, Color.red), new LineChip(new LineId(7), TransitMode.Ferry, Color.blue) });
            Assert.AreEqual(2, _root.Q("line-list").childCount);
            LineId? got = null;
            _view.LineSelected += id => got = id;
            Assert.IsTrue(_view.Press("line-chip-7"));
            Assert.AreEqual(7, got.Value.Value);
        }

        [Test]
        public void LineList_ManyChips_CollapsedBehindMoreButton()
        {
            // bugünkü ağ ~35 hat: çipler haritanın batısını kapatmasın
            var chips = Enumerable.Range(100, 35).Select(i => new LineChip(new LineId(i), TransitMode.Metro, Color.red)).ToList();
            chips[20] = new LineChip(_line, TransitMode.Metro, Color.red);
            _view.RenderList(chips);
            var list = _root.Q("line-list");
            int Visible() => list.Children().Count(c => c.style.display != DisplayStyle.None);
            var more = _root.Q<Button>(LinePanelView.MoreButtonName);
            Assert.IsNotNull(more);
            Assert.AreEqual(LinePanelView.CollapsedChipCount + 1, Visible());
            Assert.AreEqual("+27 hat", more.text);
            Assert.IsFalse(more.focusable);

            _view.Show(Model(), Color.red);                                  // açık hattın çipi gizli kalmaz
            Assert.AreNotEqual(DisplayStyle.None, list.Q("line-chip-" + _line.Value).style.display.value);
            Assert.AreEqual("+26 hat", more.text);

            Assert.IsTrue(_view.Press(LinePanelView.MoreButtonName));
            Assert.IsTrue(_view.ListExpanded);
            Assert.AreEqual(36, Visible());
            Assert.AreEqual("Daralt", more.text);
            Loc.SetLanguage("en");
            Assert.AreEqual("Show fewer", more.text);
            _view.Press(LinePanelView.MoreButtonName);
            Assert.AreEqual("+26 lines", more.text);
            Assert.AreEqual(LinePanelView.CollapsedChipCount + 2, Visible());
        }

        [Test]
        public void LineList_FewChips_NoMoreButton()
        {
            _view.RenderList(Enumerable.Range(0, LinePanelView.CollapsedChipCount)
                .Select(i => new LineChip(new LineId(i), TransitMode.Tram, Color.red)).ToList());
            Assert.IsNull(_root.Q(LinePanelView.MoreButtonName));
            Assert.AreEqual(LinePanelView.CollapsedChipCount, _root.Q("line-list").childCount);
        }

        [Test]
        public void LinePanelView_Hide_ClosesAndResetsConfirm()
        {
            _view.Show(Model(), Color.red);
            _view.Press("line-delete");
            _view.Hide();
            Assert.IsFalse(_view.IsOpen);
            _view.Show(Model(), Color.red);
            Assert.AreEqual(Loc.Get("line.delete", "0"), Text("line-delete"));
        }

        [Test]
        public void LinePanelView_NoVehicles_ShowsWarningAndBuildButtons()
        {
            var a = _net.AddStation(new Float2(0, 5000));
            var b = _net.AddStation(new Float2(3000, 5000));
            var bare = _net.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, b }, 2);
            _view.Show(LinePanelModel.From(_net.GetLine(bare), _net), Color.red);
            Assert.AreEqual(DisplayStyle.Flex, _root.Q("line-no-vehicles").style.display.value);
            Assert.AreEqual(Loc.Get("line.no_vehicles"), Text("line-no-vehicles"));
            Assert.IsNotNull(_root.Q<Button>("line-depot-build-" + a.Value));
            Assert.IsNotNull(_root.Q<Button>("line-depot-build-" + b.Value));
            Assert.AreEqual("Depo kur: 1. durak", Text("line-depot-build-" + a.Value));
            StationId? got = null;
            _view.DepotBuildRequested += s => got = s;
            Assert.IsTrue(_view.Press("line-depot-build-" + b.Value));
            Assert.AreEqual(b, got);
            Assert.IsTrue(_root.Query<Button>().ToList().All(x => !x.focusable));

            // Araçlı hat: uyarı gizli, depo açma düğmesi var, özet modelleri sayar.
            _view.Show(Model(), Color.red);
            Assert.AreEqual(DisplayStyle.None, _root.Q("line-no-vehicles").style.display.value);
            Assert.AreEqual("Poyraz × 4", Text("line-fleet"));
            Assert.AreEqual("40 km/sa", Text("line-speed"));
            var dep = _net.Fleet.DepotsServing(_line).First();
            DepotId? opened = null;
            _view.DepotOpenRequested += d => opened = d;
            Assert.IsTrue(_view.Press("line-depot-open-" + dep.Value));
            Assert.AreEqual(dep, opened);
        }

        [Test]
        public void LinePanelView_FleetLimited_ShowsTargetAndActual()
        {
            var a = _net.AddStation(new Float2(0, 9000));
            var b = _net.AddStation(new Float2(6000, 9000));
            var id = _net.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            SmokeTest.Equip(_net, new Treasury(long.MaxValue / 4), id, 2);
            var m = LinePanelModel.From(_net.GetLine(id), _net);
            Assert.IsTrue(m.HeadwayLimitedByFleet);
            _view.Show(m, Color.red);
            // 6 km, 40 km/sa, 2 durak: tur = 2·(9 + 1) = 20 dk; 2 araç → 10 dk
            Assert.AreEqual("Hedef 2 dk · şu an 10 dk", Text("line-headway"));
            Loc.SetLanguage("en");
            Assert.AreEqual("Target 2 min · now 10 min", Text("line-headway"));
        }

        [Test]
        public void LinePanelView_ShowsDailyCapacity()
        {
            _view.Show(Model(), Color.red);
            // 5 dk, 4 Poyraz: 18·60/5·1500·2 = 648.000
            Assert.AreEqual("Kapasite: 648.000 yolcu/gün", Text("line-capacity"));
        }

        [Test]
        public void LinePanelView_DeleteShowsRefund()
        {
            var a = _net.AddStation(new Float2(0, 9000));
            var b = _net.AddStation(new Float2(3000, 9000));
            Assert.IsTrue(Construction.TryBuildLine(_net, new Treasury(100_000_000_000), TransitMode.Metro,
                Elevation.Underground, new[] { a, b }, 2, out var id));
            long refund = _net.GetLine(id).PaidCost * 70 / 100;
            _view.Show(LinePanelModel.From(_net.GetLine(id), _net), Color.red);
            Assert.AreEqual("Hattı kaldır · +" + Fmt.Count(refund, "tr") + " ₺", Text("line-delete"));
            _view.Press("line-delete");
            Assert.AreEqual(Loc.Get("line.delete_confirm"), Text("line-delete"));
        }

        [Test]
        public void LinePanel_Construction_ShowsProgressAndCancelRefund()
        {
            var a = _net.AddStation(new Float2(0, 9000));
            var b = _net.AddStation(new Float2(3000, 9000));
            Construction.StartProject(_net, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5, "Deneme Tramvayı", out var id);
            var line = _net.GetLine(id);
            line.BuildDaysTotal = 40;
            line.BuildDaysDone = 10;
            line.PaidCost = line.TotalCost / 4;
            var m = LinePanelModel.From(line, _net);
            Assert.IsTrue(m.UnderConstruction);
            Assert.AreEqual(25, m.BuildPercent);
            Assert.AreEqual(30, m.BuildDaysLeft);
            Assert.AreEqual(line.TotalCost - line.PaidCost, m.RemainingCost);
            _view.Show(m, Color.red);
            Assert.AreEqual("Deneme Tramvayı · %25", Text("line-title"));
            Assert.AreEqual("İnşaat %25 · 30 gün kaldı · kalan " + Fmt.Money(m.RemainingCost, "tr"), Text("line-construction"));
            Assert.AreNotEqual(DisplayStyle.None, _root.Q("line-construction").style.display.value);
            Assert.AreEqual(DisplayStyle.None, _root.Q("line-no-vehicles").style.display.value);
            Assert.AreEqual("Projeyi iptal et (iade " + Fmt.Money(line.PaidCost * 70 / 100, "tr") + ")", Text("line-delete"));

            _view.Show(Model(), Color.red);
            Assert.AreEqual(DisplayStyle.None, _root.Q("line-construction").style.display.value);
        }

        [Test]
        public void LineList_ConstructionChip_ShowsBadge()
        {
            _view.RenderList(new[] { new LineChip(_line, TransitMode.Metro, Color.red, "M1", 42) });
            var badge = _root.Q("line-chip-" + _line.Value).Q<Label>("line-list-construction");
            Assert.IsNotNull(badge);
            Assert.AreEqual("İnşaatta %42", badge.text);
            _view.RenderList(new[] { new LineChip(_line, TransitMode.Metro, Color.red, "M1") });
            Assert.IsNull(_root.Q("line-chip-" + _line.Value).Q<Label>("line-list-construction"));
        }

        [Test]
        public void Crowded_ChipMarkAndPanelWarning()
        {
            _view.RenderList(new[] { new LineChip(_line, TransitMode.Metro, Color.red, "M1", null, crowded: true) });
            Assert.IsNotNull(_root.Q("line-chip-" + _line.Value).Q<Label>("line-chip-crowded"));
            _view.RenderList(new[] { new LineChip(_line, TransitMode.Metro, Color.red, "M1") });
            Assert.IsNull(_root.Q("line-chip-" + _line.Value).Q<Label>("line-chip-crowded"));

            var report = new RiderReport(5000, new Dictionary<LineId, long> { [_line] = 5000 }, new HashSet<LineId> { _line });
            _view.Show(LinePanelModel.From(_net.GetLine(_line), _net, report), Color.red);
            Assert.AreEqual("Yolcu: 5.000/gün", Text("line-riders"));
            Assert.AreNotEqual(DisplayStyle.None, _root.Q("line-crowded").style.display.value);
            StringAssert.StartsWith("Kalabalık", Text("line-crowded"));

            _view.Show(Model(), Color.red);
            Assert.AreEqual(DisplayStyle.None, _root.Q("line-crowded").style.display.value);
        }
    }
}
