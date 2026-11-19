using System;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>Boot sahnesinin giriş noktası. Komut satırında -smoketest varsa duman testini
    /// (ya da "-smoketest istanbul" ile şehir paketi üzerinde) çalıştırır ve sonuç koduyla kapanır; yoksa hiçbir şey yapmaz (oyun Plan 3'te).</summary>
    public sealed class Boot : MonoBehaviour
    {
        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-smoketest");
            if (i < 0) return;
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
