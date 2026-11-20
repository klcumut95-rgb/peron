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
        public VisualTreeAsset YearReport;
        public VisualTreeAsset MainMenu;
        public VisualTreeAsset PauseMenu;
        public VisualTreeAsset Settings;
        public VisualTreeAsset Credits;

        static UiCatalog _cached;
        public static UiCatalog Load() => _cached != null ? _cached : (_cached = Resources.Load<UiCatalog>(ResourcePath));
    }
}
