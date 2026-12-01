using System;

namespace Peron.Simulation
{
    /// <summary>Gerçek zamanı oyun günlerine çevirir. Hız: 0 (duraklat), 1, 2, 4.</summary>
    public sealed class SimulationClock
    {
        readonly double _secondsPerDay;
        double _accumulated;
        int _speed = 1;

        public SimulationClock(double secondsPerDay = 60)
        {
            if (!(secondsPerDay > 0)) throw new ArgumentOutOfRangeException(nameof(secondsPerDay));
            _secondsPerDay = secondsPerDay;
        }

        public int Speed
        {
            get => _speed;
            set
            {
                if (value != 0 && value != 1 && value != 2 && value != 4)
                    throw new ArgumentOutOfRangeException(nameof(value), "Hız 0, 1, 2 veya 4 olmalı.");
                _speed = value;
            }
        }

        /// <summary>Günün geçen kesri [0, 1): gece/gündüz döngüsü bunu okur (duraklatınca sabit kalır).</summary>
        public double DayFraction => _accumulated / _secondsPerDay;

        /// <summary>Kayıttan dönüş: gün kesrini kurar ([0,1) dışı ve NaN 0 sayılır).</summary>
        public void SetDayFraction(double f)
        {
            _accumulated = double.IsNaN(f) || f < 0 || f >= 1 ? 0 : f * _secondsPerDay;
        }

        /// <summary>Geçen gerçek süreyi ekler ve tamamlanan oyun günü sayısını döndürür.</summary>
        public int Tick(double realSeconds)
        {
            if (realSeconds < 0) throw new ArgumentOutOfRangeException(nameof(realSeconds));
            if (_speed == 0) return 0;
            _accumulated += realSeconds * _speed;
            int days = (int)Math.Floor(_accumulated / _secondsPerDay);
            _accumulated -= days * _secondsPerDay;
            return days;
        }
    }
}
