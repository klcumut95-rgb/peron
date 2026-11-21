using System;
using System.Collections.Generic;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Seed sonucu: kurulan hat, araç ve depo sayısı; kurulamayan hatlar "ad: neden" olarak.</summary>
    public sealed class SeedReport
    {
        public int Lines { get; }
        public int Vehicles { get; }
        public int Depots { get; }
        public IReadOnlyList<string> Failures { get; }

        public SeedReport(int lines, int vehicles, int depots, IReadOnlyList<string> failures)
        {
            Lines = lines; Vehicles = vehicles; Depots = depots; Failures = failures;
        }
    }

    /// <summary>
    /// Bugünkü ağı kurar. Hat, depo ve araç bedavadır (PaidCost = 0; depo/araç yerel sınırsız bir hazineyle
    /// alınır, oturumun hazinesine dokunulmaz). Araç = ceil(tur süresi / hedef aralık), Standart model; depo
    /// hattın ilk durağında (aynı türden depo varsa paylaşılır, gerekirse büyütülür); yetmezse son durağa
    /// ikinci depo; o da yetmezse araç sayısı kırpılır. Coğrafya kuralını (GeographyRules) veya hat
    /// doğrulamasını geçemeyen hat eklenmez ve Failures'a yazılır; durakları da eklenmez.
    /// </summary>
    public static class NetworkSeeder
    {
        public static SeedReport Seed(TransitNetwork n, NetworkData data, TerrainMask land)
        {
            if (n == null) throw new ArgumentNullException(nameof(n));
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (land == null) throw new ArgumentNullException(nameof(land));

            var free = new Treasury(long.MaxValue / 4);
            var byId = new Dictionary<int, NetworkStation>();
            foreach (var s in data.Stations) byId[s.Id] = s;
            var placed = new Dictionary<int, StationId>();
            var failures = new List<string>();
            int lines = 0, vehicles = 0, depotsBefore = n.Fleet.Depots.Count;

            for (int index = 0; index < data.Lines.Count; index++)
            {
                var nl = data.Lines[index];
                string label = string.IsNullOrEmpty(nl.Name) ? "#" + index : nl.Name;
                var positions = new List<Float2>();
                string missing = null;
                foreach (var id in nl.Stops)
                {
                    if (byId.TryGetValue(id, out var st)) positions.Add(st.Position);
                    else { missing = "bilinmeyen istasyon " + id; break; }
                }
                if (missing != null) { failures.Add(label + ": " + missing); continue; }

                var issue = GeographyRules.Check(nl.Mode, nl.Elevation, positions, land);
                if (issue != GeographyIssue.None) { failures.Add(label + ": " + issue); continue; }

                var added = new List<int>();
                var stops = new List<StationId>();
                foreach (var id in nl.Stops)
                {
                    if (!placed.TryGetValue(id, out var sid))
                    {
                        sid = n.AddStation(byId[id].Position);
                        placed[id] = sid;
                        added.Add(id);
                    }
                    stops.Add(sid);
                }

                LineId line;
                try { line = n.AddLine(nl.Mode, nl.Elevation, stops, nl.HeadwayMinutes); }
                catch (ArgumentException e)
                {
                    foreach (var id in added) placed.Remove(id);
                    n.RemoveUnusedStations();
                    failures.Add(label + ": " + e.Message);
                    continue;
                }
                n.SetLineIdentity(line, nl.Name, nl.ColorHex);

                int got = Equip(n, free, line, VehiclesFor(n.GetLine(line)));
                if (got == 0)
                {
                    Construction.RemoveLine(n, free, line);
                    foreach (var id in added) placed.Remove(id);
                    failures.Add(label + ": depo kapasitesi yok");
                    continue;
                }
                lines++;
                vehicles += got;
            }
            return new SeedReport(lines, vehicles, n.Fleet.Depots.Count - depotsBefore, failures.AsReadOnly());
        }

        /// <summary>Hedef aralığı Standart modelle tutturan araç sayısı (en az 1).</summary>
        public static int VehiclesFor(Line l)
        {
            double cycle = TransitNetwork.MinHeadwayMinutes(VehicleCatalog.Standard(l.Mode).SpeedKmh, l.LengthMeters,
                l.Stops.Count, 1);
            return Math.Max(1, (int)Math.Ceiling(cycle / l.TargetHeadwayMinutes - 1e-9));
        }

        /// <summary>İlk duraktaki, gerekirse son duraktaki depodan araç alıp atar; atanan sayıyı döndürür.</summary>
        static int Equip(TransitNetwork n, Treasury t, LineId line, int want)
        {
            var l = n.GetLine(line);
            int got = Supply(n, t, line, l.Stops[0], want);
            var last = l.Stops[l.Stops.Count - 1];
            if (got < want && last != l.Stops[0]) got += Supply(n, t, line, last, want - got);
            return got;
        }

        static int Supply(TransitNetwork n, Treasury t, LineId line, StationId station, int want)
        {
            var mode = n.GetLine(line).Mode;
            int max = DepotCatalog.Get(mode).CapacityAt(DepotSpec.MaxLevel);
            Depot depot;
            if (n.Fleet.TryGetDepotAt(station, mode, out depot))
            {
                if (max - n.Fleet.Count(depot.Id) <= 0) return 0;
            }
            else
            {
                Check(n.Fleet.BuildDepot(station, mode, t, out var id));
                depot = n.Fleet.GetDepot(id);
            }
            int take = Math.Min(want, max - n.Fleet.Count(depot.Id));
            while (n.Fleet.Count(depot.Id) + take > depot.Capacity) Check(n.Fleet.UpgradeDepot(depot.Id, t));
            var model = VehicleCatalog.Standard(mode).Id;
            Check(n.Fleet.Buy(depot.Id, model, take, t));
            Check(n.Fleet.Assign(depot.Id, line, model, take));
            return take;
        }

        static void Check(FleetResult r)
        {
            if (r != FleetResult.Ok) throw new InvalidOperationException("Ağ kurulumu: filo işlemi başarısız: " + r);
        }
    }
}
