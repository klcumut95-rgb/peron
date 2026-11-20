using System;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Hat panelinin gösterdiği değerler ve sefer sıklığı basamakları.</summary>
    public readonly struct LinePanelModel
    {
        public static readonly double[] HeadwaySteps = { 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 30 };
        const double Eps = 1e-9;

        public LineId Id { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public double LengthKm { get; }
        /// <summary>Farklı durak sayısı (halka hatta kapanış durağı bir kez sayılır).</summary>
        public int StopCount { get; }
        public int Vehicles { get; }
        public double HeadwayMinutes { get; }
        public double MinHeadway { get; }
        public bool IsLoop { get; }

        LinePanelModel(LineId id, TransitMode mode, Elevation elevation, double km, int stops, int vehicles,
            double headway, double min, bool loop)
        {
            Id = id; Mode = mode; Elevation = elevation; LengthKm = km; StopCount = stops; Vehicles = vehicles;
            HeadwayMinutes = headway; MinHeadway = min; IsLoop = loop;
        }

        public static LinePanelModel From(Line line, TransitNetwork net)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            var stops = line.Stops;
            bool loop = stops.Count >= 4 && stops[0] == stops[stops.Count - 1];
            double min = TransitNetwork.MinHeadwayMinutes(line.Mode, line.LengthMeters, stops.Count, line.Vehicles);
            return new LinePanelModel(line.Id, line.Mode, line.Elevation, line.LengthMeters / 1000.0,
                loop ? stops.Count - 1 : stops.Count, line.Vehicles, line.HeadwayMinutes, min, loop);
        }

        /// <summary>
        /// Bir basamak sık (-1) ya da seyrek (+1). Filonun izin verdiği en kısa aralığın (min) altındaki basamaklar atlanır;
        /// uçlarda değer aynı kalır. Geçerli değer min'in altındaysa ilk izinli basamağa çıkar.
        /// </summary>
        public static double StepHeadway(double current, int direction, double min)
        {
            int first = Array.FindIndex(HeadwaySteps, s => s >= min - Eps);
            if (first < 0) return current;                                  // hiçbir basamak izinli değil
            if (current < min - Eps) return HeadwaySteps[first];
            if (direction < 0)
            {
                for (int i = HeadwaySteps.Length - 1; i >= first; i--)
                    if (HeadwaySteps[i] < current - Eps) return HeadwaySteps[i];
                return current;
            }
            if (direction > 0)
            {
                for (int i = first; i < HeadwaySteps.Length; i++)
                    if (HeadwaySteps[i] > current + Eps) return HeadwaySteps[i];
                return current;
            }
            return current;
        }
    }
}
