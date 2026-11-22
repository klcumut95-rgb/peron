using System.Collections.Generic;

namespace Peron.Simulation
{
    public sealed class Line
    {
        public LineId Id { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public IReadOnlyList<StationId> Stops { get; }
        /// <summary>Oyuncunun hedef sefer aralığı; gerçekleşen aralık filoya bağlıdır (Fleet.Service).</summary>
        public double TargetHeadwayMinutes { get; internal set; }
        /// <summary>Hat açılırken ödenen inşaat parası; ödemesiz eklenen hatlarda 0. İade bunun üzerinden hesaplanır.</summary>
        public long PaidCost { get; internal set; }
        /// <summary>Devralınan (gerçek) hat adı; null = oyuncu hattı (etiket tür + sıra).</summary>
        public string Name { get; internal set; }
        /// <summary>Devralınan hat rengi "#RRGGBB"; null = paletten.</summary>
        public string ColorHex { get; internal set; }
        public double LengthMeters { get; }

        internal Line(LineId id, TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double targetHeadwayMinutes, double lengthMeters)
        {
            Id = id; Mode = mode; Elevation = elevation; Stops = stops;
            TargetHeadwayMinutes = targetHeadwayMinutes; LengthMeters = lengthMeters;
        }
    }
}
