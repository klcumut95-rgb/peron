using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// Oyun sahnesinin UI Toolkit kökü: UIDocument kurar, her karede göstergeyi oturumdan yazar ve düğmeleri
    /// GameInput'a bağlar. GameBootstrap.SessionCreated ile kendiliğinden eklenir.
    /// </summary>
    public sealed class GameUi : MonoBehaviour
    {
        GameSession _session;
        GameInput _input;
        UIDocument _doc;

        public HudView Hud { get; private set; }
        public UIDocument Document => _doc;
        public static GameUi Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Hook()
        {
            GameBootstrap.SessionCreated -= Attach;
            GameBootstrap.SessionCreated += Attach;
        }

        static void Attach(GameSession session) => session.gameObject.AddComponent<GameUi>().Init(session);

        public void Init(GameSession session)
        {
            _session = session;
            _input = session.GetComponent<GameInput>();
            var catalog = UiCatalog.Load();
            _doc = CreateDocument(transform, "GameUI", catalog.Panel, catalog.Hud, 0);
            Hud = new HudView(_doc.rootVisualElement);
            Hud.SpeedClicked += s => _input.SetSpeed(s);
            Hud.ModeClicked += m => _input.SelectMode(m);
            Hud.ElevationClicked += e => _input.SetElevation(e);
            Hud.HeatmapClicked += () => _session.CycleHeatmap();
            if (_input != null) _input.PointerBlocked = Hud.BlocksScreenPoint;
            Current = this;
        }

        /// <summary>Etkin olmayan nesnede kurar ki UIDocument ağacı ilk OnEnable'da doğru ayarlarla oluşsun.</summary>
        public static UIDocument CreateDocument(Transform parent, string name, PanelSettings panel, VisualTreeAsset tree, float sortOrder)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = tree;
            doc.sortingOrder = sortOrder;
            go.SetActive(true);
            doc.rootVisualElement.pickingMode = PickingMode.Ignore;
            return doc;
        }

        void Update()
        {
            if (_session == null || Hud == null) return;
            Hud.Render(HudState.From(_session.State, _session.Treasury, _session.Clock, _session.Editor));
            Hud.RenderToasts(_session.Toasts.Visible(Time.unscaledTimeAsDouble));
            Hud.SetHeatmap(_session.Heatmap);
        }

        void OnDestroy()
        {
            Hud?.Dispose();
            if (Current == this) Current = null;
        }
    }
}
