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

        HudState(long balance, int year, int day, int speed, long riders, TransitMode mode, Elevation elevation,
            bool drawing, int stops, long cost, string issue)
        {
            Balance = balance; Year = year; Day = day; Speed = speed; DailyRiders = riders;
            Mode = mode; Elevation = elevation; Drawing = drawing; DraftStops = stops; DraftCost = cost; IssueKey = issue;
        }

        public static HudState From(SimulationState s, Treasury t, SimulationClock c, LineEditor e) =>
            Create(t.Balance, s.Year, s.Day, c.Speed, s.LastRiders.TotalDailyRiders, e);

        public static HudState Create(long balance, int year, int day, int speed, long dailyRiders, LineEditor e)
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
            return new HudState(balance, year, day, speed, dailyRiders, e.Mode, e.Elevation, drawing, stops, cost, issue);
        }
    }
}
