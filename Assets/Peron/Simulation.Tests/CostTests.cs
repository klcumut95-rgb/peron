using System;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class CostTests
    {
        [Test]
        public void LineCost_MetroUnderground()
        {
            long cost = CostCalculator.LineCost(TransitMode.Metro, Elevation.Underground, 10_000, 5, 4);
            Assert.AreEqual(17_355_000_000L, cost);
        }

        [Test]
        public void LineCost_TramSurface()
        {
            long cost = CostCalculator.LineCost(TransitMode.Tram, Elevation.Surface, 2_000, 3, 2);
            Assert.AreEqual(440_000_000L, cost);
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
            bool ok = Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, 2, out _);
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
            bool ok = Construction.TryBuildLine(n, t, TransitMode.Tram, Elevation.Surface, new[] { a, b }, 6, 1, out var id);
            Assert.IsTrue(ok);
            long expected = CostCalculator.LineCost(TransitMode.Tram, Elevation.Surface, 2000, 2, 1);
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
                Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Surface, new[] { a }, 4, 1, out _));
            Assert.AreEqual(Treasury.DefaultStartingBalance, t.Balance);
        }

        [Test]
        public void DailyOperatingCost_SumsVehicles()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(1000, 0));
            n.AddLine(TransitMode.Metro, Elevation.Surface, new[] { a, b }, 4, 4);
            n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, b }, 6, 2);
            Assert.AreEqual(270_000L, CostCalculator.DailyOperatingCost(n));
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
