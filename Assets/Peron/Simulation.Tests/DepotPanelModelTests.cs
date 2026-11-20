using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class DepotPanelModelTests
    {
        [Test]
        public void DepotPanel_ListsServedLinesAndModels()
        {
            var n = new TransitNetwork();
            var t = new Treasury(100_000_000_000);
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(3000, 0));
            var c = n.AddStation(new Float2(0, 3000));
            var m1 = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { a, b }, 2);
            var m2 = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { c, a }, 2);
            n.AddLine(TransitMode.Tram, Elevation.Surface, new[] { a, c }, 2);
            n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { b, c }, 2);
            Assert.AreEqual(FleetResult.Ok, n.Fleet.BuildDepot(a, TransitMode.Metro, t, out var d));
            n.Fleet.Buy(d, "metro.poyraz", 3, t);
            n.Fleet.Buy(d, "metro.lodos", 2, t);
            n.Fleet.Assign(d, m2, "metro.poyraz", 2);

            var p = DepotPanelModel.From(n.Fleet, n, d);
            Assert.AreEqual(d, p.Id);
            Assert.AreEqual(TransitMode.Metro, p.Mode);
            Assert.AreEqual(a, p.Station);
            Assert.AreEqual(1, p.Number);
            Assert.AreEqual(1, p.Level);
            Assert.AreEqual(5, p.Count);
            Assert.AreEqual(20, p.Capacity);
            Assert.IsTrue(p.CanUpgrade);
            Assert.AreEqual(90_000_000, p.UpgradeCost);
            Assert.IsFalse(p.CanRemove);

            CollectionAssert.AreEqual(new[] { m1, m2 }, p.Lines.Select(l => l.Line).ToArray());
            Assert.AreEqual(0, p.Lines[0].Models.Count);
            CollectionAssert.AreEqual(new[] { ("metro.poyraz", 2) }, p.Lines[1].Models.ToArray());

            Assert.AreEqual(3, p.Models.Count);
            CollectionAssert.AreEqual(new[] { "metro.lodos", "metro.poyraz", "metro.karayel" },
                p.Models.Select(x => x.Spec.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, p.Models.Select(x => x.Idle).ToArray());

            n.Fleet.UpgradeDepot(d, t);
            n.Fleet.UpgradeDepot(d, t);
            Assert.IsFalse(DepotPanelModel.From(n.Fleet, n, d).CanUpgrade);
        }

        [Test]
        public void DepotPanel_EmptyDepot_CanRemove()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            n.Fleet.BuildDepot(a, TransitMode.Ferry, new Treasury(1_000_000_000), out var d);
            var p = DepotPanelModel.From(n.Fleet, n, d);
            Assert.IsTrue(p.CanRemove);
            Assert.AreEqual(0, p.Lines.Count);
            Assert.AreEqual(8, p.Capacity);
        }

        [Test]
        public void TextKeys_EveryFleetResultHasString()
        {
            var csv = StringCatalog.Parse(File.ReadAllText("Assets/Peron/Localization/strings.csv"));
            foreach (FleetResult r in Enum.GetValues(typeof(FleetResult)))
            {
                if (r == FleetResult.Ok) continue;
                var key = TextKeys.For(r);
                Assert.AreEqual("fleet." + TextKeys.Snake(r.ToString()), key);
                Assert.IsNotEmpty(csv.Get("tr", key) ?? "", key);
                Assert.IsNotEmpty(csv.Get("en", key) ?? "", key);
            }
        }
    }
}
