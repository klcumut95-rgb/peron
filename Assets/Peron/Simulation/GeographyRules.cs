using System;
using System.Collections.Generic;

namespace Peron.Simulation
{
    public enum GeographyIssue
    {
        None,
        StationInWater,
        FerryStationNotCoastal,
        SurfaceCrossesWater,
        BridgeTooLong,
        FerryRouteOverLand,
    }

    /// <summary>
    /// Hattın coğrafyaya uygunluğu. Kara hatlarında duraklar karada olmalı; yüzey hattı en çok 800 m kesintisiz
    /// su geçer (kısa köprü, ör. Galata Köprüsü), viyadük en çok 2 km, tünel serbesttir. Vapur iskeleleri kıyıda olmalı ve
    /// güzergâhın çoğu suda kalmalıdır. İlk bulunan sorun döner (önce duraklar, sonra segmentler).
    /// </summary>
    public static class GeographyRules
    {
        public const double SampleStepMeters = 25;
        public const double MaxBridgeWaterMeters = 2000;
        /// <summary>Yüzey hattının (tramvay, banliyö, metrobüs, oyuncu hatları dahil) geçebileceği en uzun
        /// kesintisiz su: kısa köprü. Viyadükle aynı biçimde ölçülür (segment içinde ardışık su örnekleri).</summary>
        public const double MaxSurfaceBridgeWaterMeters = 800;
        public const double FerryCoastRadiusMeters = 300;
        public const double FerryMinWaterShare = 0.6;

        public static GeographyIssue Check(TransitMode mode, Elevation elevation, IReadOnlyList<Float2> stops,
            TerrainMask mask)
        {
            if (stops == null) throw new ArgumentNullException(nameof(stops));
            if (mask == null) throw new ArgumentNullException(nameof(mask));
            bool ferry = mode == TransitMode.Ferry;

            foreach (var s in stops)
            {
                if (ferry ? !IsCoastal(s, mask) : !mask.IsLand(s))
                    return ferry ? GeographyIssue.FerryStationNotCoastal : GeographyIssue.StationInWater;
            }

            int samples = 0, waterSamples = 0;
            for (int i = 0; i + 1 < stops.Count; i++)
            {
                var a = stops[i];
                var b = stops[i + 1];
                double len = Float2.Distance(a, b);
                int n = Math.Max(1, (int)Math.Ceiling(len / SampleStepMeters));
                double step = len / n, run = 0;
                for (int k = 0; k <= n; k++)
                {
                    double t = (double)k / n;
                    bool land = mask.IsLand(new Float2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                    samples++;
                    if (land) { run = 0; continue; }
                    waterSamples++;
                    run += step;
                    if (ferry) continue;
                    if (elevation == Elevation.Surface && run > MaxSurfaceBridgeWaterMeters) return GeographyIssue.SurfaceCrossesWater;
                    if (elevation == Elevation.Viaduct && run > MaxBridgeWaterMeters) return GeographyIssue.BridgeTooLong;
                }
            }

            if (ferry && samples > 0 && (double)waterSamples / samples < FerryMinWaterShare)
                return GeographyIssue.FerryRouteOverLand;
            return GeographyIssue.None;
        }

        /// <summary>İskele: merkez ve 8 yönde 100/200/300 m'lik halkalarda hem kara hem su görülmeli.</summary>
        static bool IsCoastal(Float2 p, TerrainMask mask)
        {
            bool land = mask.IsLand(p), water = !land;
            for (int ring = 1; ring <= 3 && !(land && water); ring++)
            {
                double r = FerryCoastRadiusMeters * ring / 3;
                for (int d = 0; d < 8; d++)
                {
                    double ang = d * Math.PI / 4;
                    if (mask.IsLand(new Float2(p.X + r * Math.Cos(ang), p.Y + r * Math.Sin(ang)))) land = true;
                    else water = true;
                }
            }
            return land && water;
        }
    }
}
