using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class CountUpTests
    {
        [Test]
        public void CountUp_EndpointsAndMonotonic()
        {
            Assert.AreEqual(0, CountUp.Value(0, 1000, 0));
            Assert.AreEqual(1000, CountUp.Value(0, 1000, 0.9f));
            Assert.AreEqual(1000, CountUp.Value(0, 1000, 5));
            long prev = 0;
            for (float t = 0; t <= 0.9f; t += 0.01f)
            {
                long v = CountUp.Value(0, 1000, t);
                Assert.GreaterOrEqual(v, prev);
                prev = v;
            }
        }

        [Test]
        public void CountUp_BadElapsed_ReturnsFrom()
        {
            Assert.AreEqual(7, CountUp.Value(7, 1000, float.NaN));
            Assert.AreEqual(7, CountUp.Value(7, 1000, -1));
        }

        [Test]
        public void CountUp_NegativeAndHugeTargets()
        {
            Assert.AreEqual(-5_000_000_000, CountUp.Value(0, -5_000_000_000, 1));
            Assert.AreEqual(long.MaxValue / 2, CountUp.Value(0, long.MaxValue / 2, 1));
            long mid = CountUp.Value(0, -1000, 0.45f);
            Assert.That(mid, Is.InRange(-1000L, 0L));
        }
    }
}
