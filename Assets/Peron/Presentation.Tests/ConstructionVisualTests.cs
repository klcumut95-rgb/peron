using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class ConstructionVisualTests
    {
        readonly List<GameObject> _made = new List<GameObject>();
        GameSession _session;

        [SetUp] public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            if (_session != null) Object.DestroyImmediate(_session.gameObject);
        }

        static readonly Float2[] Stops = { new Float2(0, 0), new Float2(3000, 0), new Float2(3000, 3000) };

        (TransitNetwork n, Line line) Project()
        {
            var n = new TransitNetwork();
            var ids = Stops.Select(n.AddStation).ToList();
            Construction.StartProject(n, TransitMode.Tram, Elevation.Surface, ids, 5, "Kadıköy Tramvay", out var id);
            return (n, n.GetLine(id));
        }

        LineVisual Make(Line line)
        {
            var go = new GameObject("line");
            _made.Add(go);
            var v = go.AddComponent<LineVisual>();
            v.Init(line, Stops, Color.red);
            return v;
        }

        [Test]
        public void Visual_ConstructionLine_FadedWithPercent()
        {
            var (n, line) = Project();
            var v = Make(line);
            v.Tick(1f);
            Assert.IsTrue(v.UnderConstruction);
            var mat = v.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreEqual(LineVisual.ConstructionAlpha, mat.color.a, 1e-3f);
            Assert.Greater(v.DashCount, 1, "inşaattaki hat kesik çizilir");

            line.BuildDaysDone = line.BuildDaysTotal / 2;
            int pct = LineLabel.BuildPercent(line);
            Assert.AreEqual(100 * line.BuildDaysDone / line.BuildDaysTotal, pct);
            Assert.AreEqual("Kadıköy Tramvay", LineLabel.For(line, n));
        }

        [Test]
        public void Visual_Opening_SwitchesToNormal()
        {
            var (n, line) = Project();
            var v = Make(line);
            v.Tick(1f);
            line.Status = LineStatus.Open;
            v.Open();
            Assert.IsFalse(v.UnderConstruction);
            Assert.AreEqual(0f, v.GrowProgress, "açılışta tüp yeniden büyür");
            v.Tick(LineVisual.GrowSeconds);
            Assert.AreEqual(1f, v.GrowProgress, 1e-4f);
            Assert.AreEqual(1f, v.GetComponent<MeshRenderer>().sharedMaterial.color.a, 1e-3f);
            Assert.AreEqual(0, v.DashCount);
            Assert.AreEqual(100, LineLabel.BuildPercent(line));
        }

        [Test]
        public void Session_LineOpened_NotifiesProjectName()
        {
            var s = _session = GameSession.Create("istanbul", StartMode.Career);
            var a = s.Network.AddStation(new Float2(1000, 1000));
            var b = s.Network.AddStation(new Float2(1000, 3500));
            Construction.StartProject(s.Network, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 5, "Deneme Hattı", out var id);
            s.SyncVisuals();
            Assert.IsTrue(s.VisualOf(id).UnderConstruction);
            var line = s.Network.GetLine(id);
            LineId? needs = null;
            s.LineNeedsVehicles += x => needs = x;
            line.BuildDaysDone = line.BuildDaysTotal - 1;
            s.State.AdvanceDay();
            s.SyncVisuals();
            Assert.AreEqual(LineStatus.Open, line.Status);
            Assert.IsFalse(s.VisualOf(id).UnderConstruction);
            var t = s.Toasts.Visible(Time.unscaledTimeAsDouble).LastOrDefault(x => x.Key == GameSession.OpenedNeedsVehiclesKey);
            Assert.IsNotNull(t, "araçsız açılış bildirimi yok");
            Assert.AreEqual("Deneme Hattı", t.Args[0]);
            Assert.AreEqual(id, needs, "arayüz hat panelini açabilsin");
        }
    }
}
