using System;
using System.Linq;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>Izgara değerlerinden yarı saydam ısı haritası pikselleri. Doygunluk p99'da (aykırı değerler bozmaz).</summary>
    public static class HeatmapTexture
    {
        public const byte MaxAlpha = 200;

        public static Color32[] Build(double[] values, int w, int h, Color32 hot)
        {
            if (values.Length != w * h) throw new ArgumentException("Değer sayısı w*h olmalı.", nameof(values));
            var px = new Color32[values.Length];
            var positive = values.Where(v => v > 0 && !double.IsNaN(v)).OrderBy(v => v).ToArray();
            if (positive.Length == 0)
            {
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(hot.r, hot.g, hot.b, 0);
                return px;
            }
            double pos = 0.99 * (positive.Length - 1);
            int lo = (int)Math.Floor(pos);
            int hi = Math.Min(lo + 1, positive.Length - 1);
            double p99 = positive[lo] + (positive[hi] - positive[lo]) * (pos - lo);
            for (int i = 0; i < px.Length; i++)
            {
                double v = values[i] > 0 ? Math.Min(1.0, values[i] / p99) : 0;
                px[i] = new Color32(hot.r, hot.g, hot.b, (byte)Math.Round(v * MaxAlpha));
            }
            return px;
        }

        public static Texture2D ToTexture(Color32[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
