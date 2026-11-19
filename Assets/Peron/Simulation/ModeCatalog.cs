using System;
using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>İlk denge değerleri (oyun testinde ayarlanacak).</summary>
    public static class ModeCatalog
    {
        static readonly Elevation[] AllElevations = { Elevation.Surface, Elevation.Viaduct, Elevation.Underground };

        static readonly ModeSpec[] Specs =
        {
            new ModeSpec(TransitMode.Metro, 40, 1500, 600_000_000, 150_000_000, 120_000_000, 60_000, AllElevations),
            new ModeSpec(TransitMode.Tram, 20, 300, 150_000_000, 20_000_000, 40_000_000, 15_000, new[] { Elevation.Surface }),
            new ModeSpec(TransitMode.Metrobus, 35, 150, 80_000_000, 15_000_000, 8_000_000, 6_000, new[] { Elevation.Surface, Elevation.Viaduct }),
            new ModeSpec(TransitMode.CommuterRail, 50, 2000, 250_000_000, 60_000_000, 150_000_000, 70_000, AllElevations),
            new ModeSpec(TransitMode.Funicular, 15, 200, 400_000_000, 50_000_000, 30_000_000, 10_000, new[] { Elevation.Surface, Elevation.Underground }),
            new ModeSpec(TransitMode.Ferry, 25, 1000, 20_000_000, 40_000_000, 60_000_000, 25_000, new[] { Elevation.Surface }),
        };

        public static IReadOnlyList<ModeSpec> All => Specs;

        public static ModeSpec Get(TransitMode mode)
        {
            foreach (var s in Specs)
                if (s.Mode == mode) return s;
            throw new ArgumentOutOfRangeException(nameof(mode));
        }
    }
}
