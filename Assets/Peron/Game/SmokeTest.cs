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

        static void Build(TransitNetwork n, Treasury t, StationId[] stops)
        {
            if (!Construction.TryBuildLine(n, t, TransitMode.Metro, Elevation.Underground, stops, 4, 4, out _))
                throw new InvalidOperationException("Duman testi: başlangıç bütçesi hat için yetmedi.");
        }
    }
}
