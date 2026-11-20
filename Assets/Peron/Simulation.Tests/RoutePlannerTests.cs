using NUnit.Framework;

namespace Peron.Simulation.Tests
{
    public class RoutePlannerTests
    {
        [Test]
        public void SingleLine_TimeIncludesWaitRideDwell()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(4000, 0));
            var s2 = n.AddStation(new Float2(8000, 0));
            var l = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { s0, s1, s2 }, 4, 7);

            var r = new RoutePlanner(n).Plan(s0, s2);

            Assert.IsNotNull(r);
            Assert.AreEqual(14.5, r.Minutes, 1e-9);   // 2 bekleme + 12 yolculuk + 0.5 ara durak
            CollectionAssert.AreEqual(new[] { l }, r.LinesUsed);
            Assert.AreEqual(0, r.Transfers);
        }

        [Test]
        public void SingleLine_ReverseDirectionWorks()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(4000, 0));
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { s0, s1 }, 4, 4);
            Assert.AreEqual(8, new RoutePlanner(n).Plan(s1, s0).Minutes, 1e-9);
        }

        [Test]
        public void Transfer_AddsPenaltyAndWait()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(4000, 0));
            var s2 = n.AddStation(new Float2(4000, 2000));
            var a = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { s0, s1 }, 4, 4);
            var b = TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { s1, s2 }, 6, 3);

            var r = new RoutePlanner(n).Plan(s0, s2);

            // A: 2 bekleme + 6 yolculuk; aktarma 5 + B bekleme 3; B: 6 yolculuk
            Assert.AreEqual(22, r.Minutes, 1e-9);
            CollectionAssert.AreEqual(new[] { a, b }, r.LinesUsed);
            Assert.AreEqual(1, r.Transfers);
        }

        [Test]
        public void Unreachable_ReturnsNull()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(1000, 0));
            var s2 = n.AddStation(new Float2(5000, 0));
            var s3 = n.AddStation(new Float2(6000, 0));
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { s0, s1 }, 4, 2);
            TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { s2, s3 }, 4, 2);
            Assert.IsNull(new RoutePlanner(n).Plan(s0, s3));
        }

        [Test]
        public void StationWithoutLines_ReturnsNull()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(1000, 0));
            Assert.IsNull(new RoutePlanner(n).Plan(s0, s1));
        }

        [Test]
        public void SameStation_ZeroMinutes()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var r = new RoutePlanner(n).Plan(s0, s0);
            Assert.AreEqual(0, r.Minutes);
            Assert.AreEqual(0, r.LinesUsed.Count);
            Assert.AreEqual(0, r.Transfers);
        }

        [Test]
        public void ClosedLoop_UsesClosingSegment()
        {
            var n = new TransitNetwork();
            var a = n.AddStation(new Float2(0, 0));
            var b = n.AddStation(new Float2(4000, 0));
            var c = n.AddStation(new Float2(4000, 4000));
            var l = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Underground, new[] { a, b, c, a }, 4, 12);
            var r = new RoutePlanner(n).Plan(a, c);
            CollectionAssert.AreEqual(new[] { l }, r.LinesUsed);
            Assert.AreEqual(2 + 5656.854 / (40000.0 / 60), r.Minutes, 1e-3);   // A→C kapanış kolu, B üzerinden değil
        }

        [Test]
        public void PrefersFasterLine()
        {
            var n = new TransitNetwork();
            var s0 = n.AddStation(new Float2(0, 0));
            var s1 = n.AddStation(new Float2(6000, 0));
            TestFleet.AddEquipped(n, TransitMode.Tram, Elevation.Surface, new[] { s0, s1 }, 4, 10);
            var metro = TestFleet.AddEquipped(n, TransitMode.Metro, Elevation.Surface, new[] { s0, s1 }, 4, 5);
            CollectionAssert.AreEqual(new[] { metro }, new RoutePlanner(n).Plan(s0, s1).LinesUsed);
        }

        [Test]
        public void Route_SlowerModel_LongerTrip()
        {
            double Minutes(string model)
            {
                var n = new TransitNetwork();
                var s0 = n.AddStation(new Float2(0, 0));
                var s1 = n.AddStation(new Float2(6000, 0));
                var l = n.AddLine(TransitMode.Metro, Elevation.Underground, new[] { s0, s1 }, 10);
                TestFleet.Equip(n, l, 4, model);
                return new RoutePlanner(n).Plan(s0, s1).Minutes;
            }
            double fast = Minutes("metro.poyraz"), slow = Minutes("metro.lodos");
            Assert.AreEqual(5 + 6000 / (40 * 1000.0 / 60), fast, 1e-9);
            Assert.AreEqual(5 + 6000 / (35 * 1000.0 / 60), slow, 1e-9);
        }
    }
}
