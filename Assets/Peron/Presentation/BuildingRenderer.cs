using System.Collections.Generic;
using System.Linq;
using Peron.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace Peron.Presentation
{
    /// <summary>
    /// Maket binalar: 4 km'lik karolara bölünmüş birleştirilmiş mesh'ler (karo başına tek çizim, kamera
    /// dışındakiler kırpılır). Her bina tabansız kutu: 5 yüz × 4 köşe.
    /// </summary>
    public sealed class BuildingRenderer : MonoBehaviour
    {
        public const int VerticesPerBuilding = 20;
        public const float TileSize = 4000f;
        /// <summary>Görsel yükseklik ölçeği: hat tüpleri (45 m yarıçap) ve duraklar bina kalabalığında okunsun.</summary>
        public const float HeightScale = 0.6f;

        public int InstanceCount { get; private set; }

        public void Init(BuildingInstance[] buildings)
        {
            InstanceCount = buildings.Length;
            var tiles = buildings
                .GroupBy(b => (Mathf.FloorToInt(b.X / TileSize), Mathf.FloorToInt(b.Y / TileSize)))
                .OrderBy(g => g.Key.Item2).ThenBy(g => g.Key.Item1);
            var material = Materials.Windows(Palette.Building);
            foreach (var tile in tiles)
            {
                var go = new GameObject($"tile_{tile.Key.Item1}_{tile.Key.Item2}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = BuildTile(go.name, tile);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        static Mesh BuildTile(string name, IEnumerable<BuildingInstance> buildings)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var idx = new List<int>();
            var corners = new Vector2[4];
            foreach (var b in buildings)
            {
                float a = b.RotDeg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float hw = b.W / 2, hd = b.D / 2;
                // CCW taban köşeleri (yerel xy, Python ile aynı dönüş yönü)
                Vector2 Rot(float px, float py) => new Vector2(b.X + px * c - py * s, b.Y + px * s + py * c);
                corners[0] = Rot(-hw, -hd); corners[1] = Rot(hw, -hd); corners[2] = Rot(hw, hd); corners[3] = Rot(-hw, hd);
                float bottom = WorldBuilder.LandY, top = WorldBuilder.LandY + b.H * HeightScale;

                // Üst yüz: yukarıdan saat yönü (0,3,2,1)
                int o = verts.Count;
                foreach (var k in new[] { 0, 3, 2, 1 })
                {
                    verts.Add(new Vector3(corners[k].x, top, corners[k].y));
                    normals.Add(Vector3.up);
                }
                idx.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });

                // Yan yüzler: CCW tabanda kenarın sağı dışarısı
                for (int i = 0; i < 4; i++)
                {
                    var p = corners[i];
                    var q = corners[(i + 1) % 4];
                    var outward = new Vector3(q.y - p.y, 0, -(q.x - p.x)).normalized;
                    WorldBuilder.AddQuad(verts, idx, p, q, top, bottom);
                    for (int k = 0; k < 4; k++) normals.Add(outward);
                }
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(idx, 0, true);
            return mesh;
        }
    }
}
