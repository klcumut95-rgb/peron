using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Her hücre, merkezine en yakın ve RadiusMeters içindeki tek istasyona atanır
    /// (eşitlikte küçük id). Hiçbir istasyona yakın olmayan hücre sayılmaz.</summary>
    public static class Catchment
    {
        public const double RadiusMeters = 800;
        public const double WalkMetersPerMinute = 80;

        public static IReadOnlyDictionary<StationId, (double Population, double Attraction)> Compute(CityGrid g, TransitNetwork n)
        {
            var result = new Dictionary<StationId, (double Population, double Attraction)>();
            var stations = new List<Station>();
            foreach (var st in n.Stations) if (n.IsServed(st.Id)) stations.Add(st);
            stations.Sort((x, y) => x.Id.Value.CompareTo(y.Id.Value));
            foreach (var s in stations) result[s.Id] = (0, 0);
            if (stations.Count == 0) return result;

            for (int cell = 0; cell < g.CellCount; cell++)
            {
                double pop = g.Population[cell], attr = g.Attraction[cell];
                if (pop == 0 && attr == 0) continue;
                var center = g.CellCenter(cell);
                Station best = null;
                double bestDist = double.MaxValue;
                foreach (var s in stations)
                {
                    double d = Float2.Distance(center, s.Position);
                    if (d <= RadiusMeters && d < bestDist) { best = s; bestDist = d; }
                }
                if (best == null) continue;
                var cur = result[best.Id];
                result[best.Id] = (cur.Population + pop, cur.Attraction + attr);
            }
            return result;
        }
    }
}
