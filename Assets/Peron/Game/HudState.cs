using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Göstergenin bir karelik durumu. Metin değil değer ve anahtar taşır; görünüm Loc/Fmt ile yazar.</summary>
    public readonly struct HudState
    {
        public long Balance { get; }
        public int Year { get; }
        /// <summary>0 tabanlı gün (gösterimde +1).</summary>
        public int Day { get; }
        public int Speed { get; }
        public long DailyRiders { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public bool Drawing { get; }
        public int DraftStops { get; }
        public long DraftCost { get; }
        /// <summary>Taslak ≥ 2 durakken coğrafya sorunu ya da yetersiz bütçe anahtarı; yoksa null.</summary>
        public string IssueKey { get; }
        /// <summary>Kariyerde halk desteği (0–100); serbest oyunda null.</summary>
        public double? Support { get; }
        /// <summary>Son 30 günün destek değişimi (puan); serbest oyunda 0.</summary>
        public double SupportTrend { get; }
        /// <summary>Kariyerde çizimi kilitli türler (araç çubuğunda soluk); serbest oyunda boş.</summary>
        public System.Collections.Generic.IReadOnlyCollection<TransitMode> LockedModes { get; }

        HudState(long balance, int year, int day, int speed, long riders, TransitMode mode, Elevation elevation,
            bool drawing, int stops, long cost, string issue, double? support, double trend,
            System.Collections.Generic.IReadOnlyCollection<TransitMode> locked)
        {
            LockedModes = locked ?? System.Array.Empty<TransitMode>();
            Balance = balance; Year = year; Day = day; Speed = speed; DailyRiders = riders;
            Mode = mode; Elevation = elevation; Drawing = drawing; DraftStops = stops; DraftCost = cost; IssueKey = issue;
            Support = support; SupportTrend = support.HasValue ? trend : 0;
        }

        public static HudState From(SimulationState s, Treasury t, SimulationClock c, LineEditor e) =>
            Create(t.Balance, s.Year, s.Day, c.Speed, s.LastRiders.TotalDailyRiders, e,
                s.Career?.Support, s.Career?.SupportTrend30 ?? 0,
                s.Unlocks == null ? null : ((TransitMode[])System.Enum.GetValues(typeof(TransitMode)))
                    .Where(m => !s.Unlocks.IsModeOpen(m)).ToArray());

        public static HudState Create(long balance, int year, int day, int speed, long dailyRiders, LineEditor e,
            double? support = null, double supportTrend = 0,
            System.Collections.Generic.IReadOnlyCollection<TransitMode> lockedModes = null)
        {
            bool drawing = e.IsDrawing;
            int stops = !drawing ? 0 : e.IsClosed ? e.Draft.Count - 1 : e.Draft.Count;   // halkada ilk durak sonda tekrar eder
            long cost = 0;
            string issue = null;
            if (stops >= 2)
            {
                cost = e.PreviewCost;
                var g = e.PreviewIssue;
                if (g != GeographyIssue.None) issue = TextKeys.For(g);
                else if (cost > balance) issue = TextKeys.For(CommitResult.NotEnoughMoney);
            }
            return new HudState(balance, year, day, speed, dailyRiders, e.Mode, e.Elevation, drawing, stops, cost, issue,
                support, supportTrend, lockedModes);
        }
    }
}
