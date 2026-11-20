using System;

namespace Peron.Game
{
    /// <summary>Raporda sayıların "sayarak" artması: OutCubic ile from → to; süre bitince tam olarak to.</summary>
    public static class CountUp
    {
        public const float DefaultDuration = 0.9f;

        public static long Value(long from, long to, float elapsed, float duration = DefaultDuration)
        {
            if (float.IsNaN(elapsed) || elapsed <= 0) return from;
            if (!(duration > 0) || elapsed >= duration) return to;
            decimal k = (decimal)Easing.OutCubic(elapsed / duration);
            decimal v = from + ((decimal)to - from) * k;
            return (long)Math.Round(v);
        }
    }
}
