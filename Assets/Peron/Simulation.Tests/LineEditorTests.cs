using System;
using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class LineEditorTests
    {
        const double Snap = 200;
        TransitNetwork _net;
        Treasury _treasury;

        LineEditor Editor(TerrainMask mask = null, long balance = Treasury.DefaultStartingBalance)
        {
            _net = new TransitNetwork();
            _treasury = new Treasury(balance);
            var e = new LineEditor(_net, _treasury, mask ?? TerrainMask.AllLand(10_000, 10_000));
            e.Begin(TransitMode.Metro, Elevation.Underground);
            return e;
        }

        static TerrainMask ChannelMask()
        {
            // 4 km kare, hücre 50 m, x 1500–2500 su (1 km: yüzey hattının kısa köprü sınırından uzun)
            int w = 80, h = 80;
            var bits = new byte[(w * h + 7) / 8];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double cx = (x + 0.5) * 50;
                    if (cx < 1500 || cx >= 2500) { int i = y * w + x; bits[i >> 3] |= (byte)(1 << (i & 7)); }
                }
            return new TerrainMask(50, w, h, bits);
        }

        [Test]
        public void Click_CreatesDraftStops()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            Assert.AreEqual(2, e.Draft.Count);
            Assert.IsNull(e.Draft[0].Existing);
            Assert.AreEqual(3000, e.Draft[1].Position.X);
        }

        [Test]
        public void Click_SnapsToNearestStation()
        {
            var e = Editor();
            var far = _net.AddStation(new Float2(1150, 1000));
            var near = _net.AddStation(new Float2(1100, 1000));
            e.Click(new Float2(1000, 1000), Snap);
            Assert.AreEqual(near, e.Draft[0].Existing);
            Assert.AreNotEqual(far, e.Draft[0].Existing);
        }

        [Test]
        public void Click_SameStationTwice_Ignored()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(1050, 1000), Snap);
            Assert.AreEqual(1, e.Draft.Count);
        }

        [Test]
        public void Click_OtherDraftStopAgain_Ignored()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            e.Click(new Float2(5000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            Assert.AreEqual(3, e.Draft.Count);
        }

        [Test]
        public void Click_FirstStationAgain_ClosesLoop()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(4000, 1000), Snap);
            e.Click(new Float2(2500, 4000), Snap);
            e.Click(new Float2(1000, 1000), Snap);
            Assert.AreEqual(4, e.Draft.Count);
            Assert.IsTrue(e.IsClosed);
            e.Click(new Float2(8000, 8000), Snap);              // kapalıyken yok sayılır
            Assert.AreEqual(4, e.Draft.Count);
            Assert.AreEqual(CommitResult.Built, e.Commit(out var id));
            var line = _net.GetLine(id);
            Assert.AreEqual(4, line.Stops.Count);
            Assert.AreEqual(line.Stops[0], line.Stops[3]);
            Assert.AreEqual(3, _net.Stations.Count);
        }

        [Test]
        public void UndoLast_RemovesLastStop()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            e.UndoLast();
            Assert.AreEqual(1, e.Draft.Count);
            e.UndoLast();
            e.UndoLast();
            Assert.AreEqual(0, e.Draft.Count);
        }

        [Test]
        public void Commit_OneStop_TooFewStops()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            Assert.AreEqual(CommitResult.TooFewStops, e.Commit(out _));
        }

        [Test]
        public void Commit_AcrossWaterSurface_Geography()
        {
            var e = Editor(ChannelMask());
            e.Begin(TransitMode.Metro, Elevation.Surface);
            e.Click(new Float2(1000, 2000), Snap);
            e.Click(new Float2(3000, 2000), Snap);
            Assert.AreEqual(GeographyIssue.SurfaceCrossesWater, e.PreviewIssue);
            Assert.AreEqual(CommitResult.Geography, e.Commit(out _));
            Assert.AreEqual(2, e.Draft.Count);
            Assert.AreEqual(0, _net.Stations.Count);
        }

        [Test]
        public void Commit_DisallowedElevation_Invalid()
        {
            var e = Editor();
            e.Begin(TransitMode.Tram, Elevation.Underground);
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            Assert.AreEqual(CommitResult.Invalid, e.Commit(out _));
            Assert.AreEqual(0, _net.Stations.Count);
        }

        [Test]
        public void Commit_NotEnoughMoney_KeepsDraft()
        {
            var e = Editor(balance: 1);
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            Assert.AreEqual(CommitResult.NotEnoughMoney, e.Commit(out _));
            Assert.AreEqual(0, _net.Stations.Count);
            Assert.AreEqual(2, e.Draft.Count);
            Assert.IsTrue(e.IsDrawing);
            Assert.AreEqual(1, _treasury.Balance);
        }

        [Test]
        public void Commit_Success_UsesExistingAndNewStations()
        {
            var e = Editor();
            var existing = _net.AddStation(new Float2(1000, 1000));
            e.Click(new Float2(1010, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            e.Click(new Float2(5000, 1000), Snap);
            Assert.AreEqual(CommitResult.Built, e.Commit(out var id));
            Assert.AreEqual(3, _net.Stations.Count);
            var line = _net.GetLine(id);
            Assert.AreEqual(existing, line.Stops[0]);
            Assert.AreEqual(3, line.Stops.Count);
            Assert.AreEqual(2.0, line.TargetHeadwayMinutes);
            Assert.IsFalse(_net.Fleet.Service(id).Running);
            Assert.AreEqual(0, e.Draft.Count);
            Assert.IsFalse(e.IsDrawing);
        }

        [Test]
        public void PreviewCost_MatchesChargedAmount()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(6000, 1000), Snap);
            e.Click(new Float2(6000, 7000), Snap);
            long preview = e.PreviewCost;
            long before = _treasury.Balance;
            Assert.Greater(preview, 0);
            Assert.AreEqual(CommitResult.Built, e.Commit(out _));
            Assert.AreEqual(preview, before - _treasury.Balance);
        }

        [Test]
        public void RemoveLatestLineAt_RemovesLine()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            e.Commit(out var first);
            var hub = _net.GetLine(first).Stops[1];
            e.Begin(TransitMode.Metro, Elevation.Underground);
            e.Click(new Float2(3000, 1000), Snap);
            e.Click(new Float2(3000, 4000), Snap);
            e.Commit(out var second);
            Assert.IsTrue(e.RemoveLatestLineAt(hub, out _));
            Assert.AreEqual(1, _net.Lines.Count);
            Assert.AreEqual(first, _net.Lines.First().Id);
            Assert.IsFalse(e.RemoveLatestLineAt(_net.AddStation(new Float2(9000, 9000)), out var none));
            Assert.AreEqual(0, none);
        }

        [Test]
        public void SetMode_KeepsDraftAndRechecks()
        {
            var e = Editor(ChannelMask());
            e.Begin(TransitMode.Metro, Elevation.Surface);
            e.Click(new Float2(1000, 2000), Snap);
            e.Click(new Float2(3000, 2000), Snap);
            Assert.AreEqual(GeographyIssue.SurfaceCrossesWater, e.PreviewIssue);
            e.SetMode(TransitMode.Metro, Elevation.Underground);
            Assert.AreEqual(2, e.Draft.Count);
            Assert.IsTrue(e.IsDrawing);
            Assert.AreEqual(GeographyIssue.None, e.PreviewIssue);
            Assert.AreEqual(CommitResult.Built, e.Commit(out _));
        }

        [Test]
        public void RemoveLatestLineAt_RemovesOrphanStations()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            e.Commit(out var id);
            var first = _net.GetLine(id).Stops[0];
            Assert.IsTrue(e.RemoveLatestLineAt(first, out _));
            Assert.AreEqual(0, _net.Stations.Count);
            e.Begin(TransitMode.Metro, Elevation.Underground);
            e.Click(new Float2(1010, 1000), Snap);
            Assert.IsNull(e.Draft[0].Existing);
        }

        [Test]
        public void Texts_CoverAllEnumValues()
        {
            foreach (CommitResult r in Enum.GetValues(typeof(CommitResult)))
                Assert.IsNotEmpty(TextKeys.For(r), r.ToString());
            foreach (GeographyIssue g in Enum.GetValues(typeof(GeographyIssue)))
                Assert.IsNotEmpty(TextKeys.For(g), g.ToString());
        }

        [Test]
        public void LineEditor_RemoveLatestLineAt_Refunds()
        {
            var e = Editor();
            e.Click(new Float2(1000, 1000), Snap);
            e.Click(new Float2(3000, 1000), Snap);
            Assert.AreEqual(CommitResult.Built, e.Commit(out var id));
            long paid = _net.GetLine(id).PaidCost;
            Assert.Greater(paid, 0);
            long before = _treasury.Balance;
            Assert.IsTrue(e.RemoveLatestLineAt(_net.GetLine(id).Stops[0], out var refund));
            Assert.AreEqual(paid * 70 / 100, refund);
            Assert.AreEqual(before + refund, _treasury.Balance);
        }
    }
}
