using System.Collections.Generic;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Peron.Presentation
{
    /// <summary>
    /// Hat başına araçları VehicleSchedule ile konumlar ve tek instanced çağrıyla çizer. Araç: 90×28×24 m kutu,
    /// hat renginin açığı, tüpün üstünde, yönü tüp teğetinden.
    /// </summary>
    public sealed class VehicleRenderer : MonoBehaviour
    {
        public static readonly Vector3 VehicleSize = new Vector3(28f, 24f, 90f);

        sealed class Entry
        {
            public LineVisual Visual;
            public float[] Stops;
            public int Vehicles;
            public float Speed;
            public bool Loop;
            public Material Material;
            public Matrix4x4[] Matrices;
        }

        readonly List<Entry> _entries = new List<Entry>();
        Mesh _cube;
        float _time;

        public int LineCount => _entries.Count;

        /// <summary>Hattı kaydeder ya da kayıtlıysa araç sayısını/hızını günceller. Araçsız hatta araç çizilmez.</summary>
        public void Register(LineVisual visual, Line line, LineService service)
        {
            int vehicles = Mathf.Clamp(service.Vehicles, 0, 512);
            float speed = (float)(service.SpeedKmh / 3.6) * VehicleSchedule.VisualSpeedFactor;
            var e = _entries.Find(x => x.Visual == visual);
            if (e == null)
            {
                var stops = new float[visual.StopDistances.Count];
                for (int i = 0; i < stops.Length; i++) stops[i] = visual.StopDistances[i];
                e = new Entry
                {
                    Visual = visual,
                    Stops = stops,
                    Loop = line.Stops.Count >= 4 && line.Stops[0] == line.Stops[line.Stops.Count - 1],
                    Material = Materials.Lit(Color.Lerp(visual.Color, Color.white, 0.45f)),
                };
                _entries.Add(e);
            }
            e.Vehicles = vehicles;
            e.Speed = speed;
            if (e.Matrices == null || e.Matrices.Length != vehicles) e.Matrices = new Matrix4x4[vehicles];
        }

        public int VehiclesOf(LineVisual visual) => _entries.Find(x => x.Visual == visual)?.Vehicles ?? 0;

        public void Unregister(LineVisual visual) => _entries.RemoveAll(e => e.Visual == visual || e.Visual == null);

        void Update()
        {
            _time += Time.deltaTime;
            if (_cube == null) _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            _entries.RemoveAll(e => e.Visual == null);
            foreach (var e in _entries)
            {
                if (e.Visual.GrowProgress < 1f || e.Vehicles == 0) continue;
                for (int i = 0; i < e.Vehicles; i++)
                {
                    var (d, dir) = VehicleSchedule.PositionAt(e.Stops, e.Vehicles, i, _time, e.Speed, e.Loop);
                    e.Visual.Evaluate(d, out var pos, out var tan);
                    pos.y += LineVisual.TubeRadius + VehicleSize.y / 2;
                    var fwd = new Vector3(tan.x, 0, tan.z) * dir;
                    var rot = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd) : Quaternion.identity;
                    e.Matrices[i] = Matrix4x4.TRS(pos, rot, VehicleSize);
                }
                var rp = new RenderParams(e.Material) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
                Graphics.RenderMeshInstanced(rp, _cube, 0, e.Matrices, e.Vehicles);
            }
        }
    }
}
