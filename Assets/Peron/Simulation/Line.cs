using System.Collections.Generic;

namespace Peron.Simulation
{
    public sealed class Line
    {
        public LineId Id { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public IReadOnlyList<StationId> Stops { get; }
        public double HeadwayMinutes { get; internal set; }
        public int Vehicles { get; }
        public double LengthMeters { get; }

        internal Line(LineId id, TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double headwayMinutes, int vehicles, double lengthMeters)
        {
            Id = id; Mode = mode; Elevation = elevation; Stops = stops;
            HeadwayMinutes = headwayMinutes; Vehicles = vehicles; LengthMeters = lengthMeters;
        }
    }
}
