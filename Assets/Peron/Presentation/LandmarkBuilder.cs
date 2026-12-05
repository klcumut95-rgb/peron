using System.Collections.Generic;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Peron.Presentation
{
    /// <summary>
    /// Simge yapıların low-poly maketleri: Unity'nin yerleşik küp/silindir/küre ağlarından, çarpıştırıcısız (haritaya
    /// tıklamayı engellemez). Gövdeler bina gibi krem ve gece pencere ışığıyla yanar; çatılar/kubbeler koyu vurgulu.
    /// Okunsun diye gerçek ölçünün Exaggeration katı; köprüler gerçek kule konumları arasında kurulur.
    /// </summary>
    public static class LandmarkBuilder
    {
        public const float Exaggeration = 2.5f;
        public static readonly Color Body = new Color(0.96f, 0.93f, 0.86f);
        public static readonly Color Roof = new Color(0.36f, 0.40f, 0.52f);
        public static readonly Color Stone = new Color(0.84f, 0.78f, 0.68f);
        public static readonly Color BridgeColor = new Color(0.93f, 0.35f, 0.30f);

        static Mesh _cube, _cylinder, _sphere;

        public static GameObject Build(string cityId, Transform parent)
        {
            var root = new GameObject("Landmarks");
            if (parent != null) root.transform.SetParent(parent, false);
            _cube ??= Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            _cylinder ??= Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            _sphere ??= Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            foreach (var l in LandmarkCatalog.For(cityId))
            {
                var go = new GameObject("landmark_" + l.Id);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3((float)l.A.X, WorldBuilder.LandY, (float)l.A.Y);
                switch (l.Kind)
                {
                    case LandmarkKind.StoneTower: StoneTower(go.transform); break;
                    case LandmarkKind.MaidenTower: MaidenTower(go.transform); break;
                    case LandmarkKind.DomedMonument: DomedMonument(go.transform); break;
                    case LandmarkKind.SuspensionBridge: Bridge(go.transform, l); break;
                    case LandmarkKind.Mausoleum: Mausoleum(go.transform); break;
                    case LandmarkKind.TvTower: TvTower(go.transform); break;
                    case LandmarkKind.ClockTower: ClockTower(go.transform); break;
                    case LandmarkKind.Elevator: Elevator(go.transform); break;
                }
            }
            return root;
        }

        // --- Parçalar (ölçüler gerçek metre; Exaggeration ile büyür) ---

        /// <summary>Galata: taş silindir gövde, ince balkon halkası, kademeli konik çatı.</summary>
        static void StoneTower(Transform t)
        {
            Cyl(t, 0, 52, 9, Materials.Windows(Stone));
            Cyl(t, 52, 3, 11, Materials.Lit(Body));
            Cone(t, 55, 22, 9.5f, Materials.Lit(Roof));
        }

        /// <summary>Kız Kulesi: kayalık ada tabanı, kare yapı, ince kule ve sivri çatı.</summary>
        static void MaidenTower(Transform t)
        {
            Cyl(t, -6, 10, 22, Materials.Lit(Stone));
            Box(t, new Vector3(0, 4, 0), new Vector3(26, 10, 18), Materials.Windows(Body));
            Cyl(t, 4, 26, 11, Materials.Windows(Body));
            Cone(t, 30, 10, 12, Materials.Lit(Roof));
        }

        /// <summary>Ayasofya: kare kütle, büyük kubbe, köşelerde dört ince minare.</summary>
        static void DomedMonument(Transform t)
        {
            Box(t, new Vector3(0, 0, 0), new Vector3(78, 24, 72), Materials.Windows(new Color(0.93f, 0.80f, 0.70f)));
            // Yarım kubbeler (doğu-batı) ve ana kubbe: kare kütlenin ortasında, kenarlara taşmaz
            foreach (float x in new[] { -18f, 18f })
            {
                var h = new GameObject("half_dome").transform;
                h.SetParent(t, false);
                h.localPosition = new Vector3(x, 0, 0) * Exaggeration;
                Dome(h, 24, 13, Materials.Lit(Roof));
            }
            Cyl(t, 24, 7, 18, Materials.Lit(Body));
            Dome(t, 31, 16, Materials.Lit(Roof));
            foreach (var (x, z) in new[] { (-44f, -40f), (44f, -40f), (-44f, 40f), (44f, 40f) })
            {
                var m = new GameObject("minaret").transform;
                m.SetParent(t, false);
                m.localPosition = new Vector3(x, 0, z) * Exaggeration;
                Cyl(m, 0, 58, 4, Materials.Lit(Body));
                Cone(m, 58, 8, 4, Materials.Lit(Roof));
            }
        }

        /// <summary>Anıtkabir: geniş basamaklı platform, sütunlu dikdörtgen kütle (sütunlar ince kutular).</summary>
        static void Mausoleum(Transform t)
        {
            Box(t, new Vector3(0, 0, 0), new Vector3(110, 6, 70), Materials.Lit(Stone));
            Box(t, new Vector3(0, 6, 0), new Vector3(72, 18, 42), Materials.Windows(Body));
            for (int i = 0; i < 10; i++)
            {
                float x = -36 + i * 8;
                Box(t, new Vector3(x, 6, -23), new Vector3(2.4f, 18, 2.4f), Materials.Lit(Body));
                Box(t, new Vector3(x, 6, 23), new Vector3(2.4f, 18, 2.4f), Materials.Lit(Body));
            }
            Box(t, new Vector3(0, 24, 0), new Vector3(78, 4, 48), Materials.Lit(Stone));
        }

        /// <summary>Atakule: ince gövde, tepede disk biçimli gözlem katı ve anten.</summary>
        static void TvTower(Transform t)
        {
            Cyl(t, 0, 100, 6, Materials.Windows(Body));
            Cyl(t, 100, 14, 22, Materials.Windows(Body));
            Dome(t, 114, 15, Materials.Lit(Roof));
            Cyl(t, 120, 16, 1.2f, Materials.Lit(Roof));
        }

        /// <summary>İzmir Saat Kulesi: sekizgen kademeler (silindir), üstte kubbe.</summary>
        static void ClockTower(Transform t)
        {
            Box(t, new Vector3(0, 0, 0), new Vector3(16, 2, 16), Materials.Lit(Stone));
            Cyl(t, 2, 8, 6, Materials.Windows(Body));
            Cyl(t, 10, 7, 5, Materials.Windows(Body));
            Cyl(t, 17, 6, 4, Materials.Windows(Body));
            Dome(t, 23, 4, Materials.Lit(Roof));
        }

        /// <summary>Asansör: yamaca yaslanan kare kule ve üstte geniş seyir terası.</summary>
        static void Elevator(Transform t)
        {
            Box(t, new Vector3(0, 0, 0), new Vector3(9, 50, 9), Materials.Windows(new Color(0.88f, 0.70f, 0.58f)));
            Box(t, new Vector3(0, 50, 6), new Vector3(16, 6, 22), Materials.Windows(Body));
        }

        /// <summary>
        /// Asma köprü: A ve B kuleleri (gerçek konum), kuleler arası ve dışa uzanan tabliye, iki yanda kuleden kuleye
        /// sarkan ana kablolar (parçalı kutularla). Kule ve tabliye boyları yükseklik abartısıyla çarpılır.
        /// </summary>
        static void Bridge(Transform t, Landmark l)
        {
            var b = l.B ?? l.A;
            var a3 = Vector3.zero;
            var b3 = new Vector3((float)(b.X - l.A.X), 0, (float)(b.Y - l.A.Y));
            float span = b3.magnitude;
            if (span < 1f) return;
            var dir = b3 / span;
            var side = new Vector3(-dir.z, 0, dir.x);
            float deckY = 64f * Exaggeration * 0.6f, towerH = 165f * Exaggeration * 0.6f, half = 18f * Exaggeration;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var red = Materials.Lit(BridgeColor);
            var deck = Materials.Lit(Body);

            // Tabliye: kuleler arası + her yanda açıklığın %35'i kadar yaklaşım
            float ext = span * 0.35f;
            Raw(t, "deck", _cube, (a3 + b3) / 2 + Vector3.up * deckY, rot, new Vector3(half * 2, 6f, span + 2 * ext), deck);
            foreach (var p in new[] { a3, b3 })
            {
                foreach (float s in new[] { -1f, 1f })
                    Raw(t, "tower", _cube, p + side * (s * half) + Vector3.up * (towerH / 2), rot, new Vector3(8f, towerH, 10f), red);
                Raw(t, "tower_beam", _cube, p + Vector3.up * (towerH - 6f), rot, new Vector3(half * 2 + 8f, 5f, 8f), red);
            }
            // Ana kablo: kule tepelerinden tabliyenin biraz üstüne sarkan parabol, 16 parça
            const int seg = 16;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 prev = default;
                for (int i = 0; i <= seg; i++)
                {
                    float u = i / (float)seg;
                    float sag = 4f * u * (1 - u);   // 0 uçlarda, 1 ortada
                    var p = Vector3.Lerp(a3, b3, u) + side * (s * half) + Vector3.up * Mathf.Lerp(towerH, deckY + 8f, sag);
                    if (i > 0) Segment(t, prev, p, 2.2f, red);
                    prev = p;
                }
            }
        }

        // --- Yardımcılar ---

        /// <summary>Taban yüksekliği y'den başlayan, h boylu, yarıçapı r olan silindir (gerçek metre).</summary>
        static void Cyl(Transform t, float y, float h, float r, Material mat)
        {
            float e = Exaggeration;
            // Unity silindiri: yükseklik 2, çap 1
            Raw(t, "cyl", _cylinder, new Vector3(0, (y + h / 2) * e, 0), Quaternion.identity, new Vector3(2 * r * e, h * e / 2, 2 * r * e), mat);
        }

        /// <summary>Koni yaklaşık: daralan üç silindir kademesi.</summary>
        static void Cone(Transform t, float y, float h, float r, Material mat)
        {
            for (int i = 0; i < 3; i++)
                Cyl(t, y + i * h / 3, h / 3, r * (1 - i / 3f) * 0.95f + 0.5f, mat);
        }

        /// <summary>y yüksekliğine oturan yarım küre benzeri kubbe (basık küre).</summary>
        static void Dome(Transform t, float y, float r, Material mat)
        {
            float e = Exaggeration;
            Raw(t, "dome", _sphere, new Vector3(0, y * e, 0), Quaternion.identity, new Vector3(2 * r * e, r * e * 1.3f, 2 * r * e), mat);
        }

        /// <summary>Tabanı y'de, merkezi (x,z)'de kutu (gerçek metre).</summary>
        static void Box(Transform t, Vector3 baseCenter, Vector3 size, Material mat)
        {
            float e = Exaggeration;
            Raw(t, "box", _cube, new Vector3(baseCenter.x, baseCenter.y + size.y / 2, baseCenter.z) * e, Quaternion.identity, size * e, mat);
        }

        static void Segment(Transform t, Vector3 from, Vector3 to, float thickness, Material mat)
        {
            var d = to - from;
            Raw(t, "cable", _cube, (from + to) / 2, Quaternion.LookRotation(d.normalized, Vector3.up),
                new Vector3(thickness, thickness, d.magnitude), mat);
        }

        static void Raw(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        /// <summary>Kurulan maketlerin parça sayısı (test ve duman için).</summary>
        public static int PartCount(GameObject root) => root.GetComponentsInChildren<MeshRenderer>().Length;
    }
}
