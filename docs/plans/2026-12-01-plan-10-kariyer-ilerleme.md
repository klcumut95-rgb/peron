# Kariyer İlerlemesi Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kariyere başkanlık dönemi hikâyesi: şehir başına 4 bölüm × 3 vaat, sahne kartı, tür/model kilitleri,
oyun genelinde şehir açılımı ve menüde Kariyer/Serbest ayrımı; serbest oyun değişmez.

**Architecture:** İçerik `CareerCatalog` (C# tablosu, Peron.Simulation). Bölüm ilerlemesi `StoryState`, kilitler
`Unlocks`; ikisi de `SimulationState` üzerinde, serbest oyunda null. Değerlendirme gün sonu ve yıl sonunda
deterministik; ilçe kapsaması Game'deki `DistrictMap`'ten kurulan `DistrictIndex` (hücre → ilçe) ile Simulation'da.
Oyun geneli şehir açılımı `CareerProfile` dosyası (Game). Kayıt formatı 2 → 3.

**Tech Stack:** Unity 6000.6.10f1, C#, UI Toolkit, NUnit EditMode, Unity Localization (strings.csv).

**Spec:** `docs/specs/2026-12-01-kariyer-ilerleme-tasarim.md`

## Global Constraints

- `Peron.Simulation` motor bağımsız ve deterministik; aynı durum → aynı vaat sonucu.
- Tüm metinler `Loc` üzerinden, `Localization/strings.csv` (CRLF satır sonu) tr + en; kodda Türkçe literal yok.
- Serbest oyun (StartMode.Empty / Today): `State.Story == null`, `State.Unlocks == null` → kilit yok, vaat yok.
- Kilit mevcut hatları/araçları asla durdurmaz: tür kilidi yalnız yeni çizimi, model kilidi yalnız satın almayı engeller.
- Bölüm süresi 730 gün; 2/3 vaat → "Yeni döneme geç"; 3/3 ya da süre dolunca kendiliğinden kapanır; ödül her durumda.
- Destek: vaat tutulduğu an +5, bölüm kapanışında tutulmamış her vaat −3; 0–100 kırpılır.
- Kariyer başlangıç kümesi: türler Metro, Metrobus, CommuterRail, Ferry; kademeler Economy, Standard.
- Format 2 kayıtları açılır (geçiş: kariyer kaydı → 1. bölüm kaydın gününde başlar, her şey açık; serbest → hikâye yok).
- Testler: `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Peron-plan10\tools\run-tests.ps1 [-Filter X]`;
  build + duman: `tools\build-windows.ps1`. Önce `robocopy C:\Dev\Peron\Library C:\Dev\Peron-plan10\Library /E /NFL /NDL /NJH /NJS`
  (çıkış 1 = başarı). Unity Hub açık olmalı (exit 198 = lisans).
- Commit sonu: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Yıl sonu ile bölüm son günü aynı güne düşerse: önce yıl kapanır (Mali vaat o yılla değerlendirilir), sonra bölüm.
   → Task 2 `Story_YearEndOnDeadline_ProfitCountsBeforeClose`.
2. Tür kilidi açıkken bugünkü ağdan gelen tramvay hattı çalışır, depo paneli açılır, araç atanır; yalnız yeni tramvay
   taslağı reddedilir. → Task 4 `Locks_InheritedTramLine_StillRuns`.
3. Plan 9 kariyer kaydı (format 2) yüklenince her şey açıktır, 1. bölüm kaydın gününde başlar, bekleme listesi ve destek
   korunur. → Task 3 `Migrate_Format2Career_AllUnlockedChapter1`.
4. Kariyer profili dosyası bozuk/yoksa yalnız İstanbul açık, oyun çökmez, şehir tamamlanınca dosya yeniden yazılır.
   → Task 4 `Profile_Corrupt_OnlyIstanbul_ThenRewritten`.
5. Rapor ile bölüm kartı aynı karede düşerse önce rapor, kapanınca kart açılır; ikisi aynı anda açık olmaz.
   → Task 5 `Ui_ChapterCard_WaitsForReport`.

---

### Task 1: Katalog, kilitler ve ilçe kapsaması (Simulation)

**Files:**
- Create: `Assets/Peron/Simulation/Career/CareerCatalog.cs`, `Unlocks.cs`, `DistrictIndex.cs`
- Modify: `Assets/Peron/Game/DistrictMap.cs` (`DistrictIndex BuildIndex(CityGrid g)`)
- Test: `Assets/Peron/Simulation.Tests/CareerCatalogTests.cs`, `UnlocksTests.cs`, `DistrictCoverageTests.cs`

**Interfaces:**
- Produces:
  - `enum PromiseKind { District, Riders, Profit, Support, Mode, Projects }`
  - `sealed record PromiseSpec(string Id, PromiseKind Kind, double Target, string District = null, TransitMode Mode = default)`
    (Target: District/Support oran 0–1 / 0–100, Riders adet, Profit ₺, Projects adet; Mode için 1). Metin anahtarı
    `"career.promise." + kind.ToLowerInvariant()` (bkz. Task 5).
  - `sealed record ChapterSpec(int Number, string SceneKey, IReadOnlyList<PromiseSpec> Promises,
    IReadOnlyList<TransitMode> UnlockModes, IReadOnlyList<VehicleTier> UnlockTiers)`; SceneKey `"career.<city>.<n>"`
    (→ `.headline`, `.advisor` anahtarları).
  - `sealed record CityCareer(string CityId, IReadOnlyList<ChapterSpec> Chapters, string NextCity)` (İzmir: NextCity null).
  - `static class CareerCatalog { const int ChapterDays = 730; static readonly string[] CityOrder = {"istanbul","ankara","izmir"};
    static CityCareer For(string cityId) /* yoksa null */; static int ChapterUnlocking(string cityId, TransitMode m);
    static int ChapterUnlocking(string cityId, VehicleTier t) /* 0 = başta açık, -1 = hiç */ }`
  - `sealed class Unlocks { static Unlocks All(); static Unlocks CareerStart(); bool IsModeOpen(TransitMode);
    bool IsModelOpen(string modelId) /* VehicleCatalog.Get(id).Tier */; void Grant(IEnumerable<TransitMode>, IEnumerable<VehicleTier>);
    IReadOnlyCollection<TransitMode> Modes; IReadOnlyCollection<VehicleTier> Tiers }`
  - `sealed class DistrictIndex { DistrictIndex(IReadOnlyList<string> names, int[] cellDistrict /* -1 = yok */);
    static readonly DistrictIndex Empty; int IndexOf(string name) /* -1 */; IReadOnlyList<string> Names }`
  - `static class DistrictCoverage { static double Share(CityGrid g, TransitNetwork n, DistrictIndex idx, int district) }`
    — ilçe hücrelerinden açık hatların durak etki alanındaki (`Catchment.RadiusMeters`) nüfus / ilçe nüfusu; ilçe
    nüfusu 0 ise 0. `CareerState.Coverage` ile aynı "her hücre bir kez" kuralı.
  - `DistrictMap.BuildIndex(CityGrid g) → DistrictIndex` (hücre merkezi `At(center)`).

- [ ] **Step 1: Başarısız testleri yaz**
  - `Catalog_EveryCity_FourChaptersThreePromises` (3 şehir; Number 1..4; Id'ler benzersiz).
  - `Catalog_Districts_ExistInCityPackage` (her District vaadi için `DistrictMap.Load(city).BuildIndex(grid).IndexOf(d) >= 0`).
  - `Catalog_Istanbul_MatchesSpec`: 1. bölüm vaatleri `District "Beykoz" 0.25`, `Riders 1_000_000`, `Profit 3_000_000_000`,
    ödül `[Tram]`; 2. `Mode Tram`, `District "Gebze" 0.20`, `Support 65`, ödül tier `[Large]`; 3. `District "Adalar" 0.30`,
    `Riders 1_300_000`, `Support 70`, ödül `[Funicular]` + tier `[Fast]`; 4. `District "Çatalca" 0.20`, `Projects 3`,
    `Riders 1_600_000`; `NextCity == "ankara"`.
  - `Catalog_UnlockingChapters`: İstanbul Tram → 1, Funicular → 3, Metro → 0; tier Large → 2, Fast → 3, Standard → 0.
  - `Unlocks_CareerStart_OnlyStartSet` (Tram/Funicular kapalı, `metro.karayel` kapalı, `metro.poyraz` açık),
    `Unlocks_All_Everything`, `Unlocks_Grant_Opens`.
  - `Coverage_DistrictShare_CountsOpenLinesOnly` (Uniform şehir, iki ilçe; inşaattaki hat sayılmaz; payı 0..1).
- [ ] **Step 2:** Çalıştır, derleme RED gör (`-Filter Catalog|Unlocks|Coverage`).
- [ ] **Step 3:** Uygula. Ankara ve İzmir içeriği: aynı kalıp, 5.4'teki boş ilçeler, ödüller o şehrin başlangıçta olmayan
  türlerinden (Ankara: Tram 1, Large 2, Funicular+Fast 3; İzmir: Funicular 1, Large 2, Fast 3), sayılar taze ağın
  yolcusunun ~%10/%35/%70 üstü. Kesin sayılar Task 2'nin bedava tik testine uymalı.
- [ ] **Step 4:** Tüm suite GREEN.
- [ ] **Step 5:** Commit `feat(simulation): kariyer kataloğu, kilitler ve ilçe kapsaması`.

### Task 2: Bölüm ilerlemesi (Simulation)

**Files:**
- Create: `Assets/Peron/Simulation/Career/StoryState.cs`
- Modify: `Simulation/SimulationState.cs` (`Story`, `Unlocks`, `StoryEvent` olayı, gün/yıl sonu çağrıları),
  `Simulation/Career/CareerState.cs` (`internal void AdjustSupport(double delta)`), `Game/ProjectDesk.cs` (kabulde `Story?.OnApproved(mode)`)
- Test: `Assets/Peron/Simulation.Tests/StoryStateTests.cs`, `StoryFreeTickTests.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces:
  - `enum StoryEventKind { PromiseKept, ChapterClosed, CityCompleted }`;
    `sealed record StoryEvent(StoryEventKind Kind, int Chapter, PromiseSpec Promise = null, int KeptCount = 0)`.
  - `sealed class StoryState { StoryState(CityCareer city, DistrictIndex districts, int startAbsoluteDay);
    CityCareer City; int ChapterNumber /* 1..4; tamamlanınca 4 */; int ChapterStartDay; bool Complete;
    IReadOnlyList<bool> Kept; int KeptCount; bool CanAdvance /* KeptCount >= 2 && !Complete */;
    int DaysLeft(int today); (double current, double target) Progress(PromiseSpec p, SimulationState s);
    IReadOnlyList<StoryEvent> Advance(SimulationState s, int today) /* oyuncu "Yeni döneme geç" */ }`
    + internal: `OnApproved(TransitMode)`, `OnYearClosed(YearReport)`, `AfterDay(SimulationState, int today)`,
    `Restore(...)` (Task 3 için sayaçlar: approvedCount, approvedModes, bestProfit).
  - `SimulationState`: `public StoryState Story { get; set; }`, `public Unlocks Unlocks { get; set; }`,
    `public event Action<StoryEvent> StoryChanged`.
- Kurallar: `AfterDay` her `AdvanceDay` sonunda (Career.AdvanceDay'den sonra) — tutulmamış vaatleri değerlendirir, yeni
  tutulana +5 ve `PromiseKept`; 3/3 ya da `today − start >= 730` → kapanış: tutulmamış her vaat −3, `Unlocks.Grant(ödül)`,
  `ChapterClosed`; 4. bölüm kapanınca `Complete = true` + `CityCompleted`, değilse sonraki bölüm `today`'de başlar.
  Yıl sonunda `OnYearClosed` (YearEnded'den önce, aynı gün `AfterDay`'den önce) Profit vaatleri için yılın
  `Revenue − Expenses` değerini bölüm içi en iyi değer olarak saklar. Mode/Projects sayaçları bölüm başında sıfırlanır.

- [ ] **Step 1: Başarısız testleri yaz**
  - `Story_PromiseKept_SupportPlusFiveOnce` (Support vaadi tutulur, destek +5, ikinci gün tekrar artmaz; olay bir kez).
  - `Story_TwoKept_CanAdvance_AdvanceGrantsAndStartsNext` (Advance → ödül açılır, Kept sıfır, ChapterStartDay = today,
    tutulmamış vaat −3).
  - `Story_AllThreeKept_ClosesAutomatically`; `Story_Deadline_ClosesWithRewardsAnyway` (730. gün, 0 vaat → −9, ödül var).
  - `Story_YearEndOnDeadline_ProfitCountsBeforeClose`.
  - `Story_ApprovalCounts_ModeAndProjects` (`ProjectDesk.Submit` kabulü → Mode ve Projects ilerler; ret saymaz).
  - `Story_FourthChapterClose_CityCompleted_NoMorePromises`.
  - `Story_FreePlay_NullStory_NoEvents`.
  - `StoryFreeTick_EachCity_WaitingKeepsNothing` (her şehir: bugünkü ağ, Career + Story + Unlocks.CareerStart, hiç eylem
    yok, 730 gün; her bölümün her vaadi için `Progress` tutulma eşiğinin altında; Mode/Projects 0). Şehir paketi
    yoksa `Assert.Ignore`.
- [ ] **Step 2:** RED.
- [ ] **Step 3:** Uygula. Bedava tik testi kırılırsa katalog sayıları yükseltilir (ledger'a yazılır).
- [ ] **Step 4:** Tüm suite GREEN.
- [ ] **Step 5:** Commit `feat(simulation): bölüm ve vaat ilerlemesi`.

### Task 3: Kariyer oturumu ve kayıt formatı 3

**Files:**
- Modify: `Simulation/Save/SaveData.cs` (CurrentFormat 3 + alanlar), `Simulation/Save/SaveState.cs`, `Game/SaveFile.cs`
  (`Format2To3`), `Presentation/GameSession.cs` (Create/TryBuild: Story + Unlocks + DistrictIndex)
- Test: `Assets/Peron/Simulation.Tests/SaveStateStoryTests.cs`, `SaveFileTests.cs` (geçiş zinciri 0→1→2→3),
  `Presentation.Tests/GameSessionCareerTests.cs`

**Interfaces:**
- Consumes: Task 1–2.
- Produces: `SaveData` alanları `storyChapter` (0 = hikâye yok), `storyChapterStart`, `storyKept` (bool[3]),
  `storyApproved`, `storyApprovedModes` (string[]), `storyBestProfit` (long, yoksa long.MinValue), `storyHasProfit` (bool),
  `storyComplete`, `unlockedModes`, `unlockedTiers` (string[]). `SaveState.Restore(d, g, districts, ...)` aşırı yüklemesi:
  DistrictIndex Game'den gelir. `GameSession.Create(city, Career)`: `State.Unlocks = Unlocks.CareerStart()`,
  `State.Story = new StoryState(CareerCatalog.For(city), DistrictMap.Load(city).BuildIndex(grid), 0)`.

- [ ] **Step 1: Başarısız testleri yaz**
  - `Save_Story_RoundTrip` (bölüm 2, Kept [true,false,true], sayaçlar, kilitler aynı döner).
  - `Save_Story_Corrupt` (TestCase: bölüm 0/5 kariyerde, Kept uzunluğu ≠ 3, bilinmeyen tür/tier adı → Corrupt).
  - `Migrate_Format2Career_AllUnlockedChapter1` (bölüm 1, start = kayıt mutlak günü, `Unlocks` tüm türler/kademeler,
    destek ve bekleme listesi korunur); `Migrate_Format2Free_NoStory`.
  - `Session_Career_HasStoryAndStartLocks`; `Session_FreePlay_NoStoryNoLocks`; `Session_Career_SaveLoad_KeepsStory`.
- [ ] **Step 2:** RED. **Step 3:** Uygula. **Step 4:** Tüm suite GREEN.
- [ ] **Step 5:** Commit `feat: kariyer hikâyesi kayıtta (format 3)`.

### Task 4: Kilitlerin uygulanması ve kariyer profili (Game)

**Files:**
- Create: `Assets/Peron/Game/CareerProfile.cs`
- Modify: `Game/LineEditor.cs` (`CommitResult.Locked`), `Game/ProjectDesk.cs` (Propose: kilitli tür → Locked),
  `Game/TextKeys.cs`, `Presentation/GameInput.cs` (SelectMode/NextMode kilidi atlar), `Game/DepotPanelModel.cs`
  (`DepotModelRow.Locked`), `UI/GameUi.cs` (Buy koruması), `Presentation/GameSession.cs` (CityCompleted → profil)
- Test: `Assets/Peron/Simulation.Tests/CareerProfileTests.cs`, `Presentation.Tests/CareerLocksTests.cs`

**Interfaces:**
- Consumes: Task 1–3.
- Produces:
  - `sealed class CareerProfile { static CareerProfile Load(string path) /* yok/bozuk → boş, LogError */;
    bool IsUnlocked(string cityId) /* istanbul her zaman; tamamlananın NextCity'si */; bool IsCompleted(string cityId);
    void MarkCompleted(string cityId); bool Save() }`; JSON `{ "version": 1, "completed": ["istanbul"] }`.
    `GameSession.ProfilePath` = `persistentDataPath/career-profile.json` (testte değiştirilebilir statik).
  - `static class CareerRules { static bool CanDraw(SimulationState s, TransitMode m); static bool CanBuy(SimulationState s, string modelId) }`
    (Unlocks null → true).
  - Bildirim anahtarları `career.locked_mode` "{0} {1}. bölümde açılır" / "{0} unlocks in chapter {1}",
    `career.locked_model` aynı kalıp.

- [ ] **Step 1: Başarısız testleri yaz**
  - `Locks_SelectLockedMode_RefusedWithToast` (kariyerde Tram seçimi editör türünü değiştirmez, `career.locked_mode`).
  - `Locks_NextMode_SkipsLocked`; `Locks_ProposeLockedMode_Locked` (Desk.Propose → `CommitResult.Locked`).
  - `Locks_InheritedTramLine_StillRuns` (bugünkü ağ İstanbul kariyeri: tramvay hattı Open, araçlı, gün ilerleyince yolcu taşır).
  - `Locks_BuyLockedModel_Refused_SellAllowed`; `Locks_FreePlay_NothingLocked`.
  - `DepotPanel_LockedModel_BuyDisabledWithReason` (`DepotPanelView`: kilitli modelin "Al" düğmesi `SetEnabled(false)`,
    yanında `career.locked_model` metni; açık model etkilenmez).
  - `Profile_Corrupt_OnlyIstanbul_ThenRewritten`; `Profile_CompleteIstanbul_UnlocksAnkara`.
  - `Session_CityCompleted_WritesProfile` (Story'yi 4. bölüm sonuna getirip gün ilerlet → profil dosyasında istanbul).
- [ ] **Step 2:** RED. **Step 3:** Uygula. **Step 4:** Tüm suite GREEN.
- [ ] **Step 5:** Commit `feat(game): tür ve model kilitleri, kariyer profili`.

### Task 5: Bölüm kartı ve vaat listesi (UI)

**Files:**
- Create: `Assets/Peron/UI/ChapterCard.uxml`, `.uss`, `ChapterCardView.cs`, `PromiseListView.cs`, `StoryFlow.cs`
- Modify: `UI/Hud.uxml` + `HudView.cs` (vaat paneli kökü, kilitli araç düğmeleri), `UI/GameUi.cs`, `UI/UiCatalog.cs`,
  `Editor/Setup/UiSetup.cs`, `Resources/PeronUI/UiCatalog.asset` (ChapterCard satırı), `UI/YearReportView.cs` + uxml
  (`report-promises`), `Game/HudState.cs` (`LockedModes`), `Localization/strings.csv`
- Test: `Assets/Peron/Presentation.Tests/ChapterCardViewTests.cs`, `PromiseListViewTests.cs`, `StoryFlowTests.cs`

**Interfaces:**
- Consumes: Task 1–4.
- Produces:
  - `ChapterCardView : ScreenView` (düğme `chapter-start`), `Show(ChapterSpec c, StoryState s, SimulationState st)`.
  - `PromiseListView(VisualElement hudRoot)`; `Render(StoryState s, SimulationState st, int today)`; düğmeler
    `promises-toggle` (daralt), `promises-advance` (yalnız CanAdvance). Kökü `Hud.uxml` içinde `promises`.
  - `StoryFlow(ChapterCardView, ReportQueue, SimulationClock, notify)`: `StoryChanged` olaylarını alır; `PromiseKept` →
    bildirim `career.kept` "Vaat tutuldu: {0} (+5 destek)"; `ChapterClosed` → yeni bölümün kartı (rapor açıksa
    kapanınca); kart açıkken saat durur, "Göreve başla" eski hıza döner; yeni kariyerin ilk karesinde 1. bölüm kartı.
    `CityCompleted` → `career.<city>.end` sahnesi aynı kartla (düğme `career.continue`).
  - Metin anahtarları: `career.chapter` "{0}. bölüm · {1}" ; `career.days_left` "{0} gün kaldı"; `career.advance`
    "Yeni döneme geç"; `career.start` "Göreve başla"; `career.promises` "Vaatler"; `career.promise.district`
    "{0}'ı ağa bağla"/"Connect {0} to the network" (+ ilerleme `career.progress.percent` "%{0} / %{1}");
    `career.promise.riders` "Günde {0} yolcu"; `career.promise.profit` "Yıllık kâr {0}"; `career.promise.support`
    "Halk desteği %{0}"; `career.promise.mode` "İlk {0} projesini meclisten geçir"; `career.promise.projects`
    "Bu dönemde {0} projeyi meclisten geçir"; `report.promises` "Vaatler: {0} / {1} tutuldu"; her bölüm için
    `career.<city>.<n>.headline`, `.advisor`, şehir sonu `career.<city>.end.headline`, `.advisor` (tr + en).
- [ ] **Step 1: Başarısız testleri yaz**
  - `ChapterCard_ShowsHeadlineAdvisorPromises_TrEn`; `PromiseList_ShowsProgressAndChecks`
    ("%12 / %25", ☑ tutulan); `PromiseList_AdvanceOnlyWhenTwoKept`; `PromiseList_FreePlay_Hidden`.
  - `Ui_ChapterCard_WaitsForReport`; `StoryFlow_Card_PausesAndRestoresSpeed`; `StoryFlow_Kept_Toast`.
  - `Hud_LockedModes_ButtonsMarked` (class `tool--locked`).
  - `Report_Career_ShowsPromisesLine`.
  - `Catalog_AllTextKeysExist` (her şehir/bölüm için headline/advisor tr ve en boş değil).
- [ ] **Step 2:** RED. **Step 3:** Uygula; UiCatalog.asset'e ChapterCard satırı (uxml .meta guid). **Step 4:** GREEN.
- [ ] **Step 5:** Commit `feat(ui): bölüm kartı ve vaat listesi`.

### Task 6: Menü Kariyer/Serbest, kayıt listesi ve duman testi

**Files:**
- Modify: `UI/MainMenu.uxml` + `MenuViews.cs` (`menu-kind-career`, `menu-kind-free`; serbestte `menu-mode-today`,
  `menu-mode-empty`; kariyerde şehir düğmeleri kilit/tamamlandı durumu; `menu-mode-career` kalkar), `UI/SaveListView.cs`
  (`career.save_mode` "Kariyer · {0}. bölüm"), `Game/SaveSlots.cs` özet alanı (storyChapter), `Presentation/GameBootstrap.cs`
  (CareerSmoke genişler), `Localization/strings.csv`
- Test: `Assets/Peron/Presentation.Tests/MenuCareerTests.cs`, `SaveListViewTests.cs`

**Interfaces:**
- Consumes: Task 1–5.
- Produces: `MainMenuView.Kind` (`MenuKind { Career, Free }`), `MainMenuView.SetProfile(CareerProfile)`; kariyerde kilitli
  şehir seçilemez (`menu-play` kapalı + `menu.city_locked` "{0} tamamlanınca açılır"). Duman: `PERON_SMOKE_OK mode=career
  opened=1 chapter=1 locked_refused=1 support=<n>`.
- [ ] **Step 1: Başarısız testleri yaz**
  - `Menu_Career_LockedCityNotPlayable`; `Menu_Career_CompletedCityMarked`; `Menu_Free_AllCitiesAndBothModes`;
    `Menu_Career_StartsCareerMode` (LaunchRequest.Mode == Career).
  - `SaveList_Career_ShowsChapter`.
- [ ] **Step 2:** RED.
- [ ] **Step 3:** Uygula. CareerSmoke: oturum açılınca 1. bölüm kartı görünür → `chapter-start` ile kapatılır; kilitli
  Tram seçimi denenir ve reddedilir (editör türü değişmez); sonra Plan 9 akışı (Metro ya da Metrobus ile proje —
  `SmokeTest.PickProject` modu parametre alır) ve açılış.
- [ ] **Step 4:** Tüm suite GREEN; `tools\build-windows.ps1` → build Succeeded, bütün dumanlar `ok=True`.
- [ ] **Step 5:** Commit `feat: menüde kariyer ve serbest, kariyer duman testi`.
