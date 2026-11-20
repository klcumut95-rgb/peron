using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Bir taşıma türünün altyapı değerleri (araç değerleri VehicleCatalog'ta). Para birimi tam ₺.</summary>
    public sealed record ModeSpec(
        TransitMode Mode,
        long BuildCostPerKm,
        long StationCost,
        IReadOnlyList<Elevation> AllowedElevations);
}
