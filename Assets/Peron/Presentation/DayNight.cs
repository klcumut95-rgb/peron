using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>
    /// Gece/gündüz sürücüsü: saatin gün kesrinden görünümü hesaplar (DayCycle), ışığa, malzeme emisyonuna ve ortam
    /// sesine yazar. Ayar kapalıyken sabit öğle. Görünüm değişmedikçe (gündüz platosu, duraklatma) hiçbir şey yazılmaz.
    /// </summary>
    public sealed class DayNight : MonoBehaviour
    {
        /// <summary>Bir günde en fazla bu kadar farklı görünüm uygulanır (her karede SH kurmamak için).</summary>
        public const int Steps = 2000;

        SimulationClock _clock;
        WorldStyle _style;
        GameSettings _settings;
        int _applied = -1;

        public DayLook Look { get; private set; } = DayCycle.Noon;

        public void Init(SimulationClock clock, WorldStyle style, GameSettings settings)
        {
            _clock = clock;
            _style = style;
            _settings = settings;
            _applied = -1;
            Step();
        }

        /// <summary>Ayar kapalıyken öğle kesri; açıkken saatin kesri.</summary>
        public double Fraction => _settings != null && !_settings.DayNight ? DayCycle.NoonFraction
            : _clock != null ? _clock.DayFraction : DayCycle.NoonFraction;

        void LateUpdate() => Step();

        public void Step()
        {
            int q = (int)(Fraction * Steps) % Steps;
            if (q == _applied) return;
            _applied = q;
            Look = DayCycle.Evaluate((double)q / Steps);
            if (_style != null) _style.ApplyLook(Look);
            Materials.SetNight(Look.Night);
            AudioDirector.Current?.SetNight(Look.Night);
        }

        void OnDestroy()
        {
            // Menüye dönünce bina/hat malzemeleri gündüze dönsün (önbellek sahneler arası yaşar).
            Materials.SetNight(0f);
            AudioDirector.Current?.SetNight(0f);
        }
    }
}
