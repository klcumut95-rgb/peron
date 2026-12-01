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
    /// Yıl sonu raporu penceresi: kart OutBack ile gelir (320 ms), sayılar CountUp ile sayarak artar (900 ms),
    /// geçmiş yılların günlük yolcu çubukları soldan sağa sırayla büyür (her biri 400 ms, aralık 80 ms).
    /// </summary>
    public sealed class YearReportView : IDisposable
    {
        public const float CardSeconds = 0.32f, BarSeconds = 0.4f, BarStagger = 0.08f, BarDelay = 0.2f;

        readonly VisualElement _root, _overlay, _card, _bars, _career;
        readonly Label _title, _revenue, _expenses, _profit, _profitLabel, _riders, _balance, _investment, _support, _projects, _promises;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        readonly List<VisualElement> _fills = new List<VisualElement>();
        readonly List<float> _targets = new List<float>();

        YearReport _report;
        IReadOnlyList<YearReport> _history = new YearReport[0];
        float _elapsed;

        public bool IsOpen { get; private set; }
        public event Action Closed;

        public YearReportView(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _overlay = Q<VisualElement>("report-overlay");
            _card = Q<VisualElement>("report-card");
            _bars = Q<VisualElement>("report-bars");
            _title = Q<Label>("report-title");
            _revenue = Q<Label>("report-revenue");
            _expenses = Q<Label>("report-expenses");
            _profit = Q<Label>("report-profit");
            _profitLabel = Q<Label>("report-profit-label");
            _riders = Q<Label>("report-riders");
            _balance = Q<Label>("report-balance");
            _investment = Q<Label>("report-investment");
            _career = Q<VisualElement>("report-career");
            _support = Q<Label>("report-support");
            _projects = Q<Label>("report-projects");
            _promises = Q<Label>("report-promises");
            _career.style.display = DisplayStyle.None;
            var cont = Q<Button>("report-continue");
            _actions[cont.name] = Close;
            cont.clicked += () => Press("report-continue");
            Loc.Changed += Refresh;
            Refresh();
        }

        /// <summary>Kariyer hikâyesi (vaat satırı için); serbest oyunda null.</summary>
        public StoryState Story { get; set; }

        T Q<T>(string name) where T : VisualElement =>
            _root.Q<T>(name) ?? throw new InvalidOperationException("YearReport.uxml öğesi eksik: " + name);

        public bool Press(string name)
        {
            if (!_actions.TryGetValue(name, out var a)) return false;
            a();
            return true;
        }

        public void Dispose() => Loc.Changed -= Refresh;

        public VisualElement Overlay => _overlay;

        public void Show(YearReport report, IReadOnlyList<YearReport> history)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
            _history = history ?? new YearReport[0];
            _elapsed = 0;
            IsOpen = true;
            _overlay.RemoveFromClassList("report-overlay--hidden");
            BuildBars();
            Tick(0);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _overlay.AddToClassList("report-overlay--hidden");
            Closed?.Invoke();
        }

        void BuildBars()
        {
            _bars.Clear();
            _fills.Clear();
            _targets.Clear();
            long max = Math.Max(1, _history.Count == 0 ? 1 : _history.Max(h => h.AverageDailyRiders));
            foreach (var h in _history)
            {
                var bar = new VisualElement();
                bar.AddToClassList("bar");
                if (ReferenceEquals(h, _report)) bar.AddToClassList("bar--current");
                var value = new Label { name = "bar-value" };
                value.AddToClassList("bar-value");
                var area = new VisualElement { style = { flexGrow = 1, justifyContent = Justify.FlexEnd } };
                var fill = new VisualElement { name = "bar-fill" };
                fill.AddToClassList("bar-fill");
                fill.style.height = Length.Percent(0);
                area.Add(fill);
                var caption = new Label { name = "bar-caption" };
                caption.AddToClassList("bar-caption");
                bar.Add(value);
                bar.Add(area);
                bar.Add(caption);
                _bars.Add(bar);
                _fills.Add(fill);
                _targets.Add(100f * Math.Max(0, h.AverageDailyRiders) / max);
            }
        }

        public void Tick(float dt)
        {
            if (!IsOpen || _report == null) return;
            if (dt > 0 && !float.IsNaN(dt) && !float.IsInfinity(dt)) _elapsed += dt;
            float card = Easing.OutBack(_elapsed / CardSeconds);
            float s = 0.92f + 0.08f * card;
            _card.style.scale = new Scale(new Vector3(s, s, 1));
            for (int i = 0; i < _fills.Count; i++)
            {
                float k = Easing.OutCubic((_elapsed - BarDelay - i * BarStagger) / BarSeconds);
                _fills[i].style.height = Length.Percent(_targets[i] * k);
            }
            Refresh();
        }

        void Refresh()
        {
            Q<Label>("report-revenue-label").text = Loc.Get("report.revenue");
            Q<Label>("report-expenses-label").text = Loc.Get("report.expenses");
            Q<Label>("report-riders-label").text = Loc.Get("report.riders");
            Q<Label>("report-balance-label").text = Loc.Get("report.balance");
            Q<Label>("report-investment-label").text = Loc.Get("report.investment");
            Q<Label>("report-history-label").text = Loc.Get("report.history");
            Q<Button>("report-continue").text = Loc.Get("report.continue");
            if (_report == null) return;

            string lang = Loc.Language;
            var r = _report;
            long profit = r.Revenue - r.Expenses;
            _title.text = Loc.Get("report.title", r.Year);
            _revenue.text = Fmt.Money(CountUp.Value(0, r.Revenue, _elapsed), lang);
            _expenses.text = Fmt.Money(CountUp.Value(0, r.Expenses, _elapsed), lang);
            _profitLabel.text = Loc.Get(profit >= 0 ? "report.profit" : "report.loss");
            _profit.text = Fmt.Money(CountUp.Value(0, profit, _elapsed), lang);
            _profit.EnableInClassList("error", profit < 0);
            _profit.EnableInClassList("report-profit--ok", profit >= 0);
            _riders.text = Fmt.Count(CountUp.Value(0, r.AverageDailyRiders, _elapsed), lang);
            _balance.text = Fmt.Money(CountUp.Value(0, r.EndBalance, _elapsed), lang);
            _investment.text = Fmt.Money(CountUp.Value(0, r.Investment, _elapsed), lang);
            var c = r.Career;
            _career.style.display = c != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (c != null)
            {
                _support.text = Loc.Get("report.support", Fmt.Count((long)Math.Round(c.SupportStart), lang),
                    Fmt.Count((long)Math.Round(c.SupportEnd), lang));
                _projects.text = Loc.Get("report.projects", Fmt.Count(c.Opened, lang), Fmt.Count(c.Approved, lang),
                    Fmt.Count(c.Rejected, lang));
            }
            var st = Story;
            bool promises = c != null && st != null && st.YearEndChapter > 0;
            _promises.style.display = promises ? DisplayStyle.Flex : DisplayStyle.None;
            if (promises)
                _promises.text = Loc.Get("report.promises", st.YearEndKept, st.City.Chapters[st.YearEndChapter - 1].Promises.Count);

            for (int i = 0; i < _history.Count && i < _bars.childCount; i++)
            {
                _bars[i].Q<Label>("bar-caption").text = Fmt.Count(_history[i].Year, lang);
                _bars[i].Q<Label>("bar-value").text = Fmt.Count(_history[i].AverageDailyRiders, lang);
            }
        }
    }
}
