using System;
using System.Linq;
using NUnit.Framework;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class DepotVisualTests
    {
        static TransitMode[] Modes => (TransitMode[])Enum.GetValues(typeof(TransitMode));

        [Test]
        public void DepotVisual_PlacedBesideStation_NotOnTop()
        {
            var station = new Float2(1000, 2000);
            foreach (var m in Modes)
                Assert.Greater(Float2.Distance(station, DepotVisual.Center(station, m)),
                    DepotVisual.StationRadius + DepotVisual.HalfSize, m.ToString());
            var centers = Modes.Select(m => DepotVisual.Center(station, m)).ToList();
            for (int i = 0; i < centers.Count; i++)
                for (int j = i + 1; j < centers.Count; j++)
                    Assert.Greater(Float2.Distance(centers[i], centers[j]), 2 * DepotVisual.HalfSize, $"{Modes[i]}–{Modes[j]}");
        }

        [Test]
        public void DepotVisual_HitTest()
        {
            var c = DepotVisual.Center(new Float2(0, 0), TransitMode.Metro);
            Assert.IsTrue(DepotVisual.Hits(c, new Float2(c.X + 30, c.Y), 0));
            Assert.IsFalse(DepotVisual.Hits(c, new Float2(c.X + 200, c.Y), 0));
            Assert.IsTrue(DepotVisual.Hits(c, new Float2(c.X + 60, c.Y), 30));
        }

        [Test]
        public void Palette_ModeColorsDistinct()
        {
            var colors = Modes.Select(Palette.ModeColor).ToList();
            Assert.AreEqual(colors.Count, colors.Distinct().Count());
        }

        [Test]
        public void Session_DepotOnlyStation_IsVisible()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var c = n.AddStation(new Float2(0, 3000));
            n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            n.Fleet.BuildDepot(c, TransitMode.Tram, new Treasury(1_000_000_000), out _);
            var visible = GameSession.VisibleStations(n);
            CollectionAssert.AreEquivalent(new[] { a.Value, b.Value, c.Value }, visible.Keys);
            Assert.AreEqual(0, visible[c.Value]);
            Assert.AreEqual(1, visible[a.Value]);
        }
    }
}
