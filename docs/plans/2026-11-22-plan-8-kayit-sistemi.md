# Plan 8 — Kayıt sistemi

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Oyuncu 5 elle + 1 otomatik kayıt yerine kaydeder; "Devam et" / "Yükle" oyunu kaydedilen günün durumuyla birebir açar.

**Architecture:** `Peron.Simulation` motor bağımsız kayıt modelini (`SaveData`, düz `[Serializable]` sınıflar) ve ağ/filo/bütçe/
takvimi kimlikleri koruyarak yakalayan/geri kuran `SaveState`'i barındırır (iç `Restore*` kancaları aynı derlemede). `Peron.Game`
JSON'a yazar/okur (`JsonUtility`), sürüm geçişini ve atomik dosya yazmayı yapar (`SaveFile`, `SaveSlots`). `Peron.Presentation`
`GameSession.Load` ile oturumu kayıttan kurar ve otomatik kaydı tetikler; `Peron.UI` kayıt listesi panelini ve menü düğmelerini ekler.

**Tech Stack:** Unity 6000.6.10f1, C# 9, UI Toolkit, NUnit EditMode, Unity Localization (strings.csv).

**Spec:** `docs/specs/2026-11-22-kayit-sistemi-tasarim.md`

**Önkoşul:** PR #6 (Plan 7) main'e birleşmiş olmalı. Uygulamaya başlamadan bu dalı (`kayit-sistemi`) güncel main'e rebase et;
plan Plan 7 kodunu (`Line.Name/ColorHex/PaidCost`, `Depot.Inherited`, `Fleet._inherited`, `StartMode`, `LaunchRequest`) varsayar.

## Global Constraints
- Kayıt yerleri: `slot-1.json` … `slot-5.json` (elle) ve `auto.json` (otomatik); klasör `Application.persistentDataPath/saves/`.
- `SaveData.CurrentFormat = 1`. `format` > güncel → `SaveError.NewerVersion`; okunamayan/tutarsız → `SaveError.Corrupt`;
  şehir paketi yok → `SaveError.CityMissing`.
- Atomik yazma: `<ad>.tmp` → `File.Replace(tmp, ad, ad.bak)` (ilk yazımda `File.Move`); okuma ana dosya bozuksa `.bak`'ı dener.
- Kaydedilmeyenler: `LastRiders`, `Version`, görseller, kamera, saat hızı (yükleme `Clock.Speed = 0` açılır), bekleyen rapor/
  bildirim kuyrukları, `SimulationClock` gün kesri. Kaydedilir: yıl sonu rapor geçmişi (`ReportQueue.History`, son 10) — Claude'un kararı,
  grafiğin yüklemede boş kalmaması için.
- Negatif `balance` geçerlidir; negatiflik denetimi yalnız sayaçlar, sayılar, seviye ve kimlikler için.
- Yüklemede `GeographyRules` uygulanmaz; hatlar `TransitNetwork.ValidateLine` ile doğrulanır.
- Otomatik kayıt: yıl sonu (tick döngüsü bittikten sonra, aynı karede) ve ana menüye dönüş (yalnız oturum kirliyse). Kirli = son
  kayıt/yüklemeden beri gün ilerledi ya da `Network.Version` değişti; otomatik kayıt da kirliliği temizler.
- Yazma hatası → toast `save.failed`; başarılı elle kayıt → toast `save.saved`; eski dosya sağlam kalır.
- Pause menüsünden yükleme: yeni durum önce tamamen kurulur ve doğrulanır, ancak sonra sahne yeniden yüklenir; başarısızsa oyun değişmez.
- Bütün görünen metin strings.csv (tr, en) + `Loc.Get`; NoHardcodedTextTests geçmeli. Game derlemesinde `record` yok.
- Test: `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Peron\tools\run-tests.ps1` (worktree'de kendi yolu:
  `C:\Dev\Peron-plan8\tools\run-tests.ps1`); build+duman: `tools\build-windows.ps1`. Unity lisansı düşerse (exit 198) BLOCKED bildir.

## Review Focus
1. Kaydet → yükle → kaydetmeden devam eden oturumla aynı gelecek: sonraki 400 günün bütçesi ve yıl raporu eşit — Görev 1 `Save_RoundTrip_FutureMatches`.
2. Yüklemeden sonra eklenen hat/istasyon/depo kimliği eskisiyle çakışmaz — Görev 1 `Save_RoundTrip_PreservesIdCounters`.
3. Devralınan araç ve depo yüklemeden sonra da iade 0 — Görev 1 `Save_RoundTrip_InheritedStaysFree`.
4. Yazma ortasında kesilme (`.tmp` kalmış, ana dosya bozuk) eski kaydı kaybettirmez — Görev 2 `SaveFile_CorruptMain_FallsBackToBak`, `SaveFile_StaleTmp_Ignored`.
5. Sıfır ilerlemeli yeni oyundan ana menüye dönmek iyi otomatik kaydı ezmez — Görev 3 `Autosave_CleanSession_DoesNotOverwrite`.

---

### Task 1: Kayıt modeli ve ağın yakalanması / geri kurulması (Simulation)

**Files:**
- Create: `Assets/Peron/Simulation/Save/SaveData.cs`, `Assets/Peron/Simulation/Save/SaveState.cs`
- Modify: `TransitNetwork.cs`, `Fleet.cs`, `SimulationState.cs`, `Treasury.cs` (yalnız `internal` restore kancaları)
- Test: `Assets/Peron/Simulation.Tests/SaveStateTests.cs`

**Interfaces:**
- Produces:
  - `[Serializable] public sealed class SaveData { public const int CurrentFormat = 1; public int format; public string gameVersion, savedAtUtc, cityId, mode; public int year, day; public long yearRevenue, yearExpenses, yearRiders, balance; public int nextStation, nextLine, nextDepot; public StationDto[] stations; public LineDto[] lines; public DepotDto[] depots; public CountDto[] idle, inherited; public LineCountDto[] onLine; public YearReportDto[] reports; }`
    - `StationDto { int id; double x, y; }`, `LineDto { int id; string mode, elevation; int[] stops; double targetHeadwayMinutes; long paidCost; string name, colorHex; }`,
      `DepotDto { int id, station; string mode; int level; bool inherited; }`, `CountDto { int depot; string model; int count; }`,
      `LineCountDto { int depot; string model; int line; int count; }`, `YearReportDto` = `YearReport` alanları. Enum'lar ad olarak (`ToString()`), sayı değil.
  - `public static class SaveState`
    - `SaveData Capture(TransitNetwork net, Treasury t, SimulationState s, IReadOnlyList<YearReport> reports)` — `format`, takvim, bütçe, ağ, filo, raporlar; üst bilgiyi (`cityId`, `mode`, `gameVersion`, `savedAtUtc`) çağıran doldurur.
    - `SaveResult Restore(SaveData d, CityGrid grid, out TransitNetwork net, out Treasury t, out SimulationState s, out List<YearReport> reports)` — `enum SaveResult { Ok, Corrupt }`; Corrupt'ta tüm `out`lar null.
  - İç kancalar (yalnız `SaveState` çağırır): `TransitNetwork.RestoreStation(StationId, Float2)`, `RestoreLine(LineId, mode, elevation, stops, headway, paidCost, name, colorHex)` (ValidateLine çağırır), `RestoreCounters(int nextStation, int nextLine)`; `Fleet.RestoreDepot(DepotId, StationId, mode, level, inherited)`, `RestoreIdle/RestoreOnLine/RestoreInherited(...)`, `RestoreNextDepot(int)`; `SimulationState.RestoreCalendar(year, day, yearRevenue, yearExpenses, yearRiders)`; `Treasury` balance'lı ctor zaten var.

- [ ] **Step 1: Write the failing tests** (`SaveStateTests.cs`; yardımcı: küçük `CityGrid` + 3 istasyon, 2 hat, 1 depo, araç al/ata — mevcut `TestFleet.cs`/`FleetTests` kurulumlarını kullan)
  - `Save_RoundTrip_NetworkEqual`: istasyon kimlik+konum, hat alanlarının tümü (stops sırası, headway, paidCost, name, colorHex), depo (station, mode, level, inherited), boşta/hatta/devralınan sayıları eşit.
  - `Save_RoundTrip_FutureMatches`: oturum A 200 gün ilerler → Capture → Restore = B; A ve B'yi 400 gün daha ilerlet; `Balance` eşit, ikisinin `YearEnded` raporları alan alan eşit (yıl içi sayaçlar korunuyor).
  - `Save_RoundTrip_PreservesIdCounters`: bir hat kaldırılmış ağda Restore sonrası `AddStation`/`AddLine`/`BuildDepot` kimliği A'dakiyle aynı.
  - `Save_RoundTrip_InheritedStaysFree`: `GrantDepot`+`GrantVehicles` ile devralınan; Restore sonrası `SellRefund(..)==0`, `RemoveLine` bakiyeyi değiştirmez.
  - `Save_NegativeBalance_Ok`: `balance = -5_000_000` → Ok.
  - `Save_Restore_Corrupt` (TestCase'ler): bilinmeyen durak kimliğine giden hat, hattı olmayan `onLine`, bilinmeyen model, negatif count, `level` aralık dışı, bilinmeyen `mode` adı, `day` ≥ `DaysPerYear`, null diziler → `SaveResult.Corrupt`.
  - `Save_Reports_RoundTrip`: 3 rapor yakalanır ve aynı sırayla geri gelir.
- [ ] **Step 2: Run tests, verify they fail** — run-tests.ps1; beklenen: derleme hatası (`SaveState` yok).
- [ ] **Step 3: Implement** `SaveData`, `SaveState`, kancalar. Restore yeni nesneler üzerinde çalışır (girdi ağını değiştirmez); herhangi bir `ArgumentException`/`KeyNotFoundException`/doğrulama hatası → Corrupt. Kancalar `Version`'ı artırabilir; Restore sonunda tutarlılık önemli, sürüm değeri değil.
- [ ] **Step 4: Run tests, verify all pass** (tam suite; mevcut testler değişmeden yeşil).
- [ ] **Step 5: Commit** — `feat(simulation): kayıt modeli, ağ yakalama ve geri kurma`

### Task 2: Kayıt dosyası, sürüm geçişi, kayıt yerleri (Game)

**Files:**
- Create: `Assets/Peron/Game/SaveFile.cs`, `Assets/Peron/Game/SaveSlots.cs`
- Test: `Assets/Peron/Simulation.Tests/SaveFileTests.cs` (geçici klasör: `Path.Combine(Path.GetTempPath(), "peron-save-" + Guid)`; TearDown siler)

**Interfaces:**
- Consumes: `SaveData` (Task 1).
- Produces:
  - `public enum SaveError { None, Corrupt, NewerVersion, CityMissing, WriteFailed }`
  - `public static class SaveFile`
    - `SaveError Write(string path, SaveData d)` — JsonUtility, atomik yazma (Global Constraints); IO hatası → WriteFailed, mevcut dosya bozulmaz.
    - `SaveError Read(string path, out SaveData d)` — ana dosya, okunamazsa `.bak`; `Migrate` sonrası format kontrolü.
    - `internal static string Migrate(string json, out int format)` — `static readonly Func<string,string>[] Steps` (index = kaynak format); format 1 için boş zincir. Test kancası: `internal static Func<string,string>[] StepsForTest` ile geçici zincir.
  - `public sealed class SaveSlotInfo { public string Slot; public bool IsAuto, Exists, CityAvailable; public string CityId, Mode, SavedAtUtc; public int Year, Day; public long Balance; public SaveError Error; }`
  - `public sealed class SaveSlots`
    - `public const int ManualCount = 5; public const string AutoSlot = "auto";` slot adları `"slot-1"`…`"slot-5"`, `"auto"`.
    - `SaveSlots(string directory, Func<string,bool> cityExists)` — üretimde `Path.Combine(Application.persistentDataPath,"saves")` ve `CityPackage` varlık kontrolü (çağıran verir).
    - `IReadOnlyList<SaveSlotInfo> List()` — önce auto, sonra 1–5; yalnız üst bilgi okunur (tam `Restore` yok).
    - `SaveSlotInfo Latest()` — `Exists && Error==None && CityAvailable` olanlardan en yeni `SavedAtUtc`; yoksa null.
    - `SaveError Save(string slot, SaveData d)`, `SaveError Load(string slot, out SaveData d)` (şehir yoksa CityMissing).

- [ ] **Step 1: Write the failing tests**
  - `SaveFile_WriteRead_RoundTrip` (alan alan, Task 1 test kurulumundan bir `SaveData`).
  - `SaveFile_CorruptMain_FallsBackToBak`: iki yazım (ikincisi `.bak` oluşturur) → ana dosyaya çöp yaz → Read `.bak`'taki ilk kaydı döner, `None`.
  - `SaveFile_StaleTmp_Ignored`: `<ad>.tmp`'ye çöp, ana dosya sağlam → Read Ok; sonraki Write başarılı.
  - `SaveFile_Garbage_Corrupt` (bak yok), `SaveFile_NewerFormat_NewerVersion` (`format: 2`).
  - `SaveFile_Migrate_RunsChainInOrder`: `StepsForTest` ile format 0 → 1 adımı alan adını değiştirir; Read sonucu yeni adla dolu.
  - `SaveFile_WriteFailed_KeepsOld`: hedef klasörde aynı adlı `.tmp` *klasörü* oluştur (yazma başarısız) → WriteFailed, eski dosya okunur.
  - `SaveSlots_List_OrderAndEmpty`, `SaveSlots_Latest_PicksNewest_SkipsCorruptAndMissingCity`, `SaveSlots_Load_CityMissing`.
- [ ] **Step 2: Run, verify fail.**
- [ ] **Step 3: Implement.** `savedAtUtc` karşılaştırması `DateTime.Parse(..., RoundtripKind)`.
- [ ] **Step 4: Run, verify pass.**
- [ ] **Step 5: Commit** — `feat(game): kayıt dosyası, sürüm geçişi ve kayıt yerleri`

### Task 3: Oturumu kayıttan açma, kirlilik ve otomatik kayıt (Presentation)

**Files:**
- Modify: `Assets/Peron/Presentation/GameSession.cs`, `Assets/Peron/Presentation/GameBootstrap.cs`, `Assets/Peron/Game/GameSettings.cs` (`LaunchRequest`), `Assets/Peron/Game/ReportQueue.cs` (geçmişi geri yükleme)
- Create: `Assets/Peron/Presentation/SaveService.cs`
- Test: `Assets/Peron/Presentation.Tests/GameSessionSaveTests.cs`

**Interfaces:**
- Consumes: `SaveState`, `SaveFile`, `SaveSlots`, `SaveError` (Tasks 1–2).
- Produces:
  - `LaunchRequest.Save` (`SaveData`, null = yeni oyun); `GameBootstrap.Start` doluysa `GameSession.Load` çağırır ve alanı temizler.
  - `GameSession.Capture() : SaveData` (üst bilgi dahil: `cityId`, `mode`, `Application.version`, `DateTime.UtcNow.ToString("o")`).
  - `static SaveError GameSession.TryBuild(SaveData d, out PreparedSave p)` — şehir paketini yükler + `SaveState.Restore`; sahneye dokunmaz. `PreparedSave` = ızgara, dünya, ağ, bütçe, durum, raporlar.
  - `static GameSession GameSession.Load(PreparedSave p)` — `Create` ile aynı görsel kurulum, ağ kayıttan; `Clock.Speed = 0`; `ReportQueue.RestoreHistory(reports)`; `IsDirty = false`.
  - `bool GameSession.IsDirty`, `void GameSession.MarkSaved()` — kirli = gün ilerledi ya da `Network.Version` son işaretten farklı.
  - `event Action GameSession.YearEndedAfterTick` — tick döngüsünde en az bir yıl biterse döngüden sonra bir kez.
  - `public sealed class SaveService` — `SaveService(SaveSlots slots, GameSession s)`; `SaveError SaveTo(string slot)` (başarıda `MarkSaved` + toast `save.saved`, hata → toast `save.failed`); `void Autosave()` (auto yerine, başarıda `MarkSaved`, hatada `save.failed`); `void AutosaveIfDirty()`. Oturum kurulunca `YearEndedAfterTick += Autosave`. `static SaveSlots SaveService.DefaultSlots()` (persistentDataPath/saves + `CityPackage.ListCities()`).
  - Yükleme akışı (UI çağırır): `SaveService.LoadAndSwitch(string slot, Action<SaveError> onError)` — `Load` → `TryBuild` → başarıda `LaunchRequest.Save = d` + Game sahnesini yükle; hatada `onError`, oturum değişmez.

- [ ] **Step 1: Write the failing tests**
  - `Session_SaveLoad_Today_Equal`: Today İstanbul oturumu 10 gün → `Capture` → `TryBuild`+`Load` → hat sayısı, adlar/renkler, araç sayıları, bakiye, yıl/gün eşit; `Clock.Speed == 0`; `IsDirty == false`.
  - `Session_Load_ReportsHistoryRestored`.
  - `Session_TryBuild_CityMissing`: `cityId = "yok"` → `CityMissing`, sahnede yeni GameSession yok.
  - `Dirty_AfterDayOrEdit`: yeni oturum temiz; 1 gün sonra kirli; `MarkSaved` → temiz; `SetHeadway` → kirli.
  - `Autosave_YearEnd_WritesAuto`: geçici klasörlü `SaveSlots`; 365 gün tick → `auto.json` var, `IsDirty == false`.
  - `Autosave_CleanSession_DoesNotOverwrite`: mevcut `auto.json` (yıl 3) + temiz yeni oturum → `AutosaveIfDirty` → dosya hâlâ yıl 3.
  - `Save_WriteFailed_ToastAndOldKept`: Task 2'deki `.tmp` klasörü hilesiyle → `Toasts` içinde `save.failed`.
- [ ] **Step 2: Run, verify fail.**
- [ ] **Step 3: Implement.** `Create` ve `Load` ortak görsel kurulumu tek özel metoda taşı; `Create`'in davranışı ve testleri değişmez.
- [ ] **Step 4: Run, verify pass** (GameSessionTests dahil tüm suite).
- [ ] **Step 5: Commit** — `feat: oturumu kayıttan açma ve otomatik kayıt`

### Task 4: Kayıt arayüzü, metinler ve duman (UI)

**Files:**
- Create: `Assets/Peron/UI/SaveList.uxml`, `Assets/Peron/UI/SaveList.uss`, `Assets/Peron/UI/SaveListView.cs`
- Modify: `MainMenu.uxml`, `PauseMenu.uxml`, `MenuViews.cs`, `MenuUi.cs`, `GameUi.cs`, `UiCatalog.cs` (+ `Editor/Setup/UiSetup.cs` katalog kaydı gerekiyorsa), `Assets/Peron/Localization/strings.csv`, `GameBootstrap.cs` (duman)
- Test: `Assets/Peron/Presentation.Tests/SaveListViewTests.cs`, `MenuViewTests.cs`

**Interfaces:**
- Consumes: `SaveSlots`, `SaveSlotInfo`, `SaveService`, `GameSession.IsDirty` (Tasks 2–3); `ScreenView` deseni (`Press`, `Show`/`Hide`, Loc yenileme).
- Produces:
  - Düğme adları: ana menü `menu-continue`, `menu-load`; pause `pause-save`, `pause-load`; liste satırları `save-slot-auto`, `save-slot-1`…`save-slot-5`; onay `save-confirm-yes`, `save-confirm-no`; `save-back`.
  - `public sealed class SaveListView : ScreenView` — `enum SaveListMode { Save, Load }`; `void Open(SaveListMode mode, IReadOnlyList<SaveSlotInfo> slots)`; `event Action<string> SaveChosen, LoadChosen; event Action Back`. Save modunda auto satırı yok; dolu yere kaydetme onay ister; Load modunda boş, bozuk ve şehri olmayan satır devre dışı (`save-slot--disabled`), `IsDirty`'de yükleme onay ister (`Func<bool> needsConfirm` ctor parametresi).
  - Satır metni: `Loc.Get("save.row", şehirAdı, modAdı, yıl, gün, Fmt.Money(balance), yerel tarih)`; boş `save.empty`; otomatik `save.auto`; hata `save.error.corrupt` / `save.error.newer` / `save.error.city_missing`.
  - Ana menü: `menu-continue` yalnız `SaveSlots.Latest() != null` iken görünür; basınca `LoadAndSwitch(latest)`.
  - Duman: `-smoketest save <city>` → yeni oyun, 3 gün, `SaveTo("slot-1")` (geçici klasör: `-savedir <path>`), `TryBuild` ile geri kur, bakiye ve hat sayısı eşitse 0 ile çık.

- [ ] **Step 1: Write the failing tests**
  - `SaveList_SaveMode_NoAutoRow_FilledAsksConfirm`, `SaveList_LoadMode_DisabledRows`, `SaveList_LoadMode_DirtyAsksConfirm`, `SaveList_RowText_UsesLoc` (tr ve en).
  - `MainMenu_Continue_HiddenWithoutSaves`, `MainMenu_Continue_VisibleWithSave`; `Pause_SaveAndLoad_OpenList`.
  - Yeni anahtarlar: `menu.continue`, `menu.load`, `pause.save`, `pause.load`, `save.title_save`, `save.title_load`, `save.empty`, `save.auto`, `save.row`, `save.saved`, `save.failed`, `save.confirm_overwrite`, `save.confirm_load_unsaved`, `save.yes`, `save.no`, `save.back`, `save.error.corrupt`, `save.error.newer`, `save.error.city_missing` — tr ve en dolu (LocalizationImportTests / NoHardcodedTextTests).
- [ ] **Step 2: Run, verify fail.**
- [ ] **Step 3: Implement.** Görünüm mevcut panellerin (DepotPanel/YearReport) Theme.uss sınıflarını kullanır; menüye dönüşte `AutosaveIfDirty()` `Pause.MainMenuRequested` içinde sahne yüklemeden önce.
- [ ] **Step 4: Run, verify pass** — run-tests.ps1 tümü; ardından `tools\build-windows.ps1` (mevcut dumanlar + yeni `save` dumanı yeşil).
- [ ] **Step 5: Commit** — `feat(ui): kaydet, yükle ve devam et`
