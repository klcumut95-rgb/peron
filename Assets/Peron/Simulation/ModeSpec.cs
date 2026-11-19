using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Bir taşıma türünün denge değerleri. Para birimi tam ₺.</summary>
    public sealed record ModeSpec(
        TransitMode Mode,
        double SpeedKmh,
        int VehicleCapacity,
        long BuildCostPerKm,
        long StationCost,
        long VehiclePrice,
        long VehicleOperatingCostPerDay,
        IReadOnlyList<Elevation> AllowedElevations);
}
