using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Peron.Game;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Peron.Presentation
{
    /// <summary>
    /// Oyuncuya görünen metnin tek giriş noktası. Player'da Unity Localization "Peron" tablosu; testlerde ve
    /// editör araçlarında strings.csv'den okunan StringCatalog. Bilinmeyen anahtar "[[anahtar]]" döner, çökmez.
    /// </summary>
    public static class Loc
    {
        public const string CsvPath = "Assets/Peron/Localization/strings.csv";
        public static readonly string[] Supported = StringCatalog.Languages;

        static StringCatalog _catalog;
        static bool _unity;
        static StringTable _table;
        static readonly HashSet<string> Warned = new HashSet<string>();
        /// <summary>Web sürümünde açılışta eşzamansız yüklenen tablolar (dil → tablo).</summary>
        static readonly Dictionary<string, StringTable> Preloaded = new Dictionary<string, StringTable>();

#if UNITY_WEBGL && !UNITY_EDITOR
        // Web'de Addressables eşzamanlı yüklemeyi (WaitForCompletion) desteklemez: Boot, menüye geçmeden önce
        // Localization'ı ve iki dilin tablolarını eşzamansız yükler.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterWebPreload() => Boot.Preloads.Add(PreloadAsync);
#endif

        public static IEnumerator PreloadAsync()
        {
            var init = LocalizationSettings.InitializationOperation;
            if (!init.IsDone) yield return init;
            foreach (var lang in Supported)
            {
                var locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(CodeFor(lang)));
                if (locale == null) continue;
                var op = LocalizationSettings.StringDatabase.GetTableAsync(StringCatalog.TableName, locale);
                if (!op.IsDone) yield return op;
                if (op.Result != null) Preloaded[lang] = op.Result;
            }
        }

        public static string Language { get; private set; } = "tr";
        public static event Action Changed;

        public static void UseCatalog(StringCatalog catalog, string language = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _unity = false;
            _table = null;
            Warned.Clear();   // yeni metin kaynağı: eksikler yeniden bir kez uyarılsın
            Language = Normalize(language ?? Language);
        }

        /// <summary>Player'da: Localization başlatılmasını bekler; seçili dil başlangıç seçicilerinden gelir.</summary>
        public static void UseUnityLocalization()
        {
            var init = LocalizationSettings.InitializationOperation;
            if (!init.IsDone) init.WaitForCompletion();
            _unity = true;
            _catalog = null;
            var code = LocalizationSettings.SelectedLocale != null ? LocalizationSettings.SelectedLocale.Identifier.Code : "tr-TR";
            Language = Normalize(code.Length >= 2 ? code.Substring(0, 2) : code);
            LoadTable();
        }

        public static void SetLanguage(string lang)
        {
            lang = Normalize(lang);
            if (lang == Language) return;
            Language = lang;
            if (_unity)
            {
                var locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(CodeFor(lang)));
                if (locale != null) LocalizationSettings.SelectedLocale = locale;
                LoadTable();
            }
            Changed?.Invoke();
        }

        /// <summary>Eksik metin işareti. Inter'de olan karakterlerle: ekranda kutu değil okunur anahtar görünür.</summary>
        public static string Missing(string key) => "[[" + key + "]]";
        public const string MissingMarker = "[[";

        public static string Get(string key, params object[] args)
        {
            string raw = Raw(key);
            if (raw == null)
            {
                if (key != null && Warned.Add(key)) Debug.LogWarning($"[Loc] eksik metin anahtarı: {key} ({Language})");
                return Missing(key);
            }
            if (args == null || args.Length == 0) return raw;
            try { return string.Format(raw, args); }
            catch (FormatException)
            {
                if (Warned.Add("args:" + key)) Debug.LogWarning($"[Loc] eksik yer tutucu argümanı: {key} ({Language})");
                return Missing(key);
            }
        }

        public static bool Has(string key) => Raw(key) != null;

        static string Raw(string key)
        {
            if (key == null) return null;
            if (_unity) return _table != null ? _table.GetEntry(key)?.Value : null;
            EnsureCatalog();
            return _catalog?.Get(Language, key);
        }

        static void EnsureCatalog()
        {
            if (_catalog != null || _unity) return;
            if (Application.isEditor && File.Exists(CsvPath)) _catalog = StringCatalog.Parse(File.ReadAllText(CsvPath));
            else UseUnityLocalization();
        }

        static void LoadTable()
        {
            if (Preloaded.TryGetValue(Language, out var cached)) { _table = cached; return; }
            var locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(CodeFor(Language)));
            _table = locale != null
                ? LocalizationSettings.StringDatabase.GetTableAsync(StringCatalog.TableName, locale).WaitForCompletion()
                : null;
        }

        static string Normalize(string lang) => Array.IndexOf(Supported, lang) >= 0 ? lang : "tr";
        public static string CodeFor(string lang) => lang == "tr" ? "tr-TR" : lang;
    }
}
