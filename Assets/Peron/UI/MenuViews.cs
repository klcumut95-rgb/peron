using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>Menü ekranlarının ortak tabanı: ad → eylem eşlemesi, görünür/gizli geçişi, dil değişince yeniden yazım.</summary>
    public abstract class ScreenView : IDisposable
    {
        protected readonly VisualElement Root;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        readonly VisualElement _screen;

        protected ScreenView(VisualElement root, string screenName)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            _screen = Q<VisualElement>(screenName);
            Loc.Changed += OnLanguageChanged;
        }

        void OnLanguageChanged() => Refresh();

        protected T Q<T>(string name) where T : VisualElement =>
            Root.Q<T>(name) ?? throw new InvalidOperationException("UXML öğesi eksik: " + name);

        protected void Bind(Button b, Action a)
        {
            _actions[b.name] = a;
            string n = b.name;
            b.clicked += () => Press(n);
        }

        protected void Unbind(string prefix)
        {
            foreach (var k in _actions.Keys.Where(k => k.StartsWith(prefix)).ToList()) _actions.Remove(k);
        }

        /// <summary>Bağlı düğmenin eylemini değiştirir; null eylem düğmeyi Press'e kapatır (clicked bağlantısı kalır).</summary>
        protected void SetAction(string name, Action a)
        {
            if (a == null) _actions.Remove(name);
            else _actions[name] = a;
        }

        public bool Press(string name)
        {
            if (!_actions.TryGetValue(name, out var a)) return false;
            a();
            return true;
        }

        public bool Visible => !_screen.ClassListContains("screen--hidden");
        public VisualElement Screen => _screen;

        public virtual void Show()
        {
            _screen.RemoveFromClassList("screen--hidden");
            Refresh();
        }

        public virtual void Hide() => _screen.AddToClassList("screen--hidden");

        protected abstract void Refresh();

        public virtual void Dispose() => Loc.Changed -= OnLanguageChanged;
    }

    /// <summary>Ana menüde yeni oyun türü: kariyer (sırayla açılan şehirler) ya da serbest (bütün şehirler, iki başlangıç).</summary>
    public enum MenuKind { Career, Free }

    public sealed class MainMenuView : ScreenView
    {
        readonly IReadOnlyList<CityInfo> _cities;
        readonly VisualElement _list;
        readonly Dictionary<string, Button> _cityButtons = new Dictionary<string, Button>();

        public string Selected { get; private set; }
        StartMode _freeMode = StartMode.Today;
        CareerProfile _profile;

        public MenuKind Kind { get; private set; } = MenuKind.Free;
        /// <summary>Başlangıç modu: kariyerde Career, serbestte seçili başlangıç (varsayılan bugünkü ağ).</summary>
        public StartMode Mode => Kind == MenuKind.Career ? StartMode.Career : _freeMode;
        public event Action<string> CityChosen;
        public event Action SettingsRequested, CreditsRequested, QuitRequested, ContinueRequested, LoadRequested, TutorialRequested;

        public MainMenuView(VisualElement root, IReadOnlyList<CityInfo> cities) : base(root, "main-menu")
        {
            _cities = cities ?? new CityInfo[0];
            _list = Q<VisualElement>("city-list");
            foreach (var c in _cities)
            {
                var b = new Button { name = "city-" + c.Id };
                b.AddToClassList("btn");
                b.AddToClassList("city");
                string id = c.Id;
                Bind(b, () => Select(id));
                _list.Add(b);
                _cityButtons[c.Id] = b;
            }
            Selected = _cities.Any(c => c.Id == "istanbul") ? "istanbul" : _cities.FirstOrDefault()?.Id;
            Bind(Q<Button>("menu-mode-today"), () => SelectMode(StartMode.Today));
            Bind(Q<Button>("menu-mode-empty"), () => SelectMode(StartMode.Empty));
            Bind(Q<Button>("menu-kind-career"), () => SelectKind(MenuKind.Career));
            Bind(Q<Button>("menu-kind-free"), () => SelectKind(MenuKind.Free));
            Bind(Q<Button>("menu-play"), () => { if (Selected != null && Playable(Selected)) CityChosen?.Invoke(Selected); });
            Bind(Q<Button>("menu-settings"), () => SettingsRequested?.Invoke());
            Bind(Q<Button>("menu-credits"), () => CreditsRequested?.Invoke());
            Bind(Q<Button>("menu-quit"), () => QuitRequested?.Invoke());
            Bind(Q<Button>("menu-continue"), () => ContinueRequested?.Invoke());
            Bind(Q<Button>("menu-load"), () => LoadRequested?.Invoke());
            Bind(Q<Button>("menu-tutorial"), () => TutorialRequested?.Invoke());
            SetContinueAvailable(false);
            Refresh();
        }

        /// <summary>"Devam et" yalnız yüklenebilir bir kayıt varken görünür ve çalışır.</summary>
        public void SetContinueAvailable(bool available)
        {
            Q<Button>("menu-continue").style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            SetAction("menu-continue", available ? () => ContinueRequested?.Invoke() : (Action)null);
        }

        public void Select(string cityId)
        {
            if (!_cityButtons.ContainsKey(cityId)) return;
            Selected = cityId;
            Refresh();
        }

        /// <summary>Serbest başlangıç; Career verilirse kariyer türüne geçer.</summary>
        public void SelectMode(StartMode mode)
        {
            if (mode == StartMode.Career) Kind = MenuKind.Career;
            else { _freeMode = mode; Kind = MenuKind.Free; }
            Refresh();
        }

        public void SelectKind(MenuKind kind)
        {
            Kind = kind;
            Refresh();
        }

        /// <summary>Kariyer profili (tamamlanan şehirler); null = yalnız ilk şehir açık.</summary>
        public void SetProfile(CareerProfile profile)
        {
            _profile = profile;
            Refresh();
        }

        bool CareerUnlocked(string city) =>
            CareerCatalog.For(city) != null && (_profile?.IsUnlocked(city) ?? city == CareerCatalog.CityOrder[0]);

        bool CareerCompleted(string city) => _profile?.IsCompleted(city) ?? false;

        bool Playable(string city) => Kind == MenuKind.Free || CareerUnlocked(city);

        /// <summary>Kariyerde kilitli şehri açan şehir (kataloğun NextCity'si bu şehir olan).</summary>
        static string RequiredCity(string city) =>
            CareerCatalog.CityOrder.FirstOrDefault(c => CareerCatalog.For(c)?.NextCity == city);

        protected override void Refresh()
        {
            Q<Label>("menu-title").text = Loc.Get("menu.title");
            var today = Q<Button>("menu-mode-today");
            var empty = Q<Button>("menu-mode-empty");
            today.text = Loc.Get("menu.mode_today");
            empty.text = Loc.Get("menu.mode_empty");
            today.EnableInClassList("btn--active", _freeMode == StartMode.Today);
            empty.EnableInClassList("btn--active", _freeMode == StartMode.Empty);
            bool careerKind = Kind == MenuKind.Career;
            var kc = Q<Button>("menu-kind-career");
            var kf = Q<Button>("menu-kind-free");
            kc.text = Loc.Get("menu.kind_career");
            kf.text = Loc.Get("menu.kind_free");
            kc.EnableInClassList("btn--active", careerKind);
            kf.EnableInClassList("btn--active", !careerKind);
            Q<VisualElement>("mode-list").style.display = careerKind ? DisplayStyle.None : DisplayStyle.Flex;
            Q<Label>("menu-tagline").text = Loc.Get("menu.tagline");
            Q<Label>("menu-choose-city").text = Loc.Get("menu.choose_city");
            Q<Label>("attribution").text = Loc.Get("attrib.osm");
            var version = Q<Label>("menu-version");
            version.text = Loc.Get("menu.version", UnityEngine.Application.version);
            Q<Button>("menu-play").text = Loc.Get("menu.play");
            Q<Button>("menu-continue").text = Loc.Get("menu.continue");
            Q<Button>("menu-load").text = Loc.Get("menu.load");
            Q<Button>("menu-tutorial").text = Loc.Get("menu.tutorial");
            Q<Button>("menu-settings").text = Loc.Get("menu.settings");
            Q<Button>("menu-credits").text = Loc.Get("menu.credits");
            Q<Button>("menu-quit").text = Loc.Get("menu.quit");
            foreach (var c in _cities)
            {
                var b = _cityButtons[c.Id];
                bool locked = careerKind && !CareerUnlocked(c.Id);
                bool done = careerKind && CareerCompleted(c.Id);
                b.text = c.Name(Loc.Language) + (done ? " ✓" : "");
                b.EnableInClassList("btn--active", c.Id == Selected);
                b.EnableInClassList("city--locked", locked);
                b.EnableInClassList("city--done", done);
            }
            var status = Q<Label>("menu-city-status");
            bool selectedLocked = careerKind && Selected != null && !CareerUnlocked(Selected);
            string req = selectedLocked ? RequiredCity(Selected) : null;
            status.text = !selectedLocked ? ""
                : req != null ? Loc.Get("menu.city_locked", Loc.Get("career.city." + req)) : Loc.Get("menu.city_no_career");
            Q<Button>("menu-play").SetEnabled(Selected != null && Playable(Selected));
        }
    }

    /// <summary>Esc menüsü: açılınca oyunu durdurur, Devam ile önceki hıza döner.</summary>
    public sealed class PauseMenuView : ScreenView
    {
        readonly SimulationClock _clock;
        int _speedBefore;

        public bool IsOpen { get; private set; }
        public event Action SettingsRequested, MainMenuRequested, QuitRequested, SaveRequested, LoadRequested;

        public PauseMenuView(VisualElement root, SimulationClock clock) : base(root, "pause-menu")
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Bind(Q<Button>("pause-resume"), Close);
            Bind(Q<Button>("pause-save"), () => SaveRequested?.Invoke());
            Bind(Q<Button>("pause-load"), () => LoadRequested?.Invoke());
            Bind(Q<Button>("pause-settings"), () => SettingsRequested?.Invoke());
            Bind(Q<Button>("pause-main-menu"), () => MainMenuRequested?.Invoke());
            Bind(Q<Button>("pause-quit"), () => QuitRequested?.Invoke());
            Refresh();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _speedBefore = _clock.Speed;
            _clock.Speed = 0;
            Show();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _clock.Speed = _speedBefore;
            Hide();
        }

        protected override void Refresh()
        {
            Q<Label>("pause-title").text = Loc.Get("pause.title");
            Q<Button>("pause-resume").text = Loc.Get("pause.resume");
            Q<Button>("pause-save").text = Loc.Get("pause.save");
            Q<Button>("pause-load").text = Loc.Get("pause.load");
            Q<Button>("pause-settings").text = Loc.Get("menu.settings");
            Q<Button>("pause-main-menu").text = Loc.Get("pause.main_menu");
            Q<Button>("pause-quit").text = Loc.Get("menu.quit");
        }
    }

    /// <summary>Ayarlar: dil, arayüz ölçeği (%80–125), tam ekran. Değişiklik modelde anında uygulanır.</summary>
    public sealed class SettingsView : ScreenView
    {
        readonly GameSettings _settings;
        readonly VolumeSettings _volume;
        readonly Slider _scale;
        float? _pendingPercent;
        bool _volumeDirty;

        static readonly string[] VolumeIds = { "master", "music", "ambient", "effects" };

        public event Action Back;

        /// <summary>volume null ise ses satırları gizlenir.</summary>
        public SettingsView(VisualElement root, GameSettings settings, VolumeSettings volume = null) : base(root, "settings")
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _volume = volume;
            Q<VisualElement>("settings-audio").style.display = volume == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (volume != null)
                foreach (var id in VolumeIds)
                {
                    string v = id;
                    var s = Q<Slider>("settings-vol-" + v);
                    // Sürüklerken düzey anında duyulur; kayıt bırakınca ya da kapanınca (CommitVolume).
                    s.RegisterValueChangedCallback(e => PreviewVolume(v, e.newValue));
                    s.RegisterCallback<PointerUpEvent>(_ => CommitVolume(), TrickleDown.TrickleDown);
                    s.RegisterCallback<PointerCaptureOutEvent>(_ => CommitVolume(), TrickleDown.TrickleDown);
                }
            _scale = Q<Slider>("settings-scale");
            _scale.lowValue = GameSettings.MinUiScale * 100;
            _scale.highValue = GameSettings.MaxUiScale * 100;
            // Sürüklerken ölçek değişirse kaydırıcı imlecin altından kayar; değer bırakınca uygulanır.
            _scale.RegisterValueChangedCallback(e => PreviewScalePercent(e.newValue));
            _scale.RegisterCallback<PointerUpEvent>(_ => CommitScale(), TrickleDown.TrickleDown);
            _scale.RegisterCallback<PointerCaptureOutEvent>(_ => CommitScale(), TrickleDown.TrickleDown);
            Bind(Q<Button>("settings-lang-tr"), () => _settings.Language = "tr");
            Bind(Q<Button>("settings-lang-en"), () => _settings.Language = "en");
            Bind(Q<Button>("settings-fullscreen"), () => _settings.Fullscreen = !_settings.Fullscreen);
            Bind(Q<Button>("settings-daynight"), () => _settings.DayNight = !_settings.DayNight);
            Bind(Q<Button>("settings-back"), () => Back?.Invoke());
            _settings.Changed += Refresh;
            Refresh();
        }

        /// <summary>Sürükleme sırasında: yalnız yüzde etiketi değişir (ölçek ve kayıt bırakınca, CommitScale).</summary>
        public void PreviewScalePercent(float percent)
        {
            _pendingPercent = percent;
            Q<Label>("settings-scale-value").text = Loc.Get("settings.percent", (int)Math.Round(percent));
        }

        public void CommitScale()
        {
            if (!(_pendingPercent is float p)) return;
            _pendingPercent = null;
            SetScalePercent(p);
        }

        public override void Hide()
        {
            CommitScale();
            CommitVolume();
            base.Hide();
        }

        /// <summary>Sürgü değeri: anında uygulanır (duyulur), kayıt CommitVolume'da.</summary>
        public void PreviewVolume(string id, float pct)
        {
            pct = (float)Math.Round(pct);
            switch (id)
            {
                case "master": _volume.Master = pct; break;
                case "music": _volume.Music = pct; break;
                case "ambient": _volume.Ambient = pct; break;
                default: _volume.Effects = pct; break;
            }
            _volumeDirty = true;
            Q<Label>($"settings-vol-{id}-value").text = Loc.Get("settings.percent", (int)pct);
        }

        float VolumeOf(string id) => id == "master" ? _volume.Master : id == "music" ? _volume.Music
            : id == "ambient" ? _volume.Ambient : _volume.Effects;

        public void CommitVolume()
        {
            if (!_volumeDirty) return;
            _volumeDirty = false;
            _volume.NotifyChanged();
        }

        public void SetScalePercent(float percent)
        {
            _settings.UiScale = (float)Math.Round(percent) / 100f;
            Refresh();
        }

        protected override void Refresh()
        {
            Q<Label>("settings-title").text = Loc.Get("settings.title");
            Q<Label>("settings-language").text = Loc.Get("settings.language");
            Q<Label>("settings-ui-scale").text = Loc.Get("settings.ui_scale");
            Q<Label>("settings-fullscreen-label").text = Loc.Get("settings.fullscreen");
            Q<Button>("settings-back").text = Loc.Get("menu.back");
            var tr = Q<Button>("settings-lang-tr");
            var en = Q<Button>("settings-lang-en");
            tr.text = Loc.Get("settings.lang.tr");
            en.text = Loc.Get("settings.lang.en");
            tr.EnableInClassList("btn--active", _settings.Language == "tr");
            en.EnableInClassList("btn--active", _settings.Language == "en");
            var fs = Q<Button>("settings-fullscreen");
            fs.text = Loc.Get(_settings.Fullscreen ? "settings.on" : "settings.off");
            fs.EnableInClassList("btn--active", _settings.Fullscreen);
            Q<Label>("settings-daynight-label").text = Loc.Get("settings.daynight");
            var dn = Q<Button>("settings-daynight");
            dn.text = Loc.Get(_settings.DayNight ? "settings.on" : "settings.off");
            dn.EnableInClassList("btn--active", _settings.DayNight);
            int pct = (int)Math.Round(_settings.UiScale * 100);
            _scale.SetValueWithoutNotify(pct);
            Q<Label>("settings-scale-value").text = Loc.Get("settings.percent", pct);
            if (_volume == null) return;
            foreach (var id in VolumeIds)
            {
                int v = (int)Math.Round(VolumeOf(id));
                Q<Label>($"settings-vol-{id}-label").text = Loc.Get("settings.vol." + id);
                Q<Slider>("settings-vol-" + id).SetValueWithoutNotify(v);
                Q<Label>($"settings-vol-{id}-value").text = Loc.Get("settings.percent", v);
            }
        }

        public override void Dispose()
        {
            _settings.Changed -= Refresh;
            base.Dispose();
        }
    }

    /// <summary>Krediler: oyun, Inter (OFL), harita/nüfus verisi atıfları (city.json), Unity.</summary>
    public sealed class CreditsView : ScreenView
    {
        const string OsmLicense = " — ODbL 1.0 — openstreetmap.org/copyright";
        readonly IReadOnlyList<CityInfo> _cities;

        public event Action Back;

        public CreditsView(VisualElement root, IReadOnlyList<CityInfo> cities) : base(root, "credits")
        {
            _cities = cities ?? new CityInfo[0];
            Bind(Q<Button>("credits-back"), () => Back?.Invoke());
            Refresh();
        }

        protected override void Refresh()
        {
            Q<Label>("credits-title").text = Loc.Get("credits.title");
            Q<Button>("credits-back").text = Loc.Get("menu.back");
            var body = Q<ScrollView>("credits-body");
            body.Clear();
            Line(body, Loc.Get("credits.game"), "credits-text");
            Line(body, Loc.Get("credits.map"), "credits-head");
            Line(body, Loc.Get("attrib.osm") + OsmLicense, "credits-text");
            var other = _cities.SelectMany(c => c.Attribution)
                .Where(a => !a.Contains("OpenStreetMap")).Distinct().ToList();
            foreach (var a in other) Line(body, a, "credits-text");
            Line(body, Loc.Get("credits.font"), "credits-text");
            Line(body, Loc.Get("credits.engine"), "credits-text");
        }

        static void Line(VisualElement parent, string text, string cls)
        {
            var l = new Label(text);
            l.AddToClassList(cls);
            parent.Add(l);
        }
    }
}
