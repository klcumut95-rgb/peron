using System;
using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class GeographyRulesTests
    {
        const double Cell = 50;

        static TerrainMask Mask(double widthM, double heightM, Func<double, double, bool> isLand)
        {
            int w = (int)(widthM / Cell), h = (int)(heightM / Cell);
            var bits = new byte[(w * h + 7) / 8];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (isLand((x + 0.5) * Cell, (y + 0.5) * Cell))
                    {
                        int i = y * w + x;
                        bits[i >> 3] |= (byte)(1 << (i & 7));
                    }
            return new TerrainMask(Cell, w, h, bits);
        }

        // 4 km kare, x 1900–2100 arası 200 m'lik kanal
        static TerrainMask Channel() => Mask(4000, 4000, (x, y) => x < 1900 || x >= 2100);
        // 4 km kare, x 1600'den başlayan verilen genişlikte su
        static TerrainMask Strait(double widthM) => Mask(4000, 4000, (x, y) => x < 1600 || x >= 1600 + widthM);
        // 8 km genişlik: kara | 2,5 km deniz (x 2500–5000) | kara
        static TerrainMask WideSea() => Mask(8000, 4000, (x, y) => x < 2500 || x >= 5000);

        static GeographyIssue Check(TransitMode m, Elevation e, TerrainMask mask, params (double x, double y)[] stops)
        {
            var list = new Float2[stops.Length];
            for (int i = 0; i < stops.Length; i++) list[i] = new Float2(stops[i].x, stops[i].y);
            return GeographyRules.Check(m, e, list, mask);
        }

        [Test]
        public void SurfaceMetroOnLand_Ok() =>
            Assert.AreEqual(GeographyIssue.None,
                Check(TransitMode.Metro, Elevation.Surface, Channel(), (200, 500), (1500, 3000)));

        [Test]
        public void StationInWater_Rejected() =>
            Assert.AreEqual(GeographyIssue.StationInWater,
                Check(TransitMode.Metro, Elevation.Underground, Channel(), (200, 500), (2000, 500)));

        [Test]
        public void SurfaceMetroAcrossWater_Rejected() =>
            Assert.AreEqual(GeographyIssue.SurfaceCrossesWater,
                Check(TransitMode.Metro, Elevation.Surface, WideSea(), (1000, 2000), (6000, 2000)));

        // Kısa köprü: yüzey hattı ≤ 800 m kesintisiz su geçer (25 m örnekle ölçülür)
        [TestCase(TransitMode.Tram, 200)]
        [TestCase(TransitMode.Tram, 750)]
        [TestCase(TransitMode.Tram, 800)]
        [TestCase(TransitMode.CommuterRail, 750)]
        [TestCase(TransitMode.Metrobus, 750)]
        public void SurfaceShortBridge_Allowed(TransitMode mode, double water) =>
            Assert.AreEqual(GeographyIssue.None,
                Check(mode, Elevation.Surface, Strait(water), (1000, 2000), (3000, 2000)));

        [TestCase(TransitMode.Tram, 900)]
        [TestCase(TransitMode.CommuterRail, 900)]
        [TestCase(TransitMode.Metro, 1000)]
        public void SurfaceLongBridge_Rejected(TransitMode mode, double water) =>
            Assert.AreEqual(GeographyIssue.SurfaceCrossesWater,
                Check(mode, Elevation.Surface, Strait(water), (1000, 2000), (3000, 2000)));

        [Test]
        public void SurfaceBridge_RunIsPerContinuousWater() =>
            // iki 600 m'lik su (aradaki 400 m kara): toplam 1200 m ama her köprü kısa
            Assert.AreEqual(GeographyIssue.None,
                Check(TransitMode.Tram, Elevation.Surface,
                    Mask(4000, 4000, (x, y) => !(x >= 1000 && x < 1600) && !(x >= 2000 && x < 2600)),
                    (500, 2000), (3500, 2000)));

        [Test]
        public void ViaductLimitUnchanged()
        {
            Assert.AreEqual(2000, GeographyRules.MaxBridgeWaterMeters);
            Assert.AreEqual(GeographyIssue.None,
                Check(TransitMode.Metro, Elevation.Viaduct, Strait(1800), (1000, 2000), (3900, 2000)));
            Assert.AreEqual(GeographyIssue.BridgeTooLong,
                Check(TransitMode.Metro, Elevation.Viaduct, WideSea(), (1000, 2000), (6000, 2000)));
        }

        [Test]
        public void UndergroundAcrossWater_Allowed() =>
            Assert.AreEqual(GeographyIssue.None,
                Check(TransitMode.Metro, Elevation.Underground, WideSea(), (1000, 2000), (6000, 2000)));

        [Test]
        public void ViaductOverShortWater_Allowed() =>
            Assert.AreEqual(GeographyIssue.None,
                Check(TransitMode.Metro, Elevation.Viaduct, Channel(), (1000, 2000), (3000, 2000)));

        [Test]
        public void ViaductOverLongWater_Rejected() =>
            Assert.AreEqual(GeographyIssue.BridgeTooLong,
                Check(TransitMode.Metro, Elevation.Viaduct, WideSea(), (1000, 2000), (6000, 2000)));

        [Test]
        public void FerryBetweenCoasts_Ok() =>
            Assert.AreEqual(GeographyIssue.None,
                Check(TransitMode.Ferry, Elevation.Surface, WideSea(), (2400, 2000), (5100, 2000)));

        [Test]
        public void FerryStationInland_Rejected() =>
            Assert.AreEqual(GeographyIssue.FerryStationNotCoastal,
                Check(TransitMode.Ferry, Elevation.Surface, WideSea(), (500, 2000), (5100, 2000)));

        [Test]
        public void FerryRouteOverLand_Rejected() =>
            Assert.AreEqual(GeographyIssue.FerryRouteOverLand,
                Check(TransitMode.Ferry, Elevation.Surface, WideSea(), (2400, 500), (2400, 3500)));

        [Test]
        public void FirstIssueWins_StationsBeforeSegments() =>
            Assert.AreEqual(GeographyIssue.StationInWater,
                Check(TransitMode.Metro, Elevation.Surface, Channel(), (1000, 2000), (3000, 2000), (2000, 3000)));
    }
}
