using Peron.Game;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class LineVisualTests
    {

        static LineId AddEquipped(TransitNetwork n, TransitMode mode, Elevation e, IReadOnlyList<StationId> stops,
            double headway, int vehicles)
        {
            var id = n.AddLine(mode, e, stops, headway);
            SmokeTest.Equip(n, new Treasury(long.MaxValue / 4), id, vehicles);
            return id;
        }
        [Test]
        public void Palette_ColorOf_UsesHex()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(2500, 0));
            var id = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 5);
            var line = n.GetLine(id);
            Assert.AreEqual(Palette.LineColor(id.Value), Palette.ColorOf(line));
            n.SetLineIdentity(id, "M1", "#00A650");
            var c = Palette.ColorOf(line);
            Assert.AreEqual(0f, c.r, 0.01f); Assert.AreEqual(0.65f, c.g, 0.01f); Assert.AreEqual(0.31f, c.b, 0.01f);
            n.SetLineIdentity(id, "M1", "nonsense");
            Assert.AreEqual(Palette.LineColor(id.Value), Palette.ColorOf(line));
            n.SetLineIdentity(id, null, null);
            Assert.AreEqual(Palette.LineColor(id.Value), Palette.ColorOf(line));
        }

        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        static readonly Float2[] Stops = { new Float2(0, 0), new Float2(2000, 0), new Float2(2000, 3000), new Float2(5000, 3000) };

        LineVisual Make(TransitMode mode, Elevation e)
        {
            var net = new TransitNetwork();
            var ids = Stops.Select(net.AddStation).ToList();
            var line = net.GetLine(AddEquipped(net, mode, e, ids, 30, 4));
            var go = new GameObject("line");
            _made.Add(go);
            var v = go.AddComponent<LineVisual>();
            v.Init(line, Stops, Color.red);
            return v;
        }

        [Test]
        public void Init_KnotsIncludeEveryStop()
        {
            var v = Make(TransitMode.Metro, Elevation.Underground);
            var knots = v.Spline.Knots.Select(k => (Vector3)k.Position).ToList();
            foreach (var s in Stops)
                Assert.IsTrue(knots.Any(k => Mathf.Abs(k.x - (float)s.X) < 0.01f && Mathf.Abs(k.z - (float)s.Y) < 0.01f),
                    s.ToString());
            Assert.AreEqual(Stops.Length + 2 * (Stops.Length - 2), knots.Count);
        }

        [Test]
        public void ViaductHigherThanSurface()
        {
            var surface = Make(TransitMode.Tram, Elevation.Surface);
            var viaduct = Make(TransitMode.Metrobus, Elevation.Viaduct);
            surface.Tick(1f);
            viaduct.Tick(1f);
            Assert.Greater(viaduct.CenterHeight, surface.CenterHeight + 30f);
            Assert.Greater(viaduct.TubeMesh.bounds.min.y, surface.TubeMesh.bounds.min.y + 30f);
            Assert.Greater(viaduct.transform.Find("pillars").childCount, 10);
        }

        [Test]
        public void GrowProgress_ReachesOneAfter400ms()
        {
            var v = Make(TransitMode.Metro, Elevation.Underground);
            Assert.AreEqual(0f, v.GrowProgress, 1e-6);
            v.Tick(0.2f);
            Assert.That(v.GrowProgress, Is.InRange(0.01f, 0.99f));
            int partial = v.TubeMesh.vertexCount;
            v.Tick(0.2f);
            Assert.AreEqual(1f, v.GrowProgress, 1e-6);
            Assert.Greater(v.TubeMesh.vertexCount, 0);
            Assert.GreaterOrEqual(v.TubeMesh.vertexCount, partial);
        }

        [Test]
        public void EvaluateAtDistance_EndsAtStops()
        {
            var v = Make(TransitMode.Metro, Elevation.Surface);
            v.Evaluate(0, out var start, out _);
            v.Evaluate(v.PolylineLength, out var end, out _);
            Assert.AreEqual(0f, start.x, 1f);
            Assert.AreEqual(5000f, end.x, 1f);
            Assert.AreEqual(3000f, end.z, 1f);
        }
    }
}
