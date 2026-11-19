# Plan 4 — UI Toolkit Arayüzü ve Yerelleştirme (tr/en)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Geçici IMGUI göstergesini ve sabit Türkçe metinleri kaldırıp, tamamı Türkçe/İngilizce yerelleştirilmiş, animasyonlu
bir UI Toolkit arayüzü kurmak: ana menü, oyun içi gösterge, hat paneli, yıl sonu raporu, duraklatma, ayarlar ve krediler.

**Architecture:** Metinlerin tek kaynağı depoda tutulan `strings.csv` (anahtar, tr, en). Bir editör aracı bu dosyayı
Unity Localization String Table'ına aktarır; oyun çalışırken metinler bu tablodan gelir. Testlerde aynı CSV saf C#
`StringCatalog` ile okunur. Ekranların durumu motor bağımsız ve birim testli model sınıflarında hesaplanır
(`HudState`, `ToastQueue`, `CountUp`, `ReportQueue`, `GameSettings`). Yeni `Peron.UI` asmdef'indeki görünümler bu
modelleri UXML/USS ağacına yazar. Uçtan uca bağlantıyı (Localization, Addressables ve yerleşim) player içinde
çalışan bir duman testi doğrular.

**Tech Stack:** Unity 6000.6.10f1, UI Toolkit (UXML/USS, runtime PanelSettings), Unity Localization 1.5.14 (+ Addressables),
TextCore FontAsset, Inter 4.1 (SIL OFL 1.1), C# 9, NUnit EditMode.

**Spec:** `docs/specs/2026-11-19-metro-oyunu-tasarim.md` (Bölüm 2, 3, 5.1, 6, 8)

## Global Constraints

- Arayüz yalnızca UI Toolkit ile yapılır; IMGUI (`OnGUI`) kalmaz (spec §6). Tek, tutarlı bir tema kullanılır; koyu/açık tema seçeneği olmaz.
- Font: Inter 4.1 (Regular / SemiBold / Bold). `OFL.txt` fontun yanına konur ve `docs/lisanslar.md`'ye satır eklenir (spec §3: lisansı belirsiz font kullanılmaz).
- Font kapsamı: `çğıöşüÇĞİÖŞÜ₺·–—…“”‘’×` karakterlerinin hepsi.
- Diller: `tr` (varsayılan, spec §8 "tr-TR varsayılan") ve `en`, ikisi de tam. Oyuncuya görünen her metin `strings.csv`'den gelir; C# kodunda Türkçe metin bulunmaz.
- Anahtarlar `alan.ad` biçiminde, küçük harf ve noktalı yazılır: `hud.budget`, `commit.built`, `geo.surface_crosses_water`, `mode.metro`, `elev.underground`, `menu.play`, `report.title`.
- Yer tutucular `{0}`, `{1}` biçimindedir; tr ve en karşılıklarında aynı yer tutucular bulunmak zorundadır.
- Büyük/küçük harf dönüşümü: yerelleştirilmiş metinde `ToUpper`/`ToLower` kullanılmaz (Türkçede "i" büyüyünce "İ" olur). Büyük harf gerekiyorsa CSV'de büyük harfle yazılır.
- Sayı ve para biçimleri:
  - tr: `1.234.567 ₺`, `-1.234.567 ₺`
  - en: `₺1,234,567`, `-₺1,234,567`
  - Yolcu sayısı: tr `1.234.567`, en `1,234,567`.
- Animasyonlar:
  - Durum değişikliklerinde 150–400 ms, easing'li (spec §6).
  - Rapordaki sayılar sayarak artar; çubuklar çizilerek gelir.
  - Mevcut `Easing` sınıfı (`OutCubic`, `OutBack`, `InOutCubic`) kullanılır.
- Ölçekleme:
  - PanelSettings `ScaleWithScreenSize`, referans 1920×1080, `match` = 1 (yüksekliğe göre).
  - 16:9 ve ultrawide (21:9, 32:9) ekranlarda öğeler taşmaz ve üst üste binmez.
- OSM atfı: oyun içinde haritanın sağ altında görünür ve krediler ekranında yer alır. OSM satırı yerelleştirilmiş `attrib.osm` anahtarından gelir (`city.json`'daki atıf satırları Türkçe yazılmış). Diğer atıf satırları (GHSL vb.) `city.json`'dan olduğu gibi alınır.
- Katmanlar (spec §8): Simulation → Game → Presentation → UI.
  - `Peron.UI` asmdef'i şunlara referans verir: Presentation, Game, Simulation, Unity.Localization, UnityEngine.UIElements.
  - `Peron.Game` UnityEngine.UIElements'e referans vermez.
- C# 9 / .NET Standard 2.1. Commit mesajları `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` ile biter.

## Review Focus

1. **Oyun sırasında dil değiştirme:** görünen her metin aynı karede yeni dile geçer. Bu, gösterge, açık panel ve menü için geçerlidir; ekrandaki uyarı mesajları süresi dolana kadar eski dilde kalabilir. Yeniden başlatma gerekmez. Testler: Task 4 `HudView_RerendersOnLanguageChange`, Task 7 `Settings_LanguageChange_RaisesChanged`.
2. **Eksik veya yanlış yazılmış anahtar ya da eksik yer tutucu:** oyun çökmez ve boş metin göstermez; `⟦anahtar⟧` gösterir ve uyarıyı bir kez loglar. CSV'deki tutarsızlık testte yakalanır. Testler: Task 2 `Catalog_PlaceholdersMatchAcrossLanguages`, `Catalog_EveryKeyHasBothLanguages`; Task 3 `Loc_UnknownKey_ShowsMarker`, `Loc_MissingArgument_DoesNotThrow`.
3. **Çok büyük ya da negatif bütçe:** biçim doğru kalır (`-12.345.678.901 ₺`) ve etiket taşmaz. Testler: Task 3 `Fmt_Money_NegativeAndHuge`; yerleşim için Task 8 duman testindeki ekran görüntüleri.
4. **Yıl sonu raporu gelirken başka bir pencere açıksa ya da oyun 4× hızdaysa:** raporlar sıraya girer ve aynı anda tek pencere açılır. Pencere kapanınca oyun önceki hızına döner. Testler: Task 6 `ReportQueue_TwoReports_ShowsOneAtATime`, `ReportQueue_Close_RestoresPreviousSpeed`.
5. **Arayüze tıklama haritaya geçmemeli:** araç çubuğuna tıklamak alttaki haritaya durak koymaz. Haritanın boş bir yerine tıklamak ise durak koyar. Test: Task 8 duman testi `PERON_UI_OK`'ta `pointer_gate=ok`.

---

### Task 1: Font, tema ve panel ayarları

**Files:**
- Create: `Assets/Peron/UI/Fonts/Inter-Regular.ttf`, `Inter-SemiBold.ttf`, `Inter-Bold.ttf`, `OFL.txt` (Inter 4.1 sürüm zip'inin `extras/ttf/` klasöründen)
- Create: `Assets/Peron/UI/Peron.UI.asmdef`, `Assets/Peron/UI/Theme.uss`
- Create: `Assets/Peron/EditorTools/UiSetup.cs` (`EnsureUiAssets()`; `PeronFont.asset` ve `PeronPanel.asset` dosyalarını `Assets/Peron/Resources/PeronUI/` altına üretir)
- Create: `Assets/Peron/Presentation.Tests/UiAssetTests.cs`
- Modify: `docs/lisanslar.md` (Inter satırı), `Assets/Peron/EditorTools/BuildScript.cs` (build öncesi `UiSetup.EnsureUiAssets()`)

**Interfaces:**
- Produces:
  - `Resources.Load<PanelSettings>("PeronUI/PeronPanel")`
  - `Resources.Load<FontAsset>("PeronUI/PeronFont")`, dinamik font varlığı; SemiBold ve Bold yedek (fallback) olarak eklenir.
  - `Theme.uss`:
    - Renk değişkenleri: `--c-land #EFE6D2`, `--c-ink #2E3047`, `--c-panel rgba(250,247,240,0.94)`, `--c-error #E6403A`, `--c-accent #3C6FD8`.
    - Sınıflar: `.panel`, `.label`, `.value`, `.title`, `.btn`, `.btn--active`, `.toast`, `.toast--in`.
    - `.toast` geçişi: `opacity` ve `translate` 220 ms, ease-out-cubic.

- [ ] **Step 1: Write the failing test** — `UiAssetTests`

```csharp
[Test] public void Font_CoversTurkishAndLira()
{
    UiSetup.EnsureUiAssets();
    var f = Resources.Load<FontAsset>("PeronUI/PeronFont");
    Assert.IsTrue(f.HasCharacters("çğıöşüÇĞİÖŞÜ₺·–—…“”‘’×", out var missing, true, true), "eksik: " + string.Join(",", missing ?? new List<uint>()));
}
[Test] public void Panel_ScalesWithScreenHeight()
{
    var p = Resources.Load<PanelSettings>("PeronUI/PeronPanel");
    Assert.AreEqual(PanelScaleMode.ScaleWithScreenSize, p.scaleMode);
    Assert.AreEqual(new Vector2Int(1920, 1080), p.referenceResolution);
    Assert.AreEqual(1f, p.match);
    Assert.IsNotNull(p.textSettings);   // varsayılan font PeronFont
}
```

- [ ] **Step 2: Run** `tools\run-tests.ps1 -Filter UiAssetTests` — Expected: FAIL (`UiSetup` yok).
- [ ] **Step 3: Implement** — fontu `FontAsset.CreateFontAsset(Font)` ile dinamik (`AtlasPopulationMode.Dynamic`) olarak üret. PanelSettings'e bir `PanelTextSettings` bağla; varsayılan font PeronFont olsun. Asmdef'i Global Constraints'teki referanslarla kur. `Presentation.Tests` asmdef'ine `Peron.UI` ve `Peron.EditorTools` referanslarını ekle.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(ui): Inter font, tema ve panel ayarları`

### Task 2: Metin kataloğu (strings.csv) ve Localization içe aktarımı

**Files:**
- Create: `Assets/Peron/Localization/strings.csv`
  - Başlık satırı: `key,tr,en,note`, UTF-8, BOM'suz.
  - `Texts.cs`'teki her metin aynen `tr` sütununa taşınır.
  - Plan 4 ekranlarının metinleri de eklenir.
  - İngilizce çeviri tam yapılır.
- Create: `Assets/Peron/Game/StringCatalog.cs`
- Create: `Assets/Peron/EditorTools/LocalizationImporter.cs`
- Create: `Assets/Peron/Simulation.Tests/StringCatalogTests.cs`, `Assets/Peron/Presentation.Tests/LocalizationImportTests.cs`

**Interfaces:**
- Produces:
  - `StringCatalog.Parse(string csvText)`: RFC 4180 tırnak kuralları; çift tırnaklı alanlarda virgül, `""` ve satır sonu desteklenir. Aynı anahtar ikinci kez gelirse veya boş anahtar varsa `FormatException` fırlatır.
  - `catalog.Keys`: `IReadOnlyList<string>`.
  - `catalog.Get(string lang, string key)`: `string` döner, yoksa `null`.
  - `StringCatalog.Placeholders(string text)`: `SortedSet<int>` döner.
  - `const string StringCatalog.TableName = "Peron"`, `Languages = { "tr", "en" }`.
  - `LocalizationImporter.Import()` (menü: Peron/Metinleri İçe Aktar):
    - `Assets/Peron/Localization/Tables/` altında "Peron" StringTableCollection'ını oluşturur ya da günceller; CSV'de olmayan girdileri siler.
    - Locale'ler: `tr` (kod `tr-TR`) ve `en`.
    - `LocalizationSettings` üretir. Başlangıç seçicileri sırasıyla: kayıtlı tercih (`PlayerPrefLocaleSelector`, anahtar `peron.lang`), ardından sabit `tr-TR`.
    - Tabloları Addressables'a işaretler.

- [ ] **Step 1: Write the failing tests** — `StringCatalogTests`

```csharp
[Test] public void Parse_QuotedCommaQuoteNewline()
{
    var c = StringCatalog.Parse("key,tr,en,note\na.b,\"x, \"\"y\"\"\nz\",q,\n");
    Assert.AreEqual("x, \"y\"\nz", c.Get("tr", "a.b"));
}
[Test] public void Parse_DuplicateKey_Throws() =>
    Assert.Throws<FormatException>(() => StringCatalog.Parse("key,tr,en,note\na,1,1,\na,2,2,\n"));
[Test] public void Catalog_EveryKeyHasBothLanguages()          // gerçek strings.csv
{
    var c = StringCatalog.Parse(File.ReadAllText("Assets/Peron/Localization/strings.csv"));
    Assert.Greater(c.Keys.Count, 60);
    foreach (var k in c.Keys) foreach (var l in StringCatalog.Languages)
        Assert.IsFalse(string.IsNullOrWhiteSpace(c.Get(l, k)), $"{k}/{l} boş");
}
[Test] public void Catalog_PlaceholdersMatchAcrossLanguages()
{
    var c = StringCatalog.Parse(File.ReadAllText("Assets/Peron/Localization/strings.csv"));
    foreach (var k in c.Keys)
        CollectionAssert.AreEqual(StringCatalog.Placeholders(c.Get("tr", k)), StringCatalog.Placeholders(c.Get("en", k)), k);
}
[Test] public void Catalog_ContainsEveryKeyTheCodeUses()      // TextKeys (Task 3) ve UXML'deki tüm anahtarlar
```

The last test is written in Task 3, once `TextKeys` exists. In `LocalizationImportTests`:
- `Import_CreatesBothLocalesWithEveryKey`: after import, the collection's `tr-TR` and `en` tables contain every CSV key, and `GetEntry(key).Value` matches the CSV text.
- `Import_RemovesStaleEntries`: a key that was imported earlier and then deleted from the CSV is gone after a fresh import.

- [ ] **Step 2: Run** — Expected: FAIL (`StringCatalog` yok).
- [ ] **Step 3: Implement** — `StringCatalog` is pure C# in `Peron.Game`. Build the importer on `LocalizationEditorSettings.CreateStringTableCollection` / `GetStringTableCollection` and `AddressableAssetSettingsDefaultObject.GetSettings(true)`; it creates the Addressables settings if they don't exist yet.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(loc): strings.csv kataloğu ve Unity Localization içe aktarımı`

### Task 3: Çalışma zamanı metin erişimi (Loc), biçimleme (Fmt) ve Texts'in kaldırılması

**Files:**
- Create: `Assets/Peron/Game/TextKeys.cs` (`Texts.cs`'in yerine geçer; metin değil anahtar döndürür)
- Create: `Assets/Peron/Game/Fmt.cs`, `Assets/Peron/Presentation/Loc.cs`
- Delete: `Assets/Peron/Game/Texts.cs`
- Modify: `GameInput.cs`, `GameSession.cs` (`Notify(string key, params object[] args)`)
- Test: `Assets/Peron/Simulation.Tests/FmtTests.cs`, `Assets/Peron/Presentation.Tests/LocTests.cs`, `Assets/Peron/Presentation.Tests/NoHardcodedTextTests.cs`

**Interfaces:**
- Consumes: `StringCatalog` (Task 2).
- Produces:
  - `TextKeys.For(CommitResult | GeographyIssue | TransitMode | Elevation)`, `string` (anahtar) döndürür.
  - `Fmt.Money(long amount, string lang)`, `Fmt.Count(long n, string lang)`. Yalnızca tr ve en desteklenir; bilinmeyen dil en gibi biçimlenir.
  - `Loc` (statik, Peron.Presentation):
    - `string Get(string key, params object[] args)`
    - `string Language { get; }`, `void SetLanguage(string lang)`, `event Action Changed`
    - `void UseCatalog(StringCatalog c)`: testler ve editör için.
    - `void UseUnityLocalization()`: player'da; `LocalizationSettings.InitializationOperation.WaitForCompletion()` sonrası `StringDatabase.GetTable("Peron")`.
    - Bilinmeyen anahtar `⟦key⟧` döndürür ve anahtar başına bir kez `Debug.LogWarning` yazar.
    - Eksik argümanlar `FormatException` fırlatmaz; ham metin döner.
    - `SetLanguage` Unity'de `LocalizationSettings.SelectedLocale` değerini değiştirir ve `PlayerPrefs` `peron.lang` anahtarına yazar.

- [ ] **Step 1: Write the failing tests**

```csharp
// FmtTests
Assert.AreEqual("1.234.567 ₺", Fmt.Money(1234567, "tr"));
Assert.AreEqual("₺1,234,567", Fmt.Money(1234567, "en"));
Assert.AreEqual("-12.345.678.901 ₺", Fmt.Money(-12345678901, "tr"));   // Fmt_Money_NegativeAndHuge
Assert.AreEqual("-₺12,345,678,901", Fmt.Money(-12345678901, "en"));
Assert.AreEqual("0 ₺", Fmt.Money(0, "tr"));
Assert.AreEqual("1,234,567", Fmt.Count(1234567, "en"));
// LocTests (UseCatalog ile gerçek strings.csv)
Loc.SetLanguage("tr"); Assert.AreEqual("Hat açıldı", Loc.Get(TextKeys.For(CommitResult.Built)));
Loc.SetLanguage("en"); Assert.AreNotEqual("Hat açıldı", Loc.Get(TextKeys.For(CommitResult.Built)));
Assert.AreEqual("⟦yok.boyle⟧", Loc.Get("yok.boyle")); // Loc_UnknownKey_ShowsMarker
Assert.DoesNotThrow(() => Loc.Get("hud.budget"));                                             // Loc_MissingArgument_DoesNotThrow ({0} var, argüman yok)
int changed = 0; Loc.Changed += () => changed++; Loc.SetLanguage("tr"); Assert.AreEqual(1, changed);
// StringCatalogTests.Catalog_ContainsEveryKeyTheCodeUses: tüm enum değerleri için TextKeys.For(...) katalogda var
```

`NoHardcodedTextTests.Code_HasNoTurkishLiterals`: tarar:
- **Dosyalar:** `Assets/Peron/{Game,Presentation,UI}` altındaki `*.cs` dosyaları.
- **Çıkarma:** yorumlar (`//`, `///`, `/* */`) çıkarılır.
- **Bulgu:** `[çğıöşüÇĞİÖŞÜ₺]` içeren bir string literal varsa test, dosya:satır bilgisiyle başarısız olur.
- **İstisna:** yalnızca `Fmt.cs` içindeki `"₺"` sabitine izin verilir.

- [ ] **Step 2: Run** — Expected: FAIL (`TextKeys`/`Fmt`/`Loc` yok; literal taraması `DebugHud.cs`, `GameInput.cs` bulur).
- [ ] **Step 3: Implement**:
  - `Fmt`: `CultureInfo("tr-TR")` / `CultureInfo("en-US")`, `N0` biçimi, ₺ konumu Global Constraints'teki gibi.
  - `GameInput` ve `GameSession` mesajları anahtarlara geçer: `msg.line_removed`, `msg.no_line_here`, `msg.mode_selected` (`{0} · {1}`).
  - `DebugHud` bu görevde silinmez; yalnızca metinleri `Loc` üzerinden alır. Task 4'te silinir.
  - `GameBootstrap` açılışta `Loc.UseUnityLocalization()` çağırır.
  - `Boot` smoketest yollarında ve editör araçlarında `Loc.UseCatalog` kullanılır.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(loc): Loc/Fmt, anahtar tabanlı metinler; Texts kaldırıldı`

### Task 4: Oyun içi gösterge (HUD), araç çubuğu ve bildirimler

**Files:**
- Create: `Assets/Peron/Game/HudState.cs`, `Assets/Peron/Game/ToastQueue.cs`
- Create: `Assets/Peron/UI/Hud.uxml`, `Assets/Peron/UI/HudView.cs`, `Assets/Peron/UI/GameUi.cs` (UIDocument kökü)
- Delete: `Assets/Peron/Presentation/DebugHud.cs`
- Modify: `GameSession.cs` (`Message` → `ToastQueue Toasts`), `GameBootstrap.cs` (`GameUi` ekler)
- Test: `Assets/Peron/Simulation.Tests/HudStateTests.cs`, `ToastQueueTests.cs`, `Assets/Peron/Presentation.Tests/HudViewTests.cs`

**Interfaces:**
- Consumes: `Loc`, `Fmt`, `TextKeys` (Task 3); `Theme.uss`, `PeronPanel` (Task 1).
- Produces:
  - `HudState.From(SimulationState s, Treasury t, SimulationClock c, LineEditor e)`, readonly struct. Alanlar:
    - `long Balance`; `int Year`; `int Day`
    - `int Speed` (0 = duraklatıldı); `long DailyRiders`
    - `TransitMode Mode`; `Elevation Elevation`
    - `bool Drawing`; `long DraftCost`
    - `string IssueKey`: sorun yoksa `null`; `GeographyIssue` varsa onun anahtarı; yoksa ve bütçe yetmiyorsa `commit.not_enough_money`.
  - `ToastQueue`:
    - `Push(string key, object[] args, double now)`, `Visible(double now)` → `IReadOnlyList<Toast>`. `Toast` alanları: `Key`, `Args`, `ShownAt`.
    - En çok 3 bildirim görünür; her biri 3 sn kalır.
    - Aynı anahtar ve argümanla art arda gelen bildirim yenisini eklemez, var olanın süresini yeniler.
  - `HudView(VisualElement root)`:
    - `Render(HudState)`.
    - Elemanlar: `hud-budget`, `hud-date`, `hud-riders`, `hud-speed-0/1/2/4`, `tool-mode-<mode>`, `tool-elev-<elev>`, `draft-cost`, `draft-issue`, `heatmap-btn`, `toasts`, `attribution`.
    - Olaylar: `event Action<int> SpeedClicked`, `event Action<TransitMode> ModeClicked`, `event Action<Elevation> ElevationClicked`, `event Action HeatmapClicked`.
    - `Loc.Changed` gelince son durumu yeniden çizer.
    - `VisualElement[] PointerBlockers`: üst çubuk, araç çubuğu ve taslak paneli.

- [ ] **Step 1: Write the failing tests**
  - `HudState_IssueKey`:
    - Coğrafya sorunu varken `IssueKey == TextKeys.For(issue)`.
    - Sorun yok, `DraftCost > Balance` iken `IssueKey == "commit.not_enough_money"`.
    - Taslak yokken `null`.
  - `ToastQueue_MaxThree_ExpireAfter3s_DedupConsecutive`:
    - 4 farklı push sonrası `Visible(now).Count == 3`, en eskisi düşer.
    - `now + 3.01` anında görünen bildirim yok.
    - Aynı push iki kez yapılınca `Count == 1` ve `ShownAt` yenilenir.
  - `HudView_RendersBudgetAndDate_Tr`: UXML `AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/Hud.uxml").Instantiate()` ile yüklenir, `Loc.UseCatalog` + `tr` seçilir.
    - `Balance = 1234567` için `hud-budget` metni `"1.234.567 ₺"` içerir.
    - `Speed = 0` iken `hud-speed-0` elemanı `.btn--active` sınıfına sahiptir.
  - `HudView_RerendersOnLanguageChange`: render tr'de yapılır, sonra `Loc.SetLanguage("en")` çağrılır. `hud-budget` metni `"₺1,234,567"` içerir; `Render` yeniden çağrılmaz.
  - `HudView_ModeButton_RaisesModeClicked`: `using (var e = ClickEvent.GetPooled()) { e.target = btn; btn.SendEvent(e); }` ile tıklanır, olay `TransitMode.Tram` ile gelir.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**:
  - Yerleşim:
    - Üst çubuk solda: bütçe, tarih, yolcu.
    - Üst çubuk sağda: hız düğmeleri ve ısı haritası düğmesi.
    - Alt ortada araç çubuğu: 6 tür ve 3 kot; seçili olan `.btn--active`.
    - Araç çubuğunun üstünde taslak paneli: yalnız çizim sırasında görünür, maliyet ve kırmızı sorun metni.
    - Sağ üstte bildirimler, sağ altta OSM atfı.
  - `GameUi` (MonoBehaviour):
    - `UIDocument` ile `PeronPanel` kurar.
    - Her karede `HudState.From(...)` → `Render`.
    - Olayları oturuma bağlar: `Clock.Speed`, `Editor.SetMode`, `CycleHeatmap`.
  - Bildirim girişi: `.toast` + `.toast--in` sınıfı bir kare sonra eklenir, 220 ms geçiş.
  - `DebugHud` silinir.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(ui): UI Toolkit gösterge, araç çubuğu ve bildirimler; IMGUI kaldırıldı`

### Task 5: Hat listesi ve hat paneli

**Files:**
- Create: `Assets/Peron/Game/LinePanelModel.cs`
- Create: `Assets/Peron/UI/LinePanel.uxml`, `Assets/Peron/UI/LinePanelView.cs`
- Modify: `GameInput.cs`: hat çizilmiyorken bir durağa sol tıklayınca, o duraktaki en son hat seçilir. Delete tuşunun davranışı değişmez.
- Test: `Assets/Peron/Simulation.Tests/LinePanelModelTests.cs`, `Assets/Peron/Presentation.Tests/LinePanelViewTests.cs`

**Interfaces:**
- Consumes: `TransitNetwork.SetHeadway`, `TransitNetwork.MinHeadwayMinutes`, `LineEditor.RemoveLatestLineAt`, `Palette.LineColor`.
- Produces:
  - `LinePanelModel.From(Line line, TransitNetwork net)` döndürür:
    - `LineId Id`, `TransitMode Mode`, `Elevation Elevation`
    - `double LengthKm`, `int StopCount`, `int Vehicles`
    - `double HeadwayMinutes`, `double MinHeadway`
    - `bool IsLoop`
  - `LinePanelModel.StepHeadway(double current, int direction, double min)`:
    - Basamaklar 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 30 dakika.
    - `min` değerinin altındaki basamaklar atlanır; uçlarda değer aynı kalır.
  - `TransitNetwork.RemoveLine(LineId)` + `RemoveUnusedStations()`: tek doğrudan silme yolu.
  - `LinePanelView`:
    - `Show(LinePanelModel m, Color color)`, `Hide()`.
    - Olaylar: `event Action<int> HeadwayStepped`, `event Action DeleteConfirmed`.
    - Silme iki adımlıdır: ilk tıklamada düğme `line.delete_confirm` metnine geçer; 3 saniye içinde ikinci tıklama gelirse silinir.

- [ ] **Step 1: Write the failing tests**
  - `StepHeadway_SkipsBelowMin_ClampsAtEnds`:
    - `StepHeadway(5, -1, 4) == 4`, `StepHeadway(4, -1, 4) == 4`.
    - `StepHeadway(30, +1, 2) == 30`.
    - `StepHeadway(5, -1, 5.5) == 6`: geçerli değer en düşük sınırın altında kalıyorsa, değer sınıra uyan ilk basamağa çıkar.
  - `From_ComputesLengthKmAndLoop`.
  - `LinePanelView_DeleteNeedsTwoClicks`: tek tıklamada `DeleteConfirmed` gelmez; ikinci tıklamada gelir.
  - `LinePanelView_ShowsHeadwayInMinutes_Tr`: metin `"5 dk"` içerir. `en`'de `"5 min"` içerir.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**:
  - Panel sağdan kayarak açılır: `translate` 260 ms, OutCubic.
  - Esc ya da haritaya boş tıklama paneli kapatır.
  - Silme ya da sıklık değişikliğinden sonra `GameSession.SyncVisuals` çalışır ve bildirim gösterilir.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(ui): hat paneli (sıklık, silme onayı)`

### Task 6: Yıl sonu raporu

**Files:**
- Create: `Assets/Peron/Game/CountUp.cs`, `Assets/Peron/Game/ReportQueue.cs`
- Create: `Assets/Peron/UI/YearReport.uxml`, `Assets/Peron/UI/YearReportView.cs`
- Modify: `GameSession.cs` (`State.YearEnded` → `Reports.Enqueue`), `GameUi.cs`
- Test: `Assets/Peron/Simulation.Tests/CountUpTests.cs`, `ReportQueueTests.cs`, `Assets/Peron/Presentation.Tests/YearReportViewTests.cs`

**Interfaces:**
- Produces:
  - `CountUp.Value(long from, long to, float elapsed, float duration = 0.9f)` → `long`, `Easing.OutCubic` ile. Değer `elapsed ≥ duration` iken tam olarak `to` olur; negatif ya da NaN `elapsed` verilirse `from` olur.
  - `ReportQueue(SimulationClock clock)`:
    - `Enqueue(YearReport r)`; `YearReport Current` (yoksa `null`); `void Close()`; `IReadOnlyList<YearReport> History` (en çok 10).
    - İlk rapor geldiğinde o anki hız saklanır ve `clock.Speed = 0` yapılır.
    - `Close()` sıradaki raporu açar. Sıra boşalınca saklanan hıza döner; saklanan hız 0 ise 0 kalır.
  - `YearReportView`:
    - `Show(YearReport r, IReadOnlyList<YearReport> history)`, `Tick(float dt)`.
    - Elemanlar: `report-revenue`, `report-expenses`, `report-riders`, `report-balance`, `report-bars`.
    - `event Action Closed`.

- [ ] **Step 1: Write the failing tests**
  - `CountUp_EndpointsAndMonotonic`:
    - `Value(0, 1000, 0) == 0`; `Value(0, 1000, 0.9f) == 1000`; `Value(0, 1000, 5) == 1000`.
    - 0 ile 0,9 arasında değer azalmaz.
    - `Value(0, 1000, NaN) == 0`.
  - `ReportQueue_TwoReports_ShowsOneAtATime`:
    - İki enqueue sonrası `Current` ilk rapordur.
    - `Close` sonrası `Current` ikinci rapordur, ikinci `Close` sonrası `null`.
  - `ReportQueue_Close_RestoresPreviousSpeed`: speed 4 iken enqueue edilince speed 0 olur; tüm raporlar kapanınca 4'e döner.
  - `ReportQueue_HistoryKeepsTen`.
  - `YearReportView_CountsUpThenShowsExact_Tr`:
    - `Show` sonrası `report-revenue` başlangıçta `"0 ₺"`.
    - `Tick(1.0f)` sonrası `Fmt.Money(r.Revenue, "tr")`.
    - `report-bars` altında `history.Count` adet çubuk vardır.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**:
  - Pencere: arka plan karartması 200 ms; kart `OutBack` ile 0,92 → 1 ölçeklenerek gelir, 320 ms.
  - Sayılar `CountUp` ile artar.
  - Çubuklar soldan sağa sırayla büyür: her biri 400 ms, aralarında 80 ms gecikme. Çubukta yıl ve günlük yolcu gösterilir.
  - Gelir ve gider ayrı renktedir; kâr yeşil, zarar `--c-error`.
  - Kapatma: Devam düğmesi, Enter ya da Esc.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(ui): yıl sonu raporu (sayarak artan değerler, çizilen çubuklar)`

### Task 7: Ana menü, duraklatma menüsü, ayarlar ve krediler

**Files:**
- Create: `Assets/Peron/Game/GameSettings.cs` (`ISettingsStore`, `MemorySettingsStore`)
- Create: `Assets/Peron/Presentation/PlayerPrefsSettingsStore.cs`
- Create: `Assets/Peron/UI/MainMenu.uxml`, `MainMenuView.cs`, `PauseMenu.uxml`, `PauseMenuView.cs`, `Settings.uxml`, `SettingsView.cs`, `Credits.uxml`, `CreditsView.cs`, `MenuUi.cs`
- Create: `Assets/Scenes/Menu.unity` (`BuildScript.EnsureMenuScene()` ile üretilir)
- Modify:
  - `Boot.cs`: Menu sahnesini yükler. `-city` verilmişse ya da smoketest çalışıyorsa doğrudan Game sahnesine geçer.
  - `GameBootstrap.cs`: şehir kimliğini `-city` argümanından ya da `LaunchRequest.CityId` statik alanından alır.
  - `BuildScript.cs`: sahne listesi Boot, Menu, Game olur.
- Test: `Assets/Peron/Simulation.Tests/GameSettingsTests.cs`, `Assets/Peron/Presentation.Tests/MenuViewTests.cs`

**Interfaces:**
- Produces:
  - `GameSettings`:
    - Alanlar: `string Language` (`tr` / `en`; başka değer gelirse `tr`); `float UiScale` (0,8–1,25 arasına kırpılır; NaN gelirse 1); `bool Fullscreen`.
    - `Load(ISettingsStore)`, `Save(ISettingsStore)`, `event Action Changed`.
    - `ISettingsStore`: `GetString`, `SetString`, `GetFloat`, `SetFloat`, `GetInt`, `SetInt`.
  - `LaunchRequest.CityId`: `static string`, Peron.Game içinde.
  - `MainMenuView`:
    - Şehir listesi: `CityPackage` ile `StreamingAssets/Cities/*` klasörleri taranır. Ad `city.json`'daki `name.tr` / `name.en` alanından gelir (mevcut); alan yoksa klasör adı kullanılır.
    - Düğmeler: Oyna, Ayarlar, Krediler, Çıkış.
    - `event Action<string> CityChosen`.
  - `PauseMenuView`: Esc ile açılıp kapanır; oyunu durdurur ve önceki hıza geri döner. Düğmeler: Devam, Ayarlar, Ana menü, Çıkış.
  - `SettingsView`: dil seçimi (`settings.lang.tr` "Türkçe", `settings.lang.en` "English"; dil adları her iki dilde de kendi dilinde yazılır), arayüz ölçeği kaydırıcısı ve tam ekran düğmesi. Değişiklik anında uygulanır ve kaydedilir.
  - `CreditsView`: Peron, Inter (OFL 1.1), OpenStreetMap (ODbL; `city.json`'daki `attribution` satırları), Unity.

- [ ] **Step 1: Write the failing tests**
  - `Settings_RoundTripAndClamp`:
    - Kaydedilip yeniden yüklenen ayarlar eşittir.
    - `UiScale = 3` → `1.25`; `UiScale = NaN` → `1`; `Language = "de"` → `"tr"`.
  - `Settings_LanguageChange_RaisesChanged`.
  - `MainMenu_ListsCitiesInCurrentLanguage`: `StreamingAssets/Cities` altında üç şehir listelenir. tr'de `"İzmir"` görünür; tıklanınca `CityChosen("izmir")` gelir.
  - `PauseMenu_RestoresSpeed`: speed 2 iken menü açılınca speed 0 olur; Devam sonrası speed 2'ye döner.
  - `Credits_ContainsOsmAndOfl`: metin `"OpenStreetMap"` ve `"SIL Open Font License"` içerir.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**:
  - Menü arkasında İstanbul maketi yavaşça dönen kamerayla görünür: `GameSession.Create("istanbul")` simülasyonsuz kurulur ve `CameraRig` yaw değeri saniyede 3° artar.
  - Ekran geçişleri: `opacity` 250 ms ve `translate` 12 px.
  - `UiScale`, `PanelSettings.scale` değerine uygulanır.
- [ ] **Step 4: Run** `tools\run-tests.ps1` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(ui): ana menü, duraklatma, ayarlar, krediler; Boot → Menu → Game`

### Task 8: Build hattı ve arayüz duman testi

**Files:**
- Modify: `Assets/Peron/EditorTools/BuildScript.cs`: build öncesinde sırasıyla `UiSetup.EnsureUiAssets()`, `LocalizationImporter.Import()` ve `AddressableAssetSettings.BuildPlayerContent()` çalışır. Addressables hatası build'i durdurur ve `PERON_BUILD result=Failed` yazar.
- Modify: `Assets/Peron/Presentation/GameBootstrap.cs` (`-smoketest ui <lang>`), `tools/build-windows.ps1`
- Modify: `.gitignore` (`Assets/AddressableAssetsData/*/` build çıktıları; ayar varlıkları commit'lenir)

**Interfaces:**
- Consumes: her şey.
- Produces: `PERON_UI_OK lang=<tr|en> sample=<metin> pointer_gate=ok missing=0 shots=2` satırı, `Logs/shots/ui-<lang>-1920x1080.png` ve `Logs/shots/ui-<lang>-2560x1080.png`.

- [ ] **Step 1: Duman testini yaz** — `-smoketest ui <lang>` sırayla:
  1. `Loc.UseUnityLocalization()` ve `Loc.SetLanguage(lang)` çağırır.
  2. Menu sahnesini yükler. `menu.play` metni CSV'deki o dilin değerine eşit olmalı; değilse `PERON_SMOKE_FAIL loc`.
  3. Game sahnesini istanbul ile yükler, 2 kare bekler.
  4. Ekrandaki tüm `Label` ve `Button` metinlerinde `⟦` aranır; bulunanların sayısı `missing`'e yazılır.
  5. `GameUi` üzerinden bir durak taslağı başlatır, araç çubuğunun ortasına tıklama benzetir. Taslak durak sayısı değişmemelidir. Ardından haritada bir kara noktasına tıklama benzetir; taslak durak sayısı 1 artmalıdır. İkisi de doğruysa `pointer_gate=ok`.
  6. Oyun penceresi 1920×1080 ve 2560×1080 çözünürlüğe getirilir (`Screen.SetResolution`), her birinde birer kare sonra ekran görüntüsü alınır.
  7. Yıl sonu raporu tetiklenir, 1 sn beklenir, görüntü alınır ve rapor kapatılır.
  8. Sonuç satırı yazılır; `missing > 0` ise çıkış kodu 1 olur.
- [ ] **Step 2: Run** `tools\build-windows.ps1` — Expected: ilk çalıştırmada `ui` duman testi FAIL. Sebep: henüz yok, ya da Addressables içeriği build'e girmediği için `PERON_SMOKE_FAIL loc`.
- [ ] **Step 3: Implement** — `build-windows.ps1`'e `-smoketest ui tr` ve `-smoketest ui en` ekle; ikisi de grafik aygıtıyla ve `-screen-width 1920 -screen-height 1080` ile çalışır.
- [ ] **Step 4: Run** `tools\build-windows.ps1` — Expected:
  - `PERON_BUILD result=Succeeded`.
  - 7 eski duman testi `PERON_SMOKE_OK`.
  - 2 yeni satır: `PERON_UI_OK lang=tr ... pointer_gate=ok missing=0 shots=2`, `PERON_UI_OK lang=en ...`.
  - Ekran görüntülerine bakılır: metinler kesilmez, öğeler üst üste binmez, ₺ ve Türkçe karakterler doğru görünür.
- [ ] **Step 5: Run** `tools\run-tests.ps1` ve Python testleri — Expected: tümü PASS.
- [ ] **Step 6: Commit** `feat(build): Addressables içerik build'i ve arayüz duman testleri (tr/en)`
