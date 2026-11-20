using Peron.Game;
using UnityEngine;

namespace Peron.Presentation
{
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
        public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
        public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
        public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void Flush() => PlayerPrefs.Save();
    }

    /// <summary>
    /// Oyunun tek ayar nesnesi: ilk erişimde PlayerPrefs'ten yüklenir, dil ve tam ekranı uygular, her değişiklikte kaydeder.
    /// Arayüz ölçeğini UI katmanı uygular (Changed'i dinler).
    /// </summary>
    public static class SettingsService
    {
        static GameSettings _current;
        static ISettingsStore _store;

        public static GameSettings Current
        {
            get
            {
                if (_current == null) Init(new PlayerPrefsSettingsStore());
                return _current;
            }
        }

        public static void Init(ISettingsStore store)
        {
            if (_current != null) _current.Changed -= OnChanged;
            _store = store;
            _current = new GameSettings();
            _current.Load(store);
            _current.Changed += OnChanged;
            Apply();
        }

        static void OnChanged()
        {
            _current.Save(_store);
            Apply();
        }

        static void Apply()
        {
            Loc.SetLanguage(_current.Language);
            if (!Application.isBatchMode && Application.isPlaying && Screen.fullScreen != _current.Fullscreen)
                Screen.fullScreen = _current.Fullscreen;
        }
    }
}
