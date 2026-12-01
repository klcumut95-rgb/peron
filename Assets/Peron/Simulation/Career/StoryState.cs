using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    public enum StoryEventKind { PromiseKept, ChapterClosed, CityCompleted }

    /// <summary>Hikâye olayı: tutulan vaat, kapanan bölüm (KeptCount = kapanıştaki tutulan vaat sayısı) ya da biten şehir.</summary>
    public sealed record StoryEvent(StoryEventKind Kind, int Chapter, PromiseSpec Promise = null, int KeptCount = 0);

    /// <summary>
    /// Başkanlık dönemi ilerlemesi (tasarım §5.1): bölüm başına 3 vaat, 730 gün. Vaat tutulduğu an +5 destek ve bir daha
    /// geri alınmaz; 2 tutulunca oyuncu Advance ile geçebilir; 3 tutulunca ya da süre dolunca bölüm kendiliğinden kapanır.
    /// Kapanışta tutulmamış her vaat −3 destek, ödül her durumda verilir. 4. bölüm kapanınca şehir tamamlanır.
    /// </summary>
    public sealed class StoryState
    {
        public const double KeptBonus = 5, MissedPenalty = 3;

        readonly bool[] _kept = new bool[3];
        readonly HashSet<TransitMode> _approvedModes = new HashSet<TransitMode>();
        int _chapterIndex, _approved;
        long? _bestProfit;
        int _sharesVersion = -1;
        double[] _shares;

        public CityCareer City { get; }
        public DistrictIndex Districts { get; }
        public int ChapterStartDay { get; private set; }
        public bool Complete { get; private set; }

        public int ChapterNumber => Math.Min(_chapterIndex, City.Chapters.Count - 1) + 1;
        public ChapterSpec Chapter => City.Chapters[ChapterNumber - 1];
        public IReadOnlyList<bool> Kept => _kept;
        public int KeptCount => _kept.Count(k => k);
        public bool CanAdvance => !Complete && KeptCount >= 2;
        /// <summary>Son yıl sonunda (bölüm kapanmadan hemen önce) tutulan vaat sayısı ve bölüm; yıl sonu raporu bunu gösterir.
        /// Henüz yıl kapanmadıysa bölüm 0.</summary>
        public int YearEndKept { get; private set; }
        public int YearEndChapter { get; private set; }

        public void SnapshotYearEnd()
        {
            YearEndKept = KeptCount;
            YearEndChapter = ChapterNumber;
        }

        // kayıt için
        internal int ApprovedCount => _approved;
        internal IReadOnlyCollection<TransitMode> ApprovedModes => _approvedModes;
        internal long? BestProfit => _bestProfit;

        public StoryState(CityCareer city, DistrictIndex districts, int startAbsoluteDay)
        {
            City = city ?? throw new ArgumentNullException(nameof(city));
            if (city.Chapters.Count == 0 || city.Chapters.Any(c => c.Promises.Count != 3))
                throw new ArgumentException("her bölümde 3 vaat olmalı", nameof(city));
            Districts = districts ?? DistrictIndex.Empty;
            ChapterStartDay = startAbsoluteDay;
        }

        public int DaysLeft(int today) => Complete ? 0 : Math.Max(0, ChapterStartDay + CareerCatalog.ChapterDays - today);

        /// <summary>Vaadin ilerlemesi (şu an, hedef). Profit için yıl kapanmadıysa current = double.NaN.</summary>
        public (double current, double target) Progress(PromiseSpec p, SimulationState s)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            switch (p.Kind)
            {
                case PromiseKind.District:
                    int d = Districts.IndexOf(p.District);
                    return (d < 0 ? 0 : Shares(s)[d], p.Target);
                case PromiseKind.Riders: return (s.LastRiders.TotalDailyRiders, p.Target);
                case PromiseKind.Profit: return (_bestProfit.HasValue ? _bestProfit.Value : double.NaN, p.Target);
                case PromiseKind.Support: return (s.Career?.Support ?? 0, p.Target);
                case PromiseKind.Mode: return (_approvedModes.Contains(p.Mode) ? 1 : 0, 1);
                case PromiseKind.Projects: return (_approved, p.Target);
                default: throw new ArgumentOutOfRangeException(nameof(p));
            }
        }

        bool Met(PromiseSpec p, SimulationState s)
        {
            var (cur, target) = Progress(p, s);
            return !double.IsNaN(cur) && cur >= target - 1e-12;
        }

        /// <summary>İlçe payları: ağ değiştiyse yalnız gün sonunda (refresh) yeniden taranır; arayüz önbelleği okur.</summary>
        double[] Shares(SimulationState s, bool refresh = false)
        {
            if (_shares == null || (refresh && _sharesVersion != s.Network.Version))
            {
                _shares = DistrictCoverage.ShareAll(s.Grid, s.Network, Districts);
                _sharesVersion = s.Network.Version;
            }
            return _shares;
        }

        /// <summary>Meclis bir projeyi kabul etti (ProjectDesk): Mode ve Projects vaatleri kabulde sayılır.</summary>
        public void OnApproved(TransitMode mode)
        {
            if (Complete) return;
            _approved++;
            _approvedModes.Add(mode);
        }

        internal void OnYearClosed(YearReport r)
        {
            if (Complete || r == null) return;
            long profit = r.Revenue - r.Expenses;
            if (!_bestProfit.HasValue || profit > _bestProfit.Value) _bestProfit = profit;
        }

        /// <summary>Gün sonu: yeni tutulan vaatler, sonra 3/3 ya da süre dolunca kapanış.</summary>
        internal void AfterDay(SimulationState s, int today, bool yearEnd = false)
        {
            if (Complete) return;
            if (Districts.Names.Count > 0) Shares(s, refresh: true);
            var promises = Chapter.Promises;
            for (int i = 0; i < promises.Count; i++)
            {
                if (_kept[i] || !Met(promises[i], s)) continue;
                _kept[i] = true;
                s.Career?.AdjustSupport(KeptBonus);
                s.RaiseStory(new StoryEvent(StoryEventKind.PromiseKept, ChapterNumber, promises[i]));
            }
            if (yearEnd) SnapshotYearEnd();
            if (KeptCount == promises.Count || today - ChapterStartDay >= CareerCatalog.ChapterDays) Close(s, today);
        }

        /// <summary>Oyuncu "Yeni döneme geç": 2 vaat tutulduysa bölümü kapatır. Olaylar StoryChanged ile de yayılır.</summary>
        public IReadOnlyList<StoryEvent> Advance(SimulationState s, int today)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            return CanAdvance ? Close(s, today) : Array.Empty<StoryEvent>();
        }

        List<StoryEvent> Close(SimulationState s, int today)
        {
            var events = new List<StoryEvent>();
            var ch = Chapter;
            int missed = _kept.Count(k => !k);
            s.Career?.AdjustSupport(-MissedPenalty * missed);
            s.Unlocks?.Grant(ch.UnlockModes, ch.UnlockTiers);
            events.Add(new StoryEvent(StoryEventKind.ChapterClosed, ch.Number, null, KeptCount));
            if (_chapterIndex >= City.Chapters.Count - 1)
            {
                Complete = true;
                events.Add(new StoryEvent(StoryEventKind.CityCompleted, ch.Number));
            }
            else
            {
                _chapterIndex++;
                ChapterStartDay = today;
                Array.Clear(_kept, 0, _kept.Length);
                _approved = 0;
                _approvedModes.Clear();
                _bestProfit = null;
            }
            foreach (var e in events) s.RaiseStory(e);
            return events;
        }

        /// <summary>Kayıttan geri kurma (yalnız SaveState; değerler orada doğrulanır).</summary>
        internal void Restore(int chapterNumber, int chapterStart, bool[] kept, int approved,
            IEnumerable<TransitMode> approvedModes, long? bestProfit, bool complete)
        {
            _chapterIndex = chapterNumber - 1;
            ChapterStartDay = chapterStart;
            for (int i = 0; i < _kept.Length; i++) _kept[i] = kept[i];
            _approved = approved;
            _approvedModes.Clear();
            _approvedModes.UnionWith(approvedModes);
            _bestProfit = bestProfit;
            Complete = complete;
        }
    }
}
