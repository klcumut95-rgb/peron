using System;
using System.Linq;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class TransitNetworkTests
    {
        static (TransitNetwork n, StationId a, StationId b, StationId c) ThreeStations()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var c = n.AddStation(new Float2(3000, 4000));
            return (n, a, b, c);
        }

        [Test]
        public void AddLine_ComputesLength()
        {
            var (n, a, b, c) = ThreeStations();
            var id = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b, c }, 4, 6);
            Assert.AreEqual(7000, n.GetLine(id).LengthMeters, 1e-9);
        }

        [Test]
        public void AddLine_TooFewStops_Throws_AndNetworkUnchanged()
        {
            var (n, a, _, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_RepeatedConsecutiveStop_Throws()
        {
            var (n, a, b, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, a, b }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_NonPositiveHeadway_Throws()
        {
            var (n, a, b, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, 0, 1));
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, -5, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_UnknownStation_Throws()
        {
            var (n, a, _, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, new StationId(99) }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_TramUnderground_Throws()
        {
            var (n, a, b, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Underground, new[] { a, b }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void LinesAt_ReturnsAllLinesThroughStation()
        {
            var (n, a, b, c) = ThreeStations();
            var l1 = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            var l2 = TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { b, c }, 6, 5);
            CollectionAssert.AreEquivalent(new[] { l1, l2 }, n.LinesAt(b).ToArray());
            CollectionAssert.AreEquivalent(new[] { l1 }, n.LinesAt(a).ToArray());
        }

        [Test]
        public void RemoveLine_IdsNotReused()
        {
            var (n, a, b, _) = ThreeStations();
            var l1 = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            n.RemoveLine(l1);
            var l2 = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            Assert.AreNotEqual(l1, l2);
            Assert.AreEqual(1, n.Lines.Count);
        }

        [Test]
        public void AddLine_RepeatedNonConsecutiveStop_Throws()
        {
            var (n, a, b, c) = ThreeStations();
            Assert.Throws<ArgumentException>(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b, c, b }, 30, 5));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_ClosedLoop_Allowed()
        {
            var (n, a, b, c) = ThreeStations();
            Assert.DoesNotThrow(() => TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b, c, a }, 30, 5));
        }

        [Test]
        public void SetHeadway_Updates_AndRejectsNonPositive()
        {
            var (n, a, b, _) = ThreeStations();
            var l = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            n.SetHeadway(l, 8);
            Assert.AreEqual(8, n.GetLine(l).TargetHeadwayMinutes);
            Assert.Throws<ArgumentException>(() => n.SetHeadway(l, 0));
            Assert.AreEqual(8, n.GetLine(l).TargetHeadwayMinutes);
        }
    }

    public class ModeCatalogTests
    {
        [Test]
        public void ModeCatalog_HasAllSixModes()
        {
            Assert.AreEqual(6, ModeCatalog.All.Count);
            foreach (TransitMode m in Enum.GetValues(typeof(TransitMode)))
                Assert.AreEqual(m, ModeCatalog.Get(m).Mode);
        }

        [Test]
        public void ModeCatalog_MetroValuesMatchSpec()
        {
            var m = ModeCatalog.Get(TransitMode.Metro);
            Assert.AreEqual(600_000_000L, m.BuildCostPerKm);
            Assert.AreEqual(150_000_000L, m.StationCost);
        }
    }
}
