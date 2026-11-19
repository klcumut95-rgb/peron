using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Günlük yolcu özeti. OvercrowdedLines: talebi kapasitesini aşan hatlar.</summary>
    public sealed record RiderReport(
        long TotalDailyRiders,
        IReadOnlyDictionary<LineId, long> RidersPerLine,
        IReadOnlyCollection<LineId> OvercrowdedLines)
    {
        public static readonly RiderReport Empty =
            new RiderReport(0, new Dictionary<LineId, long>(), new HashSet<LineId>());
    }
}
