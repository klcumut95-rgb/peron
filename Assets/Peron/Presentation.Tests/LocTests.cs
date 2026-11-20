using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.TestTools;

namespace Peron.Presentation.Tests
{
    public class LocTests
    {
        [SetUp]
        public void SetUp() =>
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText("Assets/Peron/Localization/strings.csv")), "tr");

        [Test]
        public void Loc_ReturnsTextInSelectedLanguage()
        {
            Assert.AreEqual("Hat açıldı", Loc.Get(TextKeys.For(CommitResult.Built)));
            Loc.SetLanguage("en");
            Assert.AreEqual("Line opened", Loc.Get(TextKeys.For(CommitResult.Built)));
            Assert.AreEqual("en", Loc.Language);
        }

        [Test]
        public void Loc_FormatsArguments()
        {
            Assert.AreEqual("3. yıl · 12. gün", Loc.Get("hud.date", 3, 12));
            Loc.SetLanguage("en");
            Assert.AreEqual("Year 3 · Day 12", Loc.Get("hud.date", 3, 12));
        }

        [Test]
        public void Loc_UnknownKey_ShowsMarker()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("yok.boyle"));
            Assert.AreEqual(Loc.Missing("yok.boyle"), Loc.Get("yok.boyle"));
            Assert.AreEqual(Loc.Missing("yok.boyle"), Loc.Get("yok.boyle"));    // ikinci kez uyarı yok
        }

        [Test]
        public void Loc_MissingArgument_DoesNotThrow()
        {
            string s = null;
            Assert.DoesNotThrow(() => s = Loc.Get("hud.date"));
            Assert.IsNotEmpty(s);
            Assert.DoesNotThrow(() => s = Loc.Get("hud.date", 3));
        }

        [Test]
        public void Loc_MissingArgument_ShowsMarkerAndWarnsOnce()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("hud.date"));
            Assert.AreEqual(Loc.Missing("hud.date"), Loc.Get("hud.date", 3));
            Assert.AreEqual(Loc.Missing("hud.date"), Loc.Get("hud.date", 3));    // ikinci kez uyarı yok
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Loc_UnsupportedLanguage_FallsBackToTr()
        {
            Loc.SetLanguage("de");
            Assert.AreEqual("tr", Loc.Language);
        }

        [Test]
        public void Loc_Changed_FiresOnlyOnRealChange()
        {
            int changed = 0;
            System.Action h = () => changed++;
            Loc.Changed += h;
            try
            {
                Loc.SetLanguage("tr");
                Assert.AreEqual(0, changed);
                Loc.SetLanguage("en");
                Assert.AreEqual(1, changed);
            }
            finally { Loc.Changed -= h; }
        }
    }
}
