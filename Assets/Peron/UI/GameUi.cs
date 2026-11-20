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
        public YearReportView Report { get; private set; }
        public PauseMenuView Pause { get; private set; }
        public SettingsView Settings { get; private set; }
        int _listedVersion = -1;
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
            Settings = new SettingsView(MenuUi.AddScreen(_doc.rootVisualElement, catalog.Settings), SettingsService.Current);
            Pause.SettingsRequested += () => { SettingsService.SyncFullscreenFromScreen(); Settings.Show(); };
            Pause.MainMenuRequested += () => { Pause.Close(); SceneManager.LoadScene(Boot.MenuSceneName); };
            Pause.QuitRequested += Application.Quit;
            Settings.Back += () => Settings.Hide();
            UiScale.Bind(SettingsService.Current, UiCatalog.RuntimePanel);

            if (_input != null) _input.Suspended = () => _modal.Blocks(Time.frameCount, Report.IsOpen || Pause.IsOpen);
            if (_input != null)
                _input.PointerBlocked = p => Report.IsOpen || Hud.BlocksScreenPoint(p) || Lines.BlocksScreenPoint(p);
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

        void Update()
        {
            if (_session == null || Hud == null) return;
            Hud.Render(HudState.From(_session.State, _session.Treasury, _session.Clock, _session.Editor));
            Hud.RenderToasts(_session.Toasts.Visible(Time.unscaledTimeAsDouble));
            Hud.SetHeatmap(_session.Heatmap);

            var net = _session.Network;
            if (_listedVersion != net.Version)
            {
                _listedVersion = net.Version;
                Lines.RenderList(net.Lines.OrderBy(l => l.Id.Value)
                    .Select(l => new LineChip(l.Id, l.Mode, Palette.LineColor(l.Id.Value))).ToList());
                if (Lines.Shown is LineId shown)
                {
                    if (net.Lines.Any(l => l.Id == shown)) ShowLine(shown);
                    else Lines.Hide();
                }
            }
            if (Lines.IsOpen && _session.Editor.IsDrawing) Lines.Hide();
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
            if (Pause.IsOpen)
            {
                if (esc)
                {
                    if (Settings.Visible) Settings.Hide();
                    else Pause.Close();
                    _modal.MarkClosed(Time.frameCount);
                }
                return;
            }
            if (!esc) return;
            if (Lines.IsOpen) Lines.Hide();
            else if (!_session.Editor.IsDrawing) Pause.Open();   // çizim varken Esc taslağı iptal eder (GameInput)
        }

        void ShowLine(LineId id)
        {
            var line = _session.Network.GetLine(id);
            Lines.Show(LinePanelModel.From(line, _session.Network), Palette.LineColor(id.Value));
        }

        void StepHeadway(int direction)
        {
            if (!(Lines.Shown is LineId id)) return;
            var m = LinePanelModel.From(_session.Network.GetLine(id), _session.Network);
            double next = LinePanelModel.StepHeadway(m.HeadwayMinutes, direction, m.MinHeadway);
            if (System.Math.Abs(next - m.HeadwayMinutes) < 1e-9) return;
            _session.Network.SetHeadway(id, next);
            _session.Notify(TextKeys.HeadwaySet, Loc.Get("line.minutes", Fmt.Count((long)System.Math.Round(next), Loc.Language)));
        }

        void DeleteShownLine()
        {
            if (!(Lines.Shown is LineId id)) return;
            _session.Network.RemoveLine(id);
            _session.Network.RemoveUnusedStations();
            Lines.Hide();
            _session.Notify(TextKeys.LineRemoved);
        }

        void OnDestroy()
        {
            Hud?.Dispose();
            Lines?.Dispose();
            Report?.Dispose();
            Pause?.Dispose();
            Settings?.Dispose();
            UiScale.Unbind();
            if (Current == this) Current = null;
        }
    }
}
