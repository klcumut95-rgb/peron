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
    /// "-smoketest play &lt;city&gt; today" bugünkü ağla açar: hat çizmez, birkaç gün ilerletip yolcu ve hat sayısını
    /// doğrular; görüntüye arayüz (hat çipleri) de eklenir. "-mode today|empty" başlangıç modunu seçer
    /// (yoksa LaunchRequest.Mode; play dumanında varsayılan Empty).
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public const int SmokeDays = 30, TodaySmokeDays = 5, MeasureFrames = 120;
        public const float SettleSeconds = 1f;

        GameSession _session;
        bool _smokeFailed;
        float _frameMs;

        /// <summary>Oturum ve girdi kurulduktan sonra çağrılır; arayüz katmanı (Peron.UI) kendini buradan bağlar.</summary>
        public static event Action<GameSession> SessionCreated;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            string city = Arg(args, "-city") ?? LaunchRequest.CityId ?? "istanbul";
            var argMode = LaunchRequest.ParseMode(Arg(args, "-mode"));
            var mode = argMode ?? LaunchRequest.Mode;
            int i = Array.IndexOf(args, "-smoketest");
            bool saveSmoke = i >= 0 && i + 2 < args.Length && args[i + 1] == "save";
            bool careerSmoke = i >= 0 && i + 2 < args.Length && args[i + 1] == "career";
            bool tutorialSmoke = i >= 0 && i + 2 < args.Length && args[i + 1] == "tutorial";
            bool nightSmoke = i >= 0 && i + 2 < args.Length && args[i + 1] == "night";
            bool smoke = saveSmoke || careerSmoke || tutorialSmoke || nightSmoke || (i >= 0 && i + 2 < args.Length && args[i + 1] == "play");
            if (saveSmoke || careerSmoke || tutorialSmoke || nightSmoke)
            {
                city = args[i + 2];
                mode = careerSmoke ? StartMode.Career : tutorialSmoke ? StartMode.Tutorial : StartMode.Today;
                Application.logMessageReceived += OnLog;
            }
            else if (smoke)
            {
                city = args[i + 2];
                mode = (i + 3 < args.Length ? LaunchRequest.ParseMode(args[i + 3]) : null) ?? argMode ?? StartMode.Empty;
                Application.logMessageReceived += OnLog;
            }

            try
            {
                Loc.UseUnityLocalization();
                // Duman testleri geliştiricinin kayıtlı ayarlarına (ör. sessize alınmış müzik) bağlı olmasın.
                if (smoke) SettingsService.Init(new MemorySettingsStore());
                _ = SettingsService.Current;   // ayarları yükle ve uygula (dil, tam ekran)
                _session = smoke ? null : OpenPendingSave();
                if (_session == null) _session = GameSession.Create(city, mode);
                SaveService.Current = new SaveService(SaveService.DefaultSlots(), _session);
                _session.gameObject.AddComponent<GameInput>().Init(_session);
                SessionCreated?.Invoke(_session);
            }
            catch (Exception e)
            {
                Fail("oturum kurulamadı: " + e);
                return;
            }
            if (saveSmoke) StartCoroutine(SaveSmoke(Arg(args, "-savedir")));
            else if (careerSmoke) StartCoroutine(CareerSmoke(Arg(args, "-shot")));
            else if (tutorialSmoke) StartCoroutine(TutorialSmoke(Arg(args, "-shot")));
            else if (nightSmoke) StartCoroutine(NightSmoke(Arg(args, "-shot")));
            else if (smoke)
                StartCoroutine(mode == StartMode.Today ? PlayTodaySmoke(Arg(args, "-shot")) : PlaySmoke(city, Arg(args, "-shot")));
        }

        /// <summary>Menüden seçilen kayıt (LaunchRequest.Save) varsa onu açar ve alanı temizler. Kayıt menüde doğrulandığı
        /// için burada başarısızlık beklenmez; olursa hata loglanır ve seçili şehirde yeni oyun açılır.</summary>
        static GameSession OpenPendingSave()
        {
            var d = LaunchRequest.Save;
            LaunchRequest.Save = null;
            if (d == null) return null;
            var e = GameSession.TryBuild(d, out var p);
            if (e == SaveError.None) return GameSession.Load(p);
            Debug.LogError("Save could not be opened: " + e);
            return null;
        }

        void OnDestroy()
        {
            SaveService.Current = null;   // menüye dönünce eski oturumun servisi kalmasın
        }

        /// <summary>"-smoketest save &lt;city&gt;": bugünkü ağla 3 gün oynar, geçici klasöre (-savedir, yoksa
        /// temporaryCachePath) slot-1'e kaydeder, dosyadan okuyup kayıttan oturum kurar; bütçe, gün ve hat sayısı eşitse 0.</summary>
        IEnumerator SaveSmoke(string dir)
        {
            yield return null;
            var s = _session;
            s.Clock.Speed = 4;
            while (s.State.Day < 3) { s.Tick(60f / s.Clock.Speed); yield return null; }
            dir ??= System.IO.Path.Combine(Application.temporaryCachePath, "save-smoke");
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            var slots = new SaveSlots(dir, id => id == s.CityId);
            var svc = new SaveService(slots, s);
            var w = svc.SaveTo("slot-1");
            if (w != SaveError.None) { Fail("kayıt yazılamadı: " + w); yield break; }
            var r = slots.Load("slot-1", out var d);
            if (r != SaveError.None) { Fail("kayıt okunamadı: " + r); yield break; }
            r = GameSession.TryBuild(d, out var p);
            if (r != SaveError.None) { Fail("kayıttan oturum kurulamadı: " + r); yield break; }
            var loaded = GameSession.Load(p);
            bool same = loaded.Treasury.Balance == s.Treasury.Balance && loaded.State.Day == s.State.Day
                        && loaded.Network.Lines.Count == s.Network.Lines.Count && loaded.Clock.Speed == 0;
            string summary = $"mode=save lines={loaded.Network.Lines.Count}/{s.Network.Lines.Count} " +
                             $"balance={loaded.Treasury.Balance}/{s.Treasury.Balance} day={loaded.State.Day}";
            Destroy(loaded.gameObject);
            if (!same) { Fail("kayıttan açılan durum farklı: " + summary); yield break; }
            Debug.Log("PERON_SMOKE_OK " + summary);
            Application.Quit(0);
        }

        /// <summary>"-smoketest career &lt;city&gt;": 1. bölüm kartını "Göreve başla" ile kapatır, kilitli tramvayın
        /// seçilemediğini doğrular; bugünkü ağa kısa bir metrobüs projesi çizer, Enter
        /// gibi kartı açar, karttaki "Meclise sun" ile onaylatır, kartı kapatır ve inşaat bitene kadar 4× hızda yürütür.</summary>
        IEnumerator CareerSmoke(string shotPath)
        {
            yield return null;
            var s = _session;
            if (s.Desk == null) { Fail("kariyer masası yok"); yield break; }
            if (s.State.Story == null) { Fail("kariyer hikâyesi yok"); yield break; }
            var start = FindButton("chapter-start");
            if (start == null || !ScreenOpen("chapter-card")) { Fail("1. bölüm kartı açılmadı"); yield break; }
            Click(start);
            yield return null;
            if (ScreenOpen("chapter-card")) { Fail("bölüm kartı kapanmadı"); yield break; }
            var input = s.GetComponent<GameInput>();
            var modeBefore = s.Editor.Mode;
            input.SelectMode(TransitMode.Tram);
            int lockedRefused = s.Editor.Mode == modeBefore ? 1 : 0;
            if (lockedRefused == 0) { Fail("kilitli tramvay seçilebildi"); yield break; }
            var pts = SmokeTest.PickProject(s.Grid, s.Network);
            s.Editor.Begin(TransitMode.Metrobus, Elevation.Surface);
            foreach (var p in pts) s.Editor.Click(p, 1);
            ProjectProposal proposal = null;
            input.ProjectProposed += p => proposal = p;
            input.Commit();
            if (proposal == null) { Fail("proje önerilemedi: " + s.Editor.PreviewIssue); yield break; }
            yield return null;
            var submit = FindButton("project-submit");
            if (submit == null) { Fail("proje kartı açılmadı"); yield break; }
            int before = s.Network.Lines.Count;
            Click(submit);
            yield return null;
            var built = s.Network.Lines.Where(l => l.Status == LineStatus.Construction).OrderBy(l => l.Id.Value).LastOrDefault();
            if (s.Network.Lines.Count != before + 1 || built == null)
            {
                Fail($"meclis onaylamadı: riders={proposal.ExpectedRiders} cost={proposal.Cost} support={s.State.Career.Support:0.0}");
                yield break;
            }
            Click(FindButton("project-edit"));   // onaydan sonra "Kapat": kart kapanır, hız geri gelir
            yield return null;
            var id = built.Id;
            bool opened = false;
            s.State.LineOpened += x => opened |= x == id;
            s.Clock.Speed = 4;
            FrameNetwork(s);
            int limit = built.BuildDaysTotal + 5;
            for (int d = 0; !opened && d < limit * 4; d++)
            {
                s.Tick(60f / s.Clock.Speed);
                yield return null;
            }
            yield return Settle(s);
            if (!string.IsNullOrEmpty(shotPath)) yield return WriteShotWithUi(s, shotPath);
            var visual = s.VisualOf(id);
            string summary = $"mode=career opened={(opened ? 1 : 0)} chapter={s.State.Story.ChapterNumber} " +
                             $"locked_refused={lockedRefused} support={s.State.Career.Support:0.0} " +
                             $"days={built.BuildDaysTotal} cost={built.TotalCost} balance={s.Treasury.Balance} frame_ms={_frameMs:0.0}";
            if (_smokeFailed) yield break;
            if (opened && visual != null && !visual.UnderConstruction)
            {
                Debug.Log("PERON_SMOKE_OK " + summary);
                Application.Quit(0);
            }
            else Fail(summary);
        }

        /// <summary>Eğitim: oyuncunun yapacağı eylemlerle 11 adımın hepsi geçilmeli; bitişte panel kapanmalı.</summary>
        IEnumerator TutorialSmoke(string shotPath)
        {
            yield return null;
            yield return null;
            var s = _session;
            for (int k = 0; k < 2; k++)
            {
                var cont = FindButton("tutorial-continue");
                if (cont == null) { Fail($"eğitim paneli/Devam yok (adım {k + 1})"); yield break; }
                Click(cont);
                yield return null;
            }
            int highlighted = 0;
            for (int f = 0; f < 30 && highlighted == 0; f++)
            {
                var heat = FindButton("heatmap-btn");
                if (heat != null && heat.ClassListContains("tutorial-highlight")) highlighted = 1;
                yield return null;
            }
            if (highlighted == 0) { Fail("ısı haritası düğmesi vurgulanmadı"); yield break; }
            s.CycleHeatmap();
            yield return null;
            var (a, b) = SmokeTest.PickStations(s.Grid);
            s.Editor.Begin(TransitMode.Metro, Elevation.Underground);
            yield return null;
            s.Editor.Click(a, 1);
            s.Editor.Click(new Float2((a.X + b.X) / 2, (a.Y + b.Y) / 2), 1);
            s.Editor.Click(b, 1);
            yield return null;
            var issue = s.Editor.PreviewIssue;
            if (s.Editor.Commit(out var id) != CommitResult.Built) { Fail("eğitim hattı kurulamadı: " + issue); yield break; }
            yield return null;
            try { SmokeTest.Equip(s.Network, s.Treasury, id, 4); }
            catch (InvalidOperationException ex) { Fail("eğitim hattına araç verilemedi: " + ex.Message); yield break; }
            yield return null;
            s.Clock.Speed = 4;
            int limit = s.Network.GetLine(id).BuildDaysTotal + 10, days = 0;
            UnityEngine.UIElements.Button free = null;
            for (; days < limit && (free = FindButton("tutorial-free")) == null; days++)
            {
                s.Tick(60f / s.Clock.Speed);
                yield return null;
            }
            if (free == null) { Fail($"eğitim bitiş adımına varılamadı: riders={s.State.LastRiders.TotalDailyRiders} days={days}"); yield break; }
            FrameNetwork(s);
            yield return Settle(s);
            if (!string.IsNullOrEmpty(shotPath)) yield return WriteShotWithUi(s, shotPath);
            Click(free);
            yield return null;
            bool closed = !ElementShown("tutorial");
            var audio = AudioDirector.Current;
            float music = audio == null ? 0f : audio.MusicVolume(MusicLayer.Pad) + audio.MusicVolume(MusicLayer.Arp);
            int sfx = audio == null ? 0 : audio.PlayedCount;
            string summary = $"mode=tutorial done=1 highlight={highlighted} closed={(closed ? 1 : 0)} days={days} " +
                             $"riders={s.State.LastRiders.TotalDailyRiders} music={music:0.00} sfx={sfx} frame_ms={_frameMs:0.0}";
            if (_smokeFailed) yield break;
            if (closed && music > 0f && !float.IsNaN(music) && sfx > 0)
            {
                Debug.Log("PERON_SMOKE_OK " + summary);
                Application.Quit(0);
            }
            else Fail(summary);
        }

        /// <summary>Öğe bir belgede var ve kendi satır içi stili onu gizlemiyor (üst öğe gizliyse alt düğme görünür sanılmasın diye).</summary>
        static bool ElementShown(string name)
        {
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                var e = root == null ? null : UnityEngine.UIElements.UQueryExtensions.Q(root, name);
                if (e != null && e.style.display != UnityEngine.UIElements.DisplayStyle.None) return true;
            }
            return false;
        }

        /// <summary>Ekran katmanı (ör. "chapter-card") açık mı: screen--hidden sınıfı yoksa açık.</summary>
        static bool ScreenOpen(string name)
        {
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                var e = root == null ? null : UnityEngine.UIElements.UQueryExtensions.Q(root, name);
                if (e != null && !e.ClassListContains("screen--hidden")) return true;
            }
            return false;
        }

        static UnityEngine.UIElements.Button FindButton(string name)
        {
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                var b = root == null ? null : UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, name);
                if (b != null && b.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.None) return b;
            }
            return null;
        }

        /// <summary>Düğmeye gerçek bir "submit" olayı yollar (fareyle tıklamakla aynı clicked yolu).</summary>
        static void Click(UnityEngine.UIElements.Button b)
        {
            if (b == null) return;
            using var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled();
            e.target = b;
            b.SendEvent(e);
        }

        /// <summary>Bugünkü ağ: hat çizmeden yüklenen ağı 4× hızda birkaç gün yürütür, ağı kadraja alıp görüntü yazar.</summary>
        IEnumerator PlayTodaySmoke(string shotPath)
        {
            yield return null;
            var s = _session;
            s.Clock.Speed = 4;
            FrameNetwork(s);
            while (s.State.Year == 1 && s.State.Day < TodaySmokeDays)
            {
                s.Tick(60f / s.Clock.Speed);
                yield return null;
            }
            yield return Settle(s);
            if (!string.IsNullOrEmpty(shotPath)) yield return WriteShotWithUi(s, shotPath);

            long riders = s.State.LastRiders.TotalDailyRiders;
            int lines = s.Network.Lines.Count;
            int vehicles = s.Network.Lines.Sum(l => s.Network.Fleet.Service(l.Id).Vehicles);
            string summary = $"mode=today lines={lines} riders={riders} vehicles={vehicles} depots={s.Network.Fleet.Depots.Count} " +
                             $"days={s.State.Day} balance={s.Treasury.Balance} frame_ms={_frameMs:0.0}";
            if (_smokeFailed) yield break;
            if (riders > 0 && lines > 0)
            {
                Debug.Log("PERON_SMOKE_OK " + summary);
                Application.Quit(0);
            }
            else Fail(summary);
        }

        /// <summary>"-smoketest night &lt;city&gt;": bugünkü ağla gecenin ortasına ilerler, duraklatır, gece görüntüsü yazar;
        /// güneş kısık, pencere ve hat emisyonu açık, değerler sonlu olmalı.</summary>
        IEnumerator NightSmoke(string shotPath)
        {
            yield return null;
            var s = _session;
            s.Clock.Speed = 1;
            s.Tick((float)((DayCycle.NightStart + DayCycle.NightEnd) / 2 * 60.0));
            s.Clock.Speed = 0;   // Settle sırasında gece kaymasın
            FrameNetwork(s);
            yield return Settle(s);
            if (!string.IsNullOrEmpty(shotPath)) yield return WriteShotWithUi(s, shotPath);
            var look = s.DayNight.Look;
            float sun = s.Style.Sun.intensity;
            var winMat = Materials.Windows(Palette.Building);
            float windows = winMat.IsKeywordEnabled("_EMISSION") ? Materials.EmissionOf(winMat).maxColorComponent : 0f;
            // Sahnedeki gerçek bir yer üstü hat tüpünün malzemesi (yer altı/inşaat saydam kalır, parlamaz).
            float glow = 0f;
            foreach (var r in FindObjectsByType<LineVisual>(FindObjectsSortMode.None).Select(v => v.GetComponent<MeshRenderer>()))
            {
                var m = r != null ? r.sharedMaterial : null;
                if (m == null || !m.name.StartsWith("Peron_G_") || !m.IsKeywordEnabled("_EMISSION")) continue;
                glow = Mathf.Max(glow, Materials.EmissionOf(m).maxColorComponent);
            }
            string summary = $"mode=night night={look.Night:0.00} frac={s.Clock.DayFraction:0.00} sun={sun:0.00} " +
                             $"windows={windows:0.00} line_glow={glow:0.00} frame_ms={_frameMs:0.0}";
            if (_smokeFailed) yield break;
            bool finite = !float.IsNaN(sun) && !float.IsNaN(windows) && !float.IsNaN(look.Sky.r);
            if (finite && look.Night > 0.99f && sun < 0.1f && windows > 0.3f && glow > 0.3f)
            {
                Debug.Log("PERON_SMOKE_OK " + summary);
                Application.Quit(0);
            }
            else Fail(summary);
        }

        /// <summary>Kamerayı hatlı durakların sınır kutusuna ortalar (16:9 kadraj).</summary>
        static void FrameNetwork(GameSession s)
        {
            var pts = s.Network.Lines.SelectMany(l => l.Stops).Distinct().Select(id => s.Network.GetStation(id).Position).ToList();
            if (pts.Count == 0) return;
            double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
            float extent = (float)Math.Max(maxX - minX, (maxY - minY) * 16.0 / 9.0);
            s.CameraRig.JumpTo(new Vector2((float)(minX + maxX) / 2, (float)(minY + maxY) / 2), Mathf.Max(4000f, 1.2f * extent));
        }

        /// <summary>Kare süresini ölçer; büyüme/pop animasyonlarının bitmesini bekler
        /// (batchmode kareleri çok kısa: en az SettleSeconds gerçek zaman geçmeli).</summary>
        IEnumerator Settle(GameSession s)
        {
            float total = 0;
            int frames = 0;
            while (frames < MeasureFrames || total < SettleSeconds || !AnimationsDone(s))
            {
                yield return null;
                total += Time.unscaledDeltaTime;
                frames++;
                if (total > 30f) break;
            }
            _frameMs = total / frames * 1000f;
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

            yield return Settle(s);
            float frameMs = _frameMs;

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

        /// <summary>Kamera ve oturumdaki arayüz belgesi ayrı dokulara çizilip birleştirilir (batchmode'da ekran
        /// yakalama yok). Arayüz belgesi yoksa yalnız kamera görüntüsü yazılır.</summary>
        IEnumerator WriteShotWithUi(GameSession s, string path)
        {
            var doc = s.GetComponentInChildren<UnityEngine.UIElements.UIDocument>();
            var panel = doc != null ? doc.panelSettings : null;
            if (panel == null) { WriteShot(s.CameraRig.Camera, path); yield break; }
            const int w = 1920, h = 1080;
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

            var cam = s.CameraRig.Camera;
            var camRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var prevCam = cam.targetTexture;
            cam.targetTexture = camRt;
            cam.Render();
            cam.targetTexture = prevCam;
            var bg = ReadRt(camRt, w, h);
            var fg = ReadRt(uiRt, w, h);
            panel.targetTexture = prevTarget;
            panel.clearColor = prevClear;
            panel.colorClearValue = prevClearValue;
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
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, bg.EncodeToPNG());
            Destroy(bg);
            Destroy(fg);
            uiRt.Release();
            camRt.Release();
            Debug.Log("PERON_SHOT ok " + path);
        }

        static Texture2D ReadRt(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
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
