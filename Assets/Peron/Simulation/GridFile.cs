using System;
using System.IO;
using System.Text;

namespace Peron.Simulation
{
    /// <summary>
    /// grid.bin (sürüm 1, little-endian): "PRNG", int32 sürüm, int32 genişlik, int32 yükseklik,
    /// float32 hücre boyu, float32 nüfus[w*h], float32 cazibe[w*h]. İndeks y*w+x, y=0 güney.
    /// Üretici: tools/citybuilder/citybuilder/package.py
    /// </summary>
    public static class GridFile
    {
        public const string Magic = "PRNG";
        public const int Version = 1;
        const int MaxCells = 16_000_000;

        public static CityGrid Read(Stream s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            using (var r = new BinaryReader(s, Encoding.ASCII, leaveOpen: true))
            {
                try
                {
                    var magic = Encoding.ASCII.GetString(r.ReadBytes(4));
                    if (magic != Magic) throw new InvalidDataException($"Şehir ızgarası değil (sihirli sayı '{magic}').");
                    int version = r.ReadInt32();
                    if (version != Version) throw new InvalidDataException($"Desteklenmeyen ızgara sürümü {version} (beklenen {Version}).");
                    int w = r.ReadInt32(), h = r.ReadInt32();
                    float cell = r.ReadSingle();
                    if (w <= 0 || h <= 0 || (long)w * h > MaxCells)
                        throw new InvalidDataException($"Geçersiz ızgara boyutu {w}x{h}.");
                    if (!(cell > 0) || float.IsInfinity(cell))
                        throw new InvalidDataException($"Geçersiz hücre boyu {cell}.");

                    var g = new CityGrid(w, h, cell);
                    ReadFloats(r, g.Population);
                    ReadFloats(r, g.Attraction);
                    return g;
                }
                catch (EndOfStreamException e)
                {
                    throw new InvalidDataException("Izgara dosyası eksik (beklenenden kısa).", e);
                }
            }
        }

        static void ReadFloats(BinaryReader r, double[] target)
        {
            for (int i = 0; i < target.Length; i++)
            {
                float v = r.ReadSingle();
                if (float.IsNaN(v) || float.IsInfinity(v) || v < 0)
                    throw new InvalidDataException($"Izgarada geçersiz değer {v} (hücre {i}).");
                target[i] = v;
            }
        }

        public static void Write(Stream s, CityGrid g)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (g == null) throw new ArgumentNullException(nameof(g));
            using (var w = new BinaryWriter(s, Encoding.ASCII, leaveOpen: true))
            {
                w.Write(Encoding.ASCII.GetBytes(Magic));
                w.Write(Version);
                w.Write(g.Width);
                w.Write(g.Height);
                w.Write((float)g.CellSize);
                foreach (var v in g.Population) w.Write((float)v);
                foreach (var v in g.Attraction) w.Write((float)v);
            }
        }
    }
}
