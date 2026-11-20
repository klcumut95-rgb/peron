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

        public Line GetLine(LineId id) =>
            _lines.TryGetValue(id.Value, out var l) ? l : throw new KeyNotFoundException("Hat yok: " + id);

        public LineId AddLine(TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double headwayMinutes, int vehicles)
        {
            double length = ValidateLine(mode, elevation, stops, headwayMinutes, vehicles);
            var id = new LineId(_nextLine++);
            _lines.Add(id.Value, new Line(id, mode, elevation, Array.AsReadOnly(stops.ToArray()), headwayMinutes, vehicles, length));
            Version++;
            return id;
        }

        /// <summary>Girdiyi doğrular ve hat uzunluğunu (metre) döndürür; ağı değiştirmez.</summary>
        public double ValidateLine(TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double headwayMinutes, int vehicles)
        {
            if (stops == null || stops.Count < 2) throw new ArgumentException("Hat en az 2 durak içermeli.", nameof(stops));
            if (!(headwayMinutes > 0)) throw new ArgumentException("Sefer aralığı pozitif olmalı.", nameof(headwayMinutes));
            if (vehicles < 1) throw new ArgumentException("En az 1 araç gerekir.", nameof(vehicles));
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
            double min = MinHeadwayMinutes(mode, length, stops.Count, vehicles);
            if (headwayMinutes < min - 1e-9)
                throw new ArgumentException($"{vehicles} araçla en kısa sefer aralığı {min:0.#} dk.", nameof(headwayMinutes));
            return length;
        }

        /// <summary>Filonun sağlayabileceği en kısa sefer aralığı: gidiş-dönüş tur süresi / araç sayısı.
        /// Tur = 2 * (uzunluk / hız + durak sayısı * durak bekleme süresi).</summary>
        public static double MinHeadwayMinutes(TransitMode mode, double lengthMeters, int stopCount, int vehicles)
        {
            if (vehicles < 1) throw new ArgumentOutOfRangeException(nameof(vehicles));
            double metersPerMinute = ModeCatalog.Get(mode).SpeedKmh * 1000.0 / 60.0;
            double cycle = 2 * (lengthMeters / metersPerMinute + stopCount * RoutePlanner.DwellMinutes);
            return cycle / vehicles;
        }

        public void RemoveLine(LineId id)
        {
            if (!_lines.Remove(id.Value)) throw new KeyNotFoundException("Hat yok: " + id);
            Version++;
        }

        public void SetHeadway(LineId id, double minutes)
        {
            if (!(minutes > 0)) throw new ArgumentException("Sefer aralığı pozitif olmalı.", nameof(minutes));
            var line = GetLine(id);
            double min = MinHeadwayMinutes(line.Mode, line.LengthMeters, line.Stops.Count, line.Vehicles);
            if (minutes < min - 1e-9)
                throw new ArgumentException($"{line.Vehicles} araçla en kısa sefer aralığı {min:0.#} dk.", nameof(minutes));
            line.HeadwayMinutes = minutes;
            Version++;
        }

        /// <summary>Hiçbir hatta geçmeyen durakları siler (hat kaldırıldıktan sonra görünmez durak kalmasın).
        /// Silinen durak sayısını döndürür.</summary>
        public int RemoveUnusedStations()
        {
            var used = new HashSet<StationId>(_lines.Values.SelectMany(l => l.Stops));
            var orphans = _stations.Keys.Where(k => !used.Contains(k)).ToList();
            foreach (var k in orphans) _stations.Remove(k);
            if (orphans.Count > 0) Version++;
            return orphans.Count;
        }

        public IEnumerable<LineId> LinesAt(StationId station)
        {
            foreach (var l in _lines.Values)
                if (l.Stops.Contains(station)) yield return l.Id;
        }
    }
}
