using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;

namespace Peron.Simulation.Tests
{
    public class TutorialTests
    {
        static TutorialFacts F() => new TutorialFacts();

        static void Through(TutorialState t, string key)
        {
            for (int i = 0; i < 20 && t.Current?.Key != key; i++)
            {
                if (t.Current.Done == null) t.Continue();
                else Assert.Fail("koşullu adımda takıldı: " + t.Current.Key);
            }
            Assert.AreEqual(key, t.Current.Key);
        }

        [Test]
        public void Tutorial_InfoStepsNeedContinue()
        {
            var t = new TutorialState();
            Assert.AreEqual("welcome", t.Current.Key);
            t.Update(F());
            Assert.AreEqual("welcome", t.Current.Key, "bilgi adımı kendiliğinden geçmez");
            t.Continue();
            Assert.AreEqual("camera", t.Current.Key);
            t.Continue();
            Assert.AreEqual("heatmap", t.Current.Key);
            t.Continue();
            Assert.AreEqual("heatmap", t.Current.Key, "koşullu adımda Devam çalışmaz");
        }

        [Test]
        public void Tutorial_AdvancesOnFacts()
        {
            var t = new TutorialState();
            int changed = 0;
            t.Changed += () => changed++;
            Through(t, "heatmap");
            var f = F();
            f.HeatmapOn = true;
            t.Update(f);
            Assert.AreEqual("mode", t.Current.Key);
            f.Drawing = true; f.Mode = TransitMode.Metro; t.Update(f);
            Assert.AreEqual("stations", t.Current.Key);
            f.DraftStops = 3; t.Update(f);
            Assert.AreEqual("build", t.Current.Key);
            f.Lines = 1; t.Update(f);
            Assert.AreEqual("depot", t.Current.Key);
            f.Depots = 1; t.Update(f);
            f.Vehicles = 4; t.Update(f);
            f.AssignedVehicles = 2; t.Update(f);
            Assert.AreEqual("run", t.Current.Key);
            f.Speed = 1; f.Riders = 100; t.Update(f);
            Assert.AreEqual("run", t.Current.Key, "saat zaten 1× akar: adım hızlandırmayı ister");
            f.Speed = 4; f.Riders = 0; t.Update(f);
            Assert.AreEqual("run", t.Current.Key, "yolcu gelene kadar beklenir");
            f.Riders = 100; t.Update(f);
            Assert.AreEqual("done", t.Current.Key);
            Assert.IsFalse(t.Finished);
            t.Continue();
            Assert.IsTrue(t.Finished);
            Assert.IsFalse(t.Skipped);
            Assert.Greater(changed, 8);
        }

        [Test]
        public void Tutorial_SkipsAlreadySatisfied()
        {
            var t = new TutorialState();
            Through(t, "heatmap");
            var f = F();
            f.HeatmapOn = true; f.Drawing = true; f.Mode = TransitMode.Metro; f.DraftStops = 5;
            t.Update(f);
            Assert.AreEqual("build", t.Current.Key);
        }

        [Test]
        public void Tutorial_NeverRegresses()
        {
            var t = new TutorialState();
            Through(t, "heatmap");
            var f = F();
            f.HeatmapOn = true; f.Drawing = true; f.Mode = TransitMode.Metro; f.DraftStops = 3; f.Lines = 1;
            t.Update(f);
            Assert.AreEqual("depot", t.Current.Key);
            t.Update(F());   // oyuncu hattı sildi, ısı haritasını kapattı
            Assert.AreEqual("depot", t.Current.Key);
        }

        [Test]
        public void Tutorial_WrongMode_DoesNotAdvance()
        {
            var t = new TutorialState();
            Through(t, "heatmap");
            var f = F();
            f.HeatmapOn = true; f.Drawing = true; f.Mode = TransitMode.Tram;
            t.Update(f);
            Assert.AreEqual("mode", t.Current.Key);
        }

        [Test]
        public void Tutorial_Skip_Finishes()
        {
            var t = new TutorialState();
            t.Skip();
            Assert.IsTrue(t.Finished);
            Assert.IsTrue(t.Skipped);
            Assert.IsNull(t.Current);
            t.Update(F());
            t.Continue();
            Assert.IsTrue(t.Finished);
        }

        [Test]
        public void Tutorial_StepsHaveHighlightsAndProgress()
        {
            Assert.AreEqual(11, TutorialState.Steps.Count);
            Assert.AreEqual("heatmap-btn", TutorialState.Steps.Single(s => s.Key == "heatmap").Highlight);
            Assert.AreEqual("tool-mode-metro", TutorialState.Steps.Single(s => s.Key == "mode").Highlight);
            Assert.AreEqual("hud-speed-4", TutorialState.Steps.Single(s => s.Key == "run").Highlight);
            Assert.AreEqual(TutorialState.Steps.Select(s => s.Key).Distinct().Count(), TutorialState.Steps.Count);
            var t = new TutorialState();
            Assert.AreEqual(0, t.Index);
            t.Continue();
            Assert.AreEqual(1, t.Index);
        }

        [Test]
        public void Tutorial_SmokeRunsInGameScene()
        {
            Assert.IsTrue(Boot.IsSceneSmoke("tutorial"));
            Assert.IsTrue(Boot.IsSceneSmoke("career"));
            Assert.IsFalse(Boot.IsSceneSmoke("istanbul"));
        }

        [Test]
        public void Tutorial_ParseMode() => Assert.AreEqual(StartMode.Tutorial, LaunchRequest.ParseMode("tutorial"));

        [Test]
        public void Tutorial_TextKeys_TrEn()
        {
            var csv = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "Peron", "Localization", "strings.csv"));
            var cat = StringCatalog.Parse(csv);
            foreach (var s in TutorialState.Steps)
                foreach (var k in new[] { s.TitleKey, s.BodyKey })
                    foreach (var lang in new[] { "tr", "en" })
                        Assert.IsFalse(string.IsNullOrWhiteSpace(cat.Get(lang, k)), lang + ": " + k);
            foreach (var k in new[] { "tutorial.progress", "tutorial.continue", "tutorial.skip", "tutorial.free",
                         "tutorial.menu", "menu.tutorial" })
                foreach (var lang in new[] { "tr", "en" })
                    Assert.IsFalse(string.IsNullOrWhiteSpace(cat.Get(lang, k)), lang + ": " + k);
        }
    }
}
