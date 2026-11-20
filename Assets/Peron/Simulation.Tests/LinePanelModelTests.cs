using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class LinePanelModelTests
    {
        [Test]
        public void StepHeadway_SkipsBelowMin_ClampsAtEnds()
        {
            Assert.AreEqual(4, LinePanelModel.StepHeadway(5, -1, 4), 1e-9);
            Assert.AreEqual(4, LinePanelModel.StepHeadway(4, -1, 4), 1e-9);
            Assert.AreEqual(6, LinePanelModel.StepHeadway(5, +1, 2), 1e-9);
            Assert.AreEqual(30, LinePanelModel.StepHeadway(30, +1, 2), 1e-9);
            Assert.AreEqual(2, LinePanelModel.StepHeadway(2, -1, 0.5), 1e-9);
        }

        [Test]
        public void StepHeadway_CurrentBelowMin_SnapsUpToFirstAllowed()
        {
            Assert.AreEqual(6, LinePanelModel.StepHeadway(5, -1, 5.5), 1e-9);
            Assert.AreEqual(6, LinePanelModel.StepHeadway(5, +1, 5.5), 1e-9);
        }

        [Test]
        public void StepHeadway_OffGridValue_MovesToNeighbourStep()
        {
            Assert.AreEqual(5, LinePanelModel.StepHeadway(5.7, -1, 1), 1e-9);
            Assert.AreEqual(6, LinePanelModel.StepHeadway(5.7, +1, 1), 1e-9);
        }

        [Test]
        public void StepHeadway_MinAboveAllSteps_KeepsCurrent()
        {
            Assert.AreEqual(41, LinePanelModel.StepHeadway(41, -1, 40), 1e-9);
            Assert.AreEqual(41, LinePanelModel.StepHeadway(41, +1, 40), 1e-9);
        }

        [Test]
        public void From_ComputesLengthKmAndLoop()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var c = n.AddStation(new Float2(3000, 4000));
            var straight = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 5, 4);
            var loop = n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, b, c, a }, 15, 6);

            var m = LinePanelModel.From(n.GetLine(straight), n);
            Assert.AreEqual(3.0, m.LengthKm, 1e-6);
            Assert.AreEqual(2, m.StopCount);
            Assert.AreEqual(4, m.Vehicles);
            Assert.AreEqual(5, m.HeadwayMinutes, 1e-9);
            Assert.IsFalse(m.IsLoop);
            Assert.AreEqual(TransitNetwork.MinHeadwayMinutes(TransitMode.Metro, 3000, 2, 4), m.MinHeadway, 1e-9);

            var l = LinePanelModel.From(n.GetLine(loop), n);
            Assert.IsTrue(l.IsLoop);
            Assert.AreEqual(3, l.StopCount);
            Assert.AreEqual(12.0, l.LengthKm, 1e-6);
        }
    }
}
