using System;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>
    /// Haritada depo binası: istasyonun yanında, türün renginde basık maket kutusu. Aynı istasyondaki farklı türlerin
    /// depoları farklı açılarda durur, birbirine ve istasyona değmez.
    /// </summary>
    public sealed class DepotVisual : MonoBehaviour
    {
        /// <summary>İstasyon görselinin en geniş yarıçapı (aktarma gövdesi + halka).</summary>
        public const float StationRadius = (StationVisual.InterchangeDiameter + 50f) / 2f;
        public const float HalfSize = 40f, Gap = 60f, BoxHeight = 30f;

        public DepotId Id { get; private set; }

        /// <summary>Depo kutusunun merkezi: istasyondan StationRadius + Gap + HalfSize uzakta, tür başına 60° açıyla.</summary>
        public static Float2 Center(Float2 station, TransitMode mode)
        {
            double r = StationRadius + Gap + HalfSize;
            double a = (int)mode * Math.PI / 3.0;
            return new Float2(station.X + r * Math.Cos(a), station.Y + r * Math.Sin(a));
        }

        /// <summary>Nokta, kutunun (kare, kenar 2×HalfSize) radius kadar genişletilmiş alanında mı.</summary>
        public static bool Hits(Float2 center, Float2 p, double radius) =>
            Math.Abs(p.X - center.X) <= HalfSize + radius && Math.Abs(p.Y - center.Y) <= HalfSize + radius;

        public void Init(Depot depot, Float2 stationPos, Color modeColor)
        {
            Id = depot.Id;
            var c = Center(stationPos, depot.Mode);
            transform.position = new Vector3((float)c.X, BoxHeight / 2f, (float)c.Y);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var body = new GameObject("body");
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(2 * HalfSize, BoxHeight, 2 * HalfSize);
            body.AddComponent<MeshFilter>().sharedMesh = cube;
            body.AddComponent<MeshRenderer>().sharedMaterial = Materials.Lit(modeColor);
            var roof = new GameObject("roof");
            roof.transform.SetParent(transform, false);
            roof.transform.localPosition = new Vector3(0, BoxHeight / 2f + 2f, 0);
            roof.transform.localScale = new Vector3(2 * HalfSize - 12f, 4f, 2 * HalfSize - 12f);
            roof.AddComponent<MeshFilter>().sharedMesh = cube;
            roof.AddComponent<MeshRenderer>().sharedMaterial = Materials.Lit(Color.Lerp(modeColor, Color.white, 0.5f));
        }
    }
}
