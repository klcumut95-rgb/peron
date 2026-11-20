using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class GameSettingsTests
    {
        [Test]
        public void Settings_Defaults()
        {
            var s = new GameSettings();
            Assert.AreEqual("tr", s.Language);
            Assert.AreEqual(1f, s.UiScale);
            Assert.IsTrue(s.Fullscreen);
        }

        [Test]
        public void Settings_RoundTripAndClamp()
        {
            var store = new MemorySettingsStore();
            var s = new GameSettings { Language = "en", UiScale = 1.1f, Fullscreen = false };
            s.Save(store);
            var t = new GameSettings();
            t.Load(store);
            Assert.AreEqual("en", t.Language);
            Assert.AreEqual(1.1f, t.UiScale, 1e-6);
            Assert.IsFalse(t.Fullscreen);

            t.UiScale = 3;
            Assert.AreEqual(GameSettings.MaxUiScale, t.UiScale);
            t.UiScale = 0.1f;
            Assert.AreEqual(GameSettings.MinUiScale, t.UiScale);
            t.UiScale = float.NaN;
            Assert.AreEqual(1f, t.UiScale);
            t.Language = "de";
            Assert.AreEqual("tr", t.Language);
        }

        [Test]
        public void Settings_LoadCorruptValues_Sanitized()
        {
            var store = new MemorySettingsStore();
            store.SetString(GameSettings.LanguageKey, "xx");
            store.SetFloat(GameSettings.UiScaleKey, float.PositiveInfinity);
            store.SetInt(GameSettings.FullscreenKey, 7);
            var s = new GameSettings();
            s.Load(store);
            Assert.AreEqual("tr", s.Language);
            Assert.AreEqual(1f, s.UiScale);
            Assert.IsTrue(s.Fullscreen);
        }

        [Test]
        public void Settings_LanguageChange_RaisesChanged()
        {
            var s = new GameSettings();
            int n = 0;
            s.Changed += () => n++;
            s.Language = "tr";            // aynı değer: olay yok
            Assert.AreEqual(0, n);
            s.Language = "en";
            Assert.AreEqual(1, n);
            s.UiScale = 1.2f;
            s.Fullscreen = false;
            Assert.AreEqual(3, n);
        }
    }
}
