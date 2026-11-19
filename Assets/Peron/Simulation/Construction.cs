using System.Collections.Generic;

namespace Peron.Simulation
{
    public static class Construction
    {
        /// <summary>Hattı doğrular (geçersizse ArgumentException), maliyeti öder ve ekler.
        /// Bütçe yetmezse false döner; ağ ve bütçe değişmez.</summary>
        public static bool TryBuildLine(TransitNetwork n, Treasury t, TransitMode mode, Elevation e,
            IReadOnlyList<StationId> stops, double headway, int vehicles, out LineId id)
        {
            double length = n.ValidateLine(mode, e, stops, headway, vehicles);
            long cost = CostCalculator.LineCost(mode, e, length, stops.Count, vehicles);
            if (!t.TrySpend(cost))
            {
                id = default;
                return false;
            }
            id = n.AddLine(mode, e, stops, headway, vehicles);
            return true;
        }
    }
}
