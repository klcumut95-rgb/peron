using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Sabit bir şehir ve iki aktarmalı metro hattıyla bir yıllık simülasyon.
    /// Build'in çalıştığını doğrulamak için kullanılır.</summary>
    public static class SmokeTest
    {
        public static YearReport Run()
        {
            var grid = new CityGrid(20, 20, 250);
            for (int i = 0; i < grid.CellCount; i++)
            {
                grid.Population[i] = 5_000;
                grid.Attraction[i] = 1;
            }

            var network = new TransitNetwork();
            var treasury = new Treasury(Treasury.DefaultStartingBalance);
            var west = network.AddStation(new Float2(500, 2500));
            var center = network.AddStation(new Float2(2500, 2500));
            var east = network.AddStation(new Float2(4500, 2500));
            var south = network.AddStation(new Float2(2500, 500));
            var north = network.AddStation(new Float2(2500, 4500));

            Build(network, treasury, new[] { west, center, east });
            Build(network, treasury, new[] { south, center, north });

            var state = new SimulationState(grid, network, treasury);
            YearReport report = null;
            state.YearEnded += r => report = r;
            for (int d = 0; d < SimulationState.DaysPerYear; d++) state.AdvanceDay();
            return report;
        }

        /// <summary>Gerçek şehir ızgarasını okur; en yoğun nüfuslu hücre ile ondan 3–6 km uzaktaki en
        /// yoğun ikinci hücre arasına tek yer altı metro hattı kurup bir yıl çalıştırır.</summary>
        public static YearReport RunCity(string gridPath)
        {
            CityGrid grid;
            using (var f = System.IO.File.OpenRead(gridPath)) grid = GridFile.Read(f);
            var (a, b) = PickStations(grid);

            var network = new TransitNetwork();
            var treasury = new Treasury(Treasury.DefaultStartingBalance);
            var s1 = network.AddStation(a);
            var s2 = network.AddStation(b);
            const double headway = 4;
            var speed = VehicleCatalog.Standard(TransitMode.Metro).SpeedKmh;
            int vehicles = (int)Math.Ceiling(
                TransitNetwork.MinHeadwayMinutes(speed, Float2.Distance(a, b), 2, 1) / headway - 1e-9);
            if (!Construction.TryBuildLine(network, treasury, TransitMode.Metro, Elevation.Underground,
                    new[] { s1, s2 }, headway, out var line))
                throw new InvalidOperationException("Duman testi: başlangıç bütçesi hat için yetmedi.");
            Equip(network, treasury, line, vehicles);

            var state = new SimulationState(grid, network, treasury);
            YearReport report = null;
            state.YearEnded += r => report = r;
            for (int d = 0; d < SimulationState.DaysPerYear; d++) state.AdvanceDay();
            return report;
        }

        /// <summary>Şehrin bugünkü ağını (network.json) 70 milyarla kurar ve bir yıl çalıştırır; yıl boyunca her gün
        /// sonundaki en düşük bakiyeyi de döner.</summary>
        public static (YearReport report, long minBalance) RunToday(string cityId)
        {
            var grid = CityPackage.LoadGrid(cityId);
            var land = CityPackage.LoadWorld(cityId).Land;
            var network = new TransitNetwork();
            NetworkSeeder.Seed(network, CityPackage.LoadNetwork(cityId), land);
            var treasury = new Treasury(Treasury.TodayStartingBalance);
            var state = new SimulationState(grid, network, treasury);
            YearReport report = null;
            state.YearEnded += r => report = r;
            long min = treasury.Balance;
            for (int d = 0; d < SimulationState.DaysPerYear; d++)
            {
                state.AdvanceDay();
                min = Math.Min(min, treasury.Balance);
            }
            return (report, min);
        }

        /// <summary>Kariyer duman testi projesi: hiçbir durağa 1,6 km'den yakın olmayan en yoğun hücreye, ona en yakın
        /// mevcut duraktan 5 duraklı düz hat (ilk nokta mevcut durağın kendisi). Deterministik.</summary>
        public static List<Float2> PickProject(CityGrid g, TransitNetwork n)
        {
            var stations = n.Stations.ToList();
            if (stations.Count == 0) throw new InvalidOperationException("Duman testi: ağda durak yok.");
            int best = -1;
            double bestPop = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (g.Population[c] <= bestPop) continue;
                var center = g.CellCenter(c);
                if (stations.Any(s => Float2.Distance(s.Position, center) < 1600)) continue;
                best = c; bestPop = g.Population[c];
            }
            if (best < 0) throw new InvalidOperationException("Duman testi: proje için hizmetsiz hücre yok.");
            var target = g.CellCenter(best);
            var start = stations.OrderBy(s => Float2.Distance(s.Position, target)).ThenBy(s => s.Id.Value).First().Position;
            var pts = new List<Float2> { start };
            for (int i = 1; i <= 4; i++)
                pts.Add(new Float2(start.X + (target.X - start.X) * i / 4.0, start.Y + (target.Y - start.Y) * i / 4.0));
            return pts;
        }

        /// <summary>En yoğun nüfuslu hücre ve ondan 3–6 km uzaktaki en yoğun ikinci hücrenin merkezleri.</summary>
        public static (Float2 a, Float2 b) PickStations(CityGrid grid)
        {
            int first = 0;
            for (int i = 1; i < grid.CellCount; i++)
                if (grid.Population[i] > grid.Population[first]) first = i;
            var a = grid.CellCenter(first);
            int second = -1;
            for (int i = 0; i < grid.CellCount; i++)
                if (Float2.Distance(a, grid.CellCenter(i)) is double dist && dist >= 3000 && dist <= 6000 &&
                    (second < 0 || grid.Population[i] > grid.Population[second])) second = i;
            if (second < 0) throw new InvalidOperationException("Duman testi: ikinci durak için yer yok.");
            var b = grid.CellCenter(second);
            return (a, b);
        }

        static void Build(TransitNetwork n, Treasury t, StationId[] stops)
        {
            if (!Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Underground, stops, 4, out var line))
                throw new InvalidOperationException("Duman testi: başlangıç bütçesi hat için yetmedi.");
            Equip(n, t, line, 4);
        }

        /// <summary>Hattın ilk durağına (yoksa) depo kurar, gerekirse büyütür, Standart araç alıp hatta verir.</summary>
        public static void Equip(TransitNetwork n, Treasury t, LineId line, int vehicles)
        {
            var l = n.GetLine(line);
            var model = VehicleCatalog.Standard(l.Mode).Id;
            if (!n.Fleet.TryGetDepotAt(l.Stops[0], l.Mode, out var depot))
            {
                Check(n.Fleet.BuildDepot(l.Stops[0], l.Mode, t, out var id));
                depot = n.Fleet.GetDepot(id);
            }
            while (n.Fleet.Count(depot.Id) + vehicles > depot.Capacity && depot.Level < DepotSpec.MaxLevel)
                Check(n.Fleet.UpgradeDepot(depot.Id, t));
            Check(n.Fleet.Buy(depot.Id, model, vehicles, t));
            Check(n.Fleet.Assign(depot.Id, line, model, vehicles));
        }

        static void Check(FleetResult r)
        {
            if (r != FleetResult.Ok) throw new InvalidOperationException("Duman testi: filo kurulamadı: " + r);
        }
    }
}
