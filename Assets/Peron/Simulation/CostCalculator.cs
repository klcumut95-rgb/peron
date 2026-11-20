using System;

namespace Peron.Simulation
{
    public static class CostCalculator
    {
        public static double ElevationMultiplier(Elevation e)
        {
            switch (e)
            {
                case Elevation.Surface: return 1.0;
                case Elevation.Viaduct: return 1.6;
                case Elevation.Underground: return 2.5;
                default: throw new ArgumentOutOfRangeException(nameof(e));
            }
        }

        /// <summary>(km başı inşaat * km + durak maliyeti * durak) * kot çarpanı. Araçlar depoda ayrıca alınır.</summary>
        public static long LineCost(TransitMode mode, Elevation e, double lengthMeters, int stationCount)
        {
            var s = ModeCatalog.Get(mode);
            double infra = (s.BuildCostPerKm * (lengthMeters / 1000.0) + (double)s.StationCost * stationCount)
                           * ElevationMultiplier(e);
            return (long)Math.Round(infra, MidpointRounding.AwayFromZero);
        }

        /// <summary>Tüm araçların (boşta dahil) günlük gideri + depo bakımı.</summary>
        public static long DailyOperatingCost(TransitNetwork n) => n.Fleet.DailyCost();
    }
}
