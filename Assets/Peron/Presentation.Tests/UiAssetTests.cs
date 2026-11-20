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
        public void RuntimePanel_IsCopy_SoScaleChangesDoNotTouchAsset()
        {
            var source = Resources.Load<PanelSettings>("PeronUI/PeronPanel");
            float before = source.scale;
            var runtime = Peron.UI.UiCatalog.RuntimePanelFor(source, playing: true);
            Assert.AreNotSame(source, runtime);
            Assert.AreEqual(source.scaleMode, runtime.scaleMode);
            runtime.scale = before + 0.25f;
            Assert.AreEqual(before, source.scale, 1e-6, "oyunda ölçek değişikliği PeronPanel.asset'e yazılmamalı");
            Object.DestroyImmediate(runtime);
            Assert.AreSame(source, Peron.UI.UiCatalog.RuntimePanelFor(source, playing: false));
        }

        [Test]
        public void Font_BoldAndSemiBoldUseInterFaces()
        {
            UiSetup.EnsureUiAssets();
            var f = Resources.Load<FontAsset>("PeronUI/PeronFont");
            Assert.AreEqual("PeronFontBold", f.fontWeightTable[7].regularTypeface?.name, "700 = Inter Bold");
            Assert.AreEqual("PeronFontSemiBold", f.fontWeightTable[6].regularTypeface?.name, "600 = Inter SemiBold");
        }

        [Test]
        public void Font_CoversMissingTextMarker()
        {
            UiSetup.EnsureUiAssets();
            var f = Resources.Load<FontAsset>("PeronUI/PeronFont");
            Assert.IsTrue(f.HasCharacters(Loc.Missing("x"), out uint[] missing, true, true),
                "eksik metin işareti kutu olarak çizilir: " + string.Join(",", missing ?? new uint[0]));
        }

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
