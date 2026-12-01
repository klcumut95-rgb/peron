using System;
using System.Collections.Generic;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// HUD'daki vaat listesi (Hud.uxml "promises"): bölüm, kalan gün, üç vaat ve ilerlemesi (tutulan ✓). İki vaat tutulunca
    /// "Yeni döneme geç" görünür. Serbest oyunda gizli. Daraltılabilir.
    /// </summary>
    public sealed class PromiseListView
    {
        readonly VisualElement _root, _list;
        readonly Label _title, _days;
        readonly Button _toggle, _advance;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();

        public event Action AdvanceRequested;
        public VisualElement Panel => _root;

        public PromiseListView(VisualElement hudRoot)
        {
            if (hudRoot == null) throw new ArgumentNullException(nameof(hudRoot));
            _root = hudRoot.Q("promises") ?? throw new InvalidOperationException("UXML öğesi eksik: promises");
            _list = _root.Q("promises-list");
            _title = _root.Q<Label>("promises-title");
            _days = _root.Q<Label>("promises-days");
            _toggle = _root.Q<Button>("promises-toggle");
            _advance = _root.Q<Button>("promises-advance");
            _actions[_toggle.name] = () => _root.ToggleInClassList("promises--collapsed");
            _actions[_advance.name] = () => AdvanceRequested?.Invoke();
            _toggle.clicked += () => Press(_toggle.name);
            _advance.clicked += () => Press(_advance.name);
            _root.style.display = DisplayStyle.None;
        }

        /// <summary>Düğme eylemi (gizli "Yeni döneme geç" basılamaz).</summary>
        public bool Press(string name)
        {
            if (name == _advance.name && _advance.style.display == DisplayStyle.None) return false;
            if (!_actions.TryGetValue(name, out var a)) return false;
            a();
            return true;
        }

        /// <summary>Vaadin metni (hedefiyle).</summary>
        public static string TextOf(PromiseSpec p)
        {
            string lang = Loc.Language;
            switch (p.Kind)
            {
                case PromiseKind.District: return Loc.Get(p.TextKey, p.District, Pct(p.Target));
                case PromiseKind.Riders: return Loc.Get(p.TextKey, Fmt.Count((long)p.Target, lang));
                case PromiseKind.Profit: return Loc.Get(p.TextKey, Fmt.Money((long)p.Target, lang));
                case PromiseKind.Support: return Loc.Get(p.TextKey, Fmt.Count((long)Math.Round(p.Target), lang));
                case PromiseKind.Mode: return Loc.Get(p.TextKey, Loc.Get(TextKeys.For(p.Mode)));
                default: return Loc.Get(p.TextKey, Fmt.Count((long)p.Target, lang));
            }
        }

        static string Pct(double share) => Fmt.Count((long)Math.Floor(share * 100 + 1e-9), Loc.Language);

        /// <summary>İlerleme metni: oran ve destek yüzde, kâr para (yıl kapanmadıysa bekleme), diğerleri sayı.</summary>
        public static string ProgressOf(PromiseSpec p, StoryState story, SimulationState state)
        {
            string lang = Loc.Language;
            var (cur, target) = story.Progress(p, state);
            switch (p.Kind)
            {
                case PromiseKind.District:
                    return Loc.Get("career.progress.percent", Pct(cur), Pct(target));
                case PromiseKind.Support:
                    return Loc.Get("career.progress.percent", Fmt.Count((long)Math.Floor(cur), lang), Fmt.Count((long)Math.Round(target), lang));
                case PromiseKind.Profit:
                    return double.IsNaN(cur) ? Loc.Get("career.progress.wait_year")
                        : Loc.Get("career.progress.count", Fmt.Money((long)cur, lang), Fmt.Money((long)target, lang));
                default:
                    return Loc.Get("career.progress.count", Fmt.Count((long)cur, lang), Fmt.Count((long)target, lang));
            }
        }

        public void Render(StoryState story, SimulationState state, int today)
        {
            if (story == null || state == null || story.Complete)
            {
                _root.style.display = DisplayStyle.None;
                return;
            }
            _root.style.display = DisplayStyle.Flex;
            _title.text = Loc.Get("career.chapter", story.ChapterNumber, Loc.Get("career.city." + story.City.CityId));
            _days.text = Loc.Get("career.days_left", story.DaysLeft(today));
            _toggle.text = Loc.Get("career.promises");
            var promises = story.Chapter.Promises;
            while (_list.childCount > promises.Count) _list.RemoveAt(_list.childCount - 1);
            for (int i = 0; i < promises.Count; i++)
            {
                if (i >= _list.childCount)
                {
                    var l = new Label { name = "promise-" + i };
                    l.AddToClassList("promise");
                    _list.Add(l);
                }
                var row = (Label)_list[i];
                bool kept = story.Kept[i];
                row.text = (kept ? "✓ " : "") + TextOf(promises[i]) + " · " + ProgressOf(promises[i], story, state);
                row.EnableInClassList("promise--kept", kept);
            }
            _advance.style.display = story.CanAdvance ? DisplayStyle.Flex : DisplayStyle.None;
            _advance.text = Loc.Get("career.advance");
        }
    }
}
