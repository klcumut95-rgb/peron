using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class SmokeTestTests
    {
        [Test]
        public void SmokeTest_ProducesRiders()
        {
            var report = SmokeTest.Run();
            Assert.AreEqual(1, report.Year);
            Assert.Greater(report.AverageDailyRiders, 0);
        }
    }
}
