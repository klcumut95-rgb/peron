using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Peron.Game
{
    /// <summary>Boot sahnesinin giriş noktası. "-smoketest" / "-smoketest &lt;city&gt;" simülasyon duman testini
    /// çalıştırıp sonuç koduyla kapanır. Aksi halde (ve "-smoketest play &lt;city&gt;" ile) Game sahnesine geçer.</summary>
    public sealed class Boot : MonoBehaviour
    {
        public const string GameSceneName = "Game";

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-smoketest");
            if (i < 0 || (i + 1 < args.Length && args[i + 1] == "play"))
            {
                SceneManager.LoadScene(GameSceneName);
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
