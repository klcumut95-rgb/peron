using Peron.Game;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>
    /// Durak: beyaz silindir (çap 140 m, aktarmada 180 m; yükseklik 14 m) + hat renginde taban halkası.
    /// Yerleştirmede 250 ms pop (OutBack) ve 300 ms'lik genişleyip sönen halka dalgası.
    /// </summary>
    public sealed class StationVisual : MonoBehaviour
    {
        public const float Diameter = 140f, InterchangeDiameter = 180f, Height = 14f;
        public const float PopSeconds = 0.25f, WaveSeconds = 0.3f, WaveMaxScale = 2.2f;

        Transform _body, _ring, _wave;
        Material _waveMaterial;
        float _elapsed;
        Color _waveColor;

        public bool Interchange { get; private set; }

        public void Init(Vector3 center, Color lineColor, bool interchange)
        {
            transform.position = center;
            var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            _ring = Part("ring", cylinder, Materials.Lit(lineColor));
            _body = Part("body", cylinder, Materials.Lit(Color.white));
            _waveColor = lineColor;
            _waveMaterial = new Material(Materials.Transparent(lineColor));
            _wave = Part("wave", cylinder, _waveMaterial);
            SetInterchange(interchange);
            transform.localScale = Vector3.zero;
            _elapsed = 0;
        }

        public void SetInterchange(bool interchange)
        {
            Interchange = interchange;
            float d = interchange ? InterchangeDiameter : Diameter;
            // Unity silindiri: yükseklik 2, çap 1
            _body.localScale = new Vector3(d, Height / 2, d);
            _ring.localScale = new Vector3(d + 50f, Height / 4, d + 50f);
            _ring.localPosition = new Vector3(0, -Height / 4, 0);
            _wave.localScale = new Vector3(d, 0.5f, d);
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (!(dt > 0) || _body == null) return;
            if (_elapsed > Mathf.Max(PopSeconds, WaveSeconds)) return;
            _elapsed += dt;
            float pop = Easing.OutBack(_elapsed / PopSeconds);
            transform.localScale = Vector3.one * pop;

            float w = Mathf.Clamp01(_elapsed / WaveSeconds);
            float d = Interchange ? InterchangeDiameter : Diameter;
            float s = Mathf.Lerp(1f, WaveMaxScale, Easing.OutCubic(w));
            _wave.localScale = new Vector3(d * s, 0.5f, d * s);
            var c = _waveColor;
            c.a = 1f - w;
            _waveMaterial.color = c;
            _wave.gameObject.SetActive(w < 1f);
        }

        Transform Part(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        void OnDestroy()
        {
            if (_waveMaterial != null) Destroy(_waveMaterial);
        }
    }
}
