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
                    status = l.Status.ToString(), buildDaysTotal = l.BuildDaysTotal, buildDaysDone = l.BuildDaysDone,
                    totalCost = l.TotalCost, projectName = l.ProjectName,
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
                    investment = r.Investment, hasCareer = r.Career != null,
                    careerSupportStart = r.Career?.SupportStart ?? 0, careerSupportEnd = r.Career?.SupportEnd ?? 0,
                    careerOpened = r.Career?.Opened ?? 0, careerApproved = r.Career?.Approved ?? 0,
                    careerRejected = r.Career?.Rejected ?? 0,
                }).ToArray(),
                yearInvestment = s.YearInvestment,
                career = s.Career != null,
                support = s.Career?.Support ?? CareerState.StartSupport,
                supportAtYearStart = s.Career?.SupportAtYearStart ?? CareerState.StartSupport,
                careerOpened = s.Career?.Opened ?? 0, careerApproved = s.Career?.Approved ?? 0,
                careerRejected = s.Career?.Rejected ?? 0,
                supportHistory = s.Career?.History.ToArray() ?? Array.Empty<double>(),
                cooldowns = s.Career?.Cooldowns.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => new CooldownDto { key = kv.Key, untilDay = kv.Value }).ToArray() ?? Array.Empty<CooldownDto>(),
                storyChapter = s.Story?.ChapterNumber ?? 0,
                storyChapterStart = s.Story?.ChapterStartDay ?? 0,
                storyKept = s.Story?.Kept.ToArray() ?? Array.Empty<bool>(),
                storyApproved = s.Story?.ApprovedCount ?? 0,
                storyApprovedModes = s.Story?.ApprovedModes.OrderBy(m => m).Select(m => m.ToString()).ToArray() ?? Array.Empty<string>(),
                storyBestProfit = s.Story?.BestProfit ?? 0,
                storyHasProfit = s.Story?.BestProfit.HasValue ?? false,
                storyComplete = s.Story?.Complete ?? false,
                unlockedModes = s.Unlocks?.Modes.OrderBy(m => m).Select(m => m.ToString()).ToArray() ?? Array.Empty<string>(),
                unlockedTiers = s.Unlocks?.Tiers.OrderBy(x => x).Select(x => x.ToString()).ToArray() ?? Array.Empty<string>(),
            };
        }

        /// <summary>districts: hikâyenin ilçe tablosu (Game kurar); null = boş tablo (ilçe vaatleri 0 görünür).</summary>
        public static SaveResult Restore(SaveData d, CityGrid grid, out TransitNetwork net, out Treasury t,
            out SimulationState s, out List<YearReport> reports, DistrictIndex districts = null)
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
                if (d.yearInvestment < 0) return SaveResult.Corrupt;
                state.RestoreCalendar(d.year, d.day, d.yearRevenue, d.yearExpenses, d.yearRiders);
                state.RestoreInvestment(d.yearInvestment);
                var list = Need(d.reports).Select(r => r == null ? throw new FormatException("rapor null")
                    : new YearReport(r.year, r.revenue, r.expenses, r.averageDailyRiders, r.endBalance, r.investment,
                        r.hasCareer ? new CareerYear(r.careerSupportStart, r.careerSupportEnd, r.careerOpened,
                            r.careerApproved, r.careerRejected) : null)).ToList();
                if (list.Any(r => r.Investment < 0)) return SaveResult.Corrupt;
                state.LastYear = list.Count > 0 ? list[list.Count - 1] : null;
                if (d.career)
                {
                    if (!ValidSupport(d.support) || !ValidSupport(d.supportAtYearStart)
                        || d.careerOpened < 0 || d.careerApproved < 0 || d.careerRejected < 0) return SaveResult.Corrupt;
                    var history = d.supportHistory ?? Array.Empty<double>();
                    if (history.Length > CareerState.TrendDays || history.Any(h => !ValidSupport(h))) return SaveResult.Corrupt;
                    var cds = d.cooldowns ?? Array.Empty<CooldownDto>();
                    if (cds.Any(c => c == null || string.IsNullOrEmpty(c.key))
                        || cds.Select(c => c.key).Distinct(StringComparer.Ordinal).Count() != cds.Length) return SaveResult.Corrupt;
                    var career = new CareerState();
                    career.Restore(d.support, d.supportAtYearStart, d.careerOpened, d.careerApproved, d.careerRejected,
                        history, cds.Select(c => new KeyValuePair<string, int>(c.key, c.untilDay)));
                    state.Career = career;
                }
                // Katalogdaki şehirde kariyer kaydı hikâyesiz olamaz (format 2 geçişi 1. bölümü yazar).
                if (d.storyChapter == 0 && d.career && CareerCatalog.For(d.cityId) != null) return SaveResult.Corrupt;
                if (d.storyChapter != 0 && !RestoreStory(d, state, districts)) return SaveResult.Corrupt;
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
            {
                if (l == null) throw new FormatException("hat null");
                var id = new LineId(l.id);
                n.RestoreLine(id, Parse<TransitMode>(l.mode), Parse<Elevation>(l.elevation),
                    Need(l.stops).Select(v => new StationId(v)).ToArray(), l.targetHeadwayMinutes, l.paidCost, l.name, l.colorHex);
                var line = n.GetLine(id);
                var status = Parse<LineStatus>(l.status);
                if (status == LineStatus.Open)
                {
                    if (l.buildDaysDone != l.buildDaysTotal || l.buildDaysTotal < 0 || l.totalCost != l.paidCost)
                        throw new FormatException("açık hatta inşaat alanı");
                }
                else if (l.buildDaysTotal < 1 || l.buildDaysDone < 0 || l.buildDaysDone >= l.buildDaysTotal
                         || l.paidCost > l.totalCost || l.totalCost < 0)
                    throw new FormatException("tutarsız inşaat");
                line.Status = status;
                line.BuildDaysTotal = l.buildDaysTotal;
                line.BuildDaysDone = l.buildDaysDone;
                line.TotalCost = l.totalCost;
                line.ProjectName = string.IsNullOrEmpty(l.projectName) ? null : l.projectName;
            }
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

        static bool ValidSupport(double v) => !double.IsNaN(v) && v >= 0 && v <= 100;

        static T[] Need<T>(T[] a) => a ?? throw new FormatException("eksik dizi");

        static T Parse<T>(string s) where T : struct, Enum =>
            s != null && Enum.TryParse<T>(s, false, out var v) && Enum.IsDefined(typeof(T), v) && !char.IsDigit(s[0])
                ? v : throw new FormatException("bilinmeyen değer: " + s);

        static bool TryParseAll<T>(string[] values, out List<T> parsed) where T : struct, Enum
        {
            parsed = new List<T>();
            foreach (var v in values ?? Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(v) || char.IsDigit(v[0]) || v[0] == '-'
                    || !Enum.TryParse(v, false, out T x) || !Enum.IsDefined(typeof(T), x)) return false;
                parsed.Add(x);
            }
            return true;
        }

        /// <summary>Hikâye ve kilitler (format 3). Hikâye kariyer ister; bölüm, gün, sayaç ve tür adları doğrulanır.</summary>
        static bool RestoreStory(SaveData d, SimulationState state, DistrictIndex districts)
        {
            var city = CareerCatalog.For(d.cityId);
            if (!d.career || city == null) return false;
            if (d.storyChapter < 1 || d.storyChapter > city.Chapters.Count || d.storyChapterStart < 0
                || d.storyApproved < 0 || d.storyKept == null || d.storyKept.Length != 3) return false;
            if (d.storyChapterStart > CareerState.AbsoluteDay(d.year, d.day)) return false;        // başlangıç gelecekte olamaz
            if (d.storyComplete && d.storyChapter != city.Chapters.Count) return false;          // son bölümden önce bitmez
            if (!TryParseAll<TransitMode>(d.storyApprovedModes, out var approved)
                || !TryParseAll<TransitMode>(d.unlockedModes, out var modes)
                || !TryParseAll<VehicleTier>(d.unlockedTiers, out var tiers)) return false;
            if (Unlocks.StartModes.Any(m => !modes.Contains(m)) || Unlocks.StartTiers.Any(x => !tiers.Contains(x))) return false;
            var story = new StoryState(city, districts, d.storyChapterStart);
            story.Restore(d.storyChapter, d.storyChapterStart, d.storyKept, d.storyApproved, approved,
                d.storyHasProfit ? d.storyBestProfit : (long?)null, d.storyComplete);
            state.Story = story;
            state.Unlocks = new Unlocks(modes, tiers);
            return true;
        }
    }
}
