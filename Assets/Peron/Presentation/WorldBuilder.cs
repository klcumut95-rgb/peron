using System.Collections.Generic;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Peron.Presentation
{
    /// <summary>
    /// world.bin katmanlarından maket dünyayı kurar. Yerel metre (x doğu, y kuzey) → Unity (x, yükseklik, z).
    /// Düz katmanlar üst üste küçük yükseklik farklarıyla dizilir; kıyı halkalarından deniz tabanına inen
    /// "maket kesiti" duvarı, ızgaranın 3 km dışına taşan deniz düzlemi ve binalar eklenir.
    /// </summary>
    public static class WorldBuilder
    {
        public const float SeaY = -18f, LandY = 0f, WaterY = 0.4f, ParkY = 0.6f,
            RoadMinorY = 0.9f, RoadMajorY = 1.1f, BorderY = 1.3f;
        public const float SeaMargin = 3000f;

        static readonly (string id, float y, Color color)[] FlatLayers =
        {
            ("land", LandY, Palette.Land),
            ("water", WaterY, Palette.InlandWater),
            ("parks", ParkY, Palette.Park),
            ("roads_minor", RoadMinorY, Palette.RoadMinor),
            ("roads_major", RoadMajorY, Palette.RoadMajor),
            ("district_borders", BorderY, Palette.DistrictBorder),
        };

        public static GameObject Build(WorldData world, CityGrid grid, Transform parent)
        {
            var root = new GameObject("World");
            if (parent != null) root.transform.SetParent(parent, false);

            foreach (var (id, y, color) in FlatLayers)
            {
                if (!world.Meshes.TryGetValue(id, out var m) || m.Indices.Length == 0) continue;
                Child(root, id, FlatMesh(id, m, y), Materials.Lit(color), shadows: false);
            }
            Child(root, "coast_wall", CoastWall(world.CoastRings), Materials.Lit(Palette.CoastWall), shadows: false);
            Child(root, "sea", Sea(grid), Materials.Lit(Palette.Sea), shadows: false);

            var buildings = new GameObject("buildings");
            buildings.transform.SetParent(root.transform, false);
            buildings.AddComponent<BuildingRenderer>().Init(world.Buildings);
            return root;
        }

        static void Child(GameObject root, string name, Mesh mesh, Material material, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        public static Mesh FlatMesh(string name, WorldMesh m, float y)
        {
            int nv = m.VertexCount;
            var verts = new Vector3[nv];
            var normals = new Vector3[nv];
            for (int i = 0; i < nv; i++)
            {
                verts[i] = new Vector3(m.Xy[2 * i], y, m.Xy[2 * i + 1]);
                normals[i] = Vector3.up;
            }
            // Dosyada üçgenler yukarıdan bakınca CCW; Unity'de ön yüz saat yönü → 2. ve 3. köşe yer değiştirir.
            var idx = new int[m.Indices.Length];
            for (int t = 0; t < idx.Length; t += 3)
            {
                idx[t] = m.Indices[t];
                idx[t + 1] = m.Indices[t + 2];
                idx[t + 2] = m.Indices[t + 1];
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(idx, 0, true);
            return mesh;
        }

        /// <summary>Halkalarda kara solda: her kenar için sağa (denize) bakan dikey dörtgen.</summary>
        public static Mesh CoastWall(WorldRings rings)
        {
            var verts = new List<Vector3>();
            var idx = new List<int>();
            foreach (var r in rings.Rings)
            {
                int n = r.Length / 2;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    var a = new Vector2(r[2 * i], r[2 * i + 1]);
                    var b = new Vector2(r[2 * j], r[2 * j + 1]);
                    AddQuad(verts, idx, a, b, LandY, SeaY);
                }
            }
            var mesh = new Mesh { name = "coast_wall", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(idx, 0, true);
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>a→b kenarının sağına bakan dikey dörtgen (a üst, b üst, b alt, a alt).</summary>
        public static void AddQuad(List<Vector3> verts, List<int> idx, Vector2 a, Vector2 b, float top, float bottom)
        {
            int o = verts.Count;
            verts.Add(new Vector3(a.x, top, a.y));
            verts.Add(new Vector3(b.x, top, b.y));
            verts.Add(new Vector3(b.x, bottom, b.y));
            verts.Add(new Vector3(a.x, bottom, a.y));
            idx.Add(o); idx.Add(o + 1); idx.Add(o + 2);
            idx.Add(o); idx.Add(o + 2); idx.Add(o + 3);
        }

        static Mesh Sea(CityGrid grid)
        {
            float w = (float)(grid.Width * grid.CellSize), h = (float)(grid.Height * grid.CellSize);
            float x0 = -SeaMargin, z0 = -SeaMargin, x1 = w + SeaMargin, z1 = h + SeaMargin;
            var mesh = new Mesh { name = "sea" };
            mesh.SetVertices(new[]
            {
                new Vector3(x0, SeaY, z0), new Vector3(x0, SeaY, z1), new Vector3(x1, SeaY, z1), new Vector3(x1, SeaY, z0),
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0, true);
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            return mesh;
        }
    }
}
