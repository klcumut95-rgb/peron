using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    public enum SaveResult { Ok, Corrupt }

    /// <summary>
    /// Oyun durumunu kimlikleri ve sayaçları koruyarak kayda çevirir ve geri kurar. Geri kurma kuralları (bütçe, coğrafya)
    /// atlar ama tutarlılığı doğrular: bilinmeyen durak/hat/depo/model, negatif sayı, aralık dışı seviye ya da gün → Corrupt.
    /// Negatif bütçe geçerlidir.
    /// </summary>
    public static class SaveState
    {
        /// <summary>Üst bilgiyi (cityId, mode, gameVersion, savedAtUtc) çağıran doldurur.</summary>
        public static SaveData Capture(TransitNetwork net, Treasury t, SimulationState s, IReadOnlyList<YearReport> reports)
        {
            if (net == null) throw new ArgumentNullException(nameof(net));
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (s == null) throw new ArgumentNullException(nameof(s));
            var f = net.Fleet;
            return new SaveData
            {
                format = SaveData.CurrentFormat,
                year = s.Year, day = s.Day,
                yearRevenue = s.YearRevenue, yearExpenses = s.YearExpenses, yearRiders = s.YearRiders,
                balance = t.Balance,
                nextStation = net.NextStation, nextLine = net.NextLine, nextDepot = f.NextDepot,
                stations = net.Stations.OrderBy(x => x.Id.Value)
                    .Select(x => new StationDto { id = x.Id.Value, x = x.Position.X, y = x.Position.Y }).ToArray(),
                lines = net.Lines.Select(l => new LineDto
                {
                    id = l.Id.Value, mode = l.Mode.ToString(), elevation = l.Elevation.ToString(),
                    stops = l.Stops.Select(x => x.Value).ToArray(), targetHeadwayMinutes = l.TargetHeadwayMinutes,
                    paidCost = l.PaidCost, name = l.Name, colorHex = l.ColorHex,
                }).ToArray(),
                depots = f.Depots.Select(d => new DepotDto
                {
                    id = d.Id.Value, station = d.Station.Value, mode = d.Mode.ToString(), level = d.Level, inherited = d.Inherited,
                }).ToArray(),
                idle = f.IdleCounts.OrderBy(kv => kv.Key.depot).ThenBy(kv => kv.Key.model, StringComparer.Ordinal)
                    .Select(kv => new CountDto { depot = kv.Key.depot, model = kv.Key.model, count = kv.Value }).ToArray(),
                inherited = f.InheritedCounts.OrderBy(kv => kv.Key.depot).ThenBy(kv => kv.Key.model, StringComparer.Ordinal)
                    .Select(kv => new CountDto { depot = kv.Key.depot, model = kv.Key.model, count = kv.Value }).ToArray(),
                onLine = f.OnLineCounts.OrderBy(kv => kv.Key.depot).ThenBy(kv => kv.Key.line).ThenBy(kv => kv.Key.model, StringComparer.Ordinal)
                    .Select(kv => new LineCountDto { depot = kv.Key.depot, model = kv.Key.model, line = kv.Key.line, count = kv.Value }).ToArray(),
                reports = (reports ?? Array.Empty<YearReport>()).Select(r => new YearReportDto
                {
                    year = r.Year, revenue = r.Revenue, expenses = r.Expenses,
                    averageDailyRiders = r.AverageDailyRiders, endBalance = r.EndBalance,
                }).ToArray(),
            };
        }

        public static SaveResult Restore(SaveData d, CityGrid grid, out TransitNetwork net, out Treasury t,
            out SimulationState s, out List<YearReport> reports)
        {
            net = null; t = null; s = null; reports = null;
            if (d == null || grid == null) return SaveResult.Corrupt;
            try
            {
                var n = Build(d);
                var treasury = new Treasury(d.balance);
                var state = new SimulationState(grid, n, treasury);
                if (d.day < 0 || d.day >= SimulationState.DaysPerYear || d.year < 1
                    || d.yearRevenue < 0 || d.yearExpenses < 0 || d.yearRiders < 0) return SaveResult.Corrupt;
                state.RestoreCalendar(d.year, d.day, d.yearRevenue, d.yearExpenses, d.yearRiders);
                var list = Need(d.reports).Select(r => r == null ? throw new FormatException("rapor null")
                    : new YearReport(r.year, r.revenue, r.expenses, r.averageDailyRiders, r.endBalance)).ToList();
                net = n; t = treasury; s = state; reports = list;
                return SaveResult.Ok;
            }
            catch (Exception e) when (e is ArgumentException || e is KeyNotFoundException || e is FormatException
                                      || e is InvalidOperationException || e is NullReferenceException
                                      || e is OverflowException)
            {
                return SaveResult.Corrupt;
            }
        }

        static TransitNetwork Build(SaveData d)
        {
            var n = new TransitNetwork();
            foreach (var x in Need(d.stations)) n.RestoreStation(new StationId(x.id), new Float2(x.x, x.y));
            foreach (var l in Need(d.lines))
                n.RestoreLine(new LineId(l.id), Parse<TransitMode>(l.mode), Parse<Elevation>(l.elevation),
                    Need(l.stops).Select(v => new StationId(v)).ToArray(), l.targetHeadwayMinutes, l.paidCost, l.name, l.colorHex);
            n.RestoreCounters(d.nextStation, d.nextLine);

            var f = n.Fleet;
            foreach (var x in Need(d.depots))
                f.RestoreDepot(new DepotId(x.id), new StationId(x.station), Parse<TransitMode>(x.mode), x.level, x.inherited);
            f.RestoreNextDepot(d.nextDepot);
            foreach (var x in Need(d.idle)) f.RestoreIdle(x.depot, x.model, x.count);
            foreach (var x in Need(d.onLine)) f.RestoreOnLine(x.depot, x.model, x.line, x.count);
            foreach (var x in Need(d.inherited)) f.RestoreInherited(x.depot, x.model, x.count);
            f.CheckRestored();
            return n;
        }

        static T[] Need<T>(T[] a) => a ?? throw new FormatException("eksik dizi");

        static T Parse<T>(string s) where T : struct, Enum =>
            s != null && Enum.TryParse<T>(s, false, out var v) && Enum.IsDefined(typeof(T), v) && !char.IsDigit(s[0])
                ? v : throw new FormatException("bilinmeyen değer: " + s);
    }
}
