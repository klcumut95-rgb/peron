using System.IO;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class DistrictMapTests
    {
        const string Tiny = "{\"schema\":1,\"land\":[],\"districts\":[" +
            "{\"name\":\"Batı\",\"polygons\":[[[[0,0],[1000,0],[1000,1000],[0,1000],[0,0]]]]}," +
            "{\"name\":\"Doğu\",\"polygons\":[[[[1000,0],[2000,0],[2000,1000],[1000,1000],[1000,0]],[[1400,400],[1600,400],[1600,600],[1400,600],[1400,400]]]]}" +
            "],\"roads\":[]}";

        [Test]
        public void DistrictMap_Parse_PointInPolygonWithHoles()
        {
            var d = DistrictMap.Parse(Tiny);
            Assert.AreEqual("Batı", d.At(new Float2(500, 500)));
            Assert.AreEqual("Doğu", d.At(new Float2(1200, 500)));
            Assert.IsNull(d.At(new Float2(1500, 500)), "delik");
            Assert.IsNull(d.At(new Float2(5000, 500)));
        }

        [Test]
        public void DistrictMap_Along_OrderedUnique()
        {
            var d = DistrictMap.Parse(Tiny);
            CollectionAssert.AreEqual(new[] { "Batı", "Doğu" },
                d.Along(new[] { new Float2(100, 100), new Float2(900, 100), new Float2(1100, 100), new Float2(5000, 0), new Float2(200, 900) }));
        }

        [Test]
        public void DistrictMap_Istanbul_KnownPoints()
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "StreamingAssets", "Cities", "istanbul", "geometry.json")))
                Assert.Ignore("istanbul paketi yok");
            var d = DistrictMap.Load("istanbul");
            Assert.AreEqual("Beyoğlu", d.At(new Float2(40957.9, 23000.9)));    // Taksim
            Assert.AreEqual("Kadıköy", d.At(new Float2(44035.9, 17789.3)));
            Assert.AreEqual("Kartal", d.At(new Float2(58282.6, 6547.3)));
            Assert.IsNull(d.At(new Float2(30000, 3000)));                      // Marmara
        }

        [Test]
        public void DistrictMap_MissingFile_Empty()
        {
            var d = DistrictMap.Load("yok-boyle-sehir");
            Assert.IsNull(d.At(new Float2(0, 0)));
        }
    }
}
