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
