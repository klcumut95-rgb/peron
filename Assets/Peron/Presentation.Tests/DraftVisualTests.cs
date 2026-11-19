using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class DraftVisualTests
    {
        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        [Test]
        public void Sync_ShowsMarkerPerDraftStopAndPath()
        {
            var editor = new LineEditor(new TransitNetwork(), new Treasury(Treasury.DefaultStartingBalance),
                TerrainMask.AllLand(10_000, 10_000));
            _go = new GameObject("draft");
            var v = _go.AddComponent<DraftVisual>();
            v.Init(editor);
            v.Sync();
            Assert.AreEqual(0, v.VisibleMarkers);
            Assert.AreEqual(0, v.Path.positionCount);

            editor.Begin(TransitMode.Metro, Elevation.Underground);
            editor.Click(new Float2(1000, 1000), 50);
            editor.Click(new Float2(3000, 1000), 50);
            editor.Click(new Float2(3000, 4000), 50);
            v.Sync();
            Assert.AreEqual(3, v.VisibleMarkers);
            Assert.AreEqual(3, v.Path.positionCount);
            Assert.AreEqual(3000f, v.Path.GetPosition(2).x, 1e-3);
            Assert.AreEqual(4000f, v.Path.GetPosition(2).z, 1e-3);

            editor.UndoLast();
            v.Sync();
            Assert.AreEqual(2, v.VisibleMarkers);
            editor.Cancel();
            v.Sync();
            Assert.AreEqual(0, v.VisibleMarkers);
        }

        [Test]
        public void Sync_TurnsRedOnGeographyIssue()
        {
            var bits = new byte[] { 0b0000_0101 };                // 3×1 maske: kara, su, kara (hücre 1000 m)
            var editor = new LineEditor(new TransitNetwork(), new Treasury(Treasury.DefaultStartingBalance),
                new TerrainMask(1000, 3, 1, bits));
            _go = new GameObject("draft");
            var v = _go.AddComponent<DraftVisual>();
            v.Init(editor);
            editor.Begin(TransitMode.Metro, Elevation.Surface);
            editor.Click(new Float2(500, 500), 10);
            editor.Click(new Float2(2500, 500), 10);
            v.Sync();
            var c = v.Path.startColor;                            // LineRenderer rengi 8 bit saklar
            Assert.AreEqual(DraftVisual.ErrorColor.r, c.r, 0.01f);
            Assert.AreEqual(DraftVisual.ErrorColor.g, c.g, 0.01f);
            Assert.Greater(Mathf.Abs(DraftVisual.OkColor.r - c.r), 0.1f);
        }
    }
}
