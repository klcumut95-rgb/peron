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
    /// Depo paneli (sol üst, kalıcı pencere değil): doluluk, bu depodan geçen hatlar ve her hattaki modeller (−/+ ile
    /// atama), türün üç modeli (Al / Sat), büyütme ve boşken kaldırma. Kararları olaylarla GameUi'ye bırakır.
    /// </summary>
    public sealed class DepotPanelView : IDisposable
    {
        /// <summary>Tek basışta alınabilecek adetler.</summary>
        public static readonly int[] QuantitySteps = { 1, 2, 5, 10 };
        int _qtyIndex;
        readonly VisualElement _root, _panel, _lines, _models, _color, _fillBar;
        readonly Label _title, _count, _level, _linesLabel, _modelsLabel, _qty, _qtyLabel;
        readonly Button _close, _upgrade, _remove;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        DepotPanelModel _model;

        public bool IsOpen { get; private set; }
        public DepotId? Shown => IsOpen && _model != null ? _model.Id : (DepotId?)null;
        public VisualElement[] PointerBlockers { get; }

        /// <summary>Hat etiketi (LineLabel.For); atanmamışsa tür adı + Id+1.</summary>
        public Func<LineId, string> LineLabelOf { get; set; }

        string LabelOf(LineId id, TransitMode mode) =>
            LineLabelOf != null ? LineLabelOf(id) : Loc.Get("line.title", Loc.Get(TextKeys.For(mode))) + " " + (id.Value + 1);

        public event Action<string, int> Buy;
        public event Action<string> Sell;
        public event Action<LineId, string, int> Assign;
        public event Action<LineId, LineId, string> Move;
        public event Action Upgrade;
        public event Action Remove;
        public event Action Closed;

        public DepotPanelView(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _panel = Q<VisualElement>("depot-panel");
            _lines = Q<VisualElement>("depot-lines");
            _models = Q<VisualElement>("depot-models");
            _color = Q<VisualElement>("depot-color");
            _fillBar = Q<VisualElement>("depot-fill-bar");
            _title = Q<Label>("depot-title");
            _count = Q<Label>("depot-count");
            _level = Q<Label>("depot-level");
            _linesLabel = Q<Label>("depot-lines-label");
            _modelsLabel = Q<Label>("depot-models-label");
            _qty = Q<Label>("depot-qty");
            _qtyLabel = Q<Label>("depot-qty-label");
            _close = Q<Button>("depot-close");
            _upgrade = Q<Button>("depot-upgrade");
            _remove = Q<Button>("depot-remove");
            Bind(_close, () => { Hide(); Closed?.Invoke(); });
            Bind(_upgrade, () => Upgrade?.Invoke());
            Bind(_remove, () => Remove?.Invoke());
            Bind(Q<Button>("depot-qty-minus"), () => { _qtyIndex = Math.Max(0, _qtyIndex - 1); Refresh(); });
            Bind(Q<Button>("depot-qty-plus"), () => { _qtyIndex = Math.Min(QuantitySteps.Length - 1, _qtyIndex + 1); Refresh(); });
            _panel.style.display = DisplayStyle.None;   // gizliyken saydam panel tıklama yutmasın
            PointerBlockers = new[] { _panel };
            Unfocus();
            Loc.Changed += Refresh;
            Refresh();
        }

        T Q<T>(string name) where T : VisualElement =>
            _root.Q<T>(name) ?? throw new InvalidOperationException("DepotPanel.uxml öğesi eksik: " + name);

        void Bind(Button b, Action a)
        {
            _actions[b.name] = a;
            string n = b.name;
            b.clicked += () => Press(n);
        }

        public bool Press(string name)
        {
            if (!_actions.TryGetValue(name, out var a)) return false;
            a();
            return true;
        }

        public void Dispose() => Loc.Changed -= Refresh;

        public void Show(DepotPanelModel m)
        {
            _model = m ?? throw new ArgumentNullException(nameof(m));
            IsOpen = true;
            _panel.style.display = DisplayStyle.Flex;
            _panel.RemoveFromClassList("depot-panel--hidden");
            Rebuild();
            Refresh();
        }

        public void Hide()
        {
            IsOpen = false;
            _panel.AddToClassList("depot-panel--hidden");
            _panel.style.display = DisplayStyle.None;
        }

        void Unfocus() => _root.Query<Button>().ForEach(b => b.focusable = false);

        /// <summary>Hat ve model satırlarını modele göre yeniden kurar (düğme adları sabit biçimde).</summary>
        void Rebuild()
        {
            foreach (var key in _actions.Keys.Where(k => k.StartsWith("depot-buy-") || k.StartsWith("depot-sell-")
                         || k.StartsWith("depot-line-")).ToList())
                _actions.Remove(key);
            _lines.Clear();
            _models.Clear();
            var m = _model;
            var idle = m.Models.ToDictionary(x => x.Spec.Id, x => x.Idle);

            foreach (var row in m.Lines)
            {
                var box = new VisualElement { name = "depot-line-" + row.Line.Value };
                box.AddToClassList("depot-line");
                box.Add(new Label { name = "depot-line-name-" + row.Line.Value }.With("depot-line-name"));
                foreach (var spec in m.Models.Select(x => x.Spec))
                {
                    int on = row.Models.FirstOrDefault(x => x.modelId == spec.Id).count;
                    if (on == 0 && idle[spec.Id] == 0) continue;
                    var r = new VisualElement();
                    r.AddToClassList("depot-line-model");
                    r.Add(new Label { name = $"depot-line-{row.Line.Value}-{spec.Id}-text" }.With("depot-line-model-text"));
                    var minus = new Button { name = $"depot-line-{row.Line.Value}-{spec.Id}-minus", text = "−" }.With("btn", "depot-step");
                    var plus = new Button { name = $"depot-line-{row.Line.Value}-{spec.Id}-plus", text = "+" }.With("btn", "depot-step");
                    minus.SetEnabled(on > 0);
                    plus.SetEnabled(idle[spec.Id] > 0);
                    var line = row.Line;
                    string id = spec.Id;
                    Bind(minus, () => Assign?.Invoke(line, id, -1));
                    Bind(plus, () => Assign?.Invoke(line, id, +1));
                    r.Add(minus);
                    r.Add(plus);
                    if (m.Lines.Count >= 2 && on > 0)
                    {
                        // Aynı deponun bir sonraki hattına tek adımda 1 araç kaydır.
                        int idx = m.Lines.ToList().IndexOf(row);
                        var to = m.Lines[(idx + 1) % m.Lines.Count].Line;
                        var move = new Button { name = $"depot-line-{row.Line.Value}-{spec.Id}-move" }.With("btn", "depot-move");
                        move.userData = to;
                        Bind(move, () => Move?.Invoke(line, to, id));
                        r.Add(move);
                    }
                    box.Add(r);
                }
                _lines.Add(box);
            }
            if (m.Lines.Count == 0) _lines.Add(new Label { name = "depot-no-lines" }.With("label"));

            foreach (var mr in m.Models)
            {
                string id = mr.Spec.Id;
                var r = new VisualElement { name = "depot-model-" + id };
                r.AddToClassList("depot-model");
                var info = new VisualElement();
                info.AddToClassList("depot-model-info");
                info.Add(new Label { name = "depot-model-name-" + id }.With("depot-model-name"));
                info.Add(new Label { name = "depot-model-stats-" + id }.With("depot-model-stats"));
                info.Add(new Label { name = "depot-idle-" + id }.With("depot-model-idle"));
                if (mr.Locked) info.Add(new Label { name = "depot-locked-" + id }.With("depot-model-locked"));
                r.Add(info);
                var buy = new Button { name = "depot-buy-" + id }.With("btn", "depot-buy");
                var sell = new Button { name = "depot-sell-" + id }.With("btn", "depot-sell");
                buy.SetEnabled(!mr.Locked && m.Count < m.Capacity);
                sell.SetEnabled(mr.Idle > 0);
                Bind(buy, () => Buy?.Invoke(id, QuantitySteps[_qtyIndex]));
                Bind(sell, () => Sell?.Invoke(id));
                r.Add(buy);
                r.Add(sell);
                _models.Add(r);
            }
            Unfocus();   // Enter odaktaki düğmeyi yeniden tetiklemesin
        }

        void Refresh()
        {
            _close.text = "×";
            _linesLabel.text = Loc.Get("depot.lines");
            _modelsLabel.text = Loc.Get("depot.models");
            _remove.text = Loc.Get("depot.remove");
            _qty.text = QuantitySteps[_qtyIndex].ToString();
            _qtyLabel.text = Loc.Get("depot.qty");
            var m = _model;
            if (m == null)
            {
                _upgrade.text = Loc.Get("depot.upgrade", "");
                return;
            }
            string lang = Loc.Language;
            _color.style.backgroundColor = Palette.ModeColor(m.Mode);
            _title.text = Loc.Get("depot.title", Loc.Get(TextKeys.For(m.Mode)), m.Number);
            _count.text = Loc.Get("depot.count", Fmt.Count(m.Count, lang), Fmt.Count(m.Capacity, lang));
            _level.text = Loc.Get("depot.level", m.Level, DepotSpec.MaxLevel);
            _fillBar.style.width = Length.Percent(m.Capacity > 0 ? Mathf.Clamp01((float)m.Count / m.Capacity) * 100f : 0);
            _fillBar.EnableInClassList("depot-fill-bar--full", m.Count >= m.Capacity);
            _upgrade.text = m.CanUpgrade ? Loc.Get("depot.upgrade", Fmt.Money(m.UpgradeCost, lang)) : Loc.Get("fleet.max_level");
            _upgrade.SetEnabled(m.CanUpgrade);
            _remove.style.display = m.CanRemove ? DisplayStyle.Flex : DisplayStyle.None;

            foreach (var row in m.Lines)
            {
                var name = _lines.Q<Label>("depot-line-name-" + row.Line.Value);
                if (name != null) name.text = LabelOf(row.Line, m.Mode);
                foreach (var spec in m.Models.Select(x => x.Spec))
                {
                    var t = _lines.Q<Label>($"depot-line-{row.Line.Value}-{spec.Id}-text");
                    if (t == null) continue;
                    int on = row.Models.FirstOrDefault(x => x.modelId == spec.Id).count;
                    t.text = Loc.Get(spec.NameKey) + " × " + Fmt.Count(on, lang);
                    var mv = _lines.Q<Button>($"depot-line-{row.Line.Value}-{spec.Id}-move");
                    if (mv != null && mv.userData is LineId to)
                        mv.text = Loc.Get("depot.move", LabelOf(to, m.Mode));
                }
            }
            var none = _lines.Q<Label>("depot-no-lines");
            if (none != null) none.text = Loc.Get("depot.no_lines");

            foreach (var mr in m.Models)
            {
                var s = mr.Spec;
                _models.Q<Label>("depot-model-name-" + s.Id).text = Loc.Get(s.NameKey);
                _models.Q<Label>("depot-model-stats-" + s.Id).text = Loc.Get("depot.model_stats",
                    Fmt.Count(s.Capacity, lang), Fmt.Count((long)Math.Round(s.SpeedKmh), lang), Fmt.Money(s.OperatingCostPerDay, lang));
                _models.Q<Label>("depot-idle-" + s.Id).text = Loc.Get("depot.idle", Fmt.Count(mr.Idle, lang));
                var locked = _models.Q<Label>("depot-locked-" + s.Id);
                if (locked != null) locked.text = Loc.Get(TextKeys.LockedModel, Loc.Get(s.NameKey), mr.UnlockChapter);
                _models.Q<Button>("depot-buy-" + s.Id).text = Loc.Get("depot.buy", Fmt.Money(s.Price, lang));
                _models.Q<Button>("depot-sell-" + s.Id).text = Loc.Get("depot.sell");
            }
        }

        public bool BlocksScreenPoint(Vector2 screen)
        {
            if (!IsOpen) return false;
            var panel = _root.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            return _panel.worldBound.Contains(p);
        }
    }

    static class ElementExtensions
    {
        public static T With<T>(this T e, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) e.AddToClassList(c);
            return e;
        }
    }
}
