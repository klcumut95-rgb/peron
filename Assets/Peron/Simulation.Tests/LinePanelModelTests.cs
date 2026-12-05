using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class LinePanelModelTests
    {
        [Test]
        public void LinePanel_StepHeadway_NoMinimum()
        {
            Assert.AreEqual(2, LinePanelModel.StepHeadway(2, -1), 1e-9);
            Assert.AreEqual(3, LinePanelModel.StepHeadway(2, +1), 1e-9);
            Assert.AreEqual(4, LinePanelModel.StepHeadway(5, -1), 1e-9);
            Assert.AreEqual(30, LinePanelModel.StepHeadway(30, +1), 1e-9);
            Assert.AreEqual(5, LinePanelModel.StepHeadway(5.7, -1), 1e-9);
            Assert.AreEqual(6, LinePanelModel.StepHeadway(5.7, +1), 1e-9);
        }

        [Test]
        public void From_ComputesLengthKmAndLoop()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var c = n.AddStation(new Float2(3000, 4000));
            var straight = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 5, 4);
            var loop = TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { a, b, c, a }, 15, 6);

            var m = LinePanelModel.From(n.GetLine(straight), n);
            Assert.AreEqual(3.0, m.LengthKm, 1e-6);
            Assert.AreEqual(2, m.StopCount);
            Assert.AreEqual(4, m.Vehicles);
            Assert.AreEqual(40, m.SpeedKmh, 1e-9);
            Assert.AreEqual(5, m.TargetHeadway, 1e-9);
            Assert.AreEqual(5, m.EffectiveHeadway, 1e-9);
            Assert.IsTrue(m.Running);
            Assert.IsTrue(m.HasServingDepot);
            Assert.IsFalse(m.HeadwayLimitedByFleet);
            Assert.IsFalse(m.IsLoop);

            var l = LinePanelModel.From(n.GetLine(loop), n);
            Assert.IsTrue(l.IsLoop);
            Assert.AreEqual(3, l.StopCount);
            Assert.AreEqual(12.0, l.LengthKm, 1e-6);
        }

        [Test]
        public void From_RiderReport_GivesRidersAndOvercrowded()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var busy = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 5, 4);
            var quiet = TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 10, 2);
            var report = new RiderReport(1500,
                new System.Collections.Generic.Dictionary<LineId, long> { [busy] = 1200, [quiet] = 300 },
                new System.Collections.Generic.HashSet<LineId> { busy });

            var m = LinePanelModel.From(n.GetLine(busy), n, report);
            Assert.AreEqual(1200, m.DailyRiders);
            Assert.IsTrue(m.Overcrowded);
            var q = LinePanelModel.From(n.GetLine(quiet), n, report);
            Assert.AreEqual(300, q.DailyRiders);
            Assert.IsFalse(q.Overcrowded);
            var none = LinePanelModel.From(n.GetLine(busy), n);
            Assert.AreEqual(0, none.DailyRiders);
            Assert.IsFalse(none.Overcrowded);
        }

        [Test]
        public void LinePanel_NoVehicles_ShowsCandidatesAndNotRunning()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var c = n.AddStation(new Float2(3000, 4000));
            var id = n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, b, c, a }, 2);
            var m = LinePanelModel.From(n.GetLine(id), n);
            Assert.IsFalse(m.Running);
            Assert.AreEqual(0, m.Vehicles);
            Assert.IsFalse(m.HasServingDepot);
            Assert.IsFalse(m.HeadwayLimitedByFleet);
            Assert.IsTrue(double.IsPositiveInfinity(m.EffectiveHeadway));
            CollectionAssert.AreEqual(new[] { a, b, c }, m.DepotCandidates);
            Assert.AreEqual(0, m.Models.Count);

            // Başka türün deposu bu hattı servis etmez.
            n.Fleet.BuildDepot(a, TransitMode.Metro, new Treasury(1_000_000_000), out _);
            Assert.IsFalse(LinePanelModel.From(n.GetLine(id), n).HasServingDepot);
            n.Fleet.BuildDepot(b, TransitMode.Tram, new Treasury(1_000_000_000), out _);
            Assert.IsTrue(LinePanelModel.From(n.GetLine(id), n).HasServingDepot);
        }

        [Test]
        public void LinePanel_FleetLimited_FlagsIt()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(6000, 0));
            var id = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            TestFleet.Equip(n, id, 1);
            var m = LinePanelModel.From(n.GetLine(id), n);
            Assert.IsTrue(m.HeadwayLimitedByFleet);
            Assert.AreEqual(2, m.TargetHeadway, 1e-9);
            Assert.AreEqual(n.Fleet.Service(id).HeadwayMinutes, m.EffectiveHeadway, 1e-9);
            Assert.Greater(m.EffectiveHeadway, 2);
        }

        [Test]
        public void LinePanel_Models_InTierOrder()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var id = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            TestFleet.Equip(n, id, 1, "metro.karayel");
            TestFleet.Equip(n, id, 2, "metro.poyraz");
            var m = LinePanelModel.From(n.GetLine(id), n);
            CollectionAssert.AreEqual(new[] { ("metro.poyraz", 2), ("metro.karayel", 1) }, m.Models.ToArray());
            Assert.AreEqual(38, m.SpeedKmh, 1e-9);
        }

        [Test]
        public void LinePanel_DailyCapacity_FromFleet()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var id = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 10);
            Assert.AreEqual(0, LinePanelModel.From(n.GetLine(id), n).DailyCapacity);
            TestFleet.Equip(n, id, 4);
            // 18 sa × 60 / 10 dk × 1500 × 2 yön
            Assert.AreEqual(18 * 60 / 10 * 1500 * 2, LinePanelModel.From(n.GetLine(id), n).DailyCapacity);
        }

        [Test]
        public void LinePanel_Refund()
        {
            var n = new TransitNetwork();
            var t = new Treasury(100_000_000_000);
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            Assert.IsTrue(Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2, out var id));
            Assert.AreEqual(n.GetLine(id).PaidCost * 70 / 100, LinePanelModel.From(n.GetLine(id), n).Refund);
        }
    }
}
