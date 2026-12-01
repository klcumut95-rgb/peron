using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>Kariyer yıl özeti (yıl sonu raporuna eklenir).</summary>
    public sealed record CareerYear(double SupportStart, double SupportEnd, int Opened, int Approved, int Rejected);

    /// <summary>
    /// Kariyer durumu: halk desteği (0–100), son 30 günün destek geçmişi, yıl sayaçları ve reddedilen projelerin
    /// bekleme listesi. Destek her gün hedefe doğru kayar: destek += (hedef − destek) / 60 (tasarım §5.5).
    /// </summary>
    public sealed class CareerState
    {
        public const double StartSupport = 55, DriftDays = 60, OpeningBonus = 3;
        public const int TrendDays = 30;

        readonly Queue<double> _history = new Queue<double>();
        readonly Dictionary<string, int> _cooldowns = new Dictionary<string, int>(StringComparer.Ordinal);
        int _coverageVersion = -1;
        double _coverage;

        public double Support { get; private set; } = StartSupport;
        public double SupportAtYearStart { get; private set; } = StartSupport;
        public int Opened { get; private set; }
        public int Approved { get; private set; }
        public int Rejected { get; private set; }

        /// <summary>Bugünkü destek − en eski kayıtlı gün (en çok 30 gün önce); geçmiş yoksa 0.</summary>
        public double SupportTrend30 => _history.Count == 0 ? 0 : Support - _history.Peek();

        public IReadOnlyDictionary<string, int> Cooldowns => _cooldowns;
        internal IEnumerable<double> History => _history;

        public static double Target(double coverage, double crowdedShare, YearReport lastYear)
        {
            double t = 20 + 60 * coverage - 15 * crowdedShare;
            if (lastYear != null) t += lastYear.Revenue - lastYear.Expenses >= 0 ? 10 : -10;
            return Math.Max(0, Math.Min(100, t));
        }

        /// <summary>Açık hatların duraklarının etki alanındaki nüfus / şehir nüfusu (her hücre bir kez).</summary>
        public static double Coverage(CityGrid g, TransitNetwork n)
        {
            double total = 0;
            for (int i = 0; i < g.CellCount; i++) total += g.Population[i];
            if (!(total > 0)) return 0;
            var open = new HashSet<StationId>(n.OpenLines.SelectMany(l => l.Stops));
            double covered = 0;
            foreach (var kv in Catchment.Compute(g, n))
                if (open.Contains(kv.Key)) covered += kv.Value.Population;
            return Math.Min(1, covered / total);
        }

        public void AdvanceDay(CityGrid g, TransitNetwork n, RiderReport r, YearReport lastYear)
        {
            if (_coverageVersion != n.Version)
            {
                _coverage = Coverage(g, n);
                _coverageVersion = n.Version;
            }
            int open = n.OpenLines.Count();
            double crowded = open == 0 || r == null ? 0 : (double)r.OvercrowdedLines.Count / open;
            _history.Enqueue(Support);
            while (_history.Count > TrendDays) _history.Dequeue();
            Support += (Target(_coverage, crowded, lastYear) - Support) / DriftDays;
        }

        public void OnLineOpened()
        {
            Support = Math.Min(100, Support + OpeningBonus);
            Opened++;
        }

        public void OnApproved() => Approved++;

        /// <summary>Vaat ödülü/cezası (StoryState): desteği kaydırır, 0–100 kırpar.</summary>
        internal void AdjustSupport(double delta) => Support = Math.Max(0, Math.Min(100, Support + delta));
        public void OnRejected() => Rejected++;

        /// <summary>Yıl özetini döndürür ve sayaçları yeni yıl için sıfırlar.</summary>
        public CareerYear CloseYear()
        {
            var y = new CareerYear(SupportAtYearStart, Support, Opened, Approved, Rejected);
            SupportAtYearStart = Support;
            Opened = Approved = Rejected = 0;
            return y;
        }

        // --- Bekleme listesi (mutlak gün = (yıl − 1) × 365 + gün) ---
        public static int AbsoluteDay(int year, int day) => (year - 1) * SimulationState.DaysPerYear + day;

        public void StartCooldown(string key, int untilAbsoluteDay) => _cooldowns[key] = untilAbsoluteDay;

        /// <summary>Bekleme sürüyorsa kalan gün; bitti ya da yoksa 0 (bitmiş kayıt silinir).</summary>
        public int CooldownLeft(string key, int todayAbsolute)
        {
            if (!_cooldowns.TryGetValue(key, out var until)) return 0;
            if (until > todayAbsolute) return until - todayAbsolute;
            _cooldowns.Remove(key);
            return 0;
        }

        // --- Kayıttan geri kurma (yalnız SaveState) ---
        internal void Restore(double support, double supportAtYearStart, int opened, int approved, int rejected,
            IEnumerable<double> history, IEnumerable<KeyValuePair<string, int>> cooldowns)
        {
            Support = support; SupportAtYearStart = supportAtYearStart;
            Opened = opened; Approved = approved; Rejected = rejected;
            _history.Clear();
            foreach (var h in history) _history.Enqueue(h);
            _cooldowns.Clear();
            foreach (var kv in cooldowns) _cooldowns[kv.Key] = kv.Value;
        }
    }
}
