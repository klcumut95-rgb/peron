using System;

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
        long _yearRevenue, _yearExpenses, _yearRiders;

        public int Day { get; private set; }
        public int Year { get; private set; } = 1;
        public RiderReport LastRiders { get; private set; } = RiderReport.Empty;

        public event Action<YearReport> YearEnded;

        // Yıl içi toplamlar (kayıt için)
        internal long YearRevenue => _yearRevenue;
        internal long YearExpenses => _yearExpenses;
        internal long YearRiders => _yearRiders;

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
            Day++;

            if (Day < DaysPerYear) return;
            var report = new YearReport(Year, _yearRevenue, _yearExpenses,
                (long)Math.Round((double)_yearRiders / DaysPerYear), _treasury.Balance);
            Day = 0;
            Year++;
            _yearRevenue = _yearExpenses = _yearRiders = 0;
            YearEnded?.Invoke(report);
        }
    }
}
