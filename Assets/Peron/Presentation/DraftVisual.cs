using System.Collections.Generic;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>
    /// Çizilmekte olan hattın önizlemesi: her taslak durağa bir işaret ve aralarında yol. Coğrafya sorunu ya da
    /// yetersiz bütçe varsa kırmızı. Her karede LineEditor taslağından yeniden kurulur.
    /// </summary>
    public sealed class DraftVisual : MonoBehaviour
    {
        public const float Y = 70f, PathWidth = 30f, MarkerDiameter = 110f;
        public static readonly Color OkColor = new Color(0.18f, 0.19f, 0.28f, 0.85f);
        public static readonly Color ErrorColor = new Color(0.9f, 0.25f, 0.2f, 0.9f);

        LineEditor _editor;
        Treasury _treasury;
        readonly List<GameObject> _markers = new List<GameObject>();
        Material _pathMaterial;
        Mesh _cylinder;

        public LineRenderer Path { get; private set; }
        public int VisibleMarkers { get; private set; }

        public void Init(LineEditor editor, Treasury treasury = null)
        {
            _editor = editor;
            _treasury = treasury;
            var pathGo = new GameObject("draft_path");
            pathGo.transform.SetParent(transform, false);
            pathGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // TransformZ hizası: şerit yere paralel
            Path = pathGo.AddComponent<LineRenderer>();
            _pathMaterial = new Material(Materials.Transparent(OkColor));
            Path.sharedMaterial = _pathMaterial;
            Path.widthMultiplier = PathWidth;
            Path.useWorldSpace = true;
            Path.numCornerVertices = 4;
            Path.alignment = LineAlignment.TransformZ;
            Path.positionCount = 0;
            _cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        }

        void LateUpdate() => Sync();

        public void Sync()
        {
            if (_editor == null) return;
            var draft = _editor.IsDrawing ? _editor.Draft : (IReadOnlyList<DraftStop>)new DraftStop[0];
            bool bad = draft.Count >= 2 && (_editor.PreviewIssue != GeographyIssue.None
                                            || (_treasury != null && _editor.PreviewCost > _treasury.Balance));
            var color = bad ? ErrorColor : OkColor;

            Path.positionCount = draft.Count;
            for (int i = 0; i < draft.Count; i++)
                Path.SetPosition(i, new Vector3((float)draft[i].Position.X, Y, (float)draft[i].Position.Y));
            Path.startColor = Path.endColor = color;
            _pathMaterial.color = color;

            while (_markers.Count < draft.Count) _markers.Add(NewMarker());
            for (int i = 0; i < _markers.Count; i++)
            {
                bool on = i < draft.Count;
                _markers[i].SetActive(on);
                if (on) _markers[i].transform.position = new Vector3((float)draft[i].Position.X, Y, (float)draft[i].Position.Y);
            }
            VisibleMarkers = draft.Count;
        }

        GameObject NewMarker()
        {
            var go = new GameObject("draft_stop");
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(MarkerDiameter, 3f, MarkerDiameter);
            go.AddComponent<MeshFilter>().sharedMesh = _cylinder;
            go.AddComponent<MeshRenderer>().sharedMaterial = Materials.Lit(Color.white);
            return go;
        }

        void OnDestroy()
        {
            if (_pathMaterial == null) return;
            if (Application.isPlaying) Destroy(_pathMaterial);
            else DestroyImmediate(_pathMaterial);
        }
    }
}
