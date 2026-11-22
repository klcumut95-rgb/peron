using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>İstasyonlar ve hatlar. Geçersiz girdide ArgumentException atar ve ağı değiştirmez.</summary>
    public sealed class TransitNetwork
    {
        readonly Dictionary<StationId, Station> _stations = new Dictionary<StationId, Station>();
        readonly SortedDictionary<int, Line> _lines = new SortedDictionary<int, Line>();
        int _nextStation;
        int _nextLine;

        public TransitNetwork()
        {
            Fleet = new Fleet(this, () => Version++);
        }

        /// <summary>Depolar ve araçlar. Filo değişince ağın Version'ı da artar.</summary>
        public Fleet Fleet { get; }

        public IReadOnlyCollection<Station> Stations => _stations.Values;
        public IReadOnlyCollection<Line> Lines => _lines.Values;

        /// <summary>Yolcu taşıyan (inşaatta olmayan) hatlar, kimlik sırasıyla.</summary>
        public IEnumerable<Line> OpenLines => _lines.Values.Where(l => l.Status == LineStatus.Open).OrderBy(l => l.Id.Value);

        /// <summary>Durak hizmette mi: açık bir hattın durağıysa ya da hiçbir hatta değilse (eski davranış) true;
        /// yalnız inşaattaki hatlarda olan durak false.</summary>
        public bool IsServed(StationId station)
        {
            bool any = false;
            foreach (var l in _lines.Values)
            {
                if (!l.Stops.Contains(station)) continue;
                if (l.Status == LineStatus.Open) return true;
                any = true;
            }
            return !any;
        }

        /// <summary>İnşaatı biten hattı açar.</summary>
        internal void OpenLine(LineId id)
        {
            var l = GetLine(id);
            l.Status = LineStatus.Open;
            Version++;
        }

        /// <summary>Her değişiklikte artar; önbellekler bununla eskiyip eskimediğini anlar.</summary>
        public int Version { get; private set; }

        public StationId AddStation(Float2 position)
        {
            var id = new StationId(_nextStation++);
            _stations.Add(id, new Station(id, position));
            Version++;
            return id;
        }

        public bool HasStation(StationId id) => _stations.ContainsKey(id);

        public Station GetStation(StationId id) =>
            _stations.TryGetValue(id, out var s) ? s : throw new KeyNotFoundException("İstasyon yok: " + id);

        public bool HasLine(LineId id) => _lines.ContainsKey(id.Value);

        public Line GetLine(LineId id) =>
            _lines.TryGetValue(id.Value, out var l) ? l : throw new KeyNotFoundException("Hat yok: " + id);

        public LineId AddLine(TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double targetHeadwayMinutes)
        {
            double length = ValidateLine(mode, elevation, stops, targetHeadwayMinutes);
            var id = new LineId(_nextLine++);
            _lines.Add(id.Value, new Line(id, mode, elevation, Array.AsReadOnly(stops.ToArray()), targetHeadwayMinutes, length));
            Version++;
            return id;
        }

        /// <summary>Girdiyi doğrular ve hat uzunluğunu (metre) döndürür; ağı değiştirmez.</summary>
        public double ValidateLine(TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double targetHeadwayMinutes)
        {
            if (stops == null || stops.Count < 2) throw new ArgumentException("Hat en az 2 durak içermeli.", nameof(stops));
            if (!(targetHeadwayMinutes > 0))
                throw new ArgumentException("Sefer aralığı pozitif olmalı.", nameof(targetHeadwayMinutes));
            if (!ModeCatalog.Get(mode).AllowedElevations.Contains(elevation))
                throw new ArgumentException(mode + " için " + elevation + " kotu izinli değil.", nameof(elevation));
            double length = 0;
            var seen = new HashSet<StationId>();
            bool closedLoop = stops.Count >= 4 && stops[0] == stops[stops.Count - 1];
            for (int i = 0; i < stops.Count; i++)
            {
                if (!_stations.ContainsKey(stops[i])) throw new ArgumentException("Bilinmeyen durak: " + stops[i], nameof(stops));
                bool isLoopClose = closedLoop && i == stops.Count - 1;
                if (!seen.Add(stops[i]) && !isLoopClose)
                    throw new ArgumentException("Bir durak hatta yalnızca bir kez yer alabilir (kapalı halka hariç).", nameof(stops));
                if (i == 0) continue;
                if (stops[i] == stops[i - 1]) throw new ArgumentException("Aynı durak art arda olamaz.", nameof(stops));
                length += Float2.Distance(_stations[stops[i - 1]].Position, _stations[stops[i]].Position);
            }
            return length;
        }

        /// <summary>Filonun sağlayabileceği en kısa sefer aralığı: gidiş-dönüş tur süresi / araç sayısı.
        /// Tur = 2 * (uzunluk / hız + durak sayısı * durak bekleme süresi).</summary>
        public static double MinHeadwayMinutes(double speedKmh, double lengthMeters, int stopCount, int vehicles)
        {
            if (vehicles < 1) throw new ArgumentOutOfRangeException(nameof(vehicles));
            if (!(speedKmh > 0)) throw new ArgumentOutOfRangeException(nameof(speedKmh));
            double metersPerMinute = speedKmh * 1000.0 / 60.0;
            double cycle = 2 * (lengthMeters / metersPerMinute + stopCount * RoutePlanner.DwellMinutes);
            return cycle / vehicles;
        }

        public void RemoveLine(LineId id)
        {
            if (!_lines.ContainsKey(id.Value)) throw new KeyNotFoundException("Hat yok: " + id);
            Fleet.OnLineRemoved(id);
            _lines.Remove(id.Value);
            Version++;
        }

        /// <summary>Hattın adını ve rengini yazar (null = oyuncu hattı / palet rengi).</summary>
        public void SetLineIdentity(LineId id, string name, string colorHex)
        {
            var line = GetLine(id);
            line.Name = name; line.ColorHex = colorHex;
            Version++;
        }

        /// <summary>Hedef sefer aralığını yazar; gerçekleşen aralık filo yetmezse bundan uzun olur.</summary>
        public void SetHeadway(LineId id, double minutes)
        {
            if (!(minutes > 0)) throw new ArgumentException("Sefer aralığı pozitif olmalı.", nameof(minutes));
            GetLine(id).TargetHeadwayMinutes = minutes;
            Version++;
        }

        /// <summary>Hiçbir hatta geçmeyen ve deposu olmayan durakları siler (hat kaldırıldıktan sonra görünmez durak kalmasın).
        /// Silinen durak sayısını döndürür.</summary>
        public int RemoveUnusedStations()
        {
            var used = new HashSet<StationId>(_lines.Values.SelectMany(l => l.Stops));
            var orphans = _stations.Keys.Where(k => !used.Contains(k) && !Fleet.HasDepotAt(k)).ToList();
            foreach (var k in orphans) _stations.Remove(k);
            if (orphans.Count > 0) Version++;
            return orphans.Count;
        }

        // --- Kayıttan geri kurma (yalnız SaveState) ---
        internal int NextStation => _nextStation;
        internal int NextLine => _nextLine;

        internal void RestoreStation(StationId id, Float2 position)
        {
            if (_stations.ContainsKey(id)) throw new ArgumentException("Yinelenen istasyon: " + id);
            if (!double.IsFinite(position.X) || !double.IsFinite(position.Y))
                throw new ArgumentException("İstasyon konumu sonlu değil: " + id);
            _stations.Add(id, new Station(id, position));
            Version++;
        }

        /// <summary>Hattı kimliğiyle kurar; ValidateLine ile doğrulanır, coğrafya kuralı uygulanmaz.</summary>
        internal void RestoreLine(LineId id, TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double targetHeadwayMinutes, long paidCost, string name, string colorHex)
        {
            if (_lines.ContainsKey(id.Value)) throw new ArgumentException("Yinelenen hat: " + id);
            if (paidCost < 0) throw new ArgumentException("Negatif bedel: " + id);
            if (!double.IsFinite(targetHeadwayMinutes)) throw new ArgumentException("Sefer aralığı sonlu değil: " + id);
            double length = ValidateLine(mode, elevation, stops, targetHeadwayMinutes);
            _lines.Add(id.Value, new Line(id, mode, elevation, Array.AsReadOnly(stops.ToArray()), targetHeadwayMinutes, length)
            {
                PaidCost = paidCost, Name = name, ColorHex = colorHex,
            });
            Version++;
        }

        /// <summary>Sayaçlar mevcut kimliklerin hepsinden büyük olmalı (yeni kimlik çakışmasın).</summary>
        internal void RestoreCounters(int nextStation, int nextLine)
        {
            if (_stations.Keys.Any(k => k.Value >= nextStation)) throw new ArgumentException("İstasyon sayacı geride.");
            if (_lines.Keys.Any(k => k >= nextLine)) throw new ArgumentException("Hat sayacı geride.");
            _nextStation = nextStation;
            _nextLine = nextLine;
        }

        public IEnumerable<LineId> LinesAt(StationId station)
        {
            foreach (var l in _lines.Values)
                if (l.Stops.Contains(station)) yield return l.Id;
        }
    }
}
