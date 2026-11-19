using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class GameSessionTests
    {
        GameSession _session;

        [TearDown]
        public void TearDown()
        {
            if (_session != null) Object.DestroyImmediate(_session.gameObject);
        }

        GameSession Istanbul() => _session = GameSession.Create("istanbul");

        LineId BuildKadikoyUskudar(GameSession s)
        {
            s.Editor.Begin(TransitMode.Metro, Elevation.Underground);
            s.Editor.Click(new Float2(44694.9, 17769.8), 1);   // Kadıköy
            s.Editor.Click(new Float2(43515, 21767), 1);       // Üsküdar
            Assert.AreEqual(CommitResult.Built, s.Editor.Commit(out var id));
            s.SyncVisuals();
            return id;
        }

        [Test]
        public void Create_LoadsCityAndWorld()
        {
            var s = Istanbul();
            Assert.IsNotNull(s.transform.Find("World/land"));
            Assert.IsNotNull(s.transform.Find("World/buildings"));
            Assert.AreEqual(0, s.Network.Stations.Count);
            Assert.AreEqual(0, s.Network.Lines.Count);
            Assert.AreEqual(Treasury.DefaultStartingBalance, s.Treasury.Balance);
            Assert.AreEqual("istanbul", s.CityId);
            Assert.IsNotNull(s.CameraRig);
        }

        [Test]
        public void EditorCommit_CreatesLineVisualAndStations()
        {
            var s = Istanbul();
            BuildKadikoyUskudar(s);
            Assert.AreEqual(1, s.GetComponentsInChildren<LineVisual>().Length);
            Assert.AreEqual(2, s.GetComponentsInChildren<StationVisual>().Length);
            s.SyncVisuals();                                     // ikinci senkron çoğaltmamalı
            Assert.AreEqual(1, s.GetComponentsInChildren<LineVisual>().Length);
            Assert.AreEqual(2, s.GetComponentsInChildren<StationVisual>().Length);
        }

        [Test]
        public void SharedStation_BecomesInterchange()
        {
            var s = Istanbul();
            BuildKadikoyUskudar(s);
            s.Editor.Begin(TransitMode.Metro, Elevation.Underground);
            s.Editor.Click(new Float2(43515, 21767), 50);        // Üsküdar'a yapışır
            s.Editor.Click(new Float2(46500, 24000), 1);
            Assert.AreEqual(CommitResult.Built, s.Editor.Commit(out _));
            s.SyncVisuals();
            Assert.AreEqual(3, s.GetComponentsInChildren<StationVisual>().Length);
            int interchanges = 0;
            foreach (var v in s.GetComponentsInChildren<StationVisual>()) if (v.Interchange) interchanges++;
            Assert.AreEqual(1, interchanges);
        }

        [Test]
        public void RemoveLine_DestroysVisual()
        {
            var s = Istanbul();
            var id = BuildKadikoyUskudar(s);
            s.Network.RemoveLine(id);
            s.SyncVisuals();
            Assert.AreEqual(0, s.GetComponentsInChildren<LineVisual>().Length);
            Assert.AreEqual(0, s.GetComponentsInChildren<StationVisual>().Length);
        }

        [Test]
        public void Tick_AdvancesDays()
        {
            var s = Istanbul();
            s.Clock.Speed = 4;
            s.Tick(60);
            Assert.AreEqual(4, s.State.Day);
            s.Tick(-1);
            s.Tick(float.NaN);
            Assert.AreEqual(4, s.State.Day);
        }

        [Test]
        public void Heatmap_Cycles()
        {
            var s = Istanbul();
            Assert.AreEqual(HeatmapMode.Off, s.Heatmap);
            s.CycleHeatmap();
            Assert.AreEqual(HeatmapMode.Population, s.Heatmap);
            s.CycleHeatmap();
            Assert.AreEqual(HeatmapMode.Attraction, s.Heatmap);
            s.CycleHeatmap();
            Assert.AreEqual(HeatmapMode.Off, s.Heatmap);
        }
    }
}
