using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class VehicleScheduleTests
    {
        // 2 durak, 1000 m, 100 m/s → tek yön T = 10 + 0,6 = 10,6 sn; döngü 21,2 sn
        static readonly float[] TwoStops = { 0, 1000 };
        static readonly float[] ThreeStops = { 0, 1000, 3000 };
        const float Speed = 100;
        const float T = 10.6f;

        [Test]
        public void Vehicle0_StartsAtFirstStop()
        {
            var (d, dir) = VehicleSchedule.PositionAt(ThreeStops, 3, 0, 0, Speed);
            Assert.AreEqual(0f, d, 1e-4);
            Assert.AreEqual(1, dir);
        }

        [Test]
        public void Positions_WithinLine()
        {
            for (int v = 0; v < 5; v++)
                for (float t = 0; t < 200; t += 0.37f)
                {
                    var (d, dir) = VehicleSchedule.PositionAt(ThreeStops, 5, v, t, Speed);
                    Assert.That(d, Is.InRange(0f, 3000f));
                    Assert.That(dir == 1 || dir == -1);
                }
        }

        [Test]
        public void Vehicles_EvenlySpaced()
        {
            var p = new (float, int)[4];
            for (int i = 0; i < 4; i++) p[i] = VehicleSchedule.PositionAt(TwoStops, 4, i, 0, Speed);
            Assert.AreEqual(0f, p[0].Item1, 1e-3); Assert.AreEqual(1, p[0].Item2);
            Assert.AreEqual(530f, p[1].Item1, 1e-2); Assert.AreEqual(1, p[1].Item2);
            Assert.AreEqual(1000f, p[2].Item1, 1e-2); Assert.AreEqual(-1, p[2].Item2);
            Assert.AreEqual(470f, p[3].Item1, 1e-2); Assert.AreEqual(-1, p[3].Item2);
        }

        [Test]
        public void DwellsAtStops()
        {
            // 1. duraktan sonra 10 sn'de varış, 10,6 sn'ye kadar beklenir
            Assert.AreEqual(1000f, VehicleSchedule.PositionAt(ThreeStops, 1, 0, 10.05f, Speed).distance, 1e-3);
            Assert.AreEqual(1000f, VehicleSchedule.PositionAt(ThreeStops, 1, 0, 10.55f, Speed).distance, 1e-3);
            Assert.Greater(VehicleSchedule.PositionAt(ThreeStops, 1, 0, 10.7f, Speed).distance, 1000f);
        }

        [Test]
        public void ReturnsBackwards()
        {
            var (d1, dir1) = VehicleSchedule.PositionAt(TwoStops, 1, 0, T + 1, Speed);
            var (d2, _) = VehicleSchedule.PositionAt(TwoStops, 1, 0, T + 3, Speed);
            Assert.AreEqual(-1, dir1);
            Assert.Less(d2, d1);
            Assert.AreEqual(0f, VehicleSchedule.PositionAt(TwoStops, 1, 0, 2 * T - 0.1f, Speed).distance, 1e-3);
        }

        [Test]
        public void Loop_GoesOneWayOnly()
        {
            float[] ring = { 0, 1000, 2000, 3000 };            // son durak = ilk durak
            float loopT = 30 + 3 * VehicleSchedule.DwellSeconds;
            for (float t = 0; t < 3 * loopT; t += 0.5f)
                Assert.AreEqual(1, VehicleSchedule.PositionAt(ring, 2, 0, t, Speed, loop: true).direction);
            Assert.AreEqual(0f, VehicleSchedule.PositionAt(ring, 1, 0, loopT, Speed, loop: true).distance, 1e-2);
        }

        [Test]
        public void DegenerateInputs_Safe()
        {
            Assert.AreEqual(0f, VehicleSchedule.PositionAt(new float[] { 0 }, 1, 0, 5, Speed).distance);
            Assert.AreEqual(0f, VehicleSchedule.PositionAt(TwoStops, 0, 0, 5, 0).distance);
            var (d, _) = VehicleSchedule.PositionAt(TwoStops, 2, 1, float.NaN, Speed);
            Assert.IsFalse(float.IsNaN(d));
        }
    }
}
