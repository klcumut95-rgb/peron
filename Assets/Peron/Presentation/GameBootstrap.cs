using System.Linq;
using System;
using System.Collections;
using System.IO;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>
    /// Game sahnesinin giriş noktası. "-city &lt;id&gt;" ile şehir seçilir (varsayılan istanbul).
    /// "-smoketest play &lt;city&gt;" betikli oynanış duman testini çalıştırır: yer altı metro + (İstanbul, İzmir'de)
    /// vapur hattı kurar, 4× hızda 30 gün ilerletir, kare süresini ölçer, "-shot &lt;png&gt;" verilmişse görüntü yazar.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public const int SmokeDays = 30, MeasureFrames = 120;
        public const float SettleSeconds = 1f;

        GameSession _session;
        bool _smokeFailed;

        /// <summary>Oturum ve girdi kurulduktan sonra çağrılır; arayüz katmanı (Peron.UI) kendini buradan bağlar.</summary>
        public static event Action<GameSession> SessionCreated;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            string city = Arg(args, "-city") ?? LaunchRequest.CityId ?? "istanbul";
            int i = Array.IndexOf(args, "-smoketest");
            bool smoke = i >= 0 && i + 2 < args.Length && args[i + 1] == "play";
            if (smoke)
            {
                city = args[i + 2];
                Application.logMessageReceived += OnLog;
            }

            try
            {
                Loc.UseUnityLocalization();
                _ = SettingsService.Current;   // ayarları yükle ve uygula (dil, tam ekran)
                _session = GameSession.Create(city);
                _session.gameObject.AddComponent<GameInput>().Init(_session);
                SessionCreated?.Invoke(_session);
            }
            catch (Exception e)
            {
                Fail("oturum kurulamadı: " + e);
                return;
            }
            if (smoke) StartCoroutine(PlaySmoke(city, Arg(args, "-shot")));
        }

        IEnumerator PlaySmoke(string city, string shotPath)
        {
            yield return null;
            var s = _session;
            s.Clock.Speed = 4;
            var (a, b) = SmokeTest.PickStations(s.Grid);
            int expected = 0;
            if (!BuildLine(s, TransitMode.Metro, Elevation.Underground, a, b)) yield break;
            expected++;
            if (FerryPiers(city) is (Float2 p, Float2 q))
            {
                if (!BuildLine(s, TransitMode.Ferry, Elevation.Surface, p, q)) yield break;
                expected++;
            }
            s.CameraRig.JumpTo(new Vector2((float)(a.X + b.X) / 2, (float)(a.Y + b.Y) / 2),
                Mathf.Max(4000f, 1.6f * (float)Float2.Distance(a, b)));

            // 4× hızda bir gün = 15 sn gerçek zaman; testte her kare bir gün ilerletilir.
            while (s.State.Year == 1 && s.State.Day < SmokeDays)
            {
                s.Tick(60f / s.Clock.Speed);
                yield return null;
            }

            // Kare süresi ölçümü; aynı zamanda büyüme/pop animasyonlarının bitmesini bekler
            // (batchmode kareleri çok kısa: en az SettleSeconds gerçek zaman geçmeli).
            float total = 0;
            int frames = 0;
            while (frames < MeasureFrames || total < SettleSeconds || !AnimationsDone(s))
            {
                yield return null;
                total += Time.unscaledDeltaTime;
                frames++;
                if (total > 30f) break;
            }
            float frameMs = total / frames * 1000f;

            if (!string.IsNullOrEmpty(shotPath)) WriteShot(s.CameraRig.Camera, shotPath);

            long riders = s.State.LastRiders.TotalDailyRiders;
            int lines = s.Network.Lines.Count;
            int vehicles = s.Network.Lines.Sum(l => s.Network.Fleet.Service(l.Id).Vehicles);
            string summary = $"riders={riders} lines={lines}/{expected} vehicles={vehicles} depots={s.Network.Fleet.Depots.Count} days={s.State.Day} frame_ms={frameMs:0.0}";
            if (_smokeFailed) yield break;
            if (riders > 0 && lines == expected)
            {
                Debug.Log("PERON_SMOKE_OK " + summary);
                Application.Quit(0);
            }
            else Fail(summary);
        }

        static bool AnimationsDone(GameSession s)
        {
            foreach (var v in s.GetComponentsInChildren<LineVisual>())
                if (v.GrowProgress < 1f) return false;
            return true;
        }

        bool BuildLine(GameSession s, TransitMode mode, Elevation e, Float2 a, Float2 b)
        {
            s.Editor.Begin(mode, e);
            s.Editor.Click(a, 1);
            s.Editor.Click(b, 1);
            var issue = s.Editor.PreviewIssue;
            var result = s.Editor.Commit(out var id);
            if (result == CommitResult.Built)
            {
                // Hat araçsız açılır; oyuncunun yapacağı gibi ilk durağa depo kurup araç ata.
                try { SmokeTest.Equip(s.Network, s.Treasury, id, 4); }
                catch (InvalidOperationException ex) { Fail($"{mode} hattına araç verilemedi: {ex.Message}"); return false; }
                return true;
            }
            Fail($"{mode} hattı kurulamadı: {result} {issue}");
            return false;
        }

        /// <summary>Kıyıda doğrulanmış iskele noktaları (yerel metre): Kadıköy–Karaköy, Konak–Karşıyaka.</summary>
        static (Float2, Float2)? FerryPiers(string city)
        {
            switch (city)
            {
                case "istanbul": return (new Float2(44064, 18103), new Float2(40193, 21267));
                case "izmir": return (new Float2(24223, 13155), new Float2(22780, 16592));
                default: return null;
            }
        }

        static void WriteShot(Camera cam, string path)
        {
            const int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
            Debug.Log("PERON_SHOT ok " + path);
        }

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Exception && !_smokeFailed) Fail(message + "\n" + stackTrace);
        }

        void Fail(string why)
        {
            if (_smokeFailed) return;
            _smokeFailed = true;
            Debug.LogError("PERON_SMOKE_FAIL " + why);
            Application.Quit(1);
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
