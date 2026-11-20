using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>
    /// Hattın filodan türetilen gerçek çalışma değerleri. Hız = en yavaş model; kapasite = araç başı ortalama;
    /// gerçekleşen sefer aralığı = max(hedef, en kısa). Araç yoksa hat çalışmaz (aralık +∞).
    /// </summary>
    public readonly struct LineService
    {
        static readonly IReadOnlyDictionary<string, int> NoModels = new Dictionary<string, int>();

        public int Vehicles { get; }
        public bool Running => Vehicles > 0;
        public double SpeedKmh { get; }
        public double AverageCapacity { get; }
        public double MinHeadwayMinutes { get; }
        public double HeadwayMinutes { get; }
        public IReadOnlyDictionary<string, int> Models => _models ?? NoModels;

        readonly IReadOnlyDictionary<string, int> _models;

        internal LineService(int vehicles, double speedKmh, double averageCapacity, double minHeadway,
            double headway, IReadOnlyDictionary<string, int> models)
        {
            Vehicles = vehicles; SpeedKmh = speedKmh; AverageCapacity = averageCapacity;
            MinHeadwayMinutes = minHeadway; HeadwayMinutes = headway; _models = models;
        }

        internal static LineService Idle() =>
            new LineService(0, 0, 0, double.PositiveInfinity, double.PositiveInfinity, null);
    }
}
