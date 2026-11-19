using NUnit.Framework;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class HeatmapTextureTests
    {
        static readonly Color32 Hot = new Color32(230, 80, 40, 255);

        [Test]
        public void Heatmap_ZeroIsTransparent()
        {
            var px = HeatmapTexture.Build(new double[6], 3, 2, Hot);
            Assert.AreEqual(6, px.Length);
            foreach (var p in px) Assert.AreEqual(0, p.a);
        }

        [Test]
        public void Heatmap_P99Saturates()
        {
            var values = new double[200];
            for (int i = 0; i < values.Length; i++) values[i] = i;       // p99 ≈ 197
            values[199] = 1_000_000;                                   // aykırı değer doygunluğu bozmamalı
            var px = HeatmapTexture.Build(values, 20, 10, Hot);
            Assert.AreEqual(HeatmapTexture.MaxAlpha, px[199].a);
            Assert.AreEqual(HeatmapTexture.MaxAlpha, px[198].a);
            Assert.That(px[100].a, Is.InRange(95, 110));
            Assert.AreEqual(0, px[0].a);
            Assert.AreEqual(Hot.r, px[100].r);
        }
    }
}
