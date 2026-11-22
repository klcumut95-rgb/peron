using System.Linq;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class FleetTests
    {
        TransitNetwork _net;
        Treasury _t;
        StationId _s;

        [SetUp]
        public void SetUp()
        {
            _net = new TransitNetwork();
            _t = new Treasury(10_000_000_000);
            _s = _net.AddStation(new Float2(0, 0));
        }

        DepotId MetroDepot()
        {
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.BuildDepot(_s, TransitMode.Metro, _t, out var d));
            return d;
        }

        [Test]
        public void Fleet_BuildDepot_ChargesAndRegisters()
        {
            var d = MetroDepot();
            Assert.AreEqual(10_000_000_000 - 180_000_000, _t.Balance);
            Assert.IsTrue(_net.Fleet.TryGetDepotAt(_s, TransitMode.Metro, out var depot));
            Assert.AreEqual(d, depot.Id);
            Assert.AreEqual(1, depot.Level);
            Assert.AreEqual(20, depot.Capacity);
            long before = _t.Balance;
            Assert.AreEqual(FleetResult.AlreadyExists, _net.Fleet.BuildDepot(_s, TransitMode.Metro, _t, out _));
            Assert.AreEqual(before, _t.Balance);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.BuildDepot(_s, TransitMode.Tram, _t, out _));
            Assert.AreEqual(2, _net.Fleet.Depots.Count);
        }

        [Test]
        public void Fleet_BuildDepot_UnknownStation_NotFound()
        {
            Assert.AreEqual(FleetResult.NotFound, _net.Fleet.BuildDepot(new StationId(99), TransitMode.Metro, _t, out _));
            Assert.AreEqual(10_000_000_000, _t.Balance);
        }

        [Test]
        public void Fleet_Buy_AddsIdle_AndCharges()
        {
            var d = MetroDepot();
            long before = _t.Balance;
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Buy(d, "metro.poyraz", 3, _t));
            Assert.AreEqual(3, _net.Fleet.Idle(d, "metro.poyraz"));
            Assert.AreEqual(3, _net.Fleet.Count(d));
            Assert.AreEqual(before - 360_000_000, _t.Balance);
            Assert.AreEqual(FleetResult.WrongMode, _net.Fleet.Buy(d, "tram.kumru", 1, _t));
            Assert.AreEqual(FleetResult.InvalidCount, _net.Fleet.Buy(d, "metro.poyraz", 0, _t));
            Assert.AreEqual(FleetResult.NotFound, _net.Fleet.Buy(d, "yok", 1, _t));
            Assert.AreEqual(FleetResult.NotFound, _net.Fleet.Buy(new DepotId(9), "metro.poyraz", 1, _t));
            Assert.AreEqual(3, _net.Fleet.Count(d));
        }

        [Test]
        public void Fleet_Buy_DepotFull_NoChange()
        {
            var d = MetroDepot();
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Buy(d, "metro.lodos", 20, _t));
            long before = _t.Balance;
            Assert.AreEqual(FleetResult.DepotFull, _net.Fleet.Buy(d, "metro.lodos", 1, _t));
            Assert.AreEqual(before, _t.Balance);
            Assert.AreEqual(20, _net.Fleet.Count(d));
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.UpgradeDepot(d, _t));
            Assert.AreEqual(before - 90_000_000, _t.Balance);
            Assert.AreEqual(30, _net.Fleet.GetDepot(d).Capacity);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Buy(d, "metro.lodos", 10, _t));
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.UpgradeDepot(d, _t));
            Assert.AreEqual(FleetResult.MaxLevel, _net.Fleet.UpgradeDepot(d, _t));
        }

        [Test]
        public void Fleet_Buy_NotEnoughMoney_NoChange()
        {
            var d = MetroDepot();
            var poor = new Treasury(100_000_000);
            Assert.AreEqual(FleetResult.NotEnoughMoney, _net.Fleet.Buy(d, "metro.poyraz", 1, poor));
            Assert.AreEqual(0, _net.Fleet.Count(d));
            Assert.AreEqual(100_000_000, poor.Balance);
            Assert.AreEqual(FleetResult.NotEnoughMoney, _net.Fleet.BuildDepot(_s, TransitMode.CommuterRail, poor, out _));
            Assert.AreEqual(1, _net.Fleet.Depots.Count);
        }

        [Test]
        public void Fleet_Sell_RefundsHalf()
        {
            var d = MetroDepot();
            _net.Fleet.Buy(d, "metro.poyraz", 2, _t);
            long before = _t.Balance;
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Sell(d, "metro.poyraz", 1, _t));
            Assert.AreEqual(before + 60_000_000, _t.Balance);
            Assert.AreEqual(1, _net.Fleet.Idle(d, "metro.poyraz"));
            Assert.AreEqual(FleetResult.NotIdle, _net.Fleet.Sell(d, "metro.poyraz", 2, _t));
            Assert.AreEqual(1, _net.Fleet.Idle(d, "metro.poyraz"));
        }

        [Test]
        public void Fleet_RemoveDepot_OnlyWhenEmpty()
        {
            var d = MetroDepot();
            _net.Fleet.Buy(d, "metro.poyraz", 1, _t);
            Assert.AreEqual(FleetResult.NotEmpty, _net.Fleet.RemoveDepot(d, _t));
            _net.Fleet.Sell(d, "metro.poyraz", 1, _t);
            long before = _t.Balance;
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.RemoveDepot(d, _t));
            Assert.AreEqual(before + 90_000_000, _t.Balance);
            Assert.AreEqual(0, _net.Fleet.Depots.Count);
            Assert.IsFalse(_net.Fleet.TryGetDepotAt(_s, TransitMode.Metro, out _));
        }

        [Test]
        public void Fleet_DailyCost_IncludesIdleAndUpkeep()
        {
            var d = MetroDepot();
            _net.Fleet.Buy(d, "metro.poyraz", 2, _t);
            Assert.AreEqual(2 * 60_000 + 30_000, _net.Fleet.DailyCost());
            _net.Fleet.UpgradeDepot(d, _t);
            Assert.AreEqual(2 * 60_000 + 2 * 30_000, _net.Fleet.DailyCost());
        }

        [Test]
        public void Fleet_Change_BumpsNetworkVersion()
        {
            var d = MetroDepot();
            int v = _net.Version;
            _net.Fleet.Buy(d, "metro.poyraz", 1, _t);
            Assert.Greater(_net.Version, v);
            v = _net.Version;
            _net.Fleet.Buy(d, "tram.kumru", 1, _t);
            Assert.AreEqual(v, _net.Version);
        }

        [Test]
        public void Fleet_RemoveDepot_LastAtLinelessStation_RemovesStation()
        {
            var d = MetroDepot();
            Assert.IsTrue(_net.HasStation(_s));
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.RemoveDepot(d, _t));
            Assert.IsFalse(_net.HasStation(_s), "depo kalkınca hatsız durak görünmez kalmamalı");
        }
            [Test]
        public void Fleet_InheritedVehicle_SellRefundsZero_PlayerBoughtStillHalf()
        {
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.GrantDepot(_s, TransitMode.Metro, out var d));
            Assert.IsTrue(_net.Fleet.GetDepot(d).Inherited);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.GrantVehicles(d, "metro.poyraz", 2));
            Assert.AreEqual(10_000_000_000, _t.Balance, "devralma bedava");
            Assert.AreEqual(2, _net.Fleet.Inherited(d, "metro.poyraz"));
            _net.Fleet.Buy(d, "metro.poyraz", 1, _t);
            long before = _t.Balance;
            // önce oyuncunun aldığı satılır (yarı iade), sonra devralınanlar (0)
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Sell(d, "metro.poyraz", 1, _t));
            Assert.AreEqual(before + 60_000_000, _t.Balance);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.Sell(d, "metro.poyraz", 2, _t));
            Assert.AreEqual(before + 60_000_000, _t.Balance);
            Assert.AreEqual(0, _net.Fleet.Inherited(d, "metro.poyraz"));
            Assert.AreEqual(0, _net.Fleet.Count(d));
        }

        [Test]
        public void Fleet_InheritedVehicle_SellRefundPreview()
        {
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.GrantDepot(_s, TransitMode.Metro, out var d));
            _net.Fleet.GrantVehicles(d, "metro.poyraz", 1);
            Assert.AreEqual(0, _net.Fleet.SellRefund(d, "metro.poyraz", 1));
            _net.Fleet.Buy(d, "metro.poyraz", 1, _t);
            Assert.AreEqual(60_000_000, _net.Fleet.SellRefund(d, "metro.poyraz", 2));
        }

        [Test]
        public void Fleet_InheritedDepot_RemoveRefundsZero()
        {
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.GrantDepot(_s, TransitMode.Metro, out var d));
            Assert.AreEqual(FleetResult.AlreadyExists, _net.Fleet.GrantDepot(_s, TransitMode.Metro, out _));
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.GrantUpgrade(d));
            Assert.AreEqual(2, _net.Fleet.GetDepot(d).Level);
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.RemoveDepot(d, _t));
            Assert.AreEqual(10_000_000_000, _t.Balance);
        }

        [Test]
        public void Fleet_GrantVehicles_RespectsCapacity()
        {
            Assert.AreEqual(FleetResult.Ok, _net.Fleet.GrantDepot(_s, TransitMode.Metro, out var d));
            Assert.AreEqual(FleetResult.DepotFull, _net.Fleet.GrantVehicles(d, "metro.poyraz", 21));
            Assert.AreEqual(FleetResult.WrongMode, _net.Fleet.GrantVehicles(d, "tram.kumru", 1));
            Assert.AreEqual(0, _net.Fleet.Count(d));
        }
    }
}
