using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class DayCycleTests
    {
        static void AssertSame(DayLook a, DayLook b, string what, float tol = 1e-4f)
        {
            Assert.AreEqual(a.SunIntensity, b.SunIntensity, tol, what);
            Assert.AreEqual(a.SunPitch, b.SunPitch, tol, what);
            Assert.AreEqual(a.FillIntensity, b.FillIntensity, tol, what);
            Assert.AreEqual(a.Night, b.Night, tol, what);
            foreach (var (x, y) in new[] { (a.SunColor, b.SunColor), (a.Sky, b.Sky), (a.AmbientSky, b.AmbientSky),
                         (a.AmbientEquator, b.AmbientEquator), (a.AmbientGround, b.AmbientGround), (a.FillColor, b.FillColor) })
                for (int c = 0; c < 4; c++) Assert.AreEqual(x[c], y[c], tol, what);
        }

        [Test]
        public void Cycle_IsContinuousAcrossMidnightOfTheLoop()
        {
            AssertSame(DayCycle.Evaluate(0), DayCycle.Evaluate(0.99999), "0 ve 1");
            AssertSame(DayCycle.Evaluate(1.25), DayCycle.Evaluate(0.25), "sarma");
        }

        [Test]
        public void Day_IsTodaysNoonLook()
        {
            foreach (var f in new[] { 0.0, 0.1, DayCycle.NoonFraction, 0.45, 0.97 })
                AssertSame(DayCycle.Noon, DayCycle.Evaluate(f), "gündüz " + f);
            Assert.AreEqual(0.95f, DayCycle.Noon.SunIntensity);
            Assert.AreEqual(50f, DayCycle.Noon.SunPitch);
        }

        [Test]
        public void Night_CoversAQuarterOfTheDay()
        {
            Assert.AreEqual(0.25f, DayCycle.NightEnd - DayCycle.NightStart, 1e-6);
            for (double f = DayCycle.NightStart; f <= DayCycle.NightEnd; f += 0.01)
                Assert.AreEqual(1f, DayCycle.Evaluate(f).Night, 1e-4, "gece " + f);
            Assert.Less(DayCycle.Evaluate(0.72).SunIntensity, 0.1f);
        }

        [Test]
        public void Transitions_AreSmooth_AndFinite()
        {
            var prev = DayCycle.Evaluate(0);
            for (int i = 1; i <= 2000; i++)
            {
                var l = DayCycle.Evaluate(i / 2000.0);
                Assert.IsFalse(float.IsNaN(l.SunIntensity) || float.IsNaN(l.Sky.r) || float.IsNaN(l.Night));
                Assert.Less(Mathf.Abs(l.Night - prev.Night), 0.05f, "ani gece sıçraması " + i);
                Assert.Less(Mathf.Abs(l.SunIntensity - prev.SunIntensity), 0.05f, "ani ışık sıçraması " + i);
                Assert.That(l.Night, Is.InRange(0f, 1f));
                prev = l;
            }
            AssertSame(DayCycle.Noon, DayCycle.Evaluate(double.NaN), "NaN");
        }

        [Test]
        public void Dusk_IsWarm_DawnLeadsBackToNoon()
        {
            var dusk = DayCycle.Evaluate(0.55);
            Assert.Greater(dusk.SunColor.r - dusk.SunColor.b, 0.4f, "akşam turuncu");
            Assert.Less(dusk.SunPitch, 20f);
            var dawn = DayCycle.Evaluate(0.90);
            Assert.That(dawn.Night, Is.InRange(0.2f, 0.5f));
        }

        [Test]
        public void Clock_DayFraction_AdvancesWithTime_AndHoldsWhenPaused()
        {
            var c = new SimulationClock(60);
            Assert.AreEqual(0, c.DayFraction);
            c.Tick(15);
            Assert.AreEqual(0.25, c.DayFraction, 1e-9);
            c.Speed = 0;
            c.Tick(30);
            Assert.AreEqual(0.25, c.DayFraction, 1e-9);
            c.Speed = 4;
            Assert.AreEqual(1, c.Tick(15));   // 0,25 + 1,0 gün
            Assert.AreEqual(0.25, c.DayFraction, 1e-9);
        }

        [Test]
        public void Clock_SetDayFraction_RestoresAndRejectsBadValues()
        {
            var c = new SimulationClock(60);
            c.SetDayFraction(0.7);
            Assert.AreEqual(0.7, c.DayFraction, 1e-9);
            c.SetDayFraction(double.NaN);
            Assert.AreEqual(0, c.DayFraction);
            c.SetDayFraction(1.5);
            Assert.AreEqual(0, c.DayFraction);
        }

        [Test]
        public void NightSmoke_RunsInGameScene() => Assert.IsTrue(Boot.IsSceneSmoke("night"));

        [Test]
        public void Settings_DayNight_DefaultsOn_AndPersists()
        {
            var store = new MemorySettingsStore();
            var s = new GameSettings();
            s.Load(store);
            Assert.IsTrue(s.DayNight);
            s.DayNight = false;
            s.Save(store);
            var t = new GameSettings();
            t.Load(store);
            Assert.IsFalse(t.DayNight);
        }
    }
}
