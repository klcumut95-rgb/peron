using System;
using System.Collections.Generic;

namespace Peron.Game
{
    public interface ISettingsStore
    {
        string GetString(string key, string fallback);
        void SetString(string key, string value);
        float GetFloat(string key, float fallback);
        void SetFloat(string key, float value);
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        void Flush();
    }

    public sealed class MemorySettingsStore : ISettingsStore
    {
        readonly Dictionary<string, object> _values = new Dictionary<string, object>();
        public string GetString(string key, string fallback) => _values.TryGetValue(key, out var v) && v is string s ? s : fallback;
        public void SetString(string key, string value) => _values[key] = value;
        public float GetFloat(string key, float fallback) => _values.TryGetValue(key, out var v) && v is float f ? f : fallback;
        public void SetFloat(string key, float value) => _values[key] = value;
        public int GetInt(string key, int fallback) => _values.TryGetValue(key, out var v) && v is int i ? i : fallback;
        public void SetInt(string key, int value) => _values[key] = value;
        public void Flush() { }
    }

    /// <summary>Oyuncu ayarları: dil (tr/en), arayüz ölçeği (0,8–1,25), tam ekran. Geçersiz değerler düzeltilir.</summary>
    public sealed class GameSettings
    {
        public const float MinUiScale = 0.8f, MaxUiScale = 1.25f;
        public const string LanguageKey = "peron.settings.lang", UiScaleKey = "peron.settings.ui_scale",
            FullscreenKey = "peron.settings.fullscreen", DayNightKey = "peron.settings.daynight";

        string _language = "tr";
        float _uiScale = 1f;
        bool _fullscreen = true;
        bool _dayNight = true;

        public event Action Changed;

        public string Language
        {
            get => _language;
            set => Set(ref _language, NormalizeLanguage(value));
        }

        public float UiScale
        {
            get => _uiScale;
            set => Set(ref _uiScale, NormalizeScale(value));
        }

        public bool Fullscreen
        {
            get => _fullscreen;
            set => Set(ref _fullscreen, value);
        }

        /// <summary>Gece/gündüz döngüsü (kapalıyken sabit öğle ışığı).</summary>
        public bool DayNight
        {
            get => _dayNight;
            set => Set(ref _dayNight, value);
        }

        void Set<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            Changed?.Invoke();
        }

        public static string NormalizeLanguage(string lang) => lang == "en" ? "en" : "tr";

        public static float NormalizeScale(float v) =>
            float.IsNaN(v) || float.IsInfinity(v) ? 1f : Math.Max(MinUiScale, Math.Min(MaxUiScale, v));

        public void Load(ISettingsStore store)
        {
            _language = NormalizeLanguage(store.GetString(LanguageKey, "tr"));
            _uiScale = NormalizeScale(store.GetFloat(UiScaleKey, 1f));
            int fs = store.GetInt(FullscreenKey, 1);
            _fullscreen = fs != 0;
            _dayNight = store.GetInt(DayNightKey, 1) != 0;
            Changed?.Invoke();
        }

        public void Save(ISettingsStore store)
        {
            store.SetString(LanguageKey, _language);
            store.SetFloat(UiScaleKey, _uiScale);
            store.SetInt(FullscreenKey, _fullscreen ? 1 : 0);
            store.SetInt(DayNightKey, _dayNight ? 1 : 0);
            store.Flush();
        }
    }

    /// <summary>Başlangıç modu: bugünkü gerçek ağ (70 milyar) ya da boş şehir (50 milyar).</summary>
    /// <summary>Empty / Today: serbest oyun. Career: bugünkü ağ + meclis + halk desteği.</summary>
    public enum StartMode { Empty, Today, Career, Tutorial }

    /// <summary>Menüden Game sahnesine geçerken seçilen şehir ve mod ("-city" / "-mode" argümanları önceliklidir).</summary>
    public static class LaunchRequest
    {
        public static string CityId;
        public static StartMode Mode = StartMode.Today;
        /// <summary>Doluysa oyun sahnesi yeni oyun yerine bu kaydı açar (GameBootstrap okuyup temizler).</summary>
        public static Peron.Simulation.SaveData Save;

        /// <summary>"today" / "empty" / "career" → mod; başka her şey null.</summary>
        public static StartMode? ParseMode(string s)
        {
            switch (s)
            {
                case "today": return StartMode.Today;
                case "empty": return StartMode.Empty;
                case "career": return StartMode.Career;
                case "tutorial": return StartMode.Tutorial;
                default: return null;
            }
        }
    }
}
