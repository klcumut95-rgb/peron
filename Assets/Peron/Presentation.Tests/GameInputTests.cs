using NUnit.Framework;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class GameInputTests
    {
        [Test]
        public void ScrollNotch_IsOneZoomStep()
        {
            // Input System 1.20: varsayılan tekerlek çentiği = ±1
            Assert.AreEqual(1f, GameInput.ScrollToZoomSteps(1f), 1e-6);
            Assert.AreEqual(-1f, GameInput.ScrollToZoomSteps(-1f), 1e-6);
            Assert.AreEqual(GameInput.MaxZoomStepsPerFrame, GameInput.ScrollToZoomSteps(120f), 1e-6);
            Assert.AreEqual(0f, GameInput.ScrollToZoomSteps(float.NaN), 1e-6);
        }

        [Test]
        public void DoubleClick_NeedsSameSpot()
        {
            Assert.IsTrue(GameInput.IsDoubleClick(0.2f, new Vector2(100, 100), new Vector2(103, 98)));
            Assert.IsFalse(GameInput.IsDoubleClick(0.2f, new Vector2(100, 100), new Vector2(300, 100)));
            Assert.IsFalse(GameInput.IsDoubleClick(0.5f, new Vector2(100, 100), new Vector2(100, 100)));
        }
    }
}
