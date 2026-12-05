using System.Collections.Generic;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// Oyun sahnesinin UI Toolkit kökü: UIDocument kurar, her karede göstergeyi oturumdan yazar ve düğmeleri
    /// GameInput'a bağlar. GameBootstrap.SessionCreated ile kendiliğinden eklenir.
    /// </summary>
    [DefaultExecutionOrder(-10)]   // Esc'yi GameInput taslağı iptal etmeden önce görür
    public sealed class GameUi : MonoBehaviour
    {
        GameSession _session;
        readonly ModalGate _modal = new ModalGate();
        GameInput _input;
        UIDocument _doc;

        public HudView Hud { get; private set; }
        public LinePanelView Lines { get; private set; }
        public DepotPanelView Depot { get; private set; }
        readonly HashSet<int> _limitedWarned = new HashSet<int>();
        public YearReportView Report { get; private set; }
        public PauseMenuView Pause { get; private set; }
        public SettingsView Settings { get; private set; }
        public SaveListView Saves { get; private set; }
        /// <summary>Kariyerde proje sunum kartı; serbest oyunda null.</summary>
        public ProjectCardView Project { get; private set; }
        public ProjectFlow Projects { get; private set; }
        public ChapterCardView Chapter { get; private set; }
        public StoryFlow Story { get; private set; }
        public PromiseListView Promises { get; private set; }
        /// <summary>Eğitim modunda yeni oturumun paneli; aksi halde null.</summary>
        public TutorialView Tutorial { get; private set; }
        readonly AudioCueTracker _cues = new AudioCueTracker();
        AchievementTracker _achievements;
        OverlayPause _overlayPause;

        /// <summary>Bu oturumun başarım takipçisi (testler ve duman okur).</summary>
        public AchievementTracker Achievements => _achievements;
        int _listedVersion = -1, _listedDay = -1;
        RiderReport _listedRiders;
        const int MaxCrowdedToasts = 3;
        bool _crowdedPrimed;
        readonly HashSet<int> _crowdedWarned = new HashSet<int>();
        public UIDocument Document => _doc;
        public static GameUi Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Hook()
        {
            GameBootstrap.SessionCreated -= Attach;
            GameBootstrap.SessionCreated += Attach;
        }

        static void Attach(GameSession session) => session.gameObject.AddComponent<GameUi>().Init(session);

        public void Init(GameSession session)
        {
            _session = session;
            _input = session.GetComponent<GameInput>();
            var catalog = UiCatalog.Load();
            _doc = CreateDocument(transform, "GameUI", UiCatalog.RuntimePanel, catalog.Hud, 0);
            Hud = new HudView(_doc.rootVisualElement);
            Hud.SpeedClicked += s => _input.SetSpeed(s);
            Hud.ModeClicked += m => _input.SelectMode(m);
            Hud.ElevationClicked += e => _input.SetElevation(e);
            Hud.HeatmapClicked += () => _session.CycleHeatmap();

            var lines = catalog.LinePanel.Instantiate();
            lines.pickingMode = PickingMode.Ignore;
            lines.style.position = Position.Absolute;
            lines.style.left = 0; lines.style.top = 0; lines.style.right = 0; lines.style.bottom = 0;
            _doc.rootVisualElement.Add(lines);
            Lines = new LinePanelView(lines);
            Lines.LineSelected += ShowLine;
            Lines.HeadwayStepped += StepHeadway;
            Lines.DeleteConfirmed += DeleteShownLine;
            Lines.DepotOpenRequested += ShowDepot;
            Lines.DepotBuildRequested += BuildDepotForShownLine;

            var depot = catalog.DepotPanel.Instantiate();
            depot.pickingMode = PickingMode.Ignore;
            depot.style.position = Position.Absolute;
            depot.style.left = 0; depot.style.top = 0; depot.style.right = 0; depot.style.bottom = 0;
            _doc.rootVisualElement.Add(depot);
            Depot = new DepotPanelView(depot) { LineLabelOf = id => LineLabel.For(_session.Network.GetLine(id), _session.Network) };
            Depot.Buy += (model, count) =>
            {
                if (!CareerRules.CanBuy(_session.State, model))
                {
                    _session.Notify(TextKeys.LockedModel, Loc.Get(VehicleCatalog.Get(model).NameKey),
                        CareerRules.UnlockChapter(_session.State, model));
                    return;
                }
                OnFleet((f, d) => f.Buy(d, model, count, _session.Treasury),
                TextKeys.VehicleBought, Loc.Get(VehicleCatalog.Get(model).NameKey) + " × " + count);
            };
            Depot.Sell += model => OnFleet((f, d) => f.Sell(d, model, 1, _session.Treasury),
                TextKeys.VehicleSold, Loc.Get(VehicleCatalog.Get(model).NameKey));
            Depot.Assign += (line, model, delta) => OnFleet((f, d) => f.Assign(d, line, model, delta), null);
            Depot.Move += (from, to, model) => OnFleet((f, d) => f.Move(d, from, to, model, 1), null);
            Depot.Upgrade += () => OnFleet((f, d) => f.UpgradeDepot(d, _session.Treasury), TextKeys.DepotUpgraded);
            Depot.Remove += () =>
            {
                if (OnFleet((f, d) => f.RemoveDepot(d, _session.Treasury), TextKeys.DepotRemoved)) Depot.Hide();
            };
            if (_input != null)
            {
                _input.DepotClicked += ShowDepot;
                _input.LineBuilt += ShowLine;
            }
            // Proje hattı araçsız açılınca (başka hat paneli açık değilse) paneli aç: "Araç yok" + depo yolu görünür.
            _session.LineNeedsVehicles += id =>
            {
                if (Lines.Shown == null) ShowLine(id);
            };

            var report = catalog.YearReport.Instantiate();
            report.pickingMode = PickingMode.Ignore;
            report.style.position = Position.Absolute;
            report.style.left = 0; report.style.top = 0; report.style.right = 0; report.style.bottom = 0;
            _doc.rootVisualElement.Add(report);
            Report = new YearReportView(report);
            Report.Closed += () => _session.Reports.Close();
            _session.Reports.Opened += r => Report.Show(r, _session.Reports.History);
            if (_session.Reports.Current != null) Report.Show(_session.Reports.Current, _session.Reports.History);

            Pause = new PauseMenuView(MenuUi.AddScreen(_doc.rootVisualElement, catalog.PauseMenu), _session.Clock);
            Settings = new SettingsView(MenuUi.AddScreen(_doc.rootVisualElement, catalog.Settings), SettingsService.Current,
                SettingsService.Volume);
            Pause.SettingsRequested += () => { SettingsService.SyncFullscreenFromScreen(); Settings.Show(); };
            Pause.MainMenuRequested += () =>
            {
                if (SaveService.Current != null && !SaveService.Current.TryLeaveToMenu()) return;   // uyarı toast'ı görünsün
                Pause.Close();
                AudioDirector.LoadScene(Boot.MenuSceneName);
            };
            Saves = new SaveListView(MenuUi.AddScreen(_doc.rootVisualElement, catalog.SaveList), CityPackage.ListCities(),
                () => _session.IsDirty);
            Pause.SaveRequested += () => { if (SaveService.Current != null) Saves.Open(SaveListMode.Save, SaveService.Current.Slots.List()); };
            Pause.LoadRequested += () => { if (SaveService.Current != null) Saves.Open(SaveListMode.Load, SaveService.Current.Slots.List()); };
            Saves.SaveChosen += slot => SaveService.Current?.SaveTo(slot);
            Saves.LoadChosen += slot =>
            {
                var svc = SaveService.Current;
                if (svc == null) return;
                SaveService.LoadAndSwitch(svc.Slots, slot, e =>
                {
                    Saves.Open(SaveListMode.Load, svc.Slots.List());
                    Saves.ShowError(e);
                });
            };
            if (_session.Desk != null && catalog.ProjectCard != null)
            {
                Project = new ProjectCardView(MenuUi.AddScreen(_doc.rootVisualElement, catalog.ProjectCard));
                Projects = new ProjectFlow(Project, _session.Desk, _session.Clock, (k, a) => _session.Notify(k, a));
                Projects.Approved += ShowLine;
                if (_input != null) _input.ProjectProposed += Projects.Open;
            }
            Promises = new PromiseListView(Hud.Root);
            var state = _session.State;
            // Kariyerde vaat paneli solda: hat listesi onun sağına geçer (üst üste binmesin).
            if (state.Story != null) _doc.rootVisualElement.Q("line-list")?.AddToClassList("line-list--beside-promises");
            if (state.Story != null && catalog.ChapterCard != null)
            {
                Chapter = new ChapterCardView(MenuUi.AddScreen(_doc.rootVisualElement, catalog.ChapterCard));
                Story = new StoryFlow(Chapter, _session.Reports, _session.Clock, state, (k, a) => _session.Notify(k, a));
                Promises.AdvanceRequested += () => state.Story?.Advance(state, CareerState.AbsoluteDay(state.Year, state.Day));
                Report.Story = state.Story;
                // Yeni kariyerin ilk karesi: 1. bölümün kartı.
                if (state.Year == 1 && state.Day == 0 && state.Story.ChapterNumber == 1 && state.Story.KeptCount == 0)
                    Story.ShowCurrent();
            }
            if (_session.Mode == StartMode.Tutorial && state.Year == 1 && state.Day == 0 && _session.Network.Lines.Count == 0)
            {
                Tutorial = new TutorialView(Hud.Root, new TutorialState());
                Tutorial.Closed += () => TutorialView.Highlight(_doc.rootVisualElement, null);
                Tutorial.MenuRequested += () =>
                {
                    SaveService.Current?.TryLeaveToMenu();   // otomatik kayıt: "Devam et" eğitim şehrini açar; sonuç yok sayılır
                    AudioDirector.LoadScene(Boot.MenuSceneName);
                };
            }
            AudioDirector.Ensure();
            AudioCues.AttachClicks(_doc.rootVisualElement);
            if (_input != null) _input.LineBuilt += _ => AudioDirector.Current?.Play(Sfx.Reward);
            state.LineOpened += _ => AudioDirector.Current?.Play(Sfx.Reward);
            state.StoryChanged += e => AudioDirector.Current?.Play(AudioCues.ForStory(e.Kind));
            WireSteam(state);
            Pause.QuitRequested += Application.Quit;
            Settings.Back += () => Settings.Hide();
            UiScale.Bind(SettingsService.Current, UiCatalog.RuntimePanel);

            if (_input != null) _input.Suspended = () => _modal.Blocks(Time.frameCount, Report.IsOpen || Pause.IsOpen || ProjectOpen || StoryOpen);
            if (_input != null)
                _input.PointerBlocked = p => Report.IsOpen || ProjectOpen || StoryOpen || Hud.BlocksScreenPoint(p) || Lines.BlocksScreenPoint(p)
                                             || Depot.BlocksScreenPoint(p);
            Current = this;
        }

        /// <summary>Etkin olmayan nesnede kurar ki UIDocument ağacı ilk OnEnable'da doğru ayarlarla oluşsun.</summary>
        public static UIDocument CreateDocument(Transform parent, string name, PanelSettings panel, VisualTreeAsset tree, float sortOrder)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = tree;
            doc.sortingOrder = sortOrder;
            go.SetActive(true);
            doc.rootVisualElement.pickingMode = PickingMode.Ignore;
            return doc;
        }

        /// <summary>Müzik bağlamı (açık hat, duraklatma, açık rapor/kart), ortam (kamera uzaklığı) ve olay sesleri.</summary>
        void UpdateAudio()
        {
            var dir = AudioDirector.Current;
            if (dir == null) return;
            int open = 0;
            foreach (var l in _session.Network.Lines) if (l.Status == LineStatus.Open) open++;
            bool modal = Report.IsOpen || StoryOpen || ProjectOpen;
            // Rapor/kart açıkken saat durur; bu, oyuncunun duraklatması sayılmaz (yalnız kısma, süzgeç yok).
            dir.SetMusicContext(open, (_session.Clock.Speed == 0 && !modal) || Pause.IsOpen, modal);
            if (_session.CameraRig != null)
            {
                var (hum, waves) = AudioCues.Ambient(_session.CameraRig.State.Distance);
                dir.SetAmbient(hum, waves);
            }
            foreach (var s in _cues.Step(_session.Editor.Draft.Count, _session.Toasts.Visible(Time.unscaledTimeAsDouble),
                         modal || Pause.IsOpen))
                dir.Play(s);
        }

        bool ProjectOpen => Projects != null && Projects.IsOpen;
        bool StoryOpen => Story != null && Story.IsOpen;

        void Update()
        {
            if (_session == null || Hud == null) return;
            Hud.Render(HudState.From(_session.State, _session.Treasury, _session.Clock, _session.Editor));
            Hud.RenderToasts(_session.Toasts.Visible(Time.unscaledTimeAsDouble));
            Hud.SetHeatmap(_session.Heatmap);
            var st = _session.State;
            Promises?.Render(st.Story, st, CareerState.AbsoluteDay(st.Year, st.Day));
            Story?.Pump();
            UpdateAudio();
            if (_achievements != null && _achievements.WantsNetwork)
            {
                int open = 0;
                foreach (var l in _session.Network.Lines) if (l.Status == LineStatus.Open) open++;
                _achievements.OnNetwork(open, st.LastRiders.TotalDailyRiders);
            }
            if (Tutorial != null && !Tutorial.State.Finished)
            {
                Tutorial.State.Update(TutorialView.FactsOf(_session));
                Tutorial.Render();
                if (Time.frameCount % 10 == 0 && !Tutorial.State.Finished)
                    TutorialView.Highlight(_doc.rootVisualElement, Tutorial.State.Current.Highlight);
            }
            else Tutorial?.Render();

            var net = _session.Network;
            // İnşaat yüzdesi her gün değişir: inşaattaki hat varken liste ve panel gün başına da yenilenir.
            int day = CareerState.AbsoluteDay(_session.State.Year, _session.State.Day);
            bool building = _listedDay != day && net.Lines.Any(l => l.Status == LineStatus.Construction);
            // Yolcu raporu ağ değişince yenilenir (duraklatılmışken araç eklemek de uyarıyı hemen kaldırsın);
            // kalabalık işaretleri ve paneldeki yolcu sayısı onunla güncellenir. Aynı sürümde RefreshRiders hiçbir şey yapmaz.
            if (_listedVersion != net.Version) _session.State.RefreshRiders();
            var riders = _session.State.LastRiders;
            if (_listedVersion != net.Version || building || !ReferenceEquals(_listedRiders, riders))
            {
                _listedVersion = net.Version;
                _listedDay = day;
                _listedRiders = riders;
                Lines.RenderList(net.Lines.OrderBy(l => l.Id.Value)
                    .Select(l => new LineChip(l.Id, l.Mode, Palette.ColorOf(l), LineLabel.For(l, _session.Network),
                        l.Status == LineStatus.Construction ? LineLabel.BuildPercent(l) : (int?)null,
                        riders.OvercrowdedLines.Contains(l.Id))).ToList());
                if (Lines.Shown is LineId shown)
                {
                    if (net.Lines.Any(l => l.Id == shown)) ShowLine(shown);
                    else Lines.Hide();
                }
                if (Depot.Shown is DepotId shownDepot)
                {
                    if (net.Fleet.Depots.Any(d => d.Id == shownDepot)) ShowDepot(shownDepot);
                    else Depot.Hide();
                }
                WarnFleetLimited();
                WarnCrowded(riders);
            }
            if (Lines.IsOpen && _session.Editor.IsDrawing) Lines.Hide();
            if (Depot.IsOpen && _session.Editor.IsDrawing) Depot.Hide();
            Lines.Tick();
            Hud.SetLinePanelOpen(Lines.IsOpen);
            var kb = Keyboard.current;
            if (Report.IsOpen)
            {
                Report.Tick(Time.unscaledDeltaTime);
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                {
                    Report.Close();
                    _modal.MarkClosed(Time.frameCount);   // aynı tuş GameInput'ta taslağı açmasın/silmesin
                }
                return;
            }
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
            if (ProjectOpen)
            {
                if (esc)
                {
                    Projects.Close();   // Düzenle gibi: taslak kalır
                    _modal.MarkClosed(Time.frameCount);
                }
                return;
            }
            if (StoryOpen)
            {
                if (esc && Story.HandleEscape()) _modal.MarkClosed(Time.frameCount);
                return;
            }
            if (Pause.IsOpen)
            {
                if (esc)
                {
                    if (Settings.Visible) Settings.Hide();
                    else if (Saves.Visible) Saves.Hide();
                    else Pause.Close();
                    _modal.MarkClosed(Time.frameCount);
                }
                return;
            }
            if (!esc) return;
            if (Depot.IsOpen) Depot.Hide();
            else if (Lines.IsOpen) Lines.Hide();
            else if (!_session.Editor.IsDrawing) Pause.Open();   // çizim varken Esc taslağı iptal eder (GameInput)
        }

        public void ShowDepot(DepotId id)
        {
            Depot.Show(DepotPanelModel.From(_session.Network.Fleet, _session.Network, id, _session.State));
        }

        void BuildDepotForShownLine(StationId station)
        {
            if (!(Lines.Shown is LineId id)) return;
            var mode = _session.Network.GetLine(id).Mode;
            var r = _session.Network.Fleet.BuildDepot(station, mode, _session.Treasury, out var depot);
            if (r == FleetResult.AlreadyExists && _session.Network.Fleet.TryGetDepotAt(station, mode, out var existing))
            {
                ShowDepot(existing.Id);
                return;
            }
            if (r != FleetResult.Ok)
            {
                _session.Notify(TextKeys.For(r));
                return;
            }
            _session.Notify(TextKeys.DepotBuilt);
            ShowDepot(depot);
        }

        /// <summary>Filo işlemini uygular; başarıda okKey'i (varsa), başarısızlıkta nedeni bildirir.</summary>
        bool OnFleet(System.Func<Fleet, DepotId, FleetResult> op, string okKey, params object[] args)
        {
            if (!(Depot.Shown is DepotId depot)) return false;   // panel kapalıyken gelen tıklama
            var r = op(_session.Network.Fleet, depot);
            if (r == FleetResult.Ok)
            {
                if (okKey != null) _session.Notify(okKey, args);
                return true;
            }
            _session.Notify(TextKeys.For(r));
            return false;
        }

        /// <summary>Gerçekleşen sefer aralığı hedefin üstüne çıkan hat için bir kez uyarı (düzelince yeniden kurulur).</summary>
        void WarnFleetLimited()
        {
            var net = _session.Network;
            var live = new HashSet<int>();
            foreach (var l in net.Lines)
            {
                live.Add(l.Id.Value);
                var s = net.Fleet.Service(l.Id);
                bool limited = s.Running && s.HeadwayMinutes > l.TargetHeadwayMinutes + 1e-9;
                if (!limited) { _limitedWarned.Remove(l.Id.Value); continue; }
                if (!_limitedWarned.Add(l.Id.Value)) continue;
                _session.Notify(TextKeys.HeadwayLimited, LineLabel.For(l, _session.Network),
                    Loc.Get("line.minutes", Fmt.Count((long)System.Math.Round(s.HeadwayMinutes), Loc.Language)));
            }
            _limitedWarned.RemoveWhere(id => !live.Contains(id));
        }

        /// <summary>Talebi kapasitesini aşan hat için bir kez bildirim; kalabalık geçince yeniden kurulur.</summary>
        void WarnCrowded(RiderReport riders)
        {
            var net = _session.Network;
            var crowded = new HashSet<int>();
            var fresh = new List<LineId>();
            foreach (var id in riders.OvercrowdedLines)
            {
                if (!net.Lines.Any(l => l.Id == id)) continue;
                crowded.Add(id.Value);
                if (_crowdedWarned.Add(id.Value)) fresh.Add(id);
            }
            _crowdedWarned.RemoveWhere(v => !crowded.Contains(v));
            // Oturumun ilk listesi (yeni oyun ya da kayıttan yükleme): zaten kalabalık olanlar sessizce işaretlenir,
            // çip ve panel yine gösterir; bildirim yalnız sonradan kalabalığa düşen hatlar için.
            if (!_crowdedPrimed) { _crowdedPrimed = true; return; }
            // Bugünkü ağda ilk gün onlarca hat birden kalabalık olabilir: bildirim yağmuru yerine tek özet.
            if (fresh.Count > MaxCrowdedToasts)
                _session.Notify("line.crowded_many", Fmt.Count(fresh.Count, Loc.Language));
            else
                foreach (var id in fresh) _session.Notify("line.crowded_toast", LineLabel.For(net.GetLine(id), net));
        }

        public void ShowLine(LineId id)
        {
            var line = _session.Network.GetLine(id);
            Lines.Show(LinePanelModel.From(line, _session.Network, _session.State.LastRiders), Palette.ColorOf(line));
        }

        void StepHeadway(int direction)
        {
            if (!(Lines.Shown is LineId id)) return;
            var m = LinePanelModel.From(_session.Network.GetLine(id), _session.Network);
            double next = LinePanelModel.StepHeadway(m.TargetHeadway, direction);
            if (System.Math.Abs(next - m.TargetHeadway) < 1e-9) return;
            _session.Network.SetHeadway(id, next);
            _session.Notify(TextKeys.HeadwaySet, Loc.Get("line.minutes", Fmt.Count((long)System.Math.Round(next), Loc.Language)));
        }

        void DeleteShownLine()
        {
            if (!(Lines.Shown is LineId id)) return;
            var refund = Construction.RemoveLine(_session.Network, _session.Treasury, id);
            Lines.Hide();
            if (refund.HasValue) _session.Notify(TextKeys.LineRemoved, Fmt.Count(refund.Value, Loc.Language));
        }

        /// <summary>Başarımlar (oyun olaylarından; Steam'de açık olanlar yeniden bildirilmez) ve overlay duraklatması.</summary>
        void WireSteam(SimulationState state)
        {
            var steam = SteamService.Ensure();
            bool scratch = _session.Mode == StartMode.Empty || _session.Mode == StartMode.Tutorial;
            _achievements = new AchievementTracker(scratch, steam.UnlockedAchievements());
            _achievements.Unlocked += id => SteamService.Current?.Unlock(id);
            state.LineOpened += _ => _achievements.OnLineOpenedByPlayer();
            state.StoryChanged += e => _achievements.OnStory(e, _session.CityId);
            state.YearEnded += _ => _achievements.OnYearEnded();
            if (Tutorial != null)
                Tutorial.State.Changed += () =>
                {
                    if (Tutorial.State.Finished) _achievements.OnTutorialFinished(Tutorial.State.Skipped);
                };
            _overlayPause = new OverlayPause(_session.Clock);
            steam.OverlayChanged += OnOverlay;
        }

        void OnOverlay(bool active) => _overlayPause?.OnOverlay(active);

        void OnDestroy()
        {
            if (SteamService.Current != null) SteamService.Current.OverlayChanged -= OnOverlay;
            Hud?.Dispose();
            Lines?.Dispose();
            Depot?.Dispose();
            Report?.Dispose();
            Pause?.Dispose();
            Settings?.Dispose();
            Saves?.Dispose();
            UiScale.Unbind();
            if (Current == this) Current = null;
        }
    }
}
