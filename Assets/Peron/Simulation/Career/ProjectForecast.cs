using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>
    /// Sunum kartının "beklenen yolcu" tahmini: ağın kopyasında (inşaattaki hatlar çıkarılmış) projeyi açık ve
    /// araçlı (Standart model, 2 dk hedef aralık) bir hat olarak ekler; DemandModel toplamındaki artışı döndürür.
    /// Asıl ağa dokunmaz.
    /// </summary>
    public static class ProjectForecast
    {
        public const double AssumedHeadwayMinutes = 2;

        /// <param name="existing">Her durak için var olan istasyon (null = newStopPositions'taki yeni konum).</param>
        /// <param name="baselineRiders">Ağın bugünkü toplam yolcusu biliniyorsa (ör. LastRiders) yeniden hesaplanmaz.</param>
        public static long ExtraRiders(CityGrid g, TransitNetwork n, TransitMode mode, Elevation e,
            IReadOnlyList<Float2> newStopPositions, IReadOnlyList<StationId?> existing, long? baselineRiders = null)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            if (n == null) throw new ArgumentNullException(nameof(n));
            var copy = OpenCopy(g, n);
            long baseline = baselineRiders ?? DemandModel.Compute(g, copy).TotalDailyRiders;

            var stops = new List<StationId>(newStopPositions.Count);
            for (int i = 0; i < newStopPositions.Count; i++)
            {
                var ex = existing != null && i < existing.Count ? existing[i] : null;
                if (ex.HasValue && copy.HasStation(ex.Value)) stops.Add(ex.Value);
                else if (i == newStopPositions.Count - 1 && stops.Count >= 3 && Float2.Distance(newStopPositions[i], newStopPositions[0]) < 1e-6)
                    stops.Add(stops[0]);
                else stops.Add(copy.AddStation(newStopPositions[i]));
            }
            var id = copy.AddLine(mode, e, stops, AssumedHeadwayMinutes);
            Equip(copy, id);
            return Math.Max(0, DemandModel.Compute(g, copy).TotalDailyRiders - baseline);
        }

        static TransitNetwork OpenCopy(CityGrid g, TransitNetwork n)
        {
            var dummyT = new Treasury(0);
            var d = SaveState.Capture(n, dummyT, new SimulationState(g, n, dummyT), null);
            if (SaveState.Restore(d, g, out var copy, out _, out _, out _) != SaveResult.Ok)
                throw new InvalidOperationException("ağ kopyalanamadı");
            foreach (var l in n.Lines.Where(x => x.Status != LineStatus.Open).Select(x => x.Id).ToList())
                if (copy.HasLine(l)) copy.RemoveLine(l);
            return copy;
        }

        static void Equip(TransitNetwork n, LineId id)
        {
            var l = n.GetLine(id);
            var model = VehicleCatalog.Standard(l.Mode);
            double cycle = TransitNetwork.MinHeadwayMinutes(model.SpeedKmh, l.LengthMeters, l.Stops.Count, 1);
            int want = Math.Max(1, (int)Math.Ceiling(cycle / AssumedHeadwayMinutes - 1e-9));
            if (!n.Fleet.TryGetDepotAt(l.Stops[0], l.Mode, out var depot))
            {
                if (n.Fleet.GrantDepot(l.Stops[0], l.Mode, out var did) != FleetResult.Ok) return;
                depot = n.Fleet.GetDepot(did);
            }
            while (depot.Level < DepotSpec.MaxLevel && n.Fleet.Count(depot.Id) + want > depot.Capacity)
                n.Fleet.GrantUpgrade(depot.Id);
            int take = Math.Min(want, depot.Capacity - n.Fleet.Count(depot.Id));
            if (take < 1) return;
            n.Fleet.GrantVehicles(depot.Id, model.Id, take);
            n.Fleet.Assign(depot.Id, id, model.Id, take);
        }
    }
}
