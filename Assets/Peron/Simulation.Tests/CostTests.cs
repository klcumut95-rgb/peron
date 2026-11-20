using System;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class CostTests
    {
        [Test]
        public void LineCost_MetroUnderground()
        {
            long cost = CostCalculator.LineCost(TransitMode.Metro, Elevation.Underground, 10_000, 5);
            Assert.AreEqual(16_875_000_000L, cost);
        }

        [Test]
        public void LineCost_TramSurface()
        {
            long cost = CostCalculator.LineCost(TransitMode.Tram, Elevation.Surface, 2_000, 3);
            Assert.AreEqual(360_000_000L, cost);
        }

        [Test]
        public void Cost_LineCostExcludesVehicles()
        {
            var s = ModeCatalog.Get(TransitMode.Metro);
            long expected = (long)((s.BuildCostPerKm * 3.0 + s.StationCost * 2.0) * 1.6);
            Assert.AreEqual(expected, CostCalculator.LineCost(TransitMode.Metro, Elevation.Viaduct, 3000, 2));
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var t = new Treasury(Treasury.DefaultStartingBalance);
            Assert.IsTrue(Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Viaduct, new[] { a, b }, 2, out var id));
            Assert.AreEqual(Treasury.DefaultStartingBalance - expected, t.Balance);
            Assert.IsFalse(n.Fleet.Service(id).Running);
            Assert.AreEqual(0, CostCalculator.DailyOperatingCost(n));
        }

        [Test]
        public void ElevationMultipliers()
        {
            Assert.AreEqual(1.0, CostCalculator.ElevationMultiplier(Elevation.Surface));
            Assert.AreEqual(1.6, CostCalculator.ElevationMultiplier(Elevation.Viaduct));
            Assert.AreEqual(2.5, CostCalculator.ElevationMultiplier(Elevation.Underground));
        }

        [Test]
        public void Build_InsufficientFunds_NoChange()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(5000, 0));
            var t = new Treasury(1_000);
            bool ok = Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, out _);
            Assert.IsFalse(ok);
            Assert.AreEqual(0, n.Lines.Count);
            Assert.AreEqual(1_000, t.Balance);
        }

        [Test]
        public void Build_Success_DeductsCost()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(2000, 0));
            var t = new Treasury(Treasury.DefaultStartingBalance);
            bool ok = Construction.TryBuildLine(n, t, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 6, out var id);
            Assert.IsTrue(ok);
            long expected = CostCalculator.LineCost(TransitMode.Tram, Elevation.Surface, 2000, 2);
            Assert.AreEqual(Treasury.DefaultStartingBalance - expected, t.Balance);
            Assert.AreEqual(2000, n.GetLine(id).LengthMeters, 1e-9);
        }

        [Test]
        public void Build_InvalidLine_Throws_AndNoCharge()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var t = new Treasury(Treasury.DefaultStartingBalance);
            Assert.Throws<ArgumentException>(() =>
                Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Surface, new[] { a }, 4, out _));
            Assert.AreEqual(Treasury.DefaultStartingBalance, t.Balance);
        }

        [Test]
        public void DailyOperatingCost_SumsVehiclesAndDepotUpkeep()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(1000, 0));
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 4);
            TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 6, 2);
            // 4×60 000 + 2×15 000 araç + metro deposu 30 000 + tramvay deposu 7 500
            Assert.AreEqual(307_500L, CostCalculator.DailyOperatingCost(n));
        }

        [Test]
        public void Treasury_TrySpend_And_NegativeAmountThrows()
        {
            var t = new Treasury(100);
            Assert.IsFalse(t.TrySpend(101));
            Assert.AreEqual(100, t.Balance);
            Assert.IsTrue(t.TrySpend(100));
            Assert.AreEqual(0, t.Balance);
            t.Earn(50);
            Assert.AreEqual(50, t.Balance);
            Assert.Throws<ArgumentOutOfRangeException>(() => t.TrySpend(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => t.Earn(-1));
        }
    }
}
