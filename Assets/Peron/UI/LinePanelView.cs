using System;
using System.Collections.Generic;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.UI
{
    public readonly struct LineChip
    {
        public LineId Id { get; }
        public TransitMode Mode { get; }
        public Color Color { get; }
        /// <summary>Çip etiketi (LineLabel.For); null ise tür adı + Id+1.</summary>
        public string Label { get; }
        /// <summary>İnşaattaki hattın yüzdesi; açık hatta null (rozet yok).</summary>
        public int? BuildPercent { get; }
        /// <summary>Talep kapasiteyi aşıyor: çipte kırmızı "!" işareti.</summary>
        public bool Crowded { get; }
        public LineChip(LineId id, TransitMode mode, Color color, string label = null, int? buildPercent = null, bool crowded = false)
        {
            Id = id; Mode = mode; Color = color; Label = label; BuildPercent = buildPercent; Crowded = crowded;
        }
    }

    /// <summary>
    /// Sol üstte hat listesi (renkli çipler; CollapsedChipCount'tan çoksa ilk çipler + "+N hat" düğmesiyle daraltılmış,
    /// bugünkü ağın ~35 çipi haritanın batısını kapatmasın), sağda kayarak açılan hat paneli: uzunluk, durak, araç, sefer sıklığı −/+,
    /// iki tıklamalı silme (ikinci tıklama 3 sn içinde gelmeli).
    /// </summary>
    public sealed class LinePanelView : IDisposable
    {
        public const double DeleteConfirmSeconds = 3.0;
        /// <summary>Daraltılmış listede görünen en çok çip; açık hattın çipi bunun dışında kalsa da görünür.</summary>
        public const int CollapsedChipCount = 8;
        public const string MoreButtonName = "line-list-more";

        readonly VisualElement _root, _panel, _list, _color, _depots;
        readonly Label _title, _kind, _construction, _length, _stops, _vehicles, _headway, _lengthLabel, _stopsLabel, _vehiclesLabel, _headwayLabel,
            _speed, _speedLabel, _fleet, _noVehicles, _capacity, _riders, _crowded;
        readonly Button _delete, _close;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        readonly List<LineChip> _chips = new List<LineChip>();

        LinePanelModel? _model;
        double _armedAt = double.NegativeInfinity;
        Button _more;

        /// <summary>Hat listesi tümüyle açık mı (çip sayısı CollapsedChipCount'u aşmıyorsa önemsiz).</summary>
        public bool ListExpanded { get; private set; }

        public Func<double> Clock { get; set; } = () => Time.unscaledTimeAsDouble;
        public bool IsOpen { get; private set; }
        public LineId? Shown => IsOpen && _model.HasValue ? _model.Value.Id : (LineId?)null;
        public VisualElement[] PointerBlockers { get; }

        public event Action<int> HeadwayStepped;
        public event Action DeleteConfirmed;
        public event Action Closed;
        public event Action<LineId> LineSelected;
        public event Action<DepotId> DepotOpenRequested;
        public event Action<StationId> DepotBuildRequested;

        public LinePanelView(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _panel = Q<VisualElement>("line-panel");
            _list = Q<VisualElement>("line-list");
            _color = Q<VisualElement>("line-color");
            _title = Q<Label>("line-title");
            _kind = Q<Label>("line-kind");
            _construction = Q<Label>("line-construction");
            _length = Q<Label>("line-length");
            _stops = Q<Label>("line-stops");
            _vehicles = Q<Label>("line-vehicles");
            _headway = Q<Label>("line-headway");
            _lengthLabel = Q<Label>("line-length-label");
            _stopsLabel = Q<Label>("line-stops-label");
            _vehiclesLabel = Q<Label>("line-vehicles-label");
            _headwayLabel = Q<Label>("line-headway-label");
            _speed = Q<Label>("line-speed");
            _speedLabel = Q<Label>("line-speed-label");
            _fleet = Q<Label>("line-fleet");
            _noVehicles = Q<Label>("line-no-vehicles");
            _capacity = Q<Label>("line-capacity");
            _riders = Q<Label>("line-riders");
            _crowded = Q<Label>("line-crowded");
            _depots = Q<VisualElement>("line-depots");
            _delete = Q<Button>("line-delete");
            _close = Q<Button>("line-close");

            Bind(Q<Button>("line-headway-minus"), () => HeadwayStepped?.Invoke(-1));
            Bind(Q<Button>("line-headway-plus"), () => HeadwayStepped?.Invoke(+1));
            Bind(_delete, OnDelete);
            Bind(_close, () => { Hide(); Closed?.Invoke(); });

            _root.Query<Button>().ForEach(b => b.focusable = false);
            PointerBlockers = new[] { _panel, _list };
            Loc.Changed += Refresh;
            Refresh();
        }

        T Q<T>(string name) where T : VisualElement =>
            _root.Q<T>(name) ?? throw new InvalidOperationException("LinePanel.uxml öğesi eksik: " + name);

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

        /// <summary>Her kare: onay süresi dolunca silme düğmesi kendiliğinden eski haline döner.</summary>
        public void Tick()
        {
            if (!IsOpen) return;
            bool armed = Clock() - _armedAt <= DeleteConfirmSeconds;
            if (armed != _delete.ClassListContains("line-delete--armed")) Refresh();
        }

        public void Show(LinePanelModel m, Color color)
        {
            bool sameLine = _model.HasValue && IsOpen && _model.Value.Id == m.Id;
            _model = m;
            _color.style.backgroundColor = color;
            if (!sameLine) _armedAt = double.NegativeInfinity;
            IsOpen = true;
            _panel.RemoveFromClassList("line-panel--hidden");
            RebuildDepotButtons(m);
            ApplyCollapse();
            Refresh();
        }

        /// <summary>Araç gelmesi için: servis eden depo varsa "depoyu aç", yoksa her durak için "depo kur".</summary>
        void RebuildDepotButtons(LinePanelModel m)
        {
            foreach (var key in new List<string>(_actions.Keys))
                if (key.StartsWith("line-depot-")) _actions.Remove(key);
            _depots.Clear();
            if (m.HasServingDepot)
            {
                foreach (var d in m.ServingDepots)
                {
                    var b = new Button { name = "line-depot-open-" + d.Value };
                    b.AddToClassList("btn");
                    b.AddToClassList("line-depot-btn");
                    var id = d;
                    Bind(b, () => DepotOpenRequested?.Invoke(id));
                    _depots.Add(b);
                }
            }
            else
            {
                foreach (var s in m.DepotCandidates)
                {
                    var b = new Button { name = "line-depot-build-" + s.Value };
                    b.AddToClassList("btn");
                    b.AddToClassList("line-depot-btn");
                    var id = s;
                    Bind(b, () => DepotBuildRequested?.Invoke(id));
                    _depots.Add(b);
                }
            }
            _root.Query<Button>().ForEach(x => x.focusable = false);
        }

        public void Hide()
        {
            IsOpen = false;
            _armedAt = double.NegativeInfinity;
            _panel.AddToClassList("line-panel--hidden");
            ApplyCollapse();
            Refresh();
        }

        void OnDelete()
        {
            if (!IsOpen) return;
            double now = Clock();
            if (now - _armedAt <= DeleteConfirmSeconds)
            {
                _armedAt = double.NegativeInfinity;
                DeleteConfirmed?.Invoke();
            }
            else _armedAt = now;
            Refresh();
        }

        public void RenderList(IReadOnlyList<LineChip> chips)
        {
            _chips.Clear();
            _chips.AddRange(chips);
            foreach (var key in new List<string>(_actions.Keys))
                if (key.StartsWith("line-chip-")) _actions.Remove(key);
            _list.Clear();
            foreach (var c in chips)
            {
                var b = new Button { name = "line-chip-" + c.Id.Value };
                b.AddToClassList("btn");
                b.AddToClassList("line-chip");
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("line-chip-dot");
                dot.style.backgroundColor = c.Color;
                b.Add(dot);
                b.Add(new Label { name = "chip-label", pickingMode = PickingMode.Ignore });
                if (c.BuildPercent.HasValue)
                {
                    var badge = new Label { name = "line-list-construction", pickingMode = PickingMode.Ignore };
                    badge.AddToClassList("line-list-construction");
                    b.Add(badge);
                }
                if (c.Crowded)
                {
                    var warn = new Label { name = "line-chip-crowded", text = "!", pickingMode = PickingMode.Ignore };
                    warn.AddToClassList("line-chip-crowded");
                    b.Add(warn);
                }
                var id = c.Id;
                Bind(b, () => LineSelected?.Invoke(id));
                _list.Add(b);
            }
            _more = null;
            if (chips.Count > CollapsedChipCount)
            {
                _more = new Button { name = MoreButtonName };
                _more.AddToClassList("btn");
                _more.AddToClassList("line-chip");
                _more.AddToClassList("line-list-more");
                Bind(_more, () => { ListExpanded = !ListExpanded; ApplyCollapse(); Refresh(); });
                _list.Add(_more);
            }
            _root.Query<Button>().ForEach(b => b.focusable = false);   // Enter odaktaki düğmeyi yeniden tetiklemesin
            ApplyCollapse();
            Refresh();
        }

        /// <summary>Daraltılmışken ilk CollapsedChipCount çip ve açık hattın çipi görünür, gerisi gizlenir.</summary>
        void ApplyCollapse()
        {
            var shown = Shown;
            for (int i = 0; i < _chips.Count && i < _list.childCount; i++)
            {
                bool visible = _more == null || ListExpanded || i < CollapsedChipCount ||
                               (shown.HasValue && _chips[i].Id == shown.Value);
                _list[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        int HiddenChipCount()
        {
            int hidden = 0;
            for (int i = 0; i < _chips.Count && i < _list.childCount; i++)
                if (_list[i].style.display == DisplayStyle.None) hidden++;
            return hidden;
        }

        void Refresh()
        {
            _lengthLabel.text = Loc.Get("line.length");
            _stopsLabel.text = Loc.Get("line.stops");
            _vehiclesLabel.text = Loc.Get("line.vehicles");
            _headwayLabel.text = Loc.Get("line.headway");
            _speedLabel.text = Loc.Get("line.speed");
            _close.text = "×";
            bool armed = Clock() - _armedAt <= DeleteConfirmSeconds;
            bool building = _model.HasValue && _model.Value.UnderConstruction;
            _delete.text = armed ? Loc.Get("line.delete_confirm")
                : building ? Loc.Get("line.cancel_project", Fmt.Money(_model.Value.Refund, Loc.Language))
                : Loc.Get("line.delete", Fmt.Count(_model.HasValue ? _model.Value.Refund : 0, Loc.Language));
            _delete.EnableInClassList("line-delete--armed", armed);

            for (int i = 0; i < _chips.Count && i < _list.childCount; i++)
            {
                var label = _list[i].Q<Label>("chip-label");
                if (label != null) label.text = !string.IsNullOrEmpty(_chips[i].Label) ? _chips[i].Label : Loc.Get(TextKeys.For(_chips[i].Mode)) + " " + (_chips[i].Id.Value + 1);
                var badge = _list[i].Q<Label>("line-list-construction");
                if (badge != null && _chips[i].BuildPercent.HasValue)
                    badge.text = Loc.Get("line.list_construction", _chips[i].BuildPercent.Value);
            }
            if (_more != null)
                _more.text = ListExpanded ? Loc.Get("line.list_less") : Loc.Get("line.list_more", Fmt.Count(HiddenChipCount(), Loc.Language));

            if (!_model.HasValue) return;
            var m = _model.Value;
            string lang = Loc.Language;
            _title.text = !string.IsNullOrEmpty(m.Name) ? m.Name : Loc.Get("line.title", Loc.Get(TextKeys.For(m.Mode)));
            if (m.UnderConstruction) _title.text = Loc.Get("line.under_construction_badge", _title.text, m.BuildPercent);
            _construction.style.display = m.UnderConstruction ? DisplayStyle.Flex : DisplayStyle.None;
            _construction.text = m.UnderConstruction
                ? Loc.Get("line.construction", m.BuildPercent, Fmt.Count(m.BuildDaysLeft, lang), Fmt.Money(m.RemainingCost, lang))
                : "";
            _kind.text = Loc.Get(TextKeys.For(m.Elevation)) + (m.IsLoop ? " · " + Loc.Get("line.loop") : "");
            _length.text = Loc.Get("line.km", Fmt.Decimal(m.LengthKm, lang));
            _stops.text = Fmt.Count(m.StopCount, lang);
            _vehicles.text = Fmt.Count(m.Vehicles, lang);
            _speed.text = m.Running ? Loc.Get("line.km_h", Fmt.Count((long)Math.Round(m.SpeedKmh), lang)) : "—";
            var parts = new List<string>();
            foreach (var (modelId, count) in m.Models)
                parts.Add(Loc.Get(VehicleCatalog.Get(modelId).NameKey) + " × " + Fmt.Count(count, lang));
            _fleet.text = parts.Count > 0 ? string.Join(" · ", parts) : "";
            _fleet.style.display = parts.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _capacity.text = Loc.Get("line.capacity", Fmt.Count(m.DailyCapacity, lang));
            _capacity.style.display = m.Running ? DisplayStyle.Flex : DisplayStyle.None;
            _riders.text = Loc.Get("line.riders", Fmt.Count(m.DailyRiders, lang));
            _riders.style.display = m.Running ? DisplayStyle.Flex : DisplayStyle.None;
            _crowded.text = Loc.Get("line.crowded");
            _crowded.style.display = m.Running && m.Overcrowded ? DisplayStyle.Flex : DisplayStyle.None;
            _noVehicles.text = Loc.Get("line.no_vehicles");
            _noVehicles.style.display = m.Running || m.UnderConstruction ? DisplayStyle.None : DisplayStyle.Flex;
            string target = Loc.Get("line.minutes", Minutes(m.TargetHeadway, lang));
            _headway.text = m.HeadwayLimitedByFleet
                ? Loc.Get("line.headway_target", target, Loc.Get("line.minutes", Minutes(Math.Round(m.EffectiveHeadway), lang)))
                : target;
            var stops = m.DepotCandidates;
            for (int i = 0; i < stops.Count; i++)
            {
                var b = _depots.Q<Button>("line-depot-build-" + stops[i].Value);
                if (b != null) b.text = Loc.Get("line.build_depot_at", i + 1);
            }
            foreach (var d in m.ServingDepots)
            {
                var b = _depots.Q<Button>("line-depot-open-" + d.Value);
                if (b != null) b.text = Loc.Get("line.open_depot", d.Value + 1);
            }
        }

        static string Minutes(double v, string lang) =>
            Math.Abs(v - Math.Round(v)) < 1e-6 ? Fmt.Count((long)Math.Round(v), lang) : Fmt.Decimal(v, lang);

        public bool BlocksScreenPoint(Vector2 screen)
        {
            var panel = _root.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            if (IsOpen && _panel.worldBound.Contains(p)) return true;
            foreach (var chip in _list.Children())
                if (chip.resolvedStyle.display != DisplayStyle.None && chip.worldBound.Contains(p)) return true;
            return false;
        }
    }
}
