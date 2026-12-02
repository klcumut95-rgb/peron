using System;
using System.IO;
using Peron.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Peron.EditorTools
{
    /// <summary>Komut satırı: -executeMethod Peron.EditorTools.BuildScript.BuildWindows</summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/Peron/Scenes/Boot.unity";
        const string GameScenePath = "Assets/Peron/Scenes/" + Boot.GameSceneName + ".unity";
        const string MenuScenePath = "Assets/Peron/Scenes/" + Boot.MenuSceneName + ".unity";
        const string OutputPath = "Builds/Windows/Peron.exe";

        public static void BuildWindows()
        {
            try
            {
                EnsureBootScene();
                EnsureGameScene();
                UiSetup.EnsureUiAssets();
                LocalizationImporter.Import();
                // Metin tabloları Addressables içeriğidir: player build'i içeriği de üretsin (editör tercihine bağlı kalmasın).
                var aa = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.GetSettings(true);
                aa.BuildAddressablesWithPlayerBuild = UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                EditorUtility.SetDirty(aa);
                AssetDatabase.SaveAssets();
                ConfigureScriptingBackend();
                ApplyVersionArg();

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath, MenuScenePath, GameScenePath },
                    locationPathName = OutputPath,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log($"PERON_BUILD result={summary.result} size={summary.totalSize} errors={summary.totalErrors} time={summary.totalTime}");
                EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("PERON_BUILD_FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>"-peronVersion 0.2.0" verilirse sürümü ayarlar (menüde ve kayıtlarda görünür); yoksa var olanı korur.</summary>
        static void ApplyVersionArg()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-peronVersion");
            if (i < 0 || i + 1 >= args.Length) return;
            if (!System.Text.RegularExpressions.Regex.IsMatch(args[i + 1], @"^\d+\.\d+\.\d+$"))
                throw new ArgumentException("-peronVersion a.b.c biçiminde olmalı: " + args[i + 1]);
            PlayerSettings.bundleVersion = args[i + 1];
            AssetDatabase.SaveAssets();
        }

        static void EnsureBootScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Boot").AddComponent<Boot>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
        }

        public static void EnsureGameScene()
        {
            if (!File.Exists(GameScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("GameBootstrap").AddComponent<Peron.Presentation.GameBootstrap>();
                EditorSceneManager.SaveScene(scene, GameScenePath);
                AssetDatabase.Refresh();
            }
            if (!File.Exists(MenuScenePath))
            {
                var menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("MenuUi").AddComponent<Peron.UI.MenuUi>();
                EditorSceneManager.SaveScene(menu, MenuScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
        }

        /// <summary>IL2CPP modülü yoksa Mono kullanır ve uyarır.</summary>
        static void ConfigureScriptingBackend()
        {
            var target = NamedBuildTarget.Standalone;
            string engines = Path.Combine(EditorApplication.applicationContentsPath,
                "PlaybackEngines", "windowsstandalonesupport", "Variations");
            bool hasIl2cpp = Directory.Exists(engines) &&
                             Directory.GetDirectories(engines, "*il2cpp*").Length > 0;
            if (hasIl2cpp)
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            }
            else
            {
                Debug.LogWarning("PERON_BUILD IL2CPP modülü kurulu değil; Mono ile derleniyor.");
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
            }
        }
    }
}
