using System.IO;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Presentation.Tests
{
    public class SettingsServiceTests
    {
        [SetUp]
        public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [TearDown]
        public void TearDown()
        {
            SettingsService.FullscreenSink = null;
            SettingsService.Init(new MemorySettingsStore());
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
        }

        [Test]
        public void SettingsService_OnlyFullscreenChangeTouchesWindowMode()
        {
            int calls = 0;
            SettingsService.FullscreenSink = _ => calls++;
            SettingsService.Init(new MemorySettingsStore());
            calls = 0;
            SettingsService.Current.Language = "en";      // Alt+Enter ile pencereye geçmiş oyuncuyu tam ekrana atmamalı
            SettingsService.Current.UiScale = 1.1f;
            Assert.AreEqual(0, calls);
            SettingsService.Current.Fullscreen = !SettingsService.Current.Fullscreen;
            Assert.AreEqual(1, calls);
        }
    }
}
