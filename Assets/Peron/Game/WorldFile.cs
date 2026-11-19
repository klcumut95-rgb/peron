using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>
    /// world.bin okuyucu (sürüm 1). Üretici: tools/citybuilder/citybuilder/world.py.
    /// Bilinmeyen id'li katmanlar atlanır; her sayaç kalan akış uzunluğuyla karşılaştırılır, böylece bozuk
    /// bir başlık bellek ayırmadan reddedilir.
    /// </summary>
    public static class WorldFile
    {
        public const string Magic = "PRNW";
        public const int Version = 1;
        const int MaxItems = 50_000_000;
        const byte KindMesh = 0, KindRings = 1, KindInstances = 2, KindBitmask = 3;
        static readonly HashSet<string> KnownMeshes = new HashSet<string>
        {
            "land", "water", "parks", "roads_major", "roads_minor", "district_borders",
        };

        public static WorldData Read(Stream s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            try
            {
                using (var r = new BinaryReader(s, Encoding.UTF8, leaveOpen: true))
                {
                    var magic = Encoding.ASCII.GetString(r.ReadBytes(4));
                    if (magic != Magic) throw new InvalidDataException($"Dünya dosyası değil (sihirli sayı '{magic}').");
                    int version = r.ReadInt32();
                    if (version != Version) throw new InvalidDataException($"Desteklenmeyen world.bin sürümü {version}.");
                    int layers = r.ReadInt32();
                    if (layers < 0 || layers > 256) throw new InvalidDataException($"Geçersiz katman sayısı {layers}.");

                    var meshes = new Dictionary<string, WorldMesh>();
                    var rings = new WorldRings(new float[0][]);
                    var buildings = new BuildingInstance[0];
                    TerrainMask land = null;

                    for (int l = 0; l < layers; l++)
                    {
                        byte kind = r.ReadByte();
                        string id = Encoding.UTF8.GetString(Exact(r, r.ReadByte()));
                        switch (kind)
                        {
                            case KindMesh:
                            {
                                var xy = ReadFloats(r, s, Count(r, s, 8) * 2);
                                var idx = ReadInts(r, s, Count(r, s, 4));
                                if (KnownMeshes.Contains(id)) meshes[id] = Validate(id, new WorldMesh(xy, idx));
                                break;
                            }
                            case KindRings:
                            {
                                int n = Count(r, s, 4);
                                var list = new float[n][];
                                for (int i = 0; i < n; i++) list[i] = ReadFloats(r, s, Count(r, s, 8) * 2);
                                if (id == "coast_rings") rings = new WorldRings(list);
                                break;
                            }
                            case KindInstances:
                            {
                                var f = ReadFloats(r, s, Count(r, s, 24) * 6);
                                if (id != "buildings") break;
                                buildings = new BuildingInstance[f.Length / 6];
                                for (int i = 0; i < buildings.Length; i++)
                                {
                                    int o = i * 6;
                                    buildings[i] = new BuildingInstance(f[o], f[o + 1], f[o + 2], f[o + 3], f[o + 4], f[o + 5]);
                                }
                                break;
                            }
                            case KindBitmask:
                            {
                                float cell = r.ReadSingle();
                                int w = r.ReadInt32(), h = r.ReadInt32();
                                if (w <= 0 || h <= 0 || (long)w * h > (long)MaxItems * 8 || !(cell > 0))
                                    throw new InvalidDataException($"Geçersiz maske {w}x{h} hücre {cell}.");
                                int nbytes = (int)(((long)w * h + 7) / 8);
                                EnsureAvailable(s, nbytes);
                                var bits = Exact(r, nbytes);
                                if (id == "landmask") land = new TerrainMask(cell, w, h, bits);
                                break;
                            }
                            default:
                                throw new InvalidDataException($"Bilinmeyen katman türü {kind} ('{id}').");
                        }
                    }
                    if (land == null) throw new InvalidDataException("world.bin kara maskesi içermiyor.");
                    return new WorldData(meshes, rings, buildings, land);
                }
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("world.bin eksik (beklenenden kısa).", e);
            }
        }

        static WorldMesh Validate(string id, WorldMesh m)
        {
            if (m.Indices.Length % 3 != 0) throw new InvalidDataException($"'{id}' indeks sayısı 3'ün katı değil.");
            int nv = m.VertexCount;
            foreach (var i in m.Indices)
                if (i < 0 || i >= nv) throw new InvalidDataException($"'{id}' geçersiz indeks {i}.");
            return m;
        }

        static int Count(BinaryReader r, Stream s, int bytesPerItem)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > MaxItems) throw new InvalidDataException($"Geçersiz öğe sayısı {n}.");
            EnsureAvailable(s, (long)n * bytesPerItem);
            return n;
        }

        static void EnsureAvailable(Stream s, long bytes)
        {
            if (s.CanSeek && s.Length - s.Position < bytes)
                throw new InvalidDataException("world.bin eksik (beklenenden kısa).");
        }

        static byte[] Exact(BinaryReader r, int n)
        {
            var b = r.ReadBytes(n);
            if (b.Length != n) throw new EndOfStreamException();
            return b;
        }

        static float[] ReadFloats(BinaryReader r, Stream s, int n)
        {
            var bytes = Exact(r, n * 4);
            var f = new float[n];
            Buffer.BlockCopy(bytes, 0, f, 0, bytes.Length);
            return f;
        }

        static int[] ReadInts(BinaryReader r, Stream s, int n)
        {
            var bytes = Exact(r, n * 4);
            var a = new int[n];
            Buffer.BlockCopy(bytes, 0, a, 0, bytes.Length);
            return a;
        }
    }
}
