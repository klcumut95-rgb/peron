using System.IO;
using NUnit.Framework;
using Peron.EditorTools;
using Peron.Game;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

namespace Peron.Presentation.Tests
{
    public class LocalizationImportTests
    {
        [Test]
        public void Import_CreatesBothLocalesWithEveryKey()
        {
            LocalizationImporter.Import();
            var csv = StringCatalog.Parse(File.ReadAllText(LocalizationImporter.CsvPath));
            var col = LocalizationEditorSettings.GetStringTableCollection(StringCatalog.TableName);
            Assert.IsNotNull(col);
            foreach (var (lang, code) in new[] { ("tr", "tr-TR"), ("en", "en") })
            {
                var table = col.GetTable(code) as StringTable;
                Assert.IsNotNull(table, code);
                foreach (var k in csv.Keys)
                {
                    var e = table.GetEntry(k);
                    Assert.IsNotNull(e, $"{code}/{k}");
                    Assert.AreEqual(csv.Get(lang, k), e.Value, $"{code}/{k}");
                }
            }
        }

        [Test]
        public void Import_RemovesStaleEntries()
        {
            LocalizationImporter.Import();
            var col = LocalizationEditorSettings.GetStringTableCollection(StringCatalog.TableName);
            col.SharedData.AddKey("test.stale_key");
            ((StringTable)col.GetTable("en")).AddEntry("test.stale_key", "stale");
            LocalizationImporter.Import();
            col = LocalizationEditorSettings.GetStringTableCollection(StringCatalog.TableName);
            Assert.IsFalse(col.SharedData.Contains("test.stale_key"));
        }
    }
}
