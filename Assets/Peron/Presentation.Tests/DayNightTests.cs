using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class DayNightTests
    {
        GameObject _go;
        WorldStyle _style;
        SimulationClock _clock;
        GameSettings _settings;
        DayNight _dn;

        [SetUp]
        public void SetUp()
        {
            _style = WorldStyle.Apply(null);
            _go = new GameObject("dn");
            _clock = new SimulationClock(60);
            _settings = new GameSettings();
            _dn = _go.AddComponent<DayNight>();
            _dn.Init(_clock, _style, _settings);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_style.gameObject);
            Materials.SetNight(0f);
            if (AudioDirector.Current != null) Object.DestroyImmediate(AudioDirector.Current.gameObject);
        }

        [Test]
        public void Noon_MatchesTodaysScene()
        {
            Assert.AreEqual(0.95f, _style.Sun.intensity, 1e-4);
            Assert.AreEqual(Palette.Sky, DayCycle.Noon.Sky);
            Assert.AreEqual(Palette.Sky, RenderSettings.fogColor);
            Assert.AreEqual(0f, Materials.Night);
        }

        [Test]
        public void Night_DimsSun_AndLightsBuildingsAndLines()
        {
            var windows = Materials.Windows(Palette.Building);
            var line = Materials.Glow(new Color(0.9f, 0.2f, 0.2f));
            var ground = Materials.Lit(new Color(0.9f, 0.2f, 0.2f));
            Assert.AreEqual(0f, Materials.EmissionOf(windows).maxColorComponent, 1e-4, "gündüz sönük");
            _clock.Tick(0.72 * 60);
            _dn.Step();
            Assert.AreEqual(1f, _dn.Look.Night, 1e-4);
            Assert.Less(_style.Sun.intensity, 0.1f);
            Assert.Greater(Materials.EmissionOf(windows).maxColorComponent, 0.3f, "pencereler yanar");
            Assert.Greater(Materials.EmissionOf(line).r, 0.8f, "hat kendi renginde");
            Assert.AreEqual(0f, Materials.EmissionOf(ground).maxColorComponent, 1e-4, "aynı renkli zemin parlamaz");
            var later = Materials.Glow(new Color(0.1f, 0.3f, 0.9f));
            Assert.Greater(Materials.EmissionOf(later).b, 0.8f, "gece kurulan hat da yanar");
        }

        [Test]
        public void GlowMaterials_HaveEmissionKeyword_AndBaseAssetExists()
        {
            Assert.IsTrue(Materials.Windows(Palette.Building).IsKeywordEnabled("_EMISSION"));
            Assert.IsTrue(Materials.Glow(Color.green).IsKeywordEnabled("_EMISSION"));
            var baseMat = Resources.Load<Material>(Materials.GlowPath);
            Assert.IsNotNull(baseMat, "Resources/PeronMaterials/Glow.mat build'e emisyon varyantını taşır");
            Assert.IsTrue(baseMat.IsKeywordEnabled("_EMISSION"));
        }

        [Test]
        public void SettingToggle_OffThenOn_FollowsClockAgain()
        {
            _clock.Tick(0.72 * 60);
            _dn.Step();
            Assert.AreEqual(1f, Materials.Night, 1e-4);
            _settings.DayNight = false;
            _dn.Step();
            Assert.AreEqual(0f, Materials.Night, 1e-4, "kapalı: ışıklar söner");
            _settings.DayNight = true;
            _dn.Step();
            Assert.AreEqual(1f, Materials.Night, 1e-4);
        }

        [Test]
        public void SettingOff_HoldsNoon()
        {
            _clock.Tick(0.72 * 60);
            _settings.DayNight = false;
            _dn.Step();
            Assert.AreEqual(0f, _dn.Look.Night);
            Assert.AreEqual(0.95f, _style.Sun.intensity, 1e-4);
        }

        [Test]
        public void Paused_HoldsLook()
        {
            _clock.Tick(0.55 * 60);
            _dn.Step();
            float sun = _style.Sun.intensity;
            _clock.Speed = 0;
            _clock.Tick(20);
            _dn.Step();
            Assert.AreEqual(sun, _style.Sun.intensity);
        }

        [Test]
        public void Night_CalmsCityHum()
        {
            var d = AudioDirector.Ensure(new VolumeSettings { Master = 100, Ambient = 100 });
            d.SetAmbient(1f, 0f);
            for (int i = 0; i < 40; i++) d.Step(0.25f);
            float day = d.HumVolume;
            _clock.Tick(0.72 * 60);
            _dn.Step();
            d.Step(0.1f);
            Assert.AreEqual(day * (1f - AudioDirector.NightHumCut), d.HumVolume, 1e-3);
        }
    }
}
