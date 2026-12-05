using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Hat panelinin gösterdiği değerler (filodan türetilmiş) ve sefer sıklığı basamakları.</summary>
    public readonly struct LinePanelModel
    {
        public static readonly double[] HeadwaySteps = { 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 30 };
        const double Eps = 1e-9;

        public LineId Id { get; }
        /// <summary>Devralınan hat adı; null = oyuncu hattı.</summary>
        public string Name { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public double LengthKm { get; }
        /// <summary>Farklı durak sayısı (halka hatta kapanış durağı bir kez sayılır).</summary>
        public int StopCount { get; }
        public bool IsLoop { get; }
        public int Vehicles { get; }
        public bool Running => Vehicles > 0;
        /// <summary>Hattın en yavaş modelinin hızı; araç yoksa 0.</summary>
        public double SpeedKmh { get; }
        /// <summary>Oyuncunun hedef sefer aralığı.</summary>
        public double TargetHeadway { get; }
        /// <summary>Gerçekleşen sefer aralığı = max(hedef, filonun en kısası); araç yoksa +∞.</summary>
        public double EffectiveHeadway { get; }
        /// <summary>Hattaki modeller ve sayıları, katalog (Tier) sırasıyla.</summary>
        public IReadOnlyList<(string modelId, int count)> Models { get; }
        /// <summary>Hattın duraklarındaki aynı türde depolar.</summary>
        public IReadOnlyList<DepotId> ServingDepots { get; }
        /// <summary>Hattın duraklarında aynı türde en az bir depo var mı.</summary>
        public bool HasServingDepot => ServingDepots.Count > 0;
        /// <summary>Depo kurulabilecek duraklar: hattın benzersiz durakları, sırasıyla.</summary>
        public IReadOnlyList<StationId> DepotCandidates { get; }
        /// <summary>Günlük kapasite (iki yön), DemandModel ile aynı formül; araç yoksa 0.</summary>
        public long DailyCapacity { get; }
        /// <summary>Hat kaldırılırsa bütçeye dönecek tutar.</summary>
        public long Refund { get; }
        /// <summary>Meclisten geçmiş, taksitleri süren hat.</summary>
        public bool UnderConstruction { get; }
        /// <summary>İnşaat yüzdesi (aşağı yuvarlanır); açık hatta 100.</summary>
        public int BuildPercent { get; }
        public int BuildDaysLeft { get; }
        /// <summary>Ödenecek kalan taksit toplamı; açık hatta 0.</summary>
        public long RemainingCost { get; }
        public bool HeadwayLimitedByFleet => Running && EffectiveHeadway > TargetHeadway + Eps;
        /// <summary>Son günün yolcusu (DemandModel); rapor yoksa 0.</summary>
        public long DailyRiders { get; }
        /// <summary>Talep kapasiteyi aştı: halk desteğini düşürür (CareerState), oyuncuya panelde gösterilir.</summary>
        public bool Overcrowded { get; }

        LinePanelModel(Line line, bool loop, LineService service, IReadOnlyList<(string, int)> models, IReadOnlyList<DepotId> depots,
            RiderReport riders)
        {
            DailyRiders = riders != null && riders.RidersPerLine.TryGetValue(line.Id, out var r) ? r : 0;
            Overcrowded = riders != null && riders.OvercrowdedLines.Contains(line.Id);
            Id = line.Id; Name = !string.IsNullOrEmpty(line.Name) ? line.Name : line.ProjectName; Mode = line.Mode; Elevation = line.Elevation; LengthKm = line.LengthMeters / 1000.0;
            IsLoop = loop;
            StopCount = loop ? line.Stops.Count - 1 : line.Stops.Count;
            Vehicles = service.Vehicles; SpeedKmh = service.SpeedKmh;
            TargetHeadway = line.TargetHeadwayMinutes; EffectiveHeadway = service.HeadwayMinutes;
            Models = models; ServingDepots = depots;
            DepotCandidates = line.Stops.Distinct().ToList();
            Refund = Construction.Refund(line);
            UnderConstruction = line.Status == LineStatus.Construction;
            BuildPercent = !UnderConstruction || line.BuildDaysTotal <= 0 ? 100 : (int)(100L * line.BuildDaysDone / line.BuildDaysTotal);
            BuildDaysLeft = UnderConstruction ? Math.Max(0, line.BuildDaysTotal - line.BuildDaysDone) : 0;
            RemainingCost = UnderConstruction ? Math.Max(0, line.TotalCost - line.PaidCost) : 0;
            DailyCapacity = service.Running
                ? (long)Math.Round(DemandModel.ServiceHoursPerDay * 60.0 / service.HeadwayMinutes * service.AverageCapacity * 2)
                : 0;
        }

        public static LinePanelModel From(Line line, TransitNetwork net, RiderReport riders = null)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            if (net == null) throw new ArgumentNullException(nameof(net));
            var stops = line.Stops;
            bool loop = stops.Count >= 4 && stops[0] == stops[stops.Count - 1];
            var service = net.Fleet.Service(line.Id);
            var models = VehicleCatalog.ForMode(line.Mode)
                .Where(s => service.Models.ContainsKey(s.Id))
                .Select(s => (s.Id, service.Models[s.Id]))
                .ToList();
            return new LinePanelModel(line, loop, service, models, net.Fleet.DepotsServing(line.Id).ToList(), riders);
        }

        /// <summary>Bir basamak sık (-1) ya da seyrek (+1); uçlarda değer aynı kalır. Hedef serbesttir: filo yetmezse
        /// gerçekleşen aralık hedeften uzun olur.</summary>
        public static double StepHeadway(double current, int direction)
        {
            if (direction < 0)
            {
                for (int i = HeadwaySteps.Length - 1; i >= 0; i--)
                    if (HeadwaySteps[i] < current - Eps) return HeadwaySteps[i];
                return current;
            }
            if (direction > 0)
            {
                for (int i = 0; i < HeadwaySteps.Length; i++)
                    if (HeadwaySteps[i] > current + Eps) return HeadwaySteps[i];
                return current;
            }
            return current;
        }
    }
}
