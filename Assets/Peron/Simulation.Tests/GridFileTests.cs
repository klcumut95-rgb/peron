using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class GridFileTests
    {
        static string FixturePath =>
            Path.Combine(Application.dataPath, "Peron/Simulation.Tests/Fixtures/tiny.grid.bin");

        static byte[] Serialize(CityGrid g)
        {
            using (var ms = new MemoryStream())
            {
                GridFile.Write(ms, g);
                return ms.ToArray();
            }
        }

        static CityGrid Parse(byte[] bytes)
        {
            using (var ms = new MemoryStream(bytes)) return GridFile.Read(ms);
        }

        [Test]
        public void Read_TinyFixture_MatchesPythonWriter()
        {
            CityGrid g;
            using (var f = File.OpenRead(FixturePath)) g = GridFile.Read(f);
            Assert.AreEqual(3, g.Width);
            Assert.AreEqual(2, g.Height);
            Assert.AreEqual(250, g.CellSize);
            Assert.AreEqual(6, g.Population[g.Index(2, 1)]);
            Assert.AreEqual(1, g.Population[g.Index(0, 0)]);
            Assert.AreEqual(6, g.Attraction[g.Index(0, 0)]);
        }

        [Test]
        public void WriteRead_Roundtrip()
        {
            var g = new CityGrid(4, 3, 250);
            for (int i = 0; i < g.CellCount; i++) { g.Population[i] = i * 1.5; g.Attraction[i] = 100 - i; }
            var back = Parse(Serialize(g));
            Assert.AreEqual(g.Width, back.Width);
            Assert.AreEqual(g.Height, back.Height);
            CollectionAssert.AreEqual(g.Population, back.Population);
            CollectionAssert.AreEqual(g.Attraction, back.Attraction);
        }

        [Test]
        public void Read_BadMagic_Throws()
        {
            var bytes = Serialize(new CityGrid(2, 2, 250));
            bytes[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => Parse(bytes));
        }

        [Test]
        public void Read_WrongVersion_Throws()
        {
            var bytes = Serialize(new CityGrid(2, 2, 250));
            bytes[4] = 99;
            Assert.Throws<InvalidDataException>(() => Parse(bytes));
        }

        [Test]
        public void Read_Truncated_Throws()
        {
            var bytes = Serialize(new CityGrid(2, 2, 250));
            System.Array.Resize(ref bytes, bytes.Length - 4);
            Assert.Throws<InvalidDataException>(() => Parse(bytes));
        }

        [Test]
        public void Read_NegativeSize_Throws()
        {
            var bytes = Serialize(new CityGrid(2, 2, 250));
            bytes[8] = 0xFF; bytes[9] = 0xFF; bytes[10] = 0xFF; bytes[11] = 0xFF;   // width = -1
            Assert.Throws<InvalidDataException>(() => Parse(bytes));
        }
    }
}
