using System;

namespace Peron.Simulation
{
    /// <summary>Düzlemde nokta; birim metre.</summary>
    public readonly struct Float2 : IEquatable<Float2>
    {
        public readonly double X;
        public readonly double Y;

        public Float2(double x, double y) { X = x; Y = y; }

        public static double Distance(Float2 a, Float2 b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        public bool Equals(Float2 other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object obj) => obj is Float2 o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }
}
