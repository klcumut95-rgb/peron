using System;
using System.Collections.Generic;

namespace Peron.Simulation
{
    public sealed record RouteResult(double Minutes, IReadOnlyList<LineId> LinesUsed, int Transfers);

    /// <summary>
    /// Ağ üzerinde en kısa süreli yolculuk. Hatlar iki yönlüdür; araçsız hatlar grafa girmez.
    /// Bekleme ve hız filodan (Fleet.Service): gerçekleşen aralık/2, hattın en yavaş modeli.
    /// Süre = ilk biniş beklemesi (headway/2) + durak arası yolculuk (mesafe/hız)
    ///      + geçilen her ara durakta DwellMinutes + her aktarmada TransferPenaltyMinutes + yeni hattın headway/2.
    /// </summary>
    public sealed class RoutePlanner
    {
        public const double DwellMinutes = 0.5;
        public const double TransferPenaltyMinutes = 5;

        readonly TransitNetwork _network;
        readonly Dictionary<int, LineService> _services = new Dictionary<int, LineService>();

        public RoutePlanner(TransitNetwork network) { _network = network; }

        LineService Service(LineId id)
        {
            if (!_services.TryGetValue(id.Value, out var s)) _services[id.Value] = s = _network.Fleet.Service(id);
            return s;
        }

        // Düğüm türleri: Platform = istasyonda, araçta değil.
        // Boarded = hatta bu istasyonda yeni bindi (kalkışta durak beklemesi yok).
        // Riding = bu istasyona hatla geldi (devam ederse durak beklemesi eklenir).
        enum Kind { Platform, Boarded, Riding }

        readonly struct Node : IEquatable<Node>
        {
            public readonly Kind Kind;
            public readonly StationId Station;
            public readonly LineId Line;
            public Node(Kind kind, StationId station, LineId line) { Kind = kind; Station = station; Line = line; }
            public bool Equals(Node o) => Kind == o.Kind && Station == o.Station && Line == o.Line;
            public override bool Equals(object obj) => obj is Node o && Equals(o);
            public override int GetHashCode() => HashCode.Combine((int)Kind, Station.Value, Line.Value);
        }

        public RouteResult Plan(StationId from, StationId to)
        {
            if (!_network.HasStation(from) || !_network.HasStation(to)) return null;
            if (from == to) return new RouteResult(0, Array.Empty<LineId>(), 0);
            var (dist, prev) = Search(from, to);
            var end = new Node(Kind.Platform, to, default);
            return dist.TryGetValue(end, out double d) ? Build(end, d, prev) : null;
        }

        /// <summary>Tek aramada <paramref name="from"/>'dan ulaşılabilen tüm istasyonlara rota (kendisi hariç).</summary>
        public Dictionary<StationId, RouteResult> PlanFrom(StationId from)
        {
            var result = new Dictionary<StationId, RouteResult>();
            if (!_network.HasStation(from)) return result;
            var (dist, prev) = Search(from, null);
            foreach (var kv in dist)
            {
                if (kv.Key.Kind != Kind.Platform || kv.Key.Station == from) continue;
                result[kv.Key.Station] = Build(kv.Key, kv.Value, prev);
            }
            return result;
        }

        (Dictionary<Node, double> dist, Dictionary<Node, Node> prev) Search(StationId from, StationId? target)
        {
            var dist = new Dictionary<Node, double>();
            var prev = new Dictionary<Node, Node>();
            var done = new HashSet<Node>();
            var heap = new MinHeap<Node>();
            var start = new Node(Kind.Platform, from, default);
            dist[start] = 0;
            heap.Push(start, 0);

            while (heap.Count > 0)
            {
                var node = heap.Pop(out double d);
                if (!done.Add(node)) continue;
                if (target.HasValue && node.Kind == Kind.Platform && node.Station == target.Value) break;

                foreach (var (next, cost) in Edges(node, from))
                {
                    double nd = d + cost;
                    if (dist.TryGetValue(next, out double old) && old <= nd) continue;
                    dist[next] = nd;
                    prev[next] = node;
                    heap.Push(next, nd);
                }
            }
            return (dist, prev);
        }

        IEnumerable<(Node, double)> Edges(Node node, StationId origin)
        {
            if (node.Kind == Kind.Platform)
            {
                foreach (var lineId in _network.LinesAt(node.Station))
                {
                    if (!Service(lineId).Running) continue;   // araçsız hat yolcu taşımaz, aktarmada da kullanılmaz
                    double wait = Service(lineId).HeadwayMinutes / 2;
                    double penalty = node.Station == origin ? 0 : TransferPenaltyMinutes;
                    yield return (new Node(Kind.Boarded, node.Station, lineId), wait + penalty);
                }
                yield break;
            }

            var line = _network.GetLine(node.Line);
            if (node.Kind == Kind.Riding)
                yield return (new Node(Kind.Platform, node.Station, default), 0);

            double speedMetersPerMinute = Service(line.Id).SpeedKmh * 1000.0 / 60.0;
            double dwell = node.Kind == Kind.Riding ? DwellMinutes : 0;
            var here = _network.GetStation(node.Station).Position;
            for (int i = 0; i < line.Stops.Count; i++)
            {
                if (line.Stops[i] != node.Station) continue;
                foreach (int j in new[] { i - 1, i + 1 })
                {
                    if (j < 0 || j >= line.Stops.Count) continue;
                    var nextStation = line.Stops[j];
                    double ride = Float2.Distance(here, _network.GetStation(nextStation).Position) / speedMetersPerMinute;
                    yield return (new Node(Kind.Riding, nextStation, line.Id), dwell + ride);
                }
            }
        }

        static RouteResult Build(Node end, double minutes, Dictionary<Node, Node> prev)
        {
            var lines = new List<LineId>();
            var cur = end;
            while (prev.TryGetValue(cur, out var p))
            {
                if (cur.Kind == Kind.Boarded) lines.Add(cur.Line);
                cur = p;
            }
            lines.Reverse();
            return new RouteResult(minutes, lines, Math.Max(0, lines.Count - 1));
        }
    }
}
