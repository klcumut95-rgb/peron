using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class HudStateTests
    {
        static LineEditor Editor(long balance, TerrainMask mask, out Treasury t)
        {
            t = new Treasury(balance);
            return new LineEditor(new TransitNetwork(), t, mask ?? TerrainMask.AllLand(10_000, 10_000));
        }

        static TerrainMask ChannelMask()
        {
            // 3×1 hücre, 1000 m: kara | su | kara
            return new TerrainMask(1000, 3, 1, new byte[] { 0b101 });
        }

        [Test]
        public void HudState_ClosedLoop_CountsDistinctStops()
        {
            var e = Editor(1_000_000_000, null, out var t);
            e.Click(new Float2(1000, 1000), 50);
            e.Click(new Float2(4000, 1000), 50);
            e.Click(new Float2(2500, 4000), 50);
            e.Click(new Float2(1000, 1000), 50);
            Assert.IsTrue(e.IsClosed);
            Assert.AreEqual(3, HudState.Create(t.Balance, 1, 0, 1, 0, e).DraftStops);
        }

        [Test]
        public void HudState_CopiesValues()
        {
            var e = Editor(1000, null, out var t);
            var h = HudState.Create(t.Balance, 2, 40, 4, 12345, e);
            Assert.AreEqual(1000, h.Balance);
            Assert.AreEqual(2, h.Year);
            Assert.AreEqual(40, h.Day);
            Assert.AreEqual(4, h.Speed);
            Assert.AreEqual(12345, h.DailyRiders);
            Assert.AreEqual(e.Mode, h.Mode);
            Assert.AreEqual(e.Elevation, h.Elevation);
            Assert.IsFalse(h.Drawing);
            Assert.IsNull(h.IssueKey);
        }

        [Test]
        public void HudState_IssueKey_Geography()
        {
            var e = Editor(Treasury.DefaultStartingBalance, ChannelMask(), out var t);
            e.Begin(TransitMode.Tram, Elevation.Surface);
            e.Click(new Float2(500, 500), 0);
            e.Click(new Float2(2500, 500), 0);
            var h = HudState.Create(t.Balance, 1, 0, 1, 0, e);
            Assert.IsTrue(h.Drawing);
            Assert.AreEqual(2, h.DraftStops);
            Assert.AreEqual(TextKeys.For(GeographyIssue.SurfaceCrossesWater), h.IssueKey);
        }

        [Test]
        public void HudState_IssueKey_NotEnoughMoney()
        {
            var e = Editor(1, null, out var t);
            e.Begin(TransitMode.Metro, Elevation.Underground);
            e.Click(new Float2(1000, 1000), 0);
            e.Click(new Float2(4000, 1000), 0);
            var h = HudState.Create(t.Balance, 1, 0, 1, 0, e);
            Assert.Greater(h.DraftCost, h.Balance);
            Assert.AreEqual(TextKeys.For(CommitResult.NotEnoughMoney), h.IssueKey);
        }

        [Test]
        public void HudState_SingleStop_NoIssueOrCost()
        {
            var e = Editor(1, null, out var t);
            e.Begin(TransitMode.Metro, Elevation.Underground);
            e.Click(new Float2(1000, 1000), 0);
            var h = HudState.Create(t.Balance, 1, 0, 1, 0, e);
            Assert.IsTrue(h.Drawing);
            Assert.AreEqual(0, h.DraftCost);
            Assert.IsNull(h.IssueKey);
        }
    }
}
