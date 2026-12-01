using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Peron.EditorTools
{
    /// <summary>URP varlığını oluşturur, grafik/kalite ayarlarına atar ve Player ayarlarını yapar.
    /// Komut satırı: -executeMethod Peron.EditorTools.UrpSetup.Configure</summary>
    public static class UrpSetup
    {
        const string SettingsDir = "Assets/Peron/Settings";
        const string AssetPath = SettingsDir + "/PeronURP.asset";
        const string RendererPath = SettingsDir + "/PeronURP_Renderer.asset";

        public static void Configure()
        {
            try
            {
                EnsureFolder("Assets", "Peron");
                EnsureFolder("Assets/Peron", "Settings");

                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
                if (asset == null)
                {
                    var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                    asset = UniversalRenderPipelineAsset.Create(renderer);
                    AssetDatabase.CreateAsset(asset, AssetPath);
                }

                asset.shadowDistance = 6000f;
                asset.shadowCascadeCount = 4;
                var so = new SerializedObject(asset);
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                asset.msaaSampleCount = 4;
                EditorUtility.SetDirty(asset);
                EnsureBaseMaterials();

                GraphicsSettings.defaultRenderPipeline = asset;
                int current = QualitySettings.GetQualityLevel();
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = asset;
                }
                QualitySettings.SetQualityLevel(current, false);

                PlayerSettings.companyName = "Peron Studio";
                PlayerSettings.productName = "Peron";
                PlayerSettings.colorSpace = ColorSpace.Linear;
                SetActiveInputHandler(1); // 1 = Input System Package (New)

                AssetDatabase.SaveAssets();
                Debug.Log("PERON_URP_OK");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PERON_URP_FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Resources altındaki taban malzemeler: build'e URP Lit/Unlit shader'larını taşır.</summary>
        static void EnsureBaseMaterials()
        {
            EnsureFolder("Assets/Peron", "Resources");
            EnsureFolder("Assets/Peron/Resources", "PeronMaterials");
            foreach (var (path, transparent) in new[]
                     {
                         ("Assets/Peron/Resources/" + Peron.Presentation.Materials.LitPath + ".mat", false),
                         ("Assets/Peron/Resources/" + Peron.Presentation.Materials.UnlitTransparentPath + ".mat", true),
                     })
            {
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) continue;
                AssetDatabase.CreateAsset(Peron.Presentation.Materials.CreateFromShader(transparent), path);
            }
            const string glow = "Assets/Peron/Resources/" + Peron.Presentation.Materials.GlowPath + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(glow) == null)
            {
                var g = Peron.Presentation.Materials.CreateFromShader(false);
                g.EnableKeyword("_EMISSION");
                g.SetColor("_EmissionColor", new Color(0.05f, 0.05f, 0.05f));   // siyah olursa URP anahtarı siler
                g.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                AssetDatabase.CreateAsset(g, glow);
            }
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        static void SetActiveInputHandler(int value)
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length == 0) throw new InvalidOperationException("ProjectSettings.asset yüklenemedi");
            var so = new SerializedObject(settings[0]);
            var prop = so.FindProperty("activeInputHandler")
                       ?? throw new InvalidOperationException("activeInputHandler alanı bulunamadı");
            prop.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
