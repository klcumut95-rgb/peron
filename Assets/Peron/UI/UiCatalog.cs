using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>Çalışma zamanında yüklenen arayüz ağaçları (UiSetup doldurur, Resources/PeronUI/UiCatalog).</summary>
    public sealed class UiCatalog : ScriptableObject
    {
        public const string ResourcePath = "PeronUI/UiCatalog";

        public PanelSettings Panel;
        public VisualTreeAsset Hud;
        public VisualTreeAsset LinePanel;
        public VisualTreeAsset DepotPanel;
        public VisualTreeAsset YearReport;
        public VisualTreeAsset MainMenu;
        public VisualTreeAsset PauseMenu;
        public VisualTreeAsset Settings;
        public VisualTreeAsset Credits;
        public VisualTreeAsset SaveList;
        public VisualTreeAsset ProjectCard;
        public VisualTreeAsset ChapterCard;

        /// <summary>
        /// Oyunda kullanılan PanelSettings: oyun sırasında asset'in kopyası, ki arayüz ölçeği ve duman testinin hedef
        /// dokusu editörde PeronPanel.asset'e yazılmasın. Editör araçlarında asset'in kendisi.
        /// </summary>
        public static PanelSettings RuntimePanelFor(PanelSettings source, bool playing)
        {
            if (!playing || source == null) return source;
            var copy = Instantiate(source);
            copy.name = source.name + " (runtime)";
            return copy;
        }

        static PanelSettings _runtimePanel;

        /// <summary>Menü ve oyun sahnesinin paylaştığı tek çalışma zamanı paneli.</summary>
        public static PanelSettings RuntimePanel
        {
            get
            {
                if (_runtimePanel == null)
                {
                    _runtimePanel = RuntimePanelFor(Load().Panel, Application.isPlaying);
                    if (_runtimePanel != Load().Panel) DontDestroyOnLoad(_runtimePanel);
                }
                return _runtimePanel;
            }
        }

        static UiCatalog _cached;
        public static UiCatalog Load() => _cached != null ? _cached : (_cached = Resources.Load<UiCatalog>(ResourcePath));
    }
}
