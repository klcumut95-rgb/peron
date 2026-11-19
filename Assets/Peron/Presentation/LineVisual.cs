using System.Collections.Generic;
using Peron.Game;
using Peron.Simulation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

namespace Peron.Presentation
{
    /// <summary>
    /// Hat tüpü: durak konumlarından spline; her ara durakta köşeyi yumuşatan 2 ek düğüm (en çok 120 m geride
    /// ve ileride). Tüp 45 m yarıçaplı, 10 kenarlı; yerleştirmede 400 ms'de baştan sona büyür (OutCubic).
    /// Yüzey ve yer altı tüpü 6 m, viyadük 40 m üstte oturur (her 400 m'de krem sütun); yer altı yarı saydam.
    /// </summary>
    public sealed class LineVisual : MonoBehaviour
    {
        public const float TubeRadius = 45f, CornerRadius = 120f, GrowSeconds = 0.4f, PillarSpacing = 400f;
        public const int TubeSides = 10;

        float _elapsed;
        Mesh _mesh;
        float[] _stopDistances;

        public Spline Spline { get; private set; }
        public Mesh TubeMesh => _mesh;
        public float GrowProgress { get; private set; }
        public float CenterHeight { get; private set; }
        public float PolylineLength { get; private set; }
        public IReadOnlyList<float> StopDistances => _stopDistances;
        public LineId LineId { get; private set; }
        public Color Color { get; private set; }

        public static float BaseHeightFor(Elevation e) => e == Elevation.Viaduct ? 40f : 6f;

        public void Init(Line line, IReadOnlyList<Float2> stopPositions, Color color)
        {
            LineId = line.Id;
            Color = color;
            CenterHeight = BaseHeightFor(line.Elevation) + TubeRadius;
            Spline = BuildSpline(stopPositions, CenterHeight);

            _stopDistances = new float[stopPositions.Count];
            for (int i = 1; i < stopPositions.Count; i++)
                _stopDistances[i] = _stopDistances[i - 1] + (float)Float2.Distance(stopPositions[i - 1], stopPositions[i]);
            PolylineLength = _stopDistances[_stopDistances.Length - 1];

            _mesh = new Mesh { name = "line_" + line.Id.Value, indexFormat = IndexFormat.UInt32 };
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            if (line.Elevation == Elevation.Underground)
            {
                Color.RGBToHSV(color, out float h, out float s, out float v);
                var ghost = Color.HSVToRGB(h, s * 0.55f, Mathf.Min(1f, v * 1.05f));
                ghost.a = 0.55f;
                r.sharedMaterial = Materials.Transparent(ghost);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                r.sharedMaterial = Materials.Lit(color);
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            if (line.Elevation == Elevation.Viaduct) BuildPillars(stopPositions);

            GrowProgress = 0;
            _elapsed = 0;
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (_mesh == null || GrowProgress >= 1f || !(dt > 0)) return;
            _elapsed += dt;
            GrowProgress = Mathf.Min(1f, _elapsed / GrowSeconds);
            Rebuild();
        }

        void Rebuild()
        {
            float end = Easing.OutCubic(GrowProgress);
            if (end <= 1e-4f) { _mesh.Clear(); return; }
            int segments = Mathf.Clamp((int)(Spline.GetLength() / 80f), 8, 1500);
            SplineMesh.Extrude(Spline, _mesh, TubeRadius, TubeSides, segments, true, new float2(0, end));
            _mesh.RecalculateBounds();
        }

        /// <summary>Hat başından (durak-arası düz uzaklıkla) <paramref name="distance"/> metredeki dünya noktası.</summary>
        public void Evaluate(float distance, out Vector3 position, out Vector3 tangent)
        {
            float t = PolylineLength > 0 ? Mathf.Clamp01(distance / PolylineLength) : 0;
            SplineUtility.Evaluate(Spline, t, out float3 p, out float3 tan, out _);
            position = transform.TransformPoint(p);
            tangent = math.lengthsq(tan) > 1e-8f ? (Vector3)math.normalize(tan) : Vector3.forward;
        }

        static Spline BuildSpline(IReadOnlyList<Float2> stops, float y)
        {
            var spline = new Spline();
            int n = stops.Count;
            for (int i = 0; i < n; i++)
            {
                var p = ToV(stops[i], y);
                bool interior = i > 0 && i < n - 1;
                if (!interior)
                {
                    spline.Add(new BezierKnot(p), TangentMode.Linear);
                    continue;
                }
                var prev = ToV(stops[i - 1], y);
                var next = ToV(stops[i + 1], y);
                float inLen = math.distance(prev, p), outLen = math.distance(p, next);
                float back = math.min(CornerRadius, 0.4f * inLen), fwd = math.min(CornerRadius, 0.4f * outLen);
                spline.Add(new BezierKnot(p + math.normalizesafe(prev - p) * back), TangentMode.Linear);
                spline.Add(new BezierKnot(p), TangentMode.AutoSmooth);
                spline.Add(new BezierKnot(p + math.normalizesafe(next - p) * fwd), TangentMode.Linear);
            }
            return spline;
        }

        void BuildPillars(IReadOnlyList<Float2> stops)
        {
            var pillars = new GameObject("pillars");
            pillars.transform.SetParent(transform, false);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mat = Materials.Lit(Palette.Building);
            float top = CenterHeight - TubeRadius;
            float carry = PillarSpacing / 2;
            for (int i = 1; i < stops.Count; i++)
            {
                var a = ToV(stops[i - 1], 0);
                var b = ToV(stops[i], 0);
                float seg = math.distance(a, b);
                for (float d = carry; d < seg; d += PillarSpacing)
                {
                    var p = math.lerp(a, b, d / seg);
                    var go = new GameObject("pillar");
                    go.transform.SetParent(pillars.transform, false);
                    go.transform.localPosition = new Vector3(p.x, top / 2, p.z);
                    go.transform.localScale = new Vector3(6f, top, 6f);
                    go.AddComponent<MeshFilter>().sharedMesh = cube;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    carry = d + PillarSpacing - seg;
                }
                if (seg <= carry) carry -= seg;
            }
        }

        static float3 ToV(Float2 p, float y) => new float3((float)p.X, y, (float)p.Y);
    }
}
