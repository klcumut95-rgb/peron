using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class ReportQueueTests
    {
        static YearReport R(int year) => new YearReport(year, 100, 50, 1000, 5000);

        [Test]
        public void ReportQueue_TwoReports_ShowsOneAtATime()
        {
            var q = new ReportQueue(new SimulationClock());
            q.Enqueue(R(1));
            q.Enqueue(R(2));
            Assert.AreEqual(1, q.Current.Year);
            q.Close();
            Assert.AreEqual(2, q.Current.Year);
            q.Close();
            Assert.IsNull(q.Current);
        }

        [Test]
        public void ReportQueue_Close_RestoresPreviousSpeed()
        {
            var clock = new SimulationClock { Speed = 4 };
            var q = new ReportQueue(clock);
            q.Enqueue(R(1));
            Assert.AreEqual(0, clock.Speed);
            q.Enqueue(R(2));
            q.Close();
            Assert.AreEqual(0, clock.Speed);              // ikinci rapor hâlâ açık
            q.Close();
            Assert.AreEqual(4, clock.Speed);
        }

        [Test]
        public void ReportQueue_PausedBefore_StaysPaused()
        {
            var clock = new SimulationClock { Speed = 0 };
            var q = new ReportQueue(clock);
            q.Enqueue(R(1));
            q.Close();
            Assert.AreEqual(0, clock.Speed);
        }

        [Test]
        public void ReportQueue_HistoryKeepsTen()
        {
            var q = new ReportQueue(new SimulationClock());
            for (int y = 1; y <= 12; y++) { q.Enqueue(R(y)); q.Close(); }
            Assert.AreEqual(10, q.History.Count);
            Assert.AreEqual(3, q.History[0].Year);
            Assert.AreEqual(12, q.History[9].Year);
        }

        [Test]
        public void ReportQueue_CloseWhenEmpty_NoOp()
        {
            var clock = new SimulationClock { Speed = 2 };
            var q = new ReportQueue(clock);
            Assert.DoesNotThrow(() => q.Close());
            Assert.AreEqual(2, clock.Speed);
        }
    }
}
