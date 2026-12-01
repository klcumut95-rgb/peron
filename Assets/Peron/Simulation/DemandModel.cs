using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>
    /// İstasyonlar arası yerçekimi modeliyle günlük toplu taşıma talebi.
    /// Her istasyonun etki alanı yolculuk üretir, cazibesi yolculuk çeker; toplu taşıma payı
    /// arabayla süre farkına göre lojistik fonksiyonla belirlenir; hat kapasitesi aşılırsa kırpılır.
    /// </summary>
    public static class DemandModel
    {
        public const double TripsPerPersonPerDay = 1.2;
        public const double LongTripShare = 0.5;
        public const double DistanceDecayPerKm = 0.1;
        public const double RoadDetourFactor = 1.3;
        public const double CarSpeedKmh = 25;
        public const double CarOverheadMinutes = 10;
        public const double LogitScaleMinutes = 10;
        public const double ServiceHoursPerDay = 18;

        public static RiderReport Compute(CityGrid g, TransitNetwork n)
        {
            var lineLoad = new Dictionary<LineId, double>();
            foreach (var l in n.OpenLines) lineLoad[l.Id] = 0;
            if (lineLoad.Count == 0) return new RiderReport(0, new Dictionary<LineId, long>(), new HashSet<LineId>());

            var catchment = Catchment.Compute(g, n);
            var planner = new RoutePlanner(n);
            var stations = n.Stations.Where(s => n.IsServed(s.Id)).OrderBy(s => s.Id.Value).ToList();
            double accessWalk = 2 * (Catchment.RadiusMeters / 2) / Catchment.WalkMetersPerMinute;
            var trips = new List<(double Riders, IReadOnlyList<LineId> Lines)>();

            foreach (var origin in stations)
            {
                double produced = catchment[origin.Id].Population * TripsPerPersonPerDay * LongTripShare;
                if (produced <= 0) continue;
                var routes = planner.PlanFrom(origin.Id);
                if (routes.Count == 0) continue;

                // Ağırlıklar tüm diğer istasyonlar üzerinden normalize edilir (ulaşılamayanlar talebi "kaybeder").
                double weightSum = 0;
                var weights = new Dictionary<StationId, double>();
                foreach (var dest in stations)
                {
                    if (dest.Id == origin.Id) continue;
                    double km = Float2.Distance(origin.Position, dest.Position) / 1000.0;
                    double w = catchment[dest.Id].Attraction * Math.Exp(-DistanceDecayPerKm * km);
                    weights[dest.Id] = w;
                    weightSum += w;
                }
                if (!(weightSum > 0)) continue;

                foreach (var kv in routes)
                {
                    double w = weights[kv.Key] / weightSum;
                    if (w <= 0) continue;
                    double km = Float2.Distance(origin.Position, n.GetStation(kv.Key).Position) / 1000.0;
                    double transitMinutes = kv.Value.Minutes + accessWalk;
                    double carMinutes = km * RoadDetourFactor / CarSpeedKmh * 60.0 + CarOverheadMinutes;
                    double share = 1.0 / (1.0 + Math.Exp((transitMinutes - carMinutes) / LogitScaleMinutes));
                    double riders = produced * w * share;
                    if (!(riders > 0) || double.IsInfinity(riders)) continue;
                    trips.Add((riders, kv.Value.LinesUsed));
                    foreach (var lineId in kv.Value.LinesUsed) lineLoad[lineId] += riders;
                }
            }

            var ratio = new Dictionary<LineId, double>();
            var perLine = new Dictionary<LineId, long>();
            var overcrowded = new HashSet<LineId>();
            foreach (var l in n.OpenLines)
            {
                var service = n.Fleet.Service(l.Id);
                double capacity = service.Running
                    ? ServiceHoursPerDay * 60.0 / service.HeadwayMinutes * service.AverageCapacity * 2
                    : 0;
                double load = lineLoad[l.Id];
                if (load > capacity)
                {
                    ratio[l.Id] = capacity / load;
                    overcrowded.Add(l.Id);
                    perLine[l.Id] = (long)Math.Round(capacity);
                }
                else
                {
                    ratio[l.Id] = 1;
                    perLine[l.Id] = (long)Math.Round(load);
                }
            }

            double total = 0;
            foreach (var t in trips)
            {
                double r = 1;
                foreach (var lineId in t.Lines) r = Math.Min(r, ratio[lineId]);
                total += t.Riders * r;
            }
            return new RiderReport((long)Math.Round(total), perLine, overcrowded);
        }
    }
}
