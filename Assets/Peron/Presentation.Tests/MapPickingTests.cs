using NUnit.Framework;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class MapPickingTests
    {
        [Test]
        public void Picking_RayDown_HitsPoint()
        {
            var ray = new Ray(new Vector3(100, 500, 200), new Vector3(1, -1, 0));
            Assert.IsTrue(MapPicking.RayToGround(ray, 0, out var p));
            Assert.AreEqual(600f, p.x, 1e-2);
            Assert.AreEqual(200f, p.y, 1e-2);
        }

        [Test]
        public void Picking_ParallelRay_False()
        {
            Assert.IsFalse(MapPicking.RayToGround(new Ray(new Vector3(0, 10, 0), Vector3.right), 0, out _));
            Assert.IsFalse(MapPicking.RayToGround(new Ray(new Vector3(0, 10, 0), Vector3.up), 0, out _));
        }

        [Test]
        public void SnapRadius_GrowsWithDistance()
        {
            var go = new GameObject("cam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 35;
                float near = MapPicking.SnapRadiusMeters(cam, 1000);
                float far = MapPicking.SnapRadiusMeters(cam, 5000);
                Assert.Greater(near, 0);
                Assert.AreEqual(5f, far / near, 1e-3);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
