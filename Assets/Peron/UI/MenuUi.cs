using Peron.Game;
using Peron.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// Menu sahnesinin kökü: arkada simülasyonsuz İstanbul maketi yavaşça döner; ana menü, ayarlar ve krediler
    /// tek UIDocument içinde ekran olarak değişir. Şehir seçilince Game sahnesine geçer.
    /// </summary>
    public sealed class MenuUi : MonoBehaviour
    {
        public const string MenuSceneName = "Menu";
        public const float BackgroundYawDegPerSecond = 3f;
        public const string BackgroundCity = "istanbul";

        GameSession _background;
        UIDocument _doc;

        public MainMenuView Main { get; private set; }
        public SettingsView Settings { get; private set; }
        public CreditsView Credits { get; private set; }
        public SaveListView Saves { get; private set; }
        public static MenuUi Current { get; private set; }

        void Start()
        {
            Loc.UseUnityLocalization();
            var settings = SettingsService.Current;
            try
            {
                _background = GameSession.Create(BackgroundCity);
                _background.Clock.Speed = 0;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Menü arka planı kurulamadı: " + e.Message);
            }

            var catalog = UiCatalog.Load();
            _doc = GameUi.CreateDocument(transform, "MenuUI", UiCatalog.RuntimePanel, catalog.MainMenu, 0);
            var root = _doc.rootVisualElement;
            var cities = CityPackage.ListCities();
            Main = new MainMenuView(root, cities);
            Main.SetProfile(CareerProfile.Load(GameSession.ProfileFile));
            Settings = new SettingsView(AddScreen(root, catalog.Settings), settings, SettingsService.Volume);
            Credits = new CreditsView(AddScreen(root, catalog.Credits), cities);

            SteamService.Ensure();   // Steam (varsa) menüden itibaren bağlı: overlay ve başarımlar
            var audio = AudioDirector.Ensure();
            audio.SetMusicContext(0, false, false);   // menüde yalnız pad
            audio.SetAmbient(0.35f, 0.25f);
            AudioCues.AttachClicks(root);
            WirePlay(Main, LoadGame);
            WireTutorial(Main, LoadGame);
            Saves = new SaveListView(AddScreen(root, catalog.SaveList), cities, () => false);
            var slots = SaveService.DefaultSlots();
            WireSaves(Main, Saves, slots, LoadGame);
            Main.SettingsRequested += () => { SettingsService.SyncFullscreenFromScreen(); Settings.Show(); };
            Main.CreditsRequested += () => Credits.Show();
            Main.QuitRequested += Application.Quit;
            Settings.Back += () => Settings.Hide();
            Credits.Back += () => Credits.Hide();
            UiScale.Bind(settings, UiCatalog.RuntimePanel);
            Current = this;
        }

        /// <summary>Bir ekran ağacını tam ekran kaplayan katman olarak ekler.</summary>
        public static VisualElement AddScreen(VisualElement root, VisualTreeAsset tree)
        {
            var c = tree.Instantiate();
            c.pickingMode = PickingMode.Ignore;
            c.style.position = Position.Absolute;
            c.style.left = 0; c.style.top = 0; c.style.right = 0; c.style.bottom = 0;
            root.Add(c);
            return c;
        }

        public void Play(string cityId) => Launch(Main, cityId, LoadGame);

        static void LoadGame() => AudioDirector.LoadScene(Boot.GameSceneName);

        /// <summary>Menüde şehir seçilince (Oyna) Launch çalışır; Start bunu kullanır.</summary>
        public static void WirePlay(MainMenuView main, System.Action loadGame) =>
            main.CityChosen += cityId => Launch(main, cityId, loadGame);

        /// <summary>"Eğitim": İstanbul, boş şehir, eğitim paneliyle.</summary>
        public static void WireTutorial(MainMenuView main, System.Action loadGame) =>
            main.TutorialRequested += () =>
            {
                LaunchRequest.CityId = "istanbul";
                LaunchRequest.Mode = StartMode.Tutorial;
                loadGame();
            };

        /// <summary>"Devam et" (en yeni kayıt) ve "Yükle" (liste) düğmelerini bağlar; kayıt yoksa Devam et gizlidir.
        /// Yükleme başarısızsa liste hata metniyle yeniden açılır.</summary>
        public static void WireSaves(MainMenuView main, SaveListView saves, SaveSlots slots, System.Action loadGame)
        {
            main.SetContinueAvailable(slots.Latest() != null);
            System.Action<Peron.Game.SaveError> fail = e =>
            {
                saves.Open(SaveListMode.Load, slots.List());
                saves.ShowError(e);
                main.SetContinueAvailable(slots.Latest() != null);
            };
            main.ContinueRequested += () =>
            {
                var latest = slots.Latest();
                if (latest != null) SaveService.LoadAndSwitch(slots, latest.Slot, fail, loadGame);
            };
            main.LoadRequested += () => saves.Open(SaveListMode.Load, slots.List());
            saves.LoadChosen += slot => SaveService.LoadAndSwitch(slots, slot, fail, loadGame);
        }

        /// <summary>"Oyna": seçilen şehir ve menüde seçili mod LaunchRequest'e yazılır, ardından oyun sahnesi yüklenir.</summary>
        public static void Launch(MainMenuView main, string cityId, System.Action loadGame)
        {
            LaunchRequest.CityId = cityId;
            LaunchRequest.Mode = main.Mode;
            loadGame();
        }

        void Update()
        {
            if (_background != null)
                _background.CameraRig.Feed(Vector2.zero, 0, BackgroundYawDegPerSecond * Time.unscaledDeltaTime, 0);
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (Settings.Visible) Settings.Hide();
                else if (Credits.Visible) Credits.Hide();
                else if (Saves.Visible) Saves.Hide();
            }
        }

        void OnDestroy()
        {
            Main?.Dispose();
            Settings?.Dispose();
            Credits?.Dispose();
            Saves?.Dispose();
            UiScale.Unbind();
            if (Current == this) Current = null;
        }
    }

    /// <summary>Ayarlardaki arayüz ölçeğini paylaşılan PanelSettings'e uygular.</summary>
    public static class UiScale
    {
        static GameSettings _settings;
        static PanelSettings _panel;

        public static void Bind(GameSettings settings, PanelSettings panel)
        {
            Unbind();
            _settings = settings;
            _panel = panel;
            _settings.Changed += Apply;
            Apply();
        }

        public static void Unbind()
        {
            if (_settings != null) _settings.Changed -= Apply;
            _settings = null;
        }

        static void Apply()
        {
            if (_panel != null && _settings != null) _panel.scale = _settings.UiScale;
        }
    }
}
