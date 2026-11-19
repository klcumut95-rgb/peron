using System;

namespace Peron.Simulation
{
    /// <summary>Kara/su ızgarası (world.bin "landmask"). Bit i = y*Width+x, LSB önce; 1 = kara.
    /// Kutunun dışı ve NaN koordinatlar su sayılır.</summary>
    public sealed class TerrainMask
    {
        readonly byte[] _bits;

        public double CellSize { get; }
        public int Width { get; }
        public int Height { get; }

        public TerrainMask(double cellSize, int width, int height, byte[] bits)
        {
            if (!(cellSize > 0)) throw new ArgumentException("Hücre boyu pozitif olmalı.", nameof(cellSize));
            if (width <= 0 || height <= 0) throw new ArgumentException("Maske boyutu pozitif olmalı.");
            if (bits == null || (long)bits.Length * 8 < (long)width * height)
                throw new ArgumentException("Maske bitleri eksik.", nameof(bits));
            CellSize = cellSize;
            Width = width;
            Height = height;
            _bits = bits;
        }

        /// <summary>Verilen boyutlardaki kutunun tamamı kara (1 m hücre).</summary>
        public static TerrainMask AllLand(double widthMeters, double heightMeters)
        {
            int w = (int)Math.Ceiling(widthMeters), h = (int)Math.Ceiling(heightMeters);
            var bits = new byte[((long)w * h + 7) / 8];
            for (int i = 0; i < bits.Length; i++) bits[i] = 0xFF;
            return new TerrainMask(1, w, h, bits);
        }

        public bool IsLand(Float2 p)
        {
            if (double.IsNaN(p.X) || double.IsNaN(p.Y) || p.X < 0 || p.Y < 0) return false;
            double fx = p.X / CellSize, fy = p.Y / CellSize;
            if (fx >= Width || fy >= Height) return false;
            long i = (long)fy * Width + (long)fx;
            return (_bits[i >> 3] & (1 << (int)(i & 7))) != 0;
        }
    }
}
