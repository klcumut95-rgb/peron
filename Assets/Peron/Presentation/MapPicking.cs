using UnityEngine;

namespace Peron.Presentation
{
    public static class MapPicking
    {
        /// <summary>Işının y = groundY düzlemiyle kesişimi (yerel metre: x, z → y). Yere paralel/yukarı ışın → false.</summary>
        public static bool RayToGround(Ray ray, float groundY, out Vector2 local)
        {
            local = default;
            float dy = ray.direction.y;
            if (!(dy < -1e-6f)) return false;
            float t = (groundY - ray.origin.y) / dy;
            if (!(t >= 0) || float.IsInfinity(t)) return false;
            var p = ray.origin + ray.direction * t;
            local = new Vector2(p.x, p.z);
            return true;
        }

        /// <summary>Verilen uzaklıkta <paramref name="pixels"/> pikselin metre karşılığı (durak yapışma yarıçapı).</summary>
        public static float SnapRadiusMeters(Camera cam, float distance, float pixels = 28)
        {
            float h = cam.pixelHeight > 0 ? cam.pixelHeight : 1080;
            float metersPerPixel = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / h;
            return pixels * metersPerPixel;
        }
    }
}
