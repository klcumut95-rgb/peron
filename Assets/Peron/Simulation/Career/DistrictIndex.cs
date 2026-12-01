using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>Hücre → ilçe tablosu (Game'deki DistrictMap.BuildIndex kurar). cellDistrict[i] = Names indeksi, -1 = ilçesiz.</summary>
    public sealed class DistrictIndex
    {
        public static readonly DistrictIndex Empty = new DistrictIndex(new string[0], new int[0]);

        readonly int[] _cells;
        public IReadOnlyList<string> Names { get; }

        public DistrictIndex(IReadOnlyList<string> names, int[] cellDistrict)
        {
            Names = names ?? throw new ArgumentNullException(nameof(names));
            _cells = cellDistrict ?? throw new ArgumentNullException(nameof(cellDistrict));
        }

        public int IndexOf(string name)
        {
            for (int i = 0; i < Names.Count; i++)
                if (string.Equals(Names[i], name, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>Hücrenin ilçesi; tablo dışı ya da ilçesiz hücrede -1.</summary>
        public int DistrictOf(int cell) => cell >= 0 && cell < _cells.Length ? _cells[cell] : -1;
    }

    /// <summary>İlçe kapsaması: ilçe hücrelerinden açık hatların bir durağına Catchment.RadiusMeters içinde olanların
    /// nüfusu / ilçe nüfusu (her hücre bir kez). İnşaattaki hat sayılmaz.</summary>
    public static class DistrictCoverage
    {
        public static double Share(CityGrid g, TransitNetwork n, DistrictIndex idx, int district) =>
            district < 0 ? 0 : ShareAll(g, n, idx)[district];

        /// <summary>Bütün ilçelerin payı (Names sırasıyla), tek geçişte.</summary>
        public static double[] ShareAll(CityGrid g, TransitNetwork n, DistrictIndex idx)
        {
            var total = new double[idx.Names.Count];
            var covered = new double[idx.Names.Count];
            var stops = n.OpenLines.SelectMany(l => l.Stops).Distinct().Select(s => n.GetStation(s).Position).ToList();
            double r = Catchment.RadiusMeters;
            for (int cell = 0; cell < g.CellCount; cell++)
            {
                int d = idx.DistrictOf(cell);
                double pop = g.Population[cell];
                if (d < 0 || !(pop > 0)) continue;
                total[d] += pop;
                var c = g.CellCenter(cell);
                foreach (var p in stops)
                {
                    if (Math.Abs(p.X - c.X) > r || Math.Abs(p.Y - c.Y) > r) continue;
                    if (Float2.Distance(p, c) <= r) { covered[d] += pop; break; }
                }
            }
            var share = new double[total.Length];
            for (int i = 0; i < share.Length; i++) share[i] = total[i] > 0 ? Math.Min(1, covered[i] / total[i]) : 0;
            return share;
        }
    }
}
