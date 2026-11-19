using System;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>Boot sahnesinin giriş noktası. Komut satırında -smoketest varsa duman testini
    /// çalıştırır ve sonuç koduyla kapanır; yoksa hiçbir şey yapmaz (oyun Plan 3'te).</summary>
    public sealed class Boot : MonoBehaviour
    {
        void Start()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-smoketest") < 0) return;
            try
            {
                var report = SmokeTest.Run();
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
