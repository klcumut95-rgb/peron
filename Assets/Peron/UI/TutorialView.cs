using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// HUD'daki eğitim paneli (Hud.uxml "tutorial"): "Eğitim · n/11", adım başlığı ve metni; bilgi adımlarında "Devam",
    /// her an "Eğitimi atla", son adımda "Serbest oyuna devam" ve "Ana menü". Oyunu durdurmaz, girdiyi engellemez.
    /// </summary>
    public sealed class TutorialView
    {
        public const string HighlightClass = "tutorial-highlight";

        readonly TutorialState _state;
        readonly VisualElement _root;
        readonly Label _progress, _title, _body;
        readonly Button _continue, _skip, _free, _menu;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();

        /// <summary>Eğitim bitti ya da atlandı (panel kapanır).</summary>
        public event Action Closed;
        public event Action MenuRequested;
        public TutorialState State => _state;
        public VisualElement Panel => _root;

        public TutorialView(VisualElement hudRoot, TutorialState state)
        {
            if (hudRoot == null) throw new ArgumentNullException(nameof(hudRoot));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _root = hudRoot.Q("tutorial") ?? throw new InvalidOperationException("UXML öğesi eksik: tutorial");
            _progress = _root.Q<Label>("tutorial-progress");
            _title = _root.Q<Label>("tutorial-title");
            _body = _root.Q<Label>("tutorial-body");
            _continue = _root.Q<Button>("tutorial-continue");
            _skip = _root.Q<Button>("tutorial-skip");
            _free = _root.Q<Button>("tutorial-free");
            _menu = _root.Q<Button>("tutorial-menu");
            _actions[_continue.name] = () => _state.Continue();
            _actions[_skip.name] = () => _state.Skip();
            _actions[_free.name] = () => _state.Continue();
            _actions[_menu.name] = () => MenuRequested?.Invoke();
            foreach (var b in new[] { _continue, _skip, _free, _menu })
            {
                string n = b.name;
                b.clicked += () => Press(n);
            }
            _state.Changed += () => { if (_state.Finished) Closed?.Invoke(); };
            _root.style.display = DisplayStyle.None;
        }

        bool OnDoneStep => !_state.Finished && _state.Current.Key == TutorialState.Steps[TutorialState.Steps.Count - 1].Key;

        /// <summary>Düğme eylemi; o an gizli düğme basılamaz.</summary>
        public bool Press(string name)
        {
            if (_state.Finished || !_actions.TryGetValue(name, out var a)) return false;
            bool done = OnDoneStep;
            if (name == _continue.name && (done || !_state.Current.IsInfo)) return false;
            if (name == _skip.name && done) return false;
            if ((name == _free.name || name == _menu.name) && !done) return false;
            a();
            return true;
        }

        /// <summary>Paneli durumdan yazar (her karede çağrılabilir; dil değişimini de izler).</summary>
        public void Render()
        {
            if (_state.Finished)
            {
                _root.style.display = DisplayStyle.None;
                return;
            }
            var step = _state.Current;
            bool done = OnDoneStep;
            _root.style.display = DisplayStyle.Flex;
            _progress.text = Loc.Get("tutorial.progress", _state.Index + 1, TutorialState.Steps.Count);
            _title.text = Loc.Get(step.TitleKey);
            _body.text = Loc.Get(step.BodyKey);
            _continue.text = Loc.Get("tutorial.continue");
            _skip.text = Loc.Get("tutorial.skip");
            _free.text = Loc.Get("tutorial.free");
            _menu.text = Loc.Get("tutorial.menu");
            Show(_continue, step.IsInfo && !done);
            Show(_skip, !done);
            Show(_free, done);
            Show(_menu, done);
        }

        static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Ad kalıbına uyan düğmeleri vurgular, ötekilerin vurgusunu kaldırır; vurgulanan sayısını döner.
        /// Kalıp: "önek" ya da "önek*sonek"; null hepsini temizler.</summary>
        public static int Highlight(VisualElement root, string pattern)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (var e in root.Query<VisualElement>(className: HighlightClass).ToList())
                if (!Matches(e.name, pattern)) e.RemoveFromClassList(HighlightClass);
            if (pattern == null) return 0;
            foreach (var b in root.Query<Button>().ToList())
            {
                if (!Matches(b.name, pattern)) continue;
                b.AddToClassList(HighlightClass);
                n++;
            }
            return n;
        }

        public static bool Matches(string name, string pattern)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pattern)) return false;
            int star = pattern.IndexOf('*');
            if (star < 0) return name.StartsWith(pattern, StringComparison.Ordinal);
            string pre = pattern.Substring(0, star), suf = pattern.Substring(star + 1);
            return name.Length >= pre.Length + suf.Length && name.StartsWith(pre, StringComparison.Ordinal)
                   && name.EndsWith(suf, StringComparison.Ordinal);
        }

        /// <summary>Oturumdan eğitim koşullarının okuduğu anlık durum.</summary>
        public static TutorialFacts FactsOf(GameSession s)
        {
            var net = s.Network;
            var fleet = net.Fleet;
            return new TutorialFacts
            {
                HeatmapOn = s.Heatmap != HeatmapMode.Off,
                Mode = s.Editor.Mode,
                Drawing = s.Editor.IsDrawing,
                DraftStops = s.Editor.Draft.Count,
                Lines = net.Lines.Count,
                Depots = fleet.Depots.Count,
                Vehicles = fleet.Depots.Sum(d => fleet.Count(d.Id)),
                AssignedVehicles = fleet.AssignedTotal,
                Speed = s.Clock.Speed,
                Riders = s.State.LastRiders?.TotalDailyRiders ?? 0,
            };
        }
    }
}
