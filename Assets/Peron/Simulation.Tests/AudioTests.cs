using System;
using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class AudioTests
    {
        const float Peak = 0.71f;   // −3 dBFS

        static void AssertClean(float[] x, string what)
        {
            Assert.IsNotNull(x, what);
            Assert.IsTrue(x.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), what + ": NaN");
            Assert.LessOrEqual(x.Max(Math.Abs), Peak, what + ": tepe");
        }

        static double Rms(float[] x) => Math.Sqrt(x.Average(v => (double)v * v));

        /// <summary>Döngü eki dikişsiz: son→ilk örnek sıçraması, sinyalin içindeki en büyük ardışık sıçramayı aşmaz.</summary>
        static void AssertSeamless(float[] x, string what)
        {
            float maxStep = 0;
            for (int i = 1; i < x.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(x[i] - x[i - 1]));
            Assert.LessOrEqual(Math.Abs(x[0] - x[x.Length - 1]), maxStep + 1e-4f, what + ": döngü eki");
        }

        [Test]
        public void Sfx_ShortBoundedAndClickFree()
        {
            foreach (Sfx s in Enum.GetValues(typeof(Sfx)))
            {
                var x = Synth.Make(s);
                AssertClean(x, s.ToString());
                Assert.That(x.Length, Is.InRange(Synth.Rate * 3 / 100, Synth.Rate * 7 / 10), s + ": süre");
                Assert.Less(Math.Abs(x[0]), 0.01f, s + ": baş");
                Assert.Less(Math.Abs(x[x.Length - 1]), 0.01f, s + ": son");
                Assert.Greater(Rms(x), 0.005, s + ": duyulur");
            }
        }

        [Test]
        public void Sfx_AreDistinct()
        {
            var all = Enum.GetValues(typeof(Sfx)).Cast<Sfx>().Select(Synth.Make).ToList();
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    Assert.IsFalse(all[i].SequenceEqual(all[j]));
        }

        [Test]
        public void Ambient_LoopsSeamlessly()
        {
            foreach (var (name, x) in new[] { ("hum", Synth.CityHum(4f)), ("waves", Synth.Waves(6f)) })
            {
                AssertClean(x, name);
                Assert.Greater(Rms(x), 0.005, name);
                AssertSeamless(x, name);
            }
            Assert.AreEqual(4 * Synth.Rate, Synth.CityHum(4f).Length);
        }

        [Test]
        public void Music_LayersShareFourBarLoop()
        {
            int expected = (int)Math.Round(16 * 60.0 / Synth.Bpm * Synth.Rate);
            Assert.AreEqual(expected, Synth.LoopSamples);
            foreach (MusicLayer l in Enum.GetValues(typeof(MusicLayer)))
            {
                var x = Synth.Music(l);
                AssertClean(x, l.ToString());
                Assert.AreEqual(Synth.LoopSamples, x.Length, l.ToString());
                Assert.Greater(Rms(x), 0.005, l.ToString());
                AssertSeamless(x, l.ToString());
            }
        }

        [Test]
        public void Music_AllLayersTogether_StayBelowPeak()
        {
            var pad = Synth.Music(MusicLayer.Pad);
            var arp = Synth.Music(MusicLayer.Arp);
            var beat = Synth.Music(MusicLayer.Beat);
            float peak = 0f;
            for (int i = 0; i < pad.Length; i++) peak = Math.Max(peak, Math.Abs(pad[i] + arp[i] + beat[i]));
            Assert.LessOrEqual(peak, Synth.MusicSumPeak, "üç katman tam düzeyde kırpılmamalı");
        }

        [Test]
        public void Error_HasNoStepBetweenTones()
        {
            var x = Synth.Make(Sfx.Error);
            float jump = 0f;
            for (int i = 1; i < x.Length; i++) jump = Math.Max(jump, Math.Abs(x[i] - x[i - 1]));
            Assert.Less(jump, 0.05f, "ton geçişinde çıt");
        }

        [Test]
        public void Synth_IsDeterministic()
        {
            CollectionAssert.AreEqual(Synth.Make(Sfx.Reward), Synth.Make(Sfx.Reward));
            CollectionAssert.AreEqual(Synth.Waves(2f), Synth.Waves(2f));
        }

        [Test]
        public void Mix_ToDb()
        {
            Assert.AreEqual(0f, AudioMix.ToDb(100), 1e-4);
            Assert.AreEqual(-6.0206f, AudioMix.ToDb(50), 1e-3);
            Assert.AreEqual(AudioMix.SilentDb, AudioMix.ToDb(0));
            Assert.AreEqual(AudioMix.SilentDb, AudioMix.ToDb(float.NaN));
            Assert.AreEqual(0f, AudioMix.ToDb(150), 1e-4);
        }

        [Test]
        public void Mix_Volume_MultipliesAndClamps()
        {
            Assert.AreEqual(0.25f, AudioMix.Volume(50, 50), 1e-5);
            Assert.AreEqual(0f, AudioMix.Volume(-5, 100));
            Assert.AreEqual(0f, AudioMix.Volume(float.NaN, 100));
            Assert.AreEqual(1f, AudioMix.Volume(120, 100));
        }

        [Test]
        public void Mix_MusicLayersGrowWithNetwork()
        {
            Assert.AreEqual(1, AudioMix.MusicLayers(0));
            Assert.AreEqual(2, AudioMix.MusicLayers(1));
            Assert.AreEqual(2, AudioMix.MusicLayers(3));
            Assert.AreEqual(3, AudioMix.MusicLayers(4));
            Assert.AreEqual(3, AudioMix.MusicLayers(40));
        }

        [Test]
        public void Mix_MusicTarget_DuckAndPause()
        {
            var normal = AudioMix.MusicTarget(false, false);
            Assert.AreEqual(1f, normal.Gain);
            Assert.GreaterOrEqual(normal.CutoffHz, 20000f);
            var ducked = AudioMix.MusicTarget(false, true);
            Assert.AreEqual(0.5f, ducked.Gain, 1e-3);   // −6 dB
            var paused = AudioMix.MusicTarget(true, false);
            Assert.Less(paused.CutoffHz, 2000f);
            Assert.AreEqual(normal, AudioMix.MusicTarget(false, false), "kapanınca normale döner");
        }

        [Test]
        public void VolumeSettings_DefaultsSaveLoadClamp()
        {
            var store = new MemorySettingsStore();
            var v = VolumeSettings.Load(store);
            Assert.AreEqual(80f, v.Master);
            Assert.AreEqual(60f, v.Music);
            Assert.AreEqual(70f, v.Ambient);
            Assert.AreEqual(80f, v.Effects);
            v.Master = 40; v.Music = 0; v.Ambient = 130; v.Effects = float.NaN;
            Assert.AreEqual(100f, v.Ambient);
            Assert.AreEqual(0f, v.Effects);
            v.Save(store);
            var w = VolumeSettings.Load(store);
            Assert.AreEqual(40f, w.Master);
            Assert.AreEqual(0f, w.Music);
            Assert.AreEqual(100f, w.Ambient);
            Assert.AreEqual(0f, w.Effects);
            store.SetFloat(VolumeSettings.MasterKey, -20);
            Assert.AreEqual(0f, VolumeSettings.Load(store).Master);
        }
    }
}
