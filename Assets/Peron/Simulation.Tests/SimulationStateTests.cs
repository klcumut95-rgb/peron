using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class SimulationStateTests
    {
        [Test]
        public void Clock_AccumulatesPartialDays()
        {
            var c = new SimulationClock(60) { Speed = 1 };
            Assert.AreEqual(0, c.Tick(30));
            Assert.AreEqual(1, c.Tick(30));
            c.Speed = 4;
            Assert.AreEqual(2, c.Tick(30));
        }

        [Test]
        public void Clock_Paused_NoDays()
        {
            var c = new SimulationClock(60) { Speed = 0 };
            Assert.AreEqual(0, c.Tick(1000));
            c.Speed = 1;
            Assert.AreEqual(0, c.Tick(59));   // duraklatmadaki süre birikmemeli
        }

        [Test]
        public void Clock_InvalidSpeed_Throws()
        {
            var c = new SimulationClock();
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Speed = 3);
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Speed = -1);
        }

        static SimulationState OneLineState(out TransitNetwork n, out Treasury t)
        {
            var g = TestCities.Uniform(1000, 1);
            var (net, a, b) = TestCities.TwoStations();
            n = net;
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b }, 4, 2);
            t = new Treasury(Treasury.DefaultStartingBalance);
            return new SimulationState(g, n, t);
        }

        [Test]
        public void YearEnds_After365Days_WithTotals()
        {
            var s = OneLineState(out var n, out var t);
            var reports = new List<YearReport>();
            s.YearEnded += reports.Add;

            for (int i = 0; i < 364; i++) s.AdvanceDay();
            Assert.AreEqual(0, reports.Count);
            s.AdvanceDay();

            Assert.AreEqual(1, reports.Count);
            long riders = s.LastRiders.TotalDailyRiders;
            Assert.Greater(riders, 0);
            var r = reports[0];
            Assert.AreEqual(1, r.Year);
            Assert.AreEqual(365 * riders * SimulationState.FarePerTrip, r.Revenue);
            Assert.AreEqual(365 * CostCalculator.DailyOperatingCost(n), r.Expenses);
            Assert.AreEqual(riders, r.AverageDailyRiders);
            Assert.AreEqual(t.Balance, r.EndBalance);
            Assert.AreEqual(Treasury.DefaultStartingBalance + r.Revenue - r.Expenses, t.Balance);
            Assert.AreEqual(2, s.Year);
            Assert.AreEqual(0, s.Day);
        }

        [Test]
        public void NetworkChange_RecomputedAutomatically()
        {
            var s = OneLineState(out var n, out _);
            s.AdvanceDay();
            long before = s.LastRiders.TotalDailyRiders;
            var c = n.AddStation(new Float2(1250, 2250));
            var b = new StationId(1);
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { b, c }, 4, 2);
            s.AdvanceDay();   // MarkNetworkDirty çağrılmadan da yeni hat görülmeli
            Assert.AreNotEqual(before, s.LastRiders.TotalDailyRiders);
        }

        [Test]
        public void RemovedLine_StopsEarning()
        {
            var s = OneLineState(out var n, out _);
            s.AdvanceDay();
            Assert.Greater(s.LastRiders.TotalDailyRiders, 0);
            foreach (var l in new System.Collections.Generic.List<Line>(n.Lines)) n.RemoveLine(l.Id);
            s.AdvanceDay();
            Assert.AreEqual(0, s.LastRiders.TotalDailyRiders);
        }

        [Test]
        public void Deterministic_SameInputsSameReport()
        {
            YearReport Run()
            {
                var s = OneLineState(out _, out _);
                YearReport rep = null;
                s.YearEnded += r => rep = r;
                for (int i = 0; i < 365; i++) s.AdvanceDay();
                return rep;
            }
            Assert.AreEqual(Run(), Run());
        }
    }
}
