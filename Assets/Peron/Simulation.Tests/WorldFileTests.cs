using System.IO;
using System.Text;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class WorldFileTests
    {
        static string Fixture => Path.Combine(Application.dataPath, "Peron/Simulation.Tests/Fixtures/tiny.world.bin");

        static WorldData Parse(byte[] bytes)
        {
            using (var ms = new MemoryStream(bytes)) return WorldFile.Read(ms);
        }

        [Test]
        public void Read_TinyFixture()
        {
            WorldData w;
            using (var f = File.OpenRead(Fixture)) w = WorldFile.Read(f);
            Assert.IsTrue(w.Meshes.ContainsKey("land"));
            Assert.AreEqual(8, w.Meshes["land"].Xy.Length);
            Assert.AreEqual(6, w.Meshes["land"].Indices.Length);
            Assert.AreEqual(1, w.CoastRings.Rings.Length);
            Assert.AreEqual(6, w.CoastRings.Rings[0].Length);
            Assert.AreEqual(2, w.Buildings.Length);
            Assert.AreEqual(30f, w.Buildings[0].W);
            Assert.AreEqual(90f, w.Buildings[0].RotDeg);
            Assert.AreEqual(50f, w.Buildings[1].H);
            Assert.IsTrue(w.Land.IsLand(new Float2(75, 25)));
            Assert.IsFalse(w.Land.IsLand(new Float2(25, 25)));
        }

        [Test]
        public void Read_UnknownLayerId_Skipped()
        {
            WorldData w;
            using (var f = File.OpenRead(Fixture)) w = WorldFile.Read(f);
            Assert.IsFalse(w.Meshes.ContainsKey("mystery"));
        }

        [Test]
        public void Read_BadMagic_Throws()
        {
            var bytes = File.ReadAllBytes(Fixture);
            bytes[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => Parse(bytes));
        }

        [Test]
        public void Read_Truncated_Throws()
        {
            var bytes = File.ReadAllBytes(Fixture);
            System.Array.Resize(ref bytes, bytes.Length - 3);
            Assert.Throws<InvalidDataException>(() => Parse(bytes));
        }

        [Test]
        public void Read_HugeCount_ThrowsBeforeAllocating()
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms, Encoding.ASCII))
            {
                bw.Write(Encoding.ASCII.GetBytes("PRNW"));
                bw.Write(1);                 // sürüm
                bw.Write(1);                 // katman
                bw.Write((byte)0);           // Mesh
                bw.Write((byte)4);
                bw.Write(Encoding.ASCII.GetBytes("land"));
                bw.Write(int.MaxValue);      // nv
                bw.Flush();
                long before = System.GC.GetTotalMemory(false);
                Assert.Throws<InvalidDataException>(() => Parse(ms.ToArray()));
                Assert.Less(System.GC.GetTotalMemory(false) - before, 64L * 1024 * 1024);
            }
        }

        [Test]
        public void IstanbulWorld_Loads()
        {
            var w = CityPackage.LoadWorld("istanbul");
            Assert.Greater(w.Meshes["land"].Indices.Length / 3, 1000);
            Assert.GreaterOrEqual(w.Buildings.Length, 1000);
            Assert.IsTrue(w.Land.IsLand(new Float2(44694.9, 17769.8)), "Kadıköy kara olmalı");
            Assert.IsFalse(w.Land.IsLand(new Float2(47377.1, 28322.2)), "Boğaz su olmalı");
        }

        [Test]
        public void CityPackage_LoadGrid_MatchesWorldSize()
        {
            var g = CityPackage.LoadGrid("izmir");
            var w = CityPackage.LoadWorld("izmir");
            Assert.AreEqual(g.Width * g.CellSize, w.Land.Width * w.Land.CellSize, 1e-6);
        }
    }
}
