using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>Yörünge kamerası durumu: hedef (yerel metre x,y), yön (derece), eğim (derece), uzaklık (m).</summary>
    public struct CameraRigState
    {
        public Vector2 Target;
        public float Yaw, Pitch, Distance;
    }

    /// <summary>Saf kamera matematiği (MonoBehaviour'dan bağımsız, test edilebilir).</summary>
    public static class CameraRig
    {
        public const float MinDistance = 400, MaxDistanceFactor = 1.1f, MinPitch = 30, MaxPitch = 80;
        public const float PanPerPixelPerMeter = 0.0015f, ZoomBase = 0.85f, MaxDt = 0.25f;

        /// <summary>Kritik sönümlü yaklaşım: her bileşen exp(-dt/smoothTime) oranında hedefe yaklaşır.</summary>
        public static CameraRigState Step(CameraRigState current, CameraRigState goal, float dt, float smoothTime = 0.18f)
        {
            if (!(dt > 0) || !(smoothTime > 0)) return current;
            dt = Mathf.Min(dt, MaxDt);
            float a = 1f - Mathf.Exp(-dt / smoothTime);
            return new CameraRigState
            {
                Target = current.Target + (goal.Target - current.Target) * a,
                Yaw = current.Yaw + Mathf.DeltaAngle(current.Yaw, goal.Yaw) * a,
                Pitch = current.Pitch + (goal.Pitch - current.Pitch) * a,
                Distance = current.Distance + (goal.Distance - current.Distance) * a,
            };
        }

        /// <summary>Ekran pan'ı (piksel; x sağ, y ileri), zoom adımı (+ yakınlaş), yön/eğim değişimi (derece).</summary>
        public static CameraRigState ApplyInput(CameraRigState goal, Vector2 panScreen, float zoomSteps, float yawDelta,
            float pitchDelta, Rect cityBounds)
        {
            float maxDistance = Mathf.Max(MinDistance, MaxDistanceFactor * Mathf.Max(cityBounds.width, cityBounds.height));
            float yawRad = Finite(goal.Yaw) * Mathf.Deg2Rad;
            var forward = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
            var right = new Vector2(Mathf.Cos(yawRad), -Mathf.Sin(yawRad));
            float metersPerPixel = Finite(goal.Distance, maxDistance) * PanPerPixelPerMeter;
            var target = goal.Target + (right * Finite(panScreen.x) + forward * Finite(panScreen.y)) * metersPerPixel;

            return new CameraRigState
            {
                Target = new Vector2(Mathf.Clamp(Finite(target.x, cityBounds.center.x), cityBounds.xMin, cityBounds.xMax),
                                     Mathf.Clamp(Finite(target.y, cityBounds.center.y), cityBounds.yMin, cityBounds.yMax)),
                Yaw = Mathf.Repeat(Finite(goal.Yaw) + Finite(yawDelta), 360f),
                Pitch = Mathf.Clamp(Finite(goal.Pitch, MaxPitch) + Finite(pitchDelta), MinPitch, MaxPitch),
                Distance = Mathf.Clamp(
                    Finite(goal.Distance, maxDistance) * Mathf.Pow(ZoomBase, Mathf.Clamp(Finite(zoomSteps), -100, 100)),
                    MinDistance, maxDistance),
            };
        }

        public static Pose ToPose(CameraRigState s)
        {
            var rot = Quaternion.Euler(s.Pitch, s.Yaw, 0);
            var target = new Vector3(s.Target.x, 0, s.Target.y);
            return new Pose(target - rot * Vector3.forward * s.Distance, rot);
        }

        static float Finite(float v, float fallback = 0) => float.IsNaN(v) || float.IsInfinity(v) ? fallback : v;
    }
}
