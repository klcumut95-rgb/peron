using System;

namespace Peron.Game
{
    /// <summary>Animasyon eğrileri; girdi [0,1]'e kırpılır (NaN → 0).</summary>
    public static class Easing
    {
        public static float OutCubic(float t)
        {
            t = Clamp01(t);
            float u = 1 - t;
            return 1 - u * u * u;
        }

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t = Clamp01(t);
            float c3 = overshoot + 1;
            float u = t - 1;
            return 1 + c3 * u * u * u + overshoot * u * u;
        }

        public static float InOutCubic(float t)
        {
            t = Clamp01(t);
            return t < 0.5f ? 4 * t * t * t : 1 - (float)Math.Pow(-2 * t + 2, 3) / 2;
        }

        static float Clamp01(float t) => float.IsNaN(t) ? 0 : t < 0 ? 0 : t > 1 ? 1 : t;
    }
}
