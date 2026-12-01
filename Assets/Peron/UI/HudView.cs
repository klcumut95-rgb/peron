using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// Hud.uxml'i HudState'ten yazar. Metinler Loc'tan, sayılar Fmt'den; dil değişince son durumu yeniden çizer.
    /// </summary>
    public sealed class HudView : IDisposable
    {
        static readonly int[] Speeds = { 0, 1, 2, 4 };
        /// <summary>Destek oku: 30 günlük değişim bu puandan büyükse ▲, eksiğinden küçükse ▼.</summary>
        public const double SupportTrendThreshold = 0.5;

        readonly VisualElement _root;
        readonly Label _budgetLabel, _budget, _date, _ridersLabel, _riders, _draftStops, _draftCost, _draftIssue, _draftHint,
            _toolsLabel, _levelLabel, _attribution, _support, _supportTrend;
        readonly Button _heatmap;
        readonly VisualElement _draftPanel, _toasts, _supportStat;
        readonly Dictionary<int, Button> _speedButtons = new Dictionary<int, Button>();
        readonly Dictionary<TransitMode, Button> _modeButtons = new Dictionary<TransitMode, Button>();
        readonly Dictionary<Elevation, Button> _elevButtons = new Dictionary<Elevation, Button>();
        readonly Dictionary<long, Label> _toastLabels = new Dictionary<long, Label>();
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();

        HudState? _last;
        IReadOnlyList<Toast> _lastToasts;
        HeatmapMode _heatmapMode;

        public event Action<int> SpeedClicked;
        public event Action<TransitMode> ModeClicked;
        public event Action<Elevation> ElevationClicked;
        public event Action HeatmapClicked;

        public VisualElement Root => _root;
        public VisualElement[] PointerBlockers { get; }

        public HudView(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _budgetLabel = Q<Label>("hud-budget-label");
            _budget = Q<Label>("hud-budget");
            _date = Q<Label>("hud-date");
            _ridersLabel = Q<Label>("hud-riders-label");
            _riders = Q<Label>("hud-riders");
            _draftPanel = Q<VisualElement>("draft-panel");
            _draftStops = Q<Label>("draft-stops");
            _draftCost = Q<Label>("draft-cost");
            _draftIssue = Q<Label>("draft-issue");
            _draftHint = Q<Label>("draft-hint");
            _toolsLabel = Q<Label>("tools-label");
            _levelLabel = Q<Label>("level-label");
            _attribution = Q<Label>("attribution");
            _heatmap = Q<Button>("heatmap-btn");
            _toasts = Q<VisualElement>("toasts");
            _supportStat = Q<VisualElement>("hud-support-stat");
            _support = Q<Label>("hud-support");
            _supportTrend = Q<Label>("hud-support-trend");
            _supportStat.style.display = DisplayStyle.None;

            foreach (int s in Speeds)
            {
                var b = Q<Button>("hud-speed-" + s);
                int speed = s;
                _actions[b.name] = () => SpeedClicked?.Invoke(speed);
                _speedButtons[s] = b;
            }
            foreach (TransitMode m in Enum.GetValues(typeof(TransitMode)))
            {
                var b = Q<Button>("tool-mode-" + TextKeys.Snake(m.ToString()));
                var mode = m;
                _actions[b.name] = () => ModeClicked?.Invoke(mode);
                _modeButtons[m] = b;
            }
            foreach (Elevation e in Enum.GetValues(typeof(Elevation)))
            {
                var b = Q<Button>("tool-elev-" + TextKeys.Snake(e.ToString()));
                var elev = e;
                _actions[b.name] = () => ElevationClicked?.Invoke(elev);
                _elevButtons[e] = b;
            }
            _actions[_heatmap.name] = () => HeatmapClicked?.Invoke();
            foreach (var name in _actions.Keys)
            {
                string n = name;
                _root.Q<Button>(n).clicked += () => Press(n);
            }

            // Odak almasın: Enter (hattı aç) odaktaki düğmeyi yeniden tetiklemesin.
            _root.Query<Button>().ForEach(b => b.focusable = false);
            var blockers = new System.Collections.Generic.List<VisualElement>
                { Q<VisualElement>("stats"), Q<VisualElement>("controls"), Q<VisualElement>("toolbar"), _draftPanel };
            var promises = _root.Q("promises");
            if (promises != null) blockers.Add(promises);
            var tutorial = _root.Q("tutorial");
            if (tutorial != null) blockers.Add(tutorial);
            PointerBlockers = blockers.ToArray();
            Loc.Changed += OnLanguageChanged;
            WriteStaticTexts();
        }

        T Q<T>(string name) where T : VisualElement =>
            _root.Q<T>(name) ?? throw new InvalidOperationException("Hud.uxml öğesi eksik: " + name);

        /// <summary>Adı verilen düğmenin tıklama eylemi (düğmeler buradan geçer; testler doğrudan çağırır).</summary>
        public bool Press(string buttonName)
        {
            if (!_actions.TryGetValue(buttonName, out var a)) return false;
            var b = _root.Q<Button>(buttonName);
            if (b != null && !b.enabledSelf) return false;
            a();
            return true;
        }

        public void Dispose() => Loc.Changed -= OnLanguageChanged;

        /// <summary>Hat paneli açıkken bildirimler panelin soluna kayar.</summary>
        public void SetLinePanelOpen(bool open) => _toasts.EnableInClassList("toasts--beside-panel", open);

        void OnLanguageChanged()
        {
            WriteStaticTexts();
            if (_last.HasValue) Render(_last.Value);
            if (_lastToasts != null)
                foreach (var t in _lastToasts)
                    if (_toastLabels.TryGetValue(t.Serial, out var l)) l.text = Loc.Get(t.Key, t.Args);
            SetHeatmap(_heatmapMode);
        }

        void WriteStaticTexts()
        {
            _budgetLabel.text = Loc.Get("hud.budget");
            _ridersLabel.text = Loc.Get("hud.riders");
            _toolsLabel.text = Loc.Get("hud.tools");
            _levelLabel.text = Loc.Get("hud.level");
            _draftHint.text = Loc.Get("hud.draft_hint");
            _speedButtons[0].text = Loc.Get("hud.speed.pause");
            foreach (int s in Speeds) if (s > 0) _speedButtons[s].text = Loc.Get("hud.speed.x", s);
            foreach (var kv in _modeButtons) kv.Value.text = Loc.Get(TextKeys.For(kv.Key));
            foreach (var kv in _elevButtons) kv.Value.text = Loc.Get(TextKeys.For(kv.Key));
            _attribution.text = Loc.Get("attrib.osm");
            SetHeatmap(_heatmapMode);
        }

        public void Render(HudState s)
        {
            _last = s;
            string lang = Loc.Language;
            _budget.text = Fmt.Money(s.Balance, lang);
            _budget.EnableInClassList("error", s.Balance < 0);
            _date.text = Loc.Get("hud.date", s.Year, s.Day + 1);
            _riders.text = Fmt.Count(s.DailyRiders, lang);
            _supportStat.style.display = s.Support.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (s.Support is double support)
            {
                _support.text = Loc.Get("hud.support", Fmt.Count((long)Math.Round(support), lang));
                _supportTrend.text = s.SupportTrend > SupportTrendThreshold ? Loc.Get("hud.support_up")
                    : s.SupportTrend < -SupportTrendThreshold ? Loc.Get("hud.support_down") : "";
                _supportTrend.EnableInClassList("hud-support-trend--up", s.SupportTrend > SupportTrendThreshold);
                _supportTrend.EnableInClassList("error", s.SupportTrend < -SupportTrendThreshold);
            }
            foreach (var kv in _speedButtons) kv.Value.EnableInClassList("btn--active", kv.Key == s.Speed);
            var allowed = ModeCatalog.Get(s.Mode).AllowedElevations;
            foreach (var kv in _modeButtons)
            {
                kv.Value.EnableInClassList("btn--active", kv.Key == s.Mode);
                kv.Value.EnableInClassList("tool--locked", s.LockedModes.Contains(kv.Key));
            }
            foreach (var kv in _elevButtons)
            {
                kv.Value.EnableInClassList("btn--active", kv.Key == s.Elevation);
                kv.Value.SetEnabled(allowed.Contains(kv.Key));
            }

            _draftPanel.style.display = s.Drawing ? DisplayStyle.Flex : DisplayStyle.None;
            if (s.Drawing)
            {
                _draftStops.text = Loc.Get("hud.draft_stops", s.DraftStops);
                _draftCost.text = s.DraftStops >= 2 ? Loc.Get("hud.draft_cost", Fmt.Money(s.DraftCost, lang)) : "";
                _draftIssue.text = s.IssueKey != null ? Loc.Get(s.IssueKey) : "";
                _draftIssue.style.display = s.IssueKey != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public void SetHeatmap(HeatmapMode mode)
        {
            _heatmapMode = mode;
            string key = mode == HeatmapMode.Population ? "hud.heatmap.population"
                : mode == HeatmapMode.Attraction ? "hud.heatmap.attraction" : "hud.heatmap.off";
            _heatmap.text = Loc.Get(key);
            _heatmap.EnableInClassList("btn--active", mode != HeatmapMode.Off);
        }

        /// <summary>Görünür bildirimleri eşler: yenisi eklenir (bir kare sonra kayarak girer), süresi dolan çıkar.</summary>
        public void RenderToasts(IReadOnlyList<Toast> visible)
        {
            _lastToasts = visible;
            var keep = new HashSet<long>();
            foreach (var t in visible)
            {
                keep.Add(t.Serial);
                if (_toastLabels.ContainsKey(t.Serial)) continue;
                var label = new Label(Loc.Get(t.Key, t.Args)) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("toast");
                label.AddToClassList("toast-item");
                _toasts.Add(label);
                _toastLabels[t.Serial] = label;
                label.schedule.Execute(() => label.AddToClassList("toast--in"));
            }
            var gone = new List<long>();
            foreach (var kv in _toastLabels) if (!keep.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { _toastLabels[id].RemoveFromHierarchy(); _toastLabels.Remove(id); }
        }

        /// <summary>Ekran noktası (sol alt orijin) göstergenin bir paneline düşüyor mu? Haritaya tıklamayı engeller.</summary>
        public bool BlocksScreenPoint(Vector2 screen)
        {
            var panel = _root.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            foreach (var b in PointerBlockers)
                if (b.resolvedStyle.display != DisplayStyle.None && b.worldBound.Contains(p)) return true;
            return false;
        }
    }
}
