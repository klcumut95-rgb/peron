using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class WorldBuilderTests
    {
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        static WorldData Tiny()
        {
            var path = Path.Combine(Application.dataPath, "Peron/Simulation.Tests/Fixtures/tiny.world.bin");
            using (var f = File.OpenRead(path)) return WorldFile.Read(f);
        }

        static Mesh MeshOf(GameObject root, string child) =>
            root.transform.Find(child).GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void Build_TinyWorld_CreatesLayerChildren()
        {
            _root = WorldBuilder.Build(Tiny(), new CityGrid(1, 1, 250), null);
            foreach (var name in new[] { "land", "coast_wall", "sea", "buildings" })
                Assert.IsNotNull(_root.transform.Find(name), name);
            Assert.IsNull(_root.transform.Find("water"), "dosyada olmayan katman oluşturulmamalı");
            var land = MeshOf(_root, "land");
            Assert.AreEqual(4, land.vertexCount);
            Assert.AreEqual(6, land.triangles.Length);
            Assert.AreEqual(0f, land.bounds.min.x, 1e-4);
            Assert.AreEqual(10f, land.bounds.max.z, 1e-4);
            Assert.AreEqual(WorldBuilder.LandY, land.bounds.center.y, 1e-4);
            Assert.IsNotNull(_root.transform.Find("land").GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void Land_FacesUp()
        {
            _root = WorldBuilder.Build(Tiny(), new CityGrid(1, 1, 250), null);
            var land = Object.Instantiate(MeshOf(_root, "land"));
            land.RecalculateNormals();
            foreach (var n in land.normals) Assert.Greater(n.y, 0.99f);
            Object.DestroyImmediate(land);
        }

        [Test]
        public void CoastWall_HasQuadPerRingEdge_FacingSea()
        {
            _root = WorldBuilder.Build(Tiny(), new CityGrid(1, 1, 250), null);
            var wall = Object.Instantiate(MeshOf(_root, "coast_wall"));
            Assert.AreEqual(3 * 4, wall.vertexCount);          // halka 3 kenar
            Assert.AreEqual(3 * 6, wall.triangles.Length);
            wall.RecalculateNormals();
            // ilk kenar (0,0)→(10,0); kara solda (kuzey) → duvar güneye (−z) bakar
            Assert.Less(wall.normals[0].z, -0.99f);
            Assert.AreEqual(WorldBuilder.SeaY, wall.bounds.min.y, 1e-3);
            Object.DestroyImmediate(wall);
        }

        [Test]
        public void Sea_ExtendsBeyondGrid()
        {
            _root = WorldBuilder.Build(Tiny(), new CityGrid(4, 2, 250), null);
            var b = MeshOf(_root, "sea").bounds;
            Assert.LessOrEqual(b.min.x, -3000f);
            Assert.GreaterOrEqual(b.max.x, 1000f + 3000f);
            Assert.GreaterOrEqual(b.max.z, 500f + 3000f);
            Assert.AreEqual(WorldBuilder.SeaY, b.center.y, 1e-3);
        }

        [Test]
        public void Buildings_OneBoxPerInstance()
        {
            _root = WorldBuilder.Build(Tiny(), new CityGrid(1, 1, 250), null);
            var br = _root.GetComponentInChildren<BuildingRenderer>();
            Assert.AreEqual(2, br.InstanceCount);
            int verts = 0;
            foreach (var mf in br.GetComponentsInChildren<MeshFilter>()) verts += mf.sharedMesh.vertexCount;
            Assert.AreEqual(2 * BuildingRenderer.VerticesPerBuilding, verts);
            // ikinci bina: 28x28 taban, 50 m yükseklik, merkez (5,6)
            var all = br.GetComponentsInChildren<MeshFilter>()[0].sharedMesh.bounds;
            Assert.AreEqual(WorldBuilder.LandY + 50f * BuildingRenderer.HeightScale, all.max.y, 1e-3);
            Assert.Less(BuildingRenderer.HeightScale, 1f);
        }

        [Test]
        public void Build_IstanbulWorld_MeshCountsMatchFile()
        {
            var world = CityPackage.LoadWorld("istanbul");
            _root = WorldBuilder.Build(world, CityPackage.LoadGrid("istanbul"), null);
            foreach (var kv in world.Meshes)
            {
                var mesh = MeshOf(_root, kv.Key);
                Assert.AreEqual(kv.Value.VertexCount, mesh.vertexCount, kv.Key);
                Assert.AreEqual(kv.Value.Indices.Length, mesh.triangles.Length, kv.Key);
                Assert.AreEqual(UnityEngine.Rendering.IndexFormat.UInt32, mesh.indexFormat, kv.Key);
            }
            Assert.AreEqual(world.Buildings.Length, _root.GetComponentInChildren<BuildingRenderer>().InstanceCount);
        }
    }
}
