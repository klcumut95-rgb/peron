using System.IO;
using System.Linq;
using Peron.Game;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Peron.EditorTools
{
    /// <summary>
    /// strings.csv → Unity Localization "Peron" String Table Collection (tr-TR, en). CSV'de olmayan girdiler silinir.
    /// LocalizationSettings yoksa üretilir; başlangıç dili tr-TR (oyuncu seçimi GameSettings'te). Yeniden çalıştırmak
    /// değişmemiş dosyaları yeniden yazmaz.
    /// </summary>
    public static class LocalizationImporter
    {
        public const string CsvPath = "Assets/Peron/Localization/strings.csv";
        const string Root = "Assets/Peron/Localization";
        public const string DefaultLocale = "tr-TR";
        public static readonly (string lang, string code)[] Locales = { ("tr", "tr-TR"), ("en", "en") };

        [MenuItem("Peron/Metinleri İçe Aktar")]
        public static void Import()
        {
            var csv = StringCatalog.Parse(File.ReadAllText(CsvPath));
            var settings = EnsureSettings();
            var locales = Locales.Select(l => EnsureLocale(l.code)).ToList();

            var col = LocalizationEditorSettings.GetStringTableCollection(StringCatalog.TableName);
            if (col == null)
            {
                Directory.CreateDirectory(Root + "/Tables");
                col = LocalizationEditorSettings.CreateStringTableCollection(StringCatalog.TableName, Root + "/Tables", locales);
            }
            foreach (var loc in locales)
                if (col.GetTable(loc.Identifier) == null) col.AddNewTable(loc.Identifier);

            var wanted = csv.Keys.ToHashSet();
            foreach (var stale in col.SharedData.Entries.Select(e => e.Key).Where(k => !wanted.Contains(k)).ToList())
                col.RemoveEntry(stale);

            foreach (var (lang, code) in Locales)
            {
                var table = (StringTable)col.GetTable(code);
                foreach (var key in csv.Keys) table.AddEntry(key, csv.Get(lang, key));
                EditorUtility.SetDirty(table);
            }
            EditorUtility.SetDirty(col.SharedData);
            EditorUtility.SetDirty(col);
            AssetDatabase.SaveAssets();
        }

        static LocalizationSettings EnsureSettings()
        {
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null)
            {
                Directory.CreateDirectory(Root);
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings, Root + "/LocalizationSettings.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            // Başlangıç dili hep tr-TR; oyuncunun seçimi GameSettings'ten (peron.settings.lang) SettingsService uygular.
            // Seçiciler zaten doğruysa dokunulmaz: her yeniden kurulum yeni rid üretir ve dosyayı git'te değiştirir.
            var selectors = settings.GetStartupLocaleSelectors();
            bool ok = selectors.Count == 1 && selectors[0] is SpecificLocaleSelector s && s.LocaleId.Code == DefaultLocale;
            if (!ok)
            {
                selectors.Clear();
                selectors.Add(new SpecificLocaleSelector { LocaleId = new LocaleIdentifier(DefaultLocale) });
                EditorUtility.SetDirty(settings);
            }
            return settings;
        }

        static Locale EnsureLocale(string code)
        {
            var existing = LocalizationEditorSettings.GetLocales().FirstOrDefault(l => l.Identifier.Code == code);
            if (existing != null) return existing;
            Directory.CreateDirectory(Root + "/Locales");
            var locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, $"{Root}/Locales/{code}.asset");
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }
    }
}
