using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Peron.EditorTools
{
    /// <summary>
    /// Arayüz varlıklarını üretir: Inter'den dinamik FontAsset (SemiBold/Bold yedek), PanelTextSettings ve
    /// PanelSettings (1920×1080 referans, yüksekliğe göre ölçek). Var olanlar yeniden kullanılır.
    /// </summary>
    public static class UiSetup
    {
        public const string Dir = "Assets/Peron/Resources/PeronUI";
        const string FontDir = "Assets/Peron/UI/Fonts";

        [MenuItem("Peron/Arayüz Varlıklarını Üret")]
        public static void EnsureUiAssets()
        {
            Directory.CreateDirectory(Dir);
            var regular = EnsureFont("PeronFont", "Inter-Regular.ttf");
            var semi = EnsureFont("PeronFontSemiBold", "Inter-SemiBold.ttf");
            var bold = EnsureFont("PeronFontBold", "Inter-Bold.ttf");
            // Kalın stil ağırlık tablosundan gelir (600 SemiBold, 700 Bold); yedek listesi yalnız eksik glifler içindir.
            regular.fallbackFontAssetTable?.Remove(semi);
            regular.fallbackFontAssetTable?.Remove(bold);
            regular.fontWeightTable[6].regularTypeface = semi;
            regular.fontWeightTable[7].regularTypeface = bold;
            EditorUtility.SetDirty(regular);

            string textPath = Dir + "/PeronText.asset";
            var text = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(textPath);
            if (text == null)
            {
                text = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(text, textPath);
            }
            text.defaultFontAsset = regular;
            EditorUtility.SetDirty(text);

            string panelPath = Dir + "/PeronPanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 1f;
            panel.textSettings = text;
            panel.clearColor = false;
            EditorUtility.SetDirty(panel);

            string catPath = Dir + "/UiCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<Peron.UI.UiCatalog>(catPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<Peron.UI.UiCatalog>();
                AssetDatabase.CreateAsset(cat, catPath);
            }
            cat.Panel = panel;
            cat.Hud = Tree("Hud");
            cat.LinePanel = Tree("LinePanel");
            cat.DepotPanel = Tree("DepotPanel");
            cat.YearReport = Tree("YearReport");
            cat.MainMenu = Tree("MainMenu");
            cat.PauseMenu = Tree("PauseMenu");
            cat.Settings = Tree("Settings");
            cat.Credits = Tree("Credits");
            cat.SaveList = Tree("SaveList");
            cat.ProjectCard = Tree("ProjectCard");
            cat.ChapterCard = Tree("ChapterCard");
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
        }

        public const string UiDir = "Assets/Peron/UI";
        static VisualTreeAsset Tree(string name) => AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiDir + "/" + name + ".uxml");

        static FontAsset EnsureFont(string name, string ttf)
        {
            string path = Dir + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(path);
            if (existing != null) return existing;
            AssetDatabase.ImportAsset(FontDir + "/" + ttf);
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + ttf);
            var fa = FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            fa.name = name;
            AssetDatabase.CreateAsset(fa, path);
            foreach (var tex in fa.atlasTextures)
                if (tex != null) { tex.name = name + " Atlas"; AssetDatabase.AddObjectToAsset(tex, fa); }
            fa.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            AssetDatabase.SaveAssets();
            return fa;
        }
    }
}
