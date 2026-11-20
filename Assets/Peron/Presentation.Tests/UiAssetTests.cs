using System.Collections.Generic;
using NUnit.Framework;
using Peron.EditorTools;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class UiAssetTests
    {
        [Test]
        public void Font_CoversTurkishAndLira()
        {
            UiSetup.EnsureUiAssets();
            var f = Resources.Load<FontAsset>("PeronUI/PeronFont");
            Assert.IsNotNull(f);
            Assert.IsTrue(f.HasCharacters("çğıöşüÇĞİÖŞÜ₺·–—…“”‘’×", out uint[] missing, true, true),
                "eksik: " + string.Join(",", missing ?? new uint[0]));
        }

        [Test]
        public void Panel_ScalesWithScreenHeight()
        {
            UiSetup.EnsureUiAssets();
            var p = Resources.Load<PanelSettings>("PeronUI/PeronPanel");
            Assert.IsNotNull(p);
            Assert.AreEqual(PanelScaleMode.ScaleWithScreenSize, p.scaleMode);
            Assert.AreEqual(new Vector2Int(1920, 1080), p.referenceResolution);
            Assert.AreEqual(1f, p.match);
            Assert.IsNotNull(p.textSettings);
            Assert.AreSame(Resources.Load<FontAsset>("PeronUI/PeronFont"), p.textSettings.defaultFontAsset);
        }
    
        [Test]
        public void Catalog_ReferencesHudTree()
        {
            UiSetup.EnsureUiAssets();
            var c = Peron.UI.UiCatalog.Load();
            Assert.IsNotNull(c);
            Assert.IsNotNull(c.Panel);
            Assert.IsNotNull(c.Hud);
        }
    }
}
