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
        public DepthOfField DepthOfField { get; private set; }

        public static WorldStyle Apply(Camera cam)
        {
            var go = new GameObject("WorldStyle");
            var style = go.AddComponent<WorldStyle>();

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(go.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(50f, 35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 0.95f;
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
            fill.color = new Color(0.82f, 0.88f, 1f);
            fill.intensity = 0.45f;
            fill.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.40f, 0.41f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.35f, 0.33f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.21f, 0.20f);
            // Çalışma anında kurulan sahnede ortam probu kendiliğinden hesaplanmaz: SH'yi doğrudan kur.
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(RenderSettings.ambientEquatorColor);
            sh.AddDirectionalLight(Vector3.up, RenderSettings.ambientSkyColor - RenderSettings.ambientEquatorColor, 1f);
            RenderSettings.ambientProbe = sh;
            DynamicGI.UpdateEnvironment();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Sky;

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

            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Palette.Sky;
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

        /// <summary>Odak ve sis kameraâ€“hedef mesafesine gÃ¶re.</summary>
        public void SetFocus(float distance)
        {
            if (DepthOfField != null) DepthOfField.focusDistance.Override(distance);
            RenderSettings.fogStartDistance = distance * 1.6f;
            RenderSettings.fogEndDistance = distance * 5f;
        }
    }
}
