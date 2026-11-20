using System;

namespace Peron.Simulation
{
    public readonly struct StationId : IEquatable<StationId>
    {
        public readonly int Value;
        public StationId(int value) { Value = value; }
        public bool Equals(StationId o) => Value == o.Value;
        public override bool Equals(object obj) => obj is StationId o && Equals(o);
        public override int GetHashCode() => Value;
        public static bool operator ==(StationId a, StationId b) => a.Value == b.Value;
        public static bool operator !=(StationId a, StationId b) => a.Value != b.Value;
        public override string ToString() => "S" + Value;
    }

    public readonly struct DepotId : IEquatable<DepotId>
    {
        public readonly int Value;
        public DepotId(int value) { Value = value; }
        public bool Equals(DepotId o) => Value == o.Value;
        public override bool Equals(object obj) => obj is DepotId o && Equals(o);
        public override int GetHashCode() => Value;
        public static bool operator ==(DepotId a, DepotId b) => a.Value == b.Value;
        public static bool operator !=(DepotId a, DepotId b) => a.Value != b.Value;
        public override string ToString() => "D" + Value;
    }

    public readonly struct LineId : IEquatable<LineId>
    {
        public readonly int Value;
        public LineId(int value) { Value = value; }
        public bool Equals(LineId o) => Value == o.Value;
        public override bool Equals(object obj) => obj is LineId o && Equals(o);
        public override int GetHashCode() => Value;
        public static bool operator ==(LineId a, LineId b) => a.Value == b.Value;
        public static bool operator !=(LineId a, LineId b) => a.Value != b.Value;
        public override string ToString() => "L" + Value;
    }
}
