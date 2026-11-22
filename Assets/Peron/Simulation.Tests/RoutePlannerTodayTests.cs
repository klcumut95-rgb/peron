using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Simulation.Tests
{
    /// <summary>Bugünkü ağ (~35 hat, ~300 istasyon) üstünde rota planlayıcı: sonuçlar eski (dizinsiz) algoritmayla
    /// bire bir aynı ve tüm istasyonlardan planlama makul sürede.</summary>
    public class RoutePlannerTodayTests
    {
        /// <summary>Tüm istasyonlardan PlanFrom (DemandModel'in işi) için üst sınır. Dizinsiz planlayıcı
        /// İstanbul'da bunun birkaç katını harcıyordu (rapor: fixwave-report.md).</summary>
        const double AllOriginsBudgetMs = 1500;

        static TransitNetwork Today(string city)
        {
            string dir = Path.Combine(Application.dataPath, "StreamingAssets", "Cities", city);
            if (!File.Exists(Path.Combine(dir, "network.json")) || !File.Exists(Path.Combine(dir, "world.bin")))
                Assert.Ignore(city + " paketi (network.json/world.bin) yok");
            var n = new TransitNetwork();
            NetworkSeeder.Seed(n, CityPackage.LoadNetwork(city), CityPackage.LoadWorld(city).Land);
            return n;
        }

        [TestCase("istanbul")]
        [TestCase("izmir")]
        [TestCase("ankara")]
        public void TodayNetwork_PlanFrom_IdenticalToReference(string city)
        {
            var n = Today(city);
            var planner = new RoutePlanner(n);
            var reference = new ReferencePlanner(n);
            int routes = 0;
            foreach (var s in n.Stations.OrderBy(s => s.Id.Value))
            {
                var got = planner.PlanFrom(s.Id);
                var want = reference.PlanFrom(s.Id);
                CollectionAssert.AreEqual(want.Keys.ToList(), got.Keys.ToList(), "sıra " + s.Id);
                foreach (var kv in want)
                {
                    var g = got[kv.Key];
                    Assert.AreEqual(kv.Value.Minutes, g.Minutes, 0, s.Id + "→" + kv.Key);
                    CollectionAssert.AreEqual(kv.Value.LinesUsed, g.LinesUsed, s.Id + "→" + kv.Key);
                    Assert.AreEqual(kv.Value.Transfers, g.Transfers);
                }
                routes += want.Count;
            }
            Assert.Greater(routes, 0);
            var ids = n.Stations.Select(s => s.Id).OrderBy(i => i.Value).ToList();
            for (int k = 0; k < ids.Count; k += 7)
            {
                var a = ids[k];
                var b = ids[(k * 31 + 5) % ids.Count];
                var g = planner.Plan(a, b);
                var w = reference.Plan(a, b);
                Assert.AreEqual(w == null, g == null);
                if (w == null) continue;
                Assert.AreEqual(w.Minutes, g.Minutes, 0);
                CollectionAssert.AreEqual(w.LinesUsed, g.LinesUsed);
            }
        }

        [Test]
        public void TodayNetwork_AllOrigins_WithinBudget()
        {
            var n = Today("istanbul");
            var planner = new RoutePlanner(n);
            var stations = n.Stations.OrderBy(s => s.Id.Value).ToList();
            planner.PlanFrom(stations[0].Id);   // ısınma (JIT)
            var sw = Stopwatch.StartNew();
            int routes = 0;
            foreach (var s in stations) routes += planner.PlanFrom(s.Id).Count;
            sw.Stop();
            var reference = new ReferencePlanner(n);
            reference.PlanFrom(stations[0].Id);
            var swRef = Stopwatch.StartNew();
            foreach (var s in stations) reference.PlanFrom(s.Id);
            swRef.Stop();
            TestContext.WriteLine($"istanbul: {stations.Count} istasyon, {n.Lines.Count} hat, {routes} rota, " +
                                  $"PlanFrom(tümü) {sw.Elapsed.TotalMilliseconds:0} ms (dizinsiz eski: " +
                                  $"{swRef.Elapsed.TotalMilliseconds:0} ms)");
            var swDemand = Stopwatch.StartNew();
            var riders = DemandModel.Compute(CityPackage.LoadGrid("istanbul"), n);
            swDemand.Stop();
            TestContext.WriteLine($"DemandModel.Compute (ızgara yükleme dahil) {swDemand.Elapsed.TotalMilliseconds:0} ms, " +
                                  $"{riders.TotalDailyRiders} yolcu/gün");
            Assert.Greater(routes, 0);
            Assert.Less(sw.Elapsed.TotalMilliseconds, AllOriginsBudgetMs);
        }

        /// <summary>Dizinsiz ilk RoutePlanner (2befee3) — yalnız eşdeğerlik ve hız karşılaştırması için, olduğu gibi.</summary>
        sealed class ReferencePlanner
        {
            readonly TransitNetwork _network;
            readonly Dictionary<int, LineService> _services = new Dictionary<int, LineService>();

            public ReferencePlanner(TransitNetwork network) { _network = network; }

            LineService Service(LineId id)
            {
                if (!_services.TryGetValue(id.Value, out var s)) _services[id.Value] = s = _network.Fleet.Service(id);
                return s;
            }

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
                var heap = new Heap();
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
                        if (!Service(lineId).Running) continue;
                        double wait = Service(lineId).HeadwayMinutes / 2;
                        double penalty = node.Station == origin ? 0 : RoutePlanner.TransferPenaltyMinutes;
                        yield return (new Node(Kind.Boarded, node.Station, lineId), wait + penalty);
                    }
                    yield break;
                }

                var line = _network.GetLine(node.Line);
                if (node.Kind == Kind.Riding)
                    yield return (new Node(Kind.Platform, node.Station, default), 0);

                double speedMetersPerMinute = Service(line.Id).SpeedKmh * 1000.0 / 60.0;
                double dwell = node.Kind == Kind.Riding ? RoutePlanner.DwellMinutes : 0;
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

            /// <summary>MinHeap'in kopyası (o internal): eşit öncelikte ekleme sırası.</summary>
            sealed class Heap
            {
                readonly List<(double Priority, long Seq, Node Item)> _items = new List<(double, long, Node)>();
                long _seq;
                public int Count => _items.Count;

                public void Push(Node item, double priority)
                {
                    _items.Add((priority, _seq++, item));
                    int i = _items.Count - 1;
                    while (i > 0)
                    {
                        int parent = (i - 1) / 2;
                        if (!Less(i, parent)) break;
                        Swap(i, parent);
                        i = parent;
                    }
                }

                public Node Pop(out double priority)
                {
                    var top = _items[0];
                    int last = _items.Count - 1;
                    _items[0] = _items[last];
                    _items.RemoveAt(last);
                    int i = 0;
                    while (true)
                    {
                        int l = 2 * i + 1, r = l + 1, m = i;
                        if (l < _items.Count && Less(l, m)) m = l;
                        if (r < _items.Count && Less(r, m)) m = r;
                        if (m == i) break;
                        Swap(i, m);
                        i = m;
                    }
                    priority = top.Priority;
                    return top.Item;
                }

                bool Less(int a, int b) =>
                    _items[a].Priority < _items[b].Priority ||
                    (_items[a].Priority == _items[b].Priority && _items[a].Seq < _items[b].Seq);

                void Swap(int a, int b) { var t = _items[a]; _items[a] = _items[b]; _items[b] = t; }
            }
        }
    }
}
