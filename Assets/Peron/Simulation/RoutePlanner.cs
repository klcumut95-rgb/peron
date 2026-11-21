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
        Graph _graph;
        int _graphVersion;

        public RoutePlanner(TransitNetwork network) { _network = network; }

        // Düğümler yoğun tamsayıdır: [0, S) Platform (istasyonda, araçta değil); S + 2p Boarded (p. hat-istasyon
        // çiftinde yeni bindi, kalkışta durak beklemesi yok); S + 2p + 1 Riding (bu istasyona hatla geldi, devam
        // ederse durak beklemesi eklenir). Kenarlar ağ sürümü başına bir kez dizinlenir: eskiden her düğümde tüm
        // hatlar (LinesAt) ve hattın tüm durakları taranıyor, her kenar için nesne ayrılıyordu; ~35 hatlı bugünkü
        // ağda tüm istasyonlardan planlama (DemandModel) bu yüzden yavaştı. Kenar sırası ve maliyet aritmetiği
        // eskisiyle aynıdır, eşitlikte de aynı yol seçilir.
        sealed class Graph
        {
            public StationId[] Stations;
            public Dictionary<StationId, int> StationIndex;
            public int[][] Boardings;      // istasyon → binilebilen çiftler (hat kimliği sırasıyla, yalnız çalışan hatlar)
            public double[] BoardWait;     // çift → hattın aralığı / 2
            public int[] PairStation;      // çift → istasyon
            public LineId[] PairLine;      // çift → hat
            public int[][] Next;           // çift → komşu çiftler (durak sırası; her geçişte önce i-1, sonra i+1)
            public double[][] Ride;        // çift → komşuya yolculuk süresi (dk)
            public int NodeCount => Stations.Length + 2 * PairStation.Length;
        }

        Graph GetGraph()
        {
            if (_graph != null && _graphVersion == _network.Version) return _graph;
            var g = new Graph
            {
                Stations = new StationId[_network.Stations.Count],
                StationIndex = new Dictionary<StationId, int>(_network.Stations.Count),
            };
            int si = 0;
            foreach (var st in _network.Stations)
            {
                g.Stations[si] = st.Id;
                g.StationIndex[st.Id] = si++;
            }

            var boardings = new List<int>[g.Stations.Length];
            var wait = new List<double>();
            var pairStation = new List<int>();
            var pairLine = new List<LineId>();
            var next = new List<List<int>>();
            var ride = new List<List<double>>();
            var pairOf = new Dictionary<StationId, int>();
            foreach (var line in _network.Lines)   // hat kimliği sırasıyla (LinesAt ile aynı)
            {
                var service = _network.Fleet.Service(line.Id);
                if (!service.Running) continue;   // araçsız hat yolcu taşımaz, aktarmada da kullanılmaz
                double speedMetersPerMinute = service.SpeedKmh * 1000.0 / 60.0;
                pairOf.Clear();
                foreach (var stop in line.Stops)
                {
                    if (pairOf.ContainsKey(stop)) continue;   // kapalı halkada ilk/son durak aynı düğüm
                    int p = pairStation.Count;
                    pairOf[stop] = p;
                    int s = g.StationIndex[stop];
                    pairStation.Add(s);
                    pairLine.Add(line.Id);
                    wait.Add(service.HeadwayMinutes / 2);
                    next.Add(new List<int>());
                    ride.Add(new List<double>());
                    (boardings[s] ?? (boardings[s] = new List<int>())).Add(p);
                }
                for (int i = 0; i < line.Stops.Count; i++)
                {
                    int p = pairOf[line.Stops[i]];
                    var here = _network.GetStation(line.Stops[i]).Position;
                    for (int j = i - 1; j <= i + 1; j += 2)
                    {
                        if (j < 0 || j >= line.Stops.Count) continue;
                        next[p].Add(pairOf[line.Stops[j]]);
                        ride[p].Add(Float2.Distance(here, _network.GetStation(line.Stops[j]).Position) / speedMetersPerMinute);
                    }
                }
            }

            g.Boardings = new int[boardings.Length][];
            for (int s = 0; s < boardings.Length; s++) g.Boardings[s] = boardings[s]?.ToArray() ?? Array.Empty<int>();
            g.BoardWait = wait.ToArray();
            g.PairStation = pairStation.ToArray();
            g.PairLine = pairLine.ToArray();
            g.Next = next.ConvertAll(l => l.ToArray()).ToArray();
            g.Ride = ride.ConvertAll(l => l.ToArray()).ToArray();
            _graph = g;
            _graphVersion = _network.Version;
            return g;
        }

        public RouteResult Plan(StationId from, StationId to)
        {
            if (!_network.HasStation(from) || !_network.HasStation(to)) return null;
            if (from == to) return new RouteResult(0, Array.Empty<LineId>(), 0);
            var g = GetGraph();
            int end = g.StationIndex[to];
            var search = Search(g, g.StationIndex[from], end);
            return search.Seen[end] ? Build(g, end, search.Dist[end], search.Prev) : null;
        }

        /// <summary>Tek aramada <paramref name="from"/>'dan ulaşılabilen tüm istasyonlara rota (kendisi hariç).</summary>
        public Dictionary<StationId, RouteResult> PlanFrom(StationId from)
        {
            var result = new Dictionary<StationId, RouteResult>();
            if (!_network.HasStation(from)) return result;
            var g = GetGraph();
            int origin = g.StationIndex[from];
            var search = Search(g, origin, -1);
            foreach (int node in search.Order)   // ilk bulunma sırası: DemandModel'in toplama sırası değişmesin
            {
                if (node >= g.Stations.Length || node == origin) continue;
                result[g.Stations[node]] = Build(g, node, search.Dist[node], search.Prev);
            }
            return result;
        }

        sealed class SearchState
        {
            public double[] Dist;
            public int[] Prev;
            public bool[] Seen;
            public List<int> Order;
        }

        static SearchState Search(Graph g, int origin, int target)
        {
            int count = g.NodeCount, stations = g.Stations.Length;
            var r = new SearchState { Dist = new double[count], Prev = new int[count], Seen = new bool[count], Order = new List<int>() };
            for (int i = 0; i < count; i++) r.Prev[i] = -1;
            var done = new bool[count];
            var heap = new MinHeap<int>();
            r.Seen[origin] = true;
            r.Order.Add(origin);
            heap.Push(origin, 0);

            void Relax(int from, int to, double nd)
            {
                if (r.Seen[to] && r.Dist[to] <= nd) return;
                if (!r.Seen[to]) { r.Seen[to] = true; r.Order.Add(to); }
                r.Dist[to] = nd;
                r.Prev[to] = from;
                heap.Push(to, nd);
            }

            while (heap.Count > 0)
            {
                int node = heap.Pop(out double d);
                if (done[node]) continue;
                done[node] = true;
                if (node == target) break;

                if (node < stations)
                {
                    double penalty = node == origin ? 0 : TransferPenaltyMinutes;
                    foreach (int p in g.Boardings[node])
                        Relax(node, stations + 2 * p, d + (g.BoardWait[p] + penalty));
                    continue;
                }

                int pair = (node - stations) >> 1;
                bool riding = ((node - stations) & 1) == 1;
                if (riding) Relax(node, g.PairStation[pair], d + 0);
                double dwell = riding ? DwellMinutes : 0;
                var nexts = g.Next[pair];
                var rides = g.Ride[pair];
                for (int k = 0; k < nexts.Length; k++)
                    Relax(node, stations + 2 * nexts[k] + 1, d + (dwell + rides[k]));
            }
            return r;
        }

        static RouteResult Build(Graph g, int end, double minutes, int[] prev)
        {
            int stations = g.Stations.Length;
            var lines = new List<LineId>();
            for (int cur = end; prev[cur] >= 0; cur = prev[cur])
            {
                int k = cur - stations;
                if (k >= 0 && (k & 1) == 0) lines.Add(g.PairLine[k >> 1]);   // Boarded düğümü
            }
            lines.Reverse();
            return new RouteResult(minutes, lines, Math.Max(0, lines.Count - 1));
        }
    }
}
