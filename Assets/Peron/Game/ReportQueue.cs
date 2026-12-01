using System;
using System.Collections.Generic;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>
    /// Yıl sonu raporları: aynı anda tek pencere. İlk rapor açılınca oyun duraklar; sıra boşalınca önceki hıza döner.
    /// Son 10 rapor geçmişte tutulur (raporun çubuk grafiği için).
    /// </summary>
    public sealed class ReportQueue
    {
        public const int HistorySize = 10;

        readonly SimulationClock _clock;
        readonly Queue<YearReport> _pending = new Queue<YearReport>();
        readonly List<YearReport> _history = new List<YearReport>();
        int _speedBefore;

        public ReportQueue(SimulationClock clock) => _clock = clock ?? throw new ArgumentNullException(nameof(clock));

        public YearReport Current { get; private set; }
        public IReadOnlyList<YearReport> History => _history;
        public event Action<YearReport> Opened;
        /// <summary>Son rapor kapandı ve hız geri verildi (bekleyen bölüm kartı hemen açılabilir).</summary>
        public event Action AllClosed;

        public void Enqueue(YearReport r)
        {
            if (r == null) return;
            _history.Add(r);
            if (_history.Count > HistorySize) _history.RemoveAt(0);
            if (Current == null)
            {
                _speedBefore = _clock.Speed;
                _clock.Speed = 0;
                Current = r;
                Opened?.Invoke(r);
            }
            else _pending.Enqueue(r);
        }

        /// <summary>Kayıttan rapor geçmişini yükler (son HistorySize); pencere açmaz.</summary>
        public void RestoreHistory(IEnumerable<YearReport> reports)
        {
            _history.Clear();
            foreach (var r in reports) if (r != null) _history.Add(r);
            if (_history.Count > HistorySize) _history.RemoveRange(0, _history.Count - HistorySize);
        }

        public void Close()
        {
            if (Current == null) return;
            if (_pending.Count > 0)
            {
                Current = _pending.Dequeue();
                Opened?.Invoke(Current);
                return;
            }
            Current = null;
            _clock.Speed = _speedBefore;
            AllClosed?.Invoke();
        }
    }
}
