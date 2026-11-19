using NUnit.Framework;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class CameraRigStateTests
    {
        static readonly Rect City = new Rect(0, 0, 40_000, 20_000);

        static CameraRigState Start() => new CameraRigState
        {
            Target = new Vector2(20_000, 10_000), Yaw = 0, Pitch = 55, Distance = 10_000,
        };

        static bool Finite(CameraRigState s) =>
            !float.IsNaN(s.Target.x) && !float.IsNaN(s.Target.y) && !float.IsNaN(s.Yaw)
            && !float.IsNaN(s.Pitch) && !float.IsNaN(s.Distance)
            && !float.IsInfinity(s.Distance) && !float.IsInfinity(s.Target.x);

        [Test]
        public void Rig_ZoomClampsMinMax()
        {
            var zin = CameraRig.ApplyInput(Start(), Vector2.zero, 100, 0, 0, City);
            Assert.AreEqual(CameraRig.MinDistance, zin.Distance, 1e-3);
            var zout = CameraRig.ApplyInput(Start(), Vector2.zero, -100, 0, 0, City);
            Assert.AreEqual(CameraRig.MaxDistanceFactor * 40_000, zout.Distance, 1e-2);
            var one = CameraRig.ApplyInput(Start(), Vector2.zero, 1, 0, 0, City);
            Assert.AreEqual(10_000 * 0.85f, one.Distance, 1e-2);
        }

        [Test]
        public void Rig_PitchClamped()
        {
            Assert.AreEqual(CameraRig.MaxPitch, CameraRig.ApplyInput(Start(), Vector2.zero, 0, 0, 500, City).Pitch, 1e-4);
            Assert.AreEqual(CameraRig.MinPitch, CameraRig.ApplyInput(Start(), Vector2.zero, 0, 0, -500, City).Pitch, 1e-4);
        }

        [Test]
        public void Rig_ClampsToCityBounds()
        {
            var s = CameraRig.ApplyInput(Start(), new Vector2(1e7f, -1e7f), 0, 0, 0, City);
            Assert.That(s.Target.x, Is.InRange(City.xMin, City.xMax));
            Assert.That(s.Target.y, Is.InRange(City.yMin, City.yMax));
        }

        [Test]
        public void Rig_PanScalesWithDistance()
        {
            var near = Start(); near.Distance = 1000;
            var far = Start(); far.Distance = 8000;
            float dNear = (CameraRig.ApplyInput(near, new Vector2(100, 0), 0, 0, 0, City).Target - near.Target).magnitude;
            float dFar = (CameraRig.ApplyInput(far, new Vector2(100, 0), 0, 0, 0, City).Target - far.Target).magnitude;
            Assert.AreEqual(1000 * 0.0015f * 100, dNear, 1e-2);
            Assert.AreEqual(8f, dFar / dNear, 1e-3);
        }

        [Test]
        public void Rig_PanFollowsYaw()
        {
            var s = Start(); s.Yaw = 90;                         // kamera doÄŸuya bakÄ±yor
            var moved = CameraRig.ApplyInput(s, new Vector2(0, 100), 0, 0, 0, City);
            Assert.Greater(moved.Target.x - s.Target.x, 1f);     // ileri = doÄŸu
            Assert.AreEqual(s.Target.y, moved.Target.y, 1e-2);
        }

        [Test]
        public void Rig_StepConvergesToGoal()
        {
            var cur = Start();
            var goal = cur; goal.Distance = 2000; goal.Target += new Vector2(3000, -2000); goal.Yaw = 350; goal.Pitch = 70;
            for (int i = 0; i < 60; i++) cur = CameraRig.Step(cur, goal, 1f / 60);
            Assert.Less(Mathf.Abs(cur.Distance - goal.Distance), 0.01f * 8000);
            Assert.Less((cur.Target - goal.Target).magnitude, 0.01f * 3606);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(cur.Yaw, goal.Yaw)), 0.01f * 10);   // kÄ±sa yoldan (âˆ’10Â°)
            Assert.Less(Mathf.Abs(cur.Pitch - goal.Pitch), 0.01f * 15);
        }

        [Test]
        public void Rig_ZeroAndHugeDt_NoNaN()
        {
            var cur = Start();
            var goal = cur; goal.Distance = 3000;
            Assert.AreEqual(cur.Distance, CameraRig.Step(cur, goal, 0).Distance);
            Assert.AreEqual(cur.Distance, CameraRig.Step(cur, goal, -1).Distance);
            var big = CameraRig.Step(cur, goal, 1e6f);
            Assert.IsTrue(Finite(big));
            Assert.AreEqual(CameraRig.Step(cur, goal, 0.25f).Distance, big.Distance, 1e-3);
            var nanInput = CameraRig.ApplyInput(cur, new Vector2(float.NaN, 1), float.NaN, float.NaN, float.PositiveInfinity, City);
            Assert.IsTrue(Finite(nanInput));
        }

        [Test]
        public void ToPose_LooksAtTargetFromDistance()
        {
            var s = Start();
            var pose = CameraRig.ToPose(s);
            var target3 = new Vector3(s.Target.x, 0, s.Target.y);
            Assert.AreEqual(s.Distance, Vector3.Distance(pose.position, target3), 0.5f);
            Assert.Greater(Vector3.Dot(pose.forward, (target3 - pose.position).normalized), 0.9999f);
            Assert.Greater(pose.position.y, 0);
        }
    }
}
