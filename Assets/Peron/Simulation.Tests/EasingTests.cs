using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class EasingTests
    {
        [Test]
        public void Easing_Endpoints()
        {
            Assert.AreEqual(0f, Easing.OutCubic(0), 1e-6);
            Assert.AreEqual(1f, Easing.OutCubic(1), 1e-6);
            Assert.AreEqual(0f, Easing.OutBack(0), 1e-6);
            Assert.AreEqual(1f, Easing.OutBack(1), 1e-6);
            Assert.AreEqual(0f, Easing.InOutCubic(0), 1e-6);
            Assert.AreEqual(1f, Easing.InOutCubic(1), 1e-6);
            Assert.AreEqual(0.5f, Easing.InOutCubic(0.5f), 1e-6);
        }

        [Test]
        public void Easing_ClampsInput()
        {
            Assert.AreEqual(0f, Easing.OutCubic(-3), 1e-6);
            Assert.AreEqual(1f, Easing.OutBack(7), 1e-6);
            Assert.AreEqual(0f, Easing.InOutCubic(float.NaN), 1e-6);
        }

        [Test]
        public void OutBack_Overshoots()
        {
            float max = 0;
            for (int i = 0; i <= 100; i++) max = System.Math.Max(max, Easing.OutBack(i / 100f));
            Assert.Greater(max, 1.05f);
        }
    }
}
