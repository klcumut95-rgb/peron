using System;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>Bir andaki sahne ışığı: güneş, dolgu, üç renkli ortam, gök/sis rengi ve gece miktarı (0 gündüz – 1 gece).</summary>
    public struct DayLook
    {
        public Color SunColor;
        public float SunIntensity;
        /// <summary>Güneşin yükselme açısı (derece; yön sabit).</summary>
        public float SunPitch;
        public Color FillColor;
        public float FillIntensity;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color Sky;
        public float Night;

        public static DayLook Lerp(DayLook a, DayLook b, float t) => new DayLook
        {
            SunColor = Color.Lerp(a.SunColor, b.SunColor, t),
            SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t),
            SunPitch = Mathf.Lerp(a.SunPitch, b.SunPitch, t),
            FillColor = Color.Lerp(a.FillColor, b.FillColor, t),
            FillIntensity = Mathf.Lerp(a.FillIntensity, b.FillIntensity, t),
            AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
            AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
            AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
            Sky = Color.Lerp(a.Sky, b.Sky, t),
            Night = Mathf.Lerp(a.Night, b.Night, t),
        };
    }

    /// <summary>
    /// Gece/gündüz döngüsü (docs/specs/2026-12-02-gece-gunduz-tasarim.md). Bir oyun günü = bir döngü; kesir 0 sabahtır
    /// (yeni gün aydınlık başlar). Gündüz %55, akşam %10, gece %25, şafak %10. Saf: her kesre tek görünüm.
    /// </summary>
    public static class DayCycle
    {
        public const float DuskStart = 0.50f, NightStart = 0.60f, NightEnd = 0.85f, DawnEnd = 0.95f;
        /// <summary>Ayar kapalıyken kullanılan kesir (öğle platosunun ortası).</summary>
        public const float NoonFraction = 0.25f;
        /// <summary>Güneşin sabit yönü (derece).</summary>
        public const float SunYaw = 35f;

        /// <summary>Öğle: bugünkü sahne ayarlarının aynısı (WorldStyle bunu kurar).</summary>
        public static readonly DayLook Noon = new DayLook
        {
            SunColor = new Color(1f, 0.96f, 0.9f), SunIntensity = 0.95f, SunPitch = 50f,
            FillColor = new Color(0.82f, 0.88f, 1f), FillIntensity = 0.45f,
            AmbientSky = new Color(0.40f, 0.41f, 0.44f),
            AmbientEquator = new Color(0.36f, 0.35f, 0.33f),
            AmbientGround = new Color(0.22f, 0.21f, 0.20f),
            Sky = new Color32(0xF4, 0xEF, 0xE4, 0xFF),
            Night = 0f,
        };

        public static readonly DayLook Sunset = new DayLook
        {
            SunColor = new Color(1f, 0.62f, 0.40f), SunIntensity = 0.75f, SunPitch = 14f,
            FillColor = new Color(0.70f, 0.65f, 0.90f), FillIntensity = 0.35f,
            AmbientSky = new Color(0.42f, 0.34f, 0.36f),
            AmbientEquator = new Color(0.40f, 0.30f, 0.26f),
            AmbientGround = new Color(0.18f, 0.15f, 0.14f),
            Sky = new Color(0.96f, 0.74f, 0.62f),
            Night = 0.35f,
        };

        /// <summary>Gece: lacivert ortam, güneş %8 (ay), soğuk dolgu — harita okunur kalır.</summary>
        public static readonly DayLook Night = new DayLook
        {
            SunColor = new Color(0.55f, 0.65f, 1f), SunIntensity = 0.08f, SunPitch = 20f,
            FillColor = new Color(0.45f, 0.55f, 0.90f), FillIntensity = 0.30f,
            AmbientSky = new Color(0.14f, 0.17f, 0.27f),
            AmbientEquator = new Color(0.10f, 0.12f, 0.19f),
            AmbientGround = new Color(0.05f, 0.05f, 0.08f),
            Sky = new Color(0.07f, 0.09f, 0.16f),
            Night = 1f,
        };

        public static readonly DayLook Dawn = new DayLook
        {
            SunColor = new Color(1f, 0.78f, 0.62f), SunIntensity = 0.6f, SunPitch = 14f,
            FillColor = new Color(0.80f, 0.75f, 0.95f), FillIntensity = 0.35f,
            AmbientSky = new Color(0.36f, 0.33f, 0.38f),
            AmbientEquator = new Color(0.36f, 0.31f, 0.30f),
            AmbientGround = new Color(0.17f, 0.15f, 0.15f),
            Sky = new Color(0.95f, 0.80f, 0.76f),
            Night = 0.35f,
        };

        static readonly (float at, DayLook look)[] Keys =
        {
            (0f, Noon), (DuskStart, Noon), ((DuskStart + NightStart) / 2, Sunset), (NightStart, Night),
            (NightEnd, Night), ((NightEnd + DawnEnd) / 2, Dawn), (DawnEnd, Noon), (1f, Noon),
        };

        /// <summary>Günün kesri → görünüm (kesir [0,1) dışına taşarsa sarılır; NaN öğle sayılır).</summary>
        public static DayLook Evaluate(double fraction)
        {
            if (double.IsNaN(fraction) || double.IsInfinity(fraction)) return Noon;
            float f = (float)(fraction - Math.Floor(fraction));
            for (int i = 1; i < Keys.Length; i++)
            {
                if (f > Keys[i].at) continue;
                var (a0, a) = Keys[i - 1];
                var (b0, b) = Keys[i];
                float t = b0 > a0 ? (f - a0) / (b0 - a0) : 0f;
                return DayLook.Lerp(a, b, Easing(t));
            }
            return Noon;
        }

        /// <summary>Anahtar kareler arası yumuşak geçiş (smoothstep).</summary>
        static float Easing(float t) => t * t * (3f - 2f * t);
    }
}
