using System;

namespace Peron.Simulation
{
    /// <summary>Şehrin eşit kare hücrelere bölünmüş hali. Her hücrede nüfus ve cazibe tutulur.</summary>
    public sealed class CityGrid
    {
        public int Width { get; }
        public int Height { get; }
        public double CellSize { get; }
        public int CellCount => Width * Height;
        public double[] Population { get; }
        public double[] Attraction { get; }

        public CityGrid(int width, int height, double cellSizeMeters)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (!(cellSizeMeters > 0)) throw new ArgumentOutOfRangeException(nameof(cellSizeMeters));
            Width = width;
            Height = height;
            CellSize = cellSizeMeters;
            Population = new double[width * height];
            Attraction = new double[width * height];
        }

        public int Index(int x, int y)
        {
            if (x < 0 || x >= Width) throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= Height) throw new ArgumentOutOfRangeException(nameof(y));
            return y * Width + x;
        }

        public Float2 CellCenter(int index)
        {
            if (index < 0 || index >= CellCount) throw new ArgumentOutOfRangeException(nameof(index));
            int x = index % Width, y = index / Width;
            return new Float2((x + 0.5) * CellSize, (y + 0.5) * CellSize);
        }

        public int? CellAt(Float2 p)
        {
            if (p.X < 0 || p.Y < 0) return null;
            int x = (int)Math.Floor(p.X / CellSize), y = (int)Math.Floor(p.Y / CellSize);
            if (x >= Width || y >= Height) return null;
            return y * Width + x;
        }
    }
}
