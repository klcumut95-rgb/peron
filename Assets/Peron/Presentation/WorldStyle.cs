using Peron.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Peron.Presentation
{
    /// <summary>
    /// Sahne havasÄ±: yumuÅŸak gÃ¶lgeli gÃ¼neÅŸ, Ã¼Ã§ renkli ortam Ä±ÅŸÄ±ÄŸÄ±, uzaklÄ±k sisi ve tilt-shift (Bokeh alan
    /// derinliÄŸi). Odak her karede kameraâ€“hedef mesafesine ayarlanÄ±r (SetFocus).
    /// </summary>
    public sealed class WorldStyle : MonoBehaviour
    {
        public Light Sun { get; private set; }
        public Light Fill { get; private set; }
        public Camera Camera { get; private set; }
        /// <summary>En son uygulanan görünüm (duman testi ve testler okur).</summary>
        public DayLook Look { get; private set; }
        public DepthOfField DepthOfField { get; private set; }

        public static WorldStyle Apply(Camera cam)
        {
            var go = new GameObject("WorldStyle");
            var style = go.AddComponent<WorldStyle>();

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(go.transform, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            style.Sun = sun;

            // Dolgu ışığı: güneşin tersinden, gölgesiz. Gölgedeki cepheler ortam probuna bağlı kalmasın
            // (çalışma anında kurulan sahnede prob her ortamda güncellenmiyor).
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(go.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(30f, 215f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.shadows = LightShadows.None;
            style.Fill = fill;
            style.Camera = cam;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focalLength.Override(160f);
            dof.aperture.Override(5.6f);
            style.DepthOfField = dof;
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.15f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var color = profile.Add<ColorAdjustments>(true);
            color.colorFilter.Override(new Color(1f, 0.985f, 0.96f));
            color.saturation.Override(6f);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            style.ApplyLook(DayCycle.Noon);   // öğle: bugünkü sahne (gece/gündüz bunu her karede değiştirir)
            DynamicGI.UpdateEnvironment();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.nearClipPlane = 5f;
                cam.farClipPlane = 250_000f;
                cam.fieldOfView = 35f;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.renderShadows = true;
            }
            return style;
        }

        /// <summary>Işık, ortam (SH dahil), sis ve gök rengini görünüme göre yazar.</summary>
        public void ApplyLook(DayLook l)
        {
            Look = l;
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.Euler(l.SunPitch, DayCycle.SunYaw, 0f);
                Sun.color = l.SunColor;
                Sun.intensity = l.SunIntensity;
            }
            if (Fill != null)
            {
                Fill.color = l.FillColor;
                Fill.intensity = l.FillIntensity;
            }
            RenderSettings.ambientSkyColor = l.AmbientSky;
            RenderSettings.ambientEquatorColor = l.AmbientEquator;
            RenderSettings.ambientGroundColor = l.AmbientGround;
            // Çalışma anında kurulan sahnede ortam probu kendiliğinden hesaplanmaz: SH'yi doğrudan kur.
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(l.AmbientEquator);
            sh.AddDirectionalLight(Vector3.up, l.AmbientSky - l.AmbientEquator, 1f);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fogColor = l.Sky;
            if (Camera != null) Camera.backgroundColor = l.Sky;
        }

        /// <summary>Odak ve sis kameraâ€“hedef mesafesine gÃ¶re.</summary>
        public void SetFocus(float distance)
        {
            if (DepthOfField != null) DepthOfField.focusDistance.Override(distance);
            RenderSettings.fogStartDistance = distance * 1.6f;
            RenderSettings.fogEndDistance = distance * 5f;
        }
    }
}
