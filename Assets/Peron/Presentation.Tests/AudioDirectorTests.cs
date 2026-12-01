using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class AudioDirectorTests
    {
        AudioDirector _d;
        VolumeSettings _v;

        [SetUp]
        public void SetUp()
        {
            if (AudioDirector.Current != null) Object.DestroyImmediate(AudioDirector.Current.gameObject);
            _v = new VolumeSettings { Master = 100, Music = 50, Ambient = 100, Effects = 100 };
            _d = AudioDirector.Ensure(_v);
        }

        [TearDown]
        public void TearDown()
        {
            if (_d != null) Object.DestroyImmediate(_d.gameObject);
        }

        void Settle()
        {
            for (int i = 0; i < 40; i++) _d.Step(0.25f);
        }

        [Test]
        public void Director_IsSingleton() => Assert.AreSame(_d, AudioDirector.Ensure(new VolumeSettings()));

        [Test]
        public void Director_LayersFollowNetwork()
        {
            _d.SetMusicContext(0, false, false);
            Settle();
            Assert.AreEqual(0.5f, _d.MusicVolume(MusicLayer.Pad), 1e-3);
            Assert.AreEqual(0f, _d.MusicVolume(MusicLayer.Arp), 1e-3);
            Assert.AreEqual(0f, _d.MusicVolume(MusicLayer.Beat), 1e-3);
            _d.SetMusicContext(4, false, false);
            Settle();
            Assert.AreEqual(0.5f, _d.MusicVolume(MusicLayer.Arp), 1e-3);
            Assert.AreEqual(0.5f, _d.MusicVolume(MusicLayer.Beat), 1e-3);
        }

        [Test]
        public void Director_PauseFilters_DuckHalves_ThenRecovers()
        {
            _d.SetMusicContext(0, true, false);
            Settle();
            Assert.AreEqual(AudioMix.PausedCutoffHz, _d.MusicCutoff, 5f);
            _d.SetMusicContext(0, false, true);
            Settle();
            Assert.AreEqual(0.25f, _d.MusicVolume(MusicLayer.Pad), 1e-3);
            Assert.Greater(_d.MusicCutoff, 20000f);
            _d.SetMusicContext(0, false, false);
            Settle();
            Assert.AreEqual(0.5f, _d.MusicVolume(MusicLayer.Pad), 1e-3);
        }

        [Test]
        public void Director_MasterZero_Silences()
        {
            _d.SetMusicContext(5, false, false);
            _d.SetAmbient(1f, 1f);
            Settle();
            Assert.Greater(_d.HumVolume, 0.9f);
            _v.Master = 0;
            _d.Step(0.1f);
            Assert.AreEqual(0f, _d.MusicVolume(MusicLayer.Pad));
            Assert.AreEqual(0f, _d.HumVolume);
            Assert.AreEqual(0f, _d.WavesVolume);
        }

        [Test]
        public void Director_SceneFadeOut_RampsDownThenBackUp()
        {
            _d.SetMusicContext(0, false, false);
            Settle();
            Assert.AreEqual(0.5f, _d.MusicVolume(MusicLayer.Pad), 1e-3);
            _d.BeginSceneFadeOut();
            _d.Step(AudioDirector.SceneFadeOutSeconds / 2);
            float mid = _d.MusicVolume(MusicLayer.Pad);
            Assert.That(mid, Is.InRange(0.1f, 0.4f), "kesilmez, kısılır");
            _d.Step(AudioDirector.SceneFadeOutSeconds);
            Assert.AreEqual(0f, _d.MusicVolume(MusicLayer.Pad), 1e-4);
            Assert.AreEqual(0f, _d.HumVolume, 1e-4);
        }

        [Test]
        public void Director_ReadsLiveSettings_WhenNotGivenVolume()
        {
            Object.DestroyImmediate(_d.gameObject);
            SettingsService.Init(new MemorySettingsStore());
            _d = AudioDirector.Ensure();
            SettingsService.Init(new MemorySettingsStore());   // ayarlar yeniden yüklendi: yönetici yeni nesneyi okumalı
            Assert.AreSame(SettingsService.Volume, _d.Volume);
        }

        [Test]
        public void Director_PlaysSfx_AndBuildsLoopClips()
        {
            _d.Play(Sfx.Click);
            _d.Play(Sfx.Reward);
            Assert.AreEqual(2, _d.PlayedCount);
            Assert.AreEqual(Sfx.Reward, _d.LastPlayed);
            Assert.AreEqual(Synth.LoopSamples, _d.MusicClip(MusicLayer.Pad).samples);
            Assert.AreEqual(Synth.LoopSamples, _d.MusicClip(MusicLayer.Beat).samples);
        }
    }
}
