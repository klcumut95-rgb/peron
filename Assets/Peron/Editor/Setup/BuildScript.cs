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

        const string WebOutputPath = "Builds/WebGL";

        /// <summary>
        /// Tarayıcıda oynanan web sürümü (Builds/WebGL). Gzip + decompression fallback: sunucuda özel başlık
        /// gerekmeden her statik barındırmada açılır. Steam yalnızca Standalone'da tanımlı olduğu için webde kapalıdır.
        /// Menü: Peron/Web Sürümünü Derle; komut satırı: -executeMethod Peron.EditorTools.BuildScript.BuildWebGLBatch
        /// </summary>
        [MenuItem("Peron/Web Sürümünü Derle")]
        public static void BuildWebGLMenu() => BuildWebGL(exitWhenDone: false);

        public static void BuildWebGLBatch() => BuildWebGL(exitWhenDone: true);

        static void BuildWebGL(bool exitWhenDone)
        {
            bool ok = false;
            try
            {
                EnsureBootScene();
                EnsureGameScene();
                UiSetup.EnsureUiAssets();
                LocalizationImporter.Import();
                var aa = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.GetSettings(true);
                aa.BuildAddressablesWithPlayerBuild = UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                EditorUtility.SetDirty(aa);

                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.WebGL.nameFilesAsHashes = false;
                PlayerSettings.defaultWebScreenWidth = 1280;
                PlayerSettings.defaultWebScreenHeight = 720;
                AssetDatabase.SaveAssets();

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath, MenuScenePath, GameScenePath },
                    locationPathName = WebOutputPath,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                ok = summary.result == BuildResult.Succeeded;
                if (ok)
                {
                    // Web sürümü şehir listesini klasör taramadan bilemez (WebCityPreload): listeyi yanına yaz.
                    string cities = Path.Combine(WebOutputPath, "StreamingAssets", "Cities");
                    if (Directory.Exists(cities))
                    {
                        var ids = Array.ConvertAll(Directory.GetDirectories(cities), d => Path.GetFileName(d));
                        Array.Sort(ids, StringComparer.Ordinal);
                        File.WriteAllText(Path.Combine(cities, "cities.txt"), string.Join("\n", ids) + "\n");
                    }
                }
                Debug.Log($"PERON_WEBGL result={summary.result} size={summary.totalSize} errors={summary.totalErrors} time={summary.totalTime} path={Path.GetFullPath(WebOutputPath)}");
                if (!exitWhenDone)
                    EditorUtility.DisplayDialog("Peron web sürümü",
                        ok ? "Derleme bitti: " + Path.GetFullPath(WebOutputPath) : "Derleme başarısız oldu; ayrıntılar Console'da.", "Tamam");
            }
            catch (Exception e)
            {
                Debug.LogError("PERON_WEBGL_FAIL " + e);
            }
            if (exitWhenDone) EditorApplication.Exit(ok ? 0 : 1);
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
