using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>Gün gün ilerleyen oyun durumu: yolcu talebi, gelir-gider ve yıl sonu raporu.</summary>
    public sealed class SimulationState
    {
        public const long FarePerTrip = 20;
        public const int DaysPerYear = 365;

        readonly CityGrid _grid;
        readonly TransitNetwork _network;
        readonly Treasury _treasury;
        bool _dirty = true;
        int _seenVersion = -1;
        long _yearRevenue, _yearExpenses, _yearRiders, _yearInvestment;

        public int Day { get; private set; }
        public int Year { get; private set; } = 1;
        public RiderReport LastRiders { get; private set; } = RiderReport.Empty;

        public event Action<YearReport> YearEnded;

        /// <summary>Kariyer durumu (halk desteği, sayaçlar); serbest oyunda null.</summary>
        public CareerState Career { get; set; }
        /// <summary>Kariyer hikâyesi (bölüm ve vaatler); serbest oyunda null.</summary>
        public StoryState Story { get; set; }
        /// <summary>Kariyer kilitleri; serbest oyunda null (her şey açık).</summary>
        public Unlocks Unlocks { get; set; }
        /// <summary>Tutulan vaat, kapanan bölüm, biten şehir.</summary>
        public event Action<StoryEvent> StoryChanged;

        internal void RaiseStory(StoryEvent e) => StoryChanged?.Invoke(e);
        internal CityGrid Grid => _grid;
        internal TransitNetwork Network => _network;

        /// <summary>Son kapanan yılın raporu (desteğin kâr/zarar etkeni); ilk yıl null.</summary>
        public YearReport LastYear { get; internal set; }
        /// <summary>İnşaatı biten hat açıldı (son taksitin ödendiği gün).</summary>
        public event Action<LineId> LineOpened;

        // Yıl içi toplamlar (kayıt için)
        internal long YearRevenue => _yearRevenue;
        internal long YearExpenses => _yearExpenses;
        internal long YearRiders => _yearRiders;
        public long YearInvestment => _yearInvestment;

        internal void RestoreInvestment(long yearInvestment) => _yearInvestment = yearInvestment;

        /// <summary>Kayıttan takvim ve yıl içi toplamları yazar (yalnız SaveState; değerler orada doğrulanır).</summary>
        internal void RestoreCalendar(int year, int day, long yearRevenue, long yearExpenses, long yearRiders)
        {
            Year = year; Day = day;
            _yearRevenue = yearRevenue; _yearExpenses = yearExpenses; _yearRiders = yearRiders;
        }

        public SimulationState(CityGrid grid, TransitNetwork network, Treasury treasury)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _treasury = treasury ?? throw new ArgumentNullException(nameof(treasury));
        }

        /// <summary>Ağ dışı bir değişiklikte (ör. şehir verisi) yeniden hesaplamayı zorlar.
        /// Ağdaki değişiklikler TransitNetwork.Version ile kendiliğinden algılanır.</summary>
        public void MarkNetworkDirty() => _dirty = true;

        /// <summary>Ağ değiştiyse yolcu talebini şimdi hesaplar (AdvanceDay de çağırır); kayıttan açılan duraklatılmış
        /// oyunda gösterge ilk günü beklemeden doğru yolcuyu gösterir.</summary>
        public void RefreshRiders()
        {
            if (!_dirty && _seenVersion == _network.Version) return;
            LastRiders = DemandModel.Compute(_grid, _network);
            _dirty = false;
            _seenVersion = _network.Version;
        }

        /// <summary>İnşaattaki her hattın günlük taksitini öder (bütçe eksiye inebilir); biten hatları açar.</summary>
        void PayInstalments()
        {
            List<LineId> opened = null;
            foreach (var l in _network.Lines.Where(x => x.Status == LineStatus.Construction).OrderBy(x => x.Id.Value).ToList())
            {
                long pay = Construction.DailyInstalment(l);
                _treasury.Charge(pay);
                l.PaidCost += pay;
                _yearInvestment += pay;
                l.BuildDaysDone++;
                if (l.BuildDaysDone >= l.BuildDaysTotal) (opened ??= new List<LineId>()).Add(l.Id);
            }
            if (opened == null) return;
            foreach (var id in opened)
            {
                _network.OpenLine(id);
                _dirty = true;
                Career?.OnLineOpened();
                LineOpened?.Invoke(id);
            }
        }

        public void AdvanceDay()
        {
            RefreshRiders();

            long revenue = LastRiders.TotalDailyRiders * FarePerTrip;
            long expenses = CostCalculator.DailyOperatingCost(_network);
            _treasury.Earn(revenue);
            _treasury.Charge(expenses);
            _yearRevenue += revenue;
            _yearExpenses += expenses;
            _yearRiders += LastRiders.TotalDailyRiders;
            PayInstalments();
            Career?.AdvanceDay(_grid, _network, LastRiders, LastYear);
            Day++;

            if (Day < DaysPerYear)
            {
                Story?.AfterDay(this, CareerState.AbsoluteDay(Year, Day));
                return;
            }
            var report = new YearReport(Year, _yearRevenue, _yearExpenses,
                (long)Math.Round((double)_yearRiders / DaysPerYear), _treasury.Balance, _yearInvestment,
                Career?.CloseYear());
            LastYear = report;
            Day = 0;
            Year++;
            _yearRevenue = _yearExpenses = _yearRiders = _yearInvestment = 0;
            Story?.OnYearClosed(report);                                  // yıl, bölüm kapanışından önce sayılır
            Story?.AfterDay(this, CareerState.AbsoluteDay(Year, Day), yearEnd: true);
            YearEnded?.Invoke(report);
        }
    }
}
