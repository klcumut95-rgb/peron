using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Peron.Game
{
    /// <summary>Boot sahnesinin giriş noktası. "-smoketest" / "-smoketest &lt;city&gt;" simülasyon duman testini
    /// çalıştırıp sonuç koduyla kapanır. "-smoketest play|save|career &lt;city&gt;" ve "-city" Game sahnesine, "-smoketest ui" ve
    /// argümansız açılış Menu sahnesine geçer.</summary>
    public sealed class Boot : MonoBehaviour
    {
        public const string GameSceneName = "Game";
        public const string MenuSceneName = "Menu";

        /// <summary>Web sürümünde sahneler yüklenmeden önce sırayla beklenen eşzamansız hazırlıklar (ör. metin tabloları).</summary>
        public static readonly List<Func<IEnumerator>> Preloads = new List<Func<IEnumerator>>();

        /// <summary>Sahnede koşan duman testleri ("-smoketest &lt;tür&gt; ..."); ötekiler şehir adıdır (motorsuz simülasyon).</summary>
        public static bool IsSceneSmoke(string kind) =>
            kind == "play" || kind == "ui" || kind == "save" || kind == "career" || kind == "tutorial" || kind == "night";

        IEnumerator Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            yield return WebCityPreload.Run();
            foreach (var p in Preloads) yield return p();
#endif
            Run();
            yield break;
        }

        void Run()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-smoketest");
            if (i < 0)
            {
                // "-city <id>" menüyü atlar (geliştirme ve testler); yoksa ana menü.
                SceneManager.LoadScene(Array.IndexOf(args, "-city") >= 0 ? GameSceneName : MenuSceneName);
                return;
            }
            if (i + 1 < args.Length && IsSceneSmoke(args[i + 1]))
            {
                SceneManager.LoadScene(args[i + 1] == "ui" ? MenuSceneName : GameSceneName);
                return;
            }
            string city = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : null;
            try
            {
                var report = city == null
                    ? SmokeTest.Run()
                    : SmokeTest.RunCity(System.IO.Path.Combine(Application.streamingAssetsPath, "Cities", city, "grid.bin"));
                if (report != null && report.AverageDailyRiders > 0)
                {
                    Debug.Log("PERON_SMOKE_OK riders=" + report.AverageDailyRiders);
                    Application.Quit(0);
                    return;
                }
                Debug.LogError("PERON_SMOKE_FAIL riders=" + (report?.AverageDailyRiders ?? -1));
            }
            catch (Exception e)
            {
                Debug.LogError("PERON_SMOKE_FAIL " + e);
            }
            Application.Quit(1);
        }
    }
}
