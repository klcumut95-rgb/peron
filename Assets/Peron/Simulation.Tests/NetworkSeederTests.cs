using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    public class NetworkSeederTests
    {
        const string Sample = "{\"version\":1,\"stations\":[" +
                              "{\"id\":0,\"name\":\"Yenikapı\",\"x\":12345.6,\"y\":7890.1}," +
                              "{\"id\":4,\"name\":\"Taksim\",\"x\":13000.0,\"y\":9000.5}]," +
                              "\"lines\":[{\"name\":\"M2\",\"mode\":\"Metro\",\"elevation\":\"Underground\"," +
                              "\"colour\":\"#00A650\",\"headway_min\":5.0,\"stops\":[0,4]}]}";

        /// <summary>Tamamı kara; 100 m hücre.</summary>
        static TerrainMask Land(double w, double h, Func<double, double, bool> isLand = null)
        {
            const double cell = 100;
            int cw = (int)Math.Ceiling(w / cell), ch = (int)Math.Ceiling(h / cell);
            var bits = new byte[(cw * ch + 7) / 8];
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    if (isLand == null || isLand((x + 0.5) * cell, (y + 0.5) * cell))
                    {
                        int i = y * cw + x;
                        bits[i >> 3] |= (byte)(1 << (i & 7));
                    }
            return new TerrainMask(cell, cw, ch, bits);
        }

        static NetworkStation St(int id, double x, double y) => new NetworkStation(id, "S" + id, new Float2(x, y));

        static NetworkLine Ln(string name, TransitMode m, Elevation e, double headway, params int[] stops) =>
            new NetworkLine(name, m, e, "#123456", headway, stops);

        [Test]
        public void NetworkFile_Parse_Roundtrip()
        {
            var d = NetworkFile.Parse(Sample);
            Assert.AreEqual(2, d.Stations.Count);
            Assert.AreEqual(1, d.Lines.Count);
            Assert.AreEqual(4, d.Stations[1].Id);
            Assert.AreEqual("Yenikapı", d.Stations[0].Name);
            Assert.AreEqual(12345.6, d.Stations[0].Position.X, 1e-6);
            Assert.AreEqual(9000.5, d.Stations[1].Position.Y, 1e-6);
            var l = d.Lines[0];
            Assert.AreEqual("M2", l.Name);
            Assert.AreEqual(TransitMode.Metro, l.Mode);
            Assert.AreEqual(Elevation.Underground, l.Elevation);
            Assert.AreEqual("#00A650", l.ColorHex);
            Assert.AreEqual(5.0, l.HeadwayMinutes);
            CollectionAssert.AreEqual(new[] { 0, 4 }, l.Stops);
        }

        [Test]
        public void NetworkFile_Parse_UnknownMode_Throws() =>
            Assert.Throws<InvalidDataException>(() => NetworkFile.Parse(Sample.Replace("\"Metro\"", "\"Zeppelin\"")));

        [Test]
        public void Seeder_SmallNetwork_LinesRunWithDepots()
        {
            var data = new NetworkData(
                new[] { St(0, 1000, 1000), St(1, 4000, 1000), St(2, 4000, 4000) },
                new[]
                {
                    Ln("M1", TransitMode.Metro, Elevation.Underground, 5, 0, 1),
                    Ln("T1", TransitMode.Tram, Elevation.Surface, 6, 1, 2),   // 1'de aktarma
                });
            var n = new TransitNetwork();
            var r = NetworkSeeder.Seed(n, data, Land(5000, 5000));

            CollectionAssert.IsEmpty(r.Failures);
            Assert.AreEqual(2, r.Lines);
            Assert.AreEqual(2, r.Depots);
            Assert.AreEqual(3, n.Stations.Count);
            Assert.AreEqual(2, n.Lines.Count);
            int vehicles = 0;
            foreach (var l in n.Lines)
            {
                var s = n.Fleet.Service(l.Id);
                Assert.IsTrue(s.Running, l.Name);
                vehicles += s.Vehicles;
                Assert.AreEqual(0, l.PaidCost);
                Assert.AreEqual("#123456", l.ColorHex);
                Assert.IsTrue(n.Fleet.TryGetDepotAt(l.Stops[0], l.Mode, out _), l.Name + " deposu ilk durakta");
                int expected = (int)Math.Ceiling(TransitNetwork.MinHeadwayMinutes(
                    VehicleCatalog.Standard(l.Mode).SpeedKmh, l.LengthMeters, l.Stops.Count, 1) / l.TargetHeadwayMinutes - 1e-9);
                Assert.AreEqual(expected, s.Vehicles, l.Name);
            }
            CollectionAssert.AreEquivalent(new[] { "M1", "T1" }, n.Lines.Select(l => l.Name));
            Assert.AreEqual(vehicles, r.Vehicles);
            var shared = n.Lines.Single(l => l.Name == "M1").Stops[1];
            Assert.AreEqual(shared, n.Lines.Single(l => l.Name == "T1").Stops[0], "aktarma istasyonu ortak");
        }

        [Test]
        public void Seeder_LargeFleet_SecondDepotAndCap()
        {
            // 40 km metro, 1 dk aralık: ~122 araç gerekir
            var data = new NetworkData(new[] { St(0, 500, 500), St(1, 40500, 500) },
                new[] { Ln("M9", TransitMode.Metro, Elevation.Underground, 1, 0, 1) });
            var n = new TransitNetwork();
            var r = NetworkSeeder.Seed(n, data, Land(41000, 1000));

            CollectionAssert.IsEmpty(r.Failures);
            var line = n.Lines.Single();
            double need = TransitNetwork.MinHeadwayMinutes(VehicleCatalog.Standard(TransitMode.Metro).SpeedKmh,
                line.LengthMeters, 2, 1) / 1;
            Assume.That(need, Is.GreaterThan(90));
            Assert.AreEqual(2, n.Fleet.Depots.Count);
            Assert.AreEqual(2, r.Depots);
            Assert.AreEqual(90, n.Fleet.Service(line.Id).Vehicles);
            Assert.AreEqual(90, r.Vehicles);
            Assert.IsTrue(n.Fleet.TryGetDepotAt(line.Stops[0], TransitMode.Metro, out _));
            Assert.IsTrue(n.Fleet.TryGetDepotAt(line.Stops[1], TransitMode.Metro, out _));
        }

        [Test]
        public void Seeder_GeographyFailure_Reported()
        {
            // x 2000–3500 arası su kanalı (1500 m: kısa köprü sınırı 800 m aşılır)
            var mask = Land(5000, 2000, (x, y) => x < 2000 || x >= 3500);
            var data = new NetworkData(new[] { St(0, 500, 1000), St(1, 4500, 1000), St(2, 500, 1500) },
                new[]
                {
                    Ln("Köprüsüz", TransitMode.Metro, Elevation.Surface, 5, 0, 1),
                    Ln("Kara", TransitMode.Metro, Elevation.Surface, 5, 0, 2),
                });
            var n = new TransitNetwork();
            var r = NetworkSeeder.Seed(n, data, mask);

            Assert.AreEqual(1, r.Failures.Count);
            StringAssert.Contains("Köprüsüz", r.Failures[0]);
            Assert.AreEqual(1, r.Lines);
            Assert.AreEqual("Kara", n.Lines.Single().Name);
            Assert.AreEqual(2, n.Stations.Count, "başarısız hattın durakları eklenmez");
        }

        [Test]
        public void Seeder_InheritedLine_RemoveRefundsZero()
        {
            var data = new NetworkData(new[] { St(0, 1000, 1000), St(1, 4000, 1000) },
                new[] { Ln("M1", TransitMode.Metro, Elevation.Underground, 5, 0, 1) });
            var n = new TransitNetwork();
            NetworkSeeder.Seed(n, data, Land(5000, 5000));
            var line = n.Lines.Single();
            int vehicles = n.Fleet.Service(line.Id).Vehicles;
            Assume.That(vehicles, Is.GreaterThan(0));
            var depot = n.Fleet.Depots.Single();
            var t = new Treasury(1_000);

            Assert.AreEqual(0, Construction.RemoveLine(n, t, line.Id));
            Assert.AreEqual(1_000, t.Balance);
            Assert.AreEqual(vehicles, n.Fleet.Idle(depot.Id, VehicleCatalog.Standard(TransitMode.Metro).Id));
        }

        [Test]
        public void Seeder_InheritedFleet_SellAndRemoveDepotRefundZero()
        {
            var data = new NetworkData(new[] { St(0, 1000, 1000), St(1, 4000, 1000) },
                new[] { Ln("M1", TransitMode.Metro, Elevation.Underground, 5, 0, 1) });
            var n = new TransitNetwork();
            NetworkSeeder.Seed(n, data, Land(5000, 5000));
            var line = n.Lines.Single();
            var depot = n.Fleet.Depots.Single();
            Assert.IsTrue(depot.Inherited);
            string model = VehicleCatalog.Standard(TransitMode.Metro).Id;
            int vehicles = n.Fleet.Service(line.Id).Vehicles;
            var t = new Treasury(1_000);
            Assert.AreEqual(FleetResult.Ok, n.Fleet.Assign(depot.Id, line.Id, model, -vehicles));
            Assert.AreEqual(FleetResult.Ok, n.Fleet.Sell(depot.Id, model, vehicles, t));
            Assert.AreEqual(FleetResult.Ok, n.Fleet.RemoveDepot(depot.Id, t));
            Assert.AreEqual(1_000, t.Balance);
        }

        [TestCase("istanbul", new[] { "M2", "Marmaray", "Metrobüs" })]
        [TestCase("ankara", new[] { "M1", "Ankaray" })]
        [TestCase("izmir", new[] { "M1", "İZBAN" })]
        public void Seeder_RealCities_AllLinesValid(string city, string[] required)
        {
            string dir = Path.Combine(Application.dataPath, "StreamingAssets", "Cities", city);
            if (!File.Exists(Path.Combine(dir, "network.json")) || !File.Exists(Path.Combine(dir, "world.bin")))
                Assert.Ignore(city + " paketi (network.json/world.bin) yok");
            var data = CityPackage.LoadNetwork(city);
            var land = CityPackage.LoadWorld(city).Land;
            var n = new TransitNetwork();
            var r = NetworkSeeder.Seed(n, data, land);

            TestContext.WriteLine($"{city}: lines={r.Lines}/{data.Lines.Count} vehicles={r.Vehicles} depots={r.Depots} " +
                                  $"stations={n.Stations.Count}");
            foreach (var f in r.Failures) TestContext.WriteLine("  FAIL " + f);
            CollectionAssert.IsEmpty(r.Failures, string.Join("; ", r.Failures));
            Assert.AreEqual(data.Lines.Count, r.Lines);
            var names = n.Lines.Select(l => l.Name).ToList();
            foreach (var req in required) CollectionAssert.Contains(names, req);
            foreach (var l in n.Lines)
            {
                Assert.Greater(n.Fleet.Service(l.Id).Vehicles, 0, l.Name);
                Assert.AreEqual(0, l.PaidCost, l.Name);
            }
        }

        [Test]
        public void LoadNetwork_MissingCity_Throws() =>
            Assert.Throws<FileNotFoundException>(() => CityPackage.LoadNetwork("yok-boyle-sehir"));
    }
}
