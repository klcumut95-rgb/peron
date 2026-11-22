using System;
using System.Collections;
using System.IO;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// "-smoketest ui &lt;tr|en&gt;" (player): Unity Localization metinleri, menü → oyun geçişi, eksik anahtar taraması,
    /// arayüzün haritaya tıklamayı engellemesi ve 16:9 / 21:9 ekran görüntüleri. Sonuç: PERON_UI_OK / PERON_SMOKE_FAIL.
    /// </summary>
    public sealed class UiSmokeTest : MonoBehaviour
    {
        static readonly (int w, int h)[] Sizes = { (1920, 1080), (2560, 1080) };
        static readonly (string lang, string play)[] ExpectedPlay = { ("tr", "Oyna"), ("en", "Play") };

        string _lang;
        string _shotDir;
        int _shots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-smoketest");
            if (i < 0 || i + 1 >= args.Length || args[i + 1] != "ui") return;
            // Test dili değiştirir: geliştiricinin kayıtlı ayarları (PlayerPrefs) değil bellekteki ayarlar kullanılır.
            SettingsService.Init(new MemorySettingsStore());
            var go = new GameObject("UiSmokeTest");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<UiSmokeTest>();
            t._lang = i + 2 < args.Length && !args[i + 2].StartsWith("-") ? args[i + 2] : "tr";
            int s = Array.IndexOf(args, "-shotdir");
            t._shotDir = s >= 0 && s + 1 < args.Length ? args[s + 1] : Path.Combine(Application.persistentDataPath, "shots");
        }

        IEnumerator Start()
        {
            // İç içe IEnumerator'lar (Shot) burada sürülür ki onların hataları da bu catch'e düşsün;
            // Unity'ye ayrı coroutine olarak verilseydi hata yakalanmaz, test ya geçer ya da hiç bitmezdi.
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(Run());
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    current = top.Current;
                }
                catch (Exception e)
                {
                    Fail("exception " + e);
                    yield break;
                }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        IEnumerator Run()
        {
            // 1) Menü: Unity Localization tablosundan gelen metin beklenen dilde mi?
            float until = Time.realtimeSinceStartup + 20;
            while (MenuUi.Current == null && Time.realtimeSinceStartup < until) yield return null;
            if (MenuUi.Current == null) { Fail("menu"); yield break; }
            SettingsService.Current.Language = _lang;
            yield return null;
            var menuRoot = MenuUi.Current.Main.Screen;
            string sample = menuRoot.Q<Button>("menu-play").text;
            string expected = ExpectedPlay.First(e => e.lang == GameSettings.NormalizeLanguage(_lang)).play;
            if (sample != expected) { Fail($"loc sample='{sample}' expected='{expected}'"); yield break; }
            yield return Shot(Camera.main, UiCatalog.RuntimePanel, "menu", 1920, 1080);
            int missing = CountMissing(menuRoot);

            // 2) Oyun sahnesi: boş şehir modu (aşağıdaki kapı ve depo denetimleri boş ağ varsayar)
            if (!MenuUi.Current.Main.Press("menu-mode-empty") || MenuUi.Current.Main.Mode != StartMode.Empty)
            { Fail("mode-empty"); yield break; }
            MenuUi.Current.Play("istanbul");
            until = Time.realtimeSinceStartup + 60;
            while (GameUi.Current == null && Time.realtimeSinceStartup < until) yield return null;
            var ui = GameUi.Current;
            if (ui == null) { Fail("game"); yield break; }
            var session = ui.GetComponent<GameSession>();
            var input = ui.GetComponent<GameInput>();
            session.Clock.Speed = 0;
            yield return null;
            yield return null;

            // 3) Eksik anahtar: ekrandaki tüm metinlerde eksik metin işareti (rapor, duraklatma, ayarlarda da sayılır)
            missing += CountMissing(ui);

            // 4) Arayüz haritaya tıklamayı engelliyor mu?
            var land = SmokeTest.PickStations(session.Grid).a;
            session.CameraRig.JumpTo(new Vector2((float)land.X, (float)land.Y), 6000);
            yield return new WaitForSecondsRealtime(2f);
            var cam = session.CameraRig.Camera;
            var landScreen = (Vector2)cam.WorldToScreenPoint(new Vector3((float)land.X, 0, (float)land.Y));
            var toolbar = ui.Hud.Root.Q("toolbar");
            var toolbarScreen = PanelToScreen(ui.Document.rootVisualElement.panel, toolbar.worldBound.center);
            int before = session.Editor.Draft.Count;
            bool blocked = !input.HandleClick(toolbarScreen) && session.Editor.Draft.Count == before;
            bool landFree = !ui.Hud.BlocksScreenPoint(landScreen) && !ui.Lines.BlocksScreenPoint(landScreen);
            bool placed = landFree && input.HandleClick(landScreen) && session.Editor.Draft.Count == before + 1;
            session.Editor.Cancel();
            string gate = blocked && placed ? "ok" : $"fail(blocked={blocked} landFree={landFree} placed={placed})";

            // 4b) Depo ve filo: API ile araçsız hat → depo → araç; haritadaki depoya tıklama paneli açar.
            var (pa, pb) = SmokeTest.PickStations(session.Grid);
            var net = session.Network;
            var sa = net.AddStation(pa);
            var sb = net.AddStation(pb);
            string depotGate;
            if (!Construction.TryBuildLine(net, session.Treasury, TransitMode.Metro, Elevation.Underground,
                    new[] { sa, sb }, 2, out var demoLine))
                depotGate = "fail(line)";
            else
            {
                SmokeTest.Equip(net, session.Treasury, demoLine, 4);
                session.SyncVisuals();
                yield return null;
                net.Fleet.TryGetDepotAt(sa, TransitMode.Metro, out var demoDepot);
                var dc = DepotVisual.Center(pa, TransitMode.Metro);
                var depotScreen = (Vector2)cam.WorldToScreenPoint(new Vector3((float)dc.X, DepotVisual.BoxHeight, (float)dc.Y));
                bool clicked = input.HandleClick(depotScreen) && ui.Depot.IsOpen && ui.Depot.Shown == demoDepot.Id;
                ui.ShowLine(demoLine);
                yield return new WaitForSecondsRealtime(0.6f);   // panel kayma geçişi bitsin (görüntüler için)
                missing += CountMissing(ui);
                bool visual = session.DepotVisualCount == 1;
                bool running = net.Fleet.Service(demoLine).Running;
                depotGate = clicked && visual && running ? "ok" : $"fail(clicked={clicked} visual={visual} running={running})";
            }

            // 5) Görüntüler: 16:9 ve 21:9; sonra açık bir yıl sonu raporu
            foreach (var (w, h) in Sizes) yield return Shot(cam, UiCatalog.RuntimePanel, $"{w}x{h}", w, h);
            session.Reports.Enqueue(new YearReport(1, 3_250_000_000, 2_100_000_000, 412_000, 21_150_000_000));
            yield return new WaitForSecondsRealtime(1.3f);
            yield return Shot(cam, UiCatalog.RuntimePanel, "report", 1920, 1080);
            missing += CountMissing(ui);
            ui.Report.Close();
            yield return null;
            ui.Pause.Open();
            ui.Settings.Show();
            yield return null;
            missing += CountMissing(ui);
            ui.Settings.Hide();
            ui.Pause.Close();

            int expectedShots = 2 + Sizes.Length;
            bool ok = missing == 0 && gate == "ok" && depotGate == "ok" && _shots == expectedShots;
            string line = $"PERON_UI_OK lang={_lang} sample={sample} pointer_gate={gate} depot={depotGate} missing={missing} shots={_shots}";
            if (ok) Debug.Log(line);
            else Debug.LogError(line.Replace("PERON_UI_OK", "PERON_SMOKE_FAIL ui"));
            Application.Quit(ok ? 0 : 1);
        }

        static int CountMissing(GameUi ui) => CountMissing(ui.Document.rootVisualElement);

        static int CountMissing(VisualElement root) => root.Query<TextElement>().ToList()
            .Count(t => t.text != null && t.text.Contains(Loc.MissingMarker));

        /// <summary>Panel koordinatını (sol üst orijin) ekran koordinatına (sol alt orijin) çevirir.</summary>
        static Vector2 PanelToScreen(IPanel panel, Vector2 p)
        {
            var o = RuntimePanelUtils.ScreenToPanel(panel, Vector2.zero);
            var one = RuntimePanelUtils.ScreenToPanel(panel, Vector2.one);
            var scale = one - o;
            var topLeft = new Vector2((p.x - o.x) / scale.x, (p.y - o.y) / scale.y);
            return new Vector2(topLeft.x, Screen.height - topLeft.y);
        }

        /// <summary>
        /// Kamera ve arayüz ayrı dokulara çizilip birleştirilir (batchmode'da ekran yakalama yok). Panel hedef dokuya
        /// çizilirken yerleşim o dokunun boyutuna göre yapılır: ultrawide yerleşimi pencere olmadan denetlenir.
        /// </summary>
        IEnumerator Shot(Camera cam, PanelSettings panel, string tag, int w, int h)
        {
            var uiRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = panel.targetTexture;
            bool prevClear = panel.clearColor;
            var prevClearValue = panel.colorClearValue;
            panel.targetTexture = uiRt;
            panel.clearColor = true;
            panel.colorClearValue = new Color(0, 0, 0, 0);
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();

            var camRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var prevCam = cam.targetTexture;
            cam.targetTexture = camRt;
            cam.Render();
            cam.targetTexture = prevCam;

            var bg = Read(camRt, w, h);
            var fg = Read(uiRt, w, h);
            var a = bg.GetPixels32();
            var b = fg.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                int al = b[i].a;
                a[i].r = (byte)((b[i].r * al + a[i].r * (255 - al)) / 255);
                a[i].g = (byte)((b[i].g * al + a[i].g * (255 - al)) / 255);
                a[i].b = (byte)((b[i].b * al + a[i].b * (255 - al)) / 255);
                a[i].a = 255;
            }
            bg.SetPixels32(a);
            bg.Apply();
            Directory.CreateDirectory(_shotDir);
            File.WriteAllBytes(Path.Combine(_shotDir, $"ui-{_lang}-{tag}.png"), bg.EncodeToPNG());
            _shots++;

            panel.targetTexture = prevTarget;
            panel.clearColor = prevClear;
            panel.colorClearValue = prevClearValue;
            Destroy(bg);
            Destroy(fg);
            uiRt.Release();
            camRt.Release();
            yield return null;
        }

        static Texture2D Read(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        void Fail(string why)
        {
            Debug.LogError("PERON_SMOKE_FAIL ui " + why);
            Application.Quit(1);
        }
    }
}
