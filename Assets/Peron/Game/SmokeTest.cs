using System;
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

        /// <summary>Gerçek şehir ızgarasını okur; ızgara merkezinin 3 km batısı ve doğusu arasına tek
        /// yer altı metro hattı kurup bir yıl çalıştırır.</summary>
        public static YearReport RunCity(string gridPath)
        {
            CityGrid grid;
            using (var f = System.IO.File.OpenRead(gridPath)) grid = GridFile.Read(f);

            var network = new TransitNetwork();
            var treasury = new Treasury(Treasury.DefaultStartingBalance);
            double cx = grid.Width * grid.CellSize / 2, cy = grid.Height * grid.CellSize / 2;
            var west = network.AddStation(new Float2(cx - 3000, cy));
            var east = network.AddStation(new Float2(cx + 3000, cy));
            const double headway = 4;
            int vehicles = (int)Math.Ceiling(TransitNetwork.MinHeadwayMinutes(TransitMode.Metro, 6000, 2, 1) / headway);
            if (!Construction.TryBuildLine(network, treasury, TransitMode.Metro, Elevation.Underground,
                    new[] { west, east }, headway, vehicles, out _))
                throw new InvalidOperationException("Duman testi: başlangıç bütçesi hat için yetmedi.");

            var state = new SimulationState(grid, network, treasury);
            YearReport report = null;
            state.YearEnded += r => report = r;
            for (int d = 0; d < SimulationState.DaysPerYear; d++) state.AdvanceDay();
            return report;
        }

        static void Build(TransitNetwork n, Treasury t, StationId[] stops)
        {
            if (!Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Underground, stops, 4, 4, out _))
                throw new InvalidOperationException("Duman testi: başlangıç bütçesi hat için yetmedi.");
        }
    }
}
