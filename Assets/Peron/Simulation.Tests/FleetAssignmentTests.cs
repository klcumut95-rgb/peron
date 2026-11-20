using System;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class FleetAssignmentTests
    {
        TransitNetwork _net;
        Treasury _t;
        StationId _a, _b, _c, _d;

        [SetUp]
        public void SetUp()
        {
            _net = new TransitNetwork();
            _t = new Treasury(100_000_000_000);
            _a = _net.AddStation(new Float2(0, 0));
            _b = _net.AddStation(new Float2(4000, 0));
            _c = _net.AddStation(new Float2(8000, 0));
            _d = _net.AddStation(new Float2(8000, 4000));
        }

        DepotId Depot(StationId s, TransitMode m = TransitMode.Metro)
        {
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.BuildDepot(s, m, _t, out var d));
            return d;
        }

        LineId Metro(params StationId[] stops) => _net.AddLine(TransitMode.Metro, Elevation.Underground, stops, 2);

        [Test]
        public void Fleet_Assign_MovesIdleToLine()
        {
            var line = Metro(_a, _b);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 4, _t);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Assign(d, line, "metro.poyraz", 3));
            Assert.AreEqual(1, _net.Fleet.Idle(d, "metro.poyraz"));
            Assert.AreEqual(3, _net.Fleet.OnLine(d, line, "metro.poyraz"));
            var s = _net.Fleet.Service(line);
            Assert.AreEqual(3, s.Vehicles);
            Assert.AreEqual(3, s.Models["metro.poyraz"]);
            Assert.AreEqual(4, _net.Fleet.Count(d));
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Assign(d, line, "metro.poyraz", -1));
            Assert.AreEqual(2, _net.Fleet.Idle(d, "metro.poyraz"));
            Assert.AreEqual(2, _net.Fleet.Service(line).Vehicles);
        }

        [Test]
        public void Fleet_Assign_WrongModeOrNotPassing_Rejected()
        {
            var tram = _net.AddLine(TransitMode.Tram, Elevation.Surface, new[] { _a, _b }, 2);
            var far = Metro(_c, _d);
            var near = Metro(_a, _b);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 2, _t);
            int v = _net.Version;
            Assert.AreEqual(FleetResult.WrongMode, _net.Fleet.Assign(d, tram, "metro.poyraz", 1));
            Assert.AreEqual(FleetResult.NotServed, _net.Fleet.Assign(d, far, "metro.poyraz", 1));
            Assert.AreEqual(FleetResult.NotIdle, _net.Fleet.Assign(d, near, "metro.poyraz", 3));
            Assert.AreEqual(FleetResult.NotIdle, _net.Fleet.Assign(d, near, "metro.poyraz", -1));
            Assert.AreEqual(FleetResult.InvalidCount, _net.Fleet.Assign(d, near, "metro.poyraz", 0));
            Assert.AreEqual(FleetResult.NotFound, _net.Fleet.Assign(d, new LineId(99), "metro.poyraz", 1));
            Assert.AreEqual(2, _net.Fleet.Idle(d, "metro.poyraz"));
            Assert.AreEqual(v, _net.Version);
            Assert.IsFalse(_net.Fleet.Service(far).Running);
        }

        [Test]
        public void Fleet_Move_BetweenLinesOfSameDepot()
        {
            var m1 = Metro(_a, _b);
            var m2 = Metro(_a, _c);
            var m3 = Metro(_c, _d);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 4, _t);
            _net.Fleet.Assign(d, m1, "metro.poyraz", 4);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Move(d, m1, m2, "metro.poyraz", 2));
            Assert.AreEqual(2, _net.Fleet.Service(m1).Vehicles);
            Assert.AreEqual(2, _net.Fleet.Service(m2).Vehicles);
            Assert.AreEqual(FleetResult.NotServed, _net.Fleet.Move(d, m1, m3, "metro.poyraz", 1));
            Assert.AreEqual(FleetResult.NotIdle, _net.Fleet.Move(d, m1, m2, "metro.poyraz", 3));
            Assert.AreEqual(2, _net.Fleet.Service(m1).Vehicles);
            Assert.AreEqual(0, _net.Fleet.Service(m3).Vehicles);
        }

        [Test]
        public void Fleet_DepotsServing_SameModeAtStops()
        {
            var line = Metro(_a, _b, _c);
            var da = Depot(_a);
            var dc = Depot(_c);
            Depot(_d);
            Depot(_b, TransitMode.Tram);
            CollectionAssert.AreEquivalent(new[] { da, dc }, _net.Fleet.DepotsServing(line));
        }

        [Test]
        public void Service_SpeedIsSlowest_CapacityIsAverage()
        {
            var line = Metro(_a, _b);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 2, _t);
            _net.Fleet.Buy(d, "metro.karayel", 2, _t);
            _net.Fleet.Assign(d, line, "metro.poyraz", 2);
            _net.Fleet.Assign(d, line, "metro.karayel", 2);
            var s = _net.Fleet.Service(line);
            Assert.AreEqual(38, s.SpeedKmh, 1e-9);
            Assert.AreEqual(1850, s.AverageCapacity, 1e-9);
            Assert.AreEqual(4, s.Vehicles);
        }

        [Test]
        public void Service_SlowerModelAdded_RaisesMinHeadway_TargetKept()
        {
            var line = Metro(_a, _b, _c);
            var l = _net.GetLine(line);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 2, _t);
            _net.Fleet.Buy(d, "metro.lodos", 1, _t);
            _net.Fleet.Assign(d, line, "metro.poyraz", 2);
            var before = _net.Fleet.Service(line);
            Assert.AreEqual(TransitNetwork.MinHeadwayMinutes(40, l.LengthMeters, 3, 2), before.MinHeadwayMinutes, 1e-9);
            Assert.AreEqual(Math.Max(2, before.MinHeadwayMinutes), before.HeadwayMinutes, 1e-9);

            _net.Fleet.Assign(d, line, "metro.lodos", 1);
            var after = _net.Fleet.Service(line);
            double expected = TransitNetwork.MinHeadwayMinutes(35, l.LengthMeters, 3, 3);
            Assert.AreEqual(expected, after.MinHeadwayMinutes, 1e-9);
            Assert.Greater(after.MinHeadwayMinutes, before.MinHeadwayMinutes * 2.0 / 3.0);
            Assert.AreEqual(Math.Max(2, expected), after.HeadwayMinutes, 1e-9);
            Assert.AreEqual(2, l.TargetHeadwayMinutes, 1e-9);

            _net.SetHeadway(line, 30);
            Assert.AreEqual(30, _net.Fleet.Service(line).HeadwayMinutes, 1e-9);
        }

        [Test]
        public void Service_NoVehicles_NotRunning()
        {
            var line = Metro(_a, _b);
            var s = _net.Fleet.Service(line);
            Assert.IsFalse(s.Running);
            Assert.AreEqual(0, s.Vehicles);
            Assert.IsTrue(double.IsPositiveInfinity(s.HeadwayMinutes));
        }

        [Test]
        public void Fleet_LineRemoved_VehiclesReturnIdle()
        {
            var line = Metro(_a, _b);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 3, _t);
            _net.Fleet.Assign(d, line, "metro.poyraz", 3);
            long balance = _t.Balance;
            _net.RemoveLine(line);
            Assert.AreEqual(3, _net.Fleet.Idle(d, "metro.poyraz"));
            Assert.AreEqual(3, _net.Fleet.Count(d));
            Assert.AreEqual(balance, _t.Balance);
        }

        [Test]
        public void RemoveUnusedStations_KeepsDepotStation()
        {
            var line = Metro(_a, _b);
            var d = Depot(_a);
            _net.Fleet.Buy(d, "metro.poyraz", 1, _t);
            _net.RemoveLine(line);
            Assert.AreEqual(3, _net.RemoveUnusedStations());
            Assert.IsTrue(_net.HasStation(_a));
            Assert.IsTrue(_net.Fleet.TryGetDepotAt(_a, TransitMode.Metro, out _));
            var e = _net.AddStation(new Float2(0, 5000));
            var again = Metro(_a, e);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Assign(d, again, "metro.poyraz", 1));
        }

        [Test]
        public void SetHeadway_TargetBelowMinimum_Allowed()
        {
            var line = Metro(_a, _c);
            _net.SetHeadway(line, 2);
            Assert.AreEqual(2, _net.GetLine(line).TargetHeadwayMinutes, 1e-9);
            Assert.Throws<ArgumentException>(() => _net.SetHeadway(line, 0));
        }
    }
}
