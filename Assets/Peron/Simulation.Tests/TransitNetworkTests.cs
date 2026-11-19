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
            var id = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b, c }, 4, 6);
            Assert.AreEqual(7000, n.GetLine(id).LengthMeters, 1e-9);
        }

        [Test]
        public void AddLine_TooFewStops_Throws_AndNetworkUnchanged()
        {
            var (n, a, _, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_RepeatedConsecutiveStop_Throws()
        {
            var (n, a, b, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, a, b }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_NonPositiveHeadway_Throws()
        {
            var (n, a, b, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, 0, 1));
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, -5, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_UnknownStationOrZeroVehicles_Throws()
        {
            var (n, a, _, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, new StationId(99) }, 4, 1));
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, new StationId(1) }, 4, 0));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_TramUnderground_Throws()
        {
            var (n, a, b, _) = ThreeStations();
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Tram, Elevation.Underground, new[] { a, b }, 4, 1));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void LinesAt_ReturnsAllLinesThroughStation()
        {
            var (n, a, b, c) = ThreeStations();
            var l1 = n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            var l2 = n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { b, c }, 6, 5);
            CollectionAssert.AreEquivalent(new[] { l1, l2 }, n.LinesAt(b).ToArray());
            CollectionAssert.AreEquivalent(new[] { l1 }, n.LinesAt(a).ToArray());
        }

        [Test]
        public void RemoveLine_IdsNotReused()
        {
            var (n, a, b, _) = ThreeStations();
            var l1 = n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            n.RemoveLine(l1);
            var l2 = n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            Assert.AreNotEqual(l1, l2);
            Assert.AreEqual(1, n.Lines.Count);
        }

        [Test]
        public void AddLine_HeadwayBelowFleetMinimum_Throws()
        {
            // 30 km metro, tek araç: tur = 2 * (45 + 2*0.5) = 92 dk → en kısa sefer aralığı 92 dk
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(30_000, 0));
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 0.25, 1));
            Assert.AreEqual(0, n.Lines.Count);
            Assert.DoesNotThrow(() => n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 92, 1));
        }

        [Test]
        public void SetHeadway_BelowFleetMinimum_Throws()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(30_000, 0));
            var l = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 120, 1);
            Assert.Throws<ArgumentException>(() => n.SetHeadway(l, 0.25));
            Assert.AreEqual(120, n.GetLine(l).HeadwayMinutes);
        }

        [Test]
        public void AddLine_RepeatedNonConsecutiveStop_Throws()
        {
            var (n, a, b, c) = ThreeStations();
            Assert.Throws<ArgumentException>(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b, c, b }, 30, 5));
            Assert.AreEqual(0, n.Lines.Count);
        }

        [Test]
        public void AddLine_ClosedLoop_Allowed()
        {
            var (n, a, b, c) = ThreeStations();
            Assert.DoesNotThrow(() => n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b, c, a }, 30, 5));
        }

        [Test]
        public void SetHeadway_Updates_AndRejectsNonPositive()
        {
            var (n, a, b, _) = ThreeStations();
            var l = n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 3);
            n.SetHeadway(l, 8);
            Assert.AreEqual(8, n.GetLine(l).HeadwayMinutes);
            Assert.Throws<ArgumentException>(() => n.SetHeadway(l, 0));
            Assert.AreEqual(8, n.GetLine(l).HeadwayMinutes);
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
            Assert.AreEqual(40, m.SpeedKmh);
            Assert.AreEqual(1500, m.VehicleCapacity);
            Assert.AreEqual(600_000_000L, m.BuildCostPerKm);
            Assert.AreEqual(150_000_000L, m.StationCost);
            Assert.AreEqual(120_000_000L, m.VehiclePrice);
            Assert.AreEqual(60_000L, m.VehicleOperatingCostPerDay);
        }
    }
}
