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

        public IReadOnlyCollection<Station> Stations => _stations.Values;
        public IReadOnlyCollection<Line> Lines => _lines.Values;

        public StationId AddStation(Float2 position)
        {
            var id = new StationId(_nextStation++);
            _stations.Add(id, new Station(id, position));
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
            _lines.Add(id.Value, new Line(id, mode, elevation, stops.ToArray(), headwayMinutes, vehicles, length));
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
            for (int i = 0; i < stops.Count; i++)
            {
                if (!_stations.ContainsKey(stops[i])) throw new ArgumentException("Bilinmeyen durak: " + stops[i], nameof(stops));
                if (i == 0) continue;
                if (stops[i] == stops[i - 1]) throw new ArgumentException("Aynı durak art arda olamaz.", nameof(stops));
                length += Float2.Distance(_stations[stops[i - 1]].Position, _stations[stops[i]].Position);
            }
            return length;
        }

        public void RemoveLine(LineId id)
        {
            if (!_lines.Remove(id.Value)) throw new KeyNotFoundException("Hat yok: " + id);
        }

        public void SetHeadway(LineId id, double minutes)
        {
            if (!(minutes > 0)) throw new ArgumentException("Sefer aralığı pozitif olmalı.", nameof(minutes));
            GetLine(id).HeadwayMinutes = minutes;
        }

        public IEnumerable<LineId> LinesAt(StationId station)
        {
            foreach (var l in _lines.Values)
                if (l.Stops.Contains(station)) yield return l.Id;
        }
    }
}
