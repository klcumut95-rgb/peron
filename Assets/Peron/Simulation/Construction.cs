using System.Collections.Generic;

namespace Peron.Simulation
{
    public static class Construction
    {
        /// <summary>Hattı doğrular (geçersizse ArgumentException), altyapı maliyetini öder ve hattı araçsız ekler.
        /// Bütçe yetmezse false döner; ağ ve bütçe değişmez.</summary>
        public static bool TryBuildLine(TransitNetwork n, Treasury t, TransitMode mode, Elevation e,
            IReadOnlyList<StationId> stops, double targetHeadway, out LineId id)
        {
            double length = n.ValidateLine(mode, e, stops, targetHeadway);
            long cost = CostCalculator.LineCost(mode, e, length, stops.Count);
            if (!t.TrySpend(cost))
            {
                id = default;
                return false;
            }
            id = n.AddLine(mode, e, stops, targetHeadway);
            return true;
        }
    }
}
