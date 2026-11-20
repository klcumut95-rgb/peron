using System;
using System.Collections.Generic;

namespace Peron.Simulation.Tests
{
    /// <summary>Testler için: hattın ilk durağına (yoksa) depo kurar, gerekirse büyütür, araç alır ve atar.</summary>
    public static class TestFleet
    {
        public static void Equip(TransitNetwork n, Treasury t, LineId line, int vehicles, string modelId = null)
        {
            if (vehicles <= 0) return;
            var l = n.GetLine(line);
            modelId ??= VehicleCatalog.Standard(l.Mode).Id;
            var station = l.Stops[0];
            if (!n.Fleet.TryGetDepotAt(station, l.Mode, out var depot))
            {
                Check(n.Fleet.BuildDepot(station, l.Mode, t, out var id));
                depot = n.Fleet.GetDepot(id);
            }
            while (n.Fleet.Count(depot.Id) + vehicles > depot.Capacity && depot.Level < DepotSpec.MaxLevel)
                Check(n.Fleet.UpgradeDepot(depot.Id, t));
            Check(n.Fleet.Buy(depot.Id, modelId, vehicles, t));
            Check(n.Fleet.Assign(depot.Id, line, modelId, vehicles));
        }

        public static void Equip(TransitNetwork n, LineId line, int vehicles, string modelId = null) =>
            Equip(n, new Treasury(long.MaxValue / 4), line, vehicles, modelId);

        /// <summary>Eski AddLine(…, headway, vehicles) kullanımının karşılığı: hattı ekler ve araç verir.</summary>
        public static LineId AddEquipped(TransitNetwork n, TransitMode mode, Elevation e, IReadOnlyList<StationId> stops,
            double headway, int vehicles)
        {
            var id = n.AddLine(mode, e, stops, headway);
            Equip(n, id, vehicles);
            return id;
        }

        static void Check(FleetResult r)
        {
            if (r != FleetResult.Ok) throw new InvalidOperationException("TestFleet: " + r);
        }
    }
}
