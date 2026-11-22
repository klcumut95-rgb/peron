# Meclis ve Proje Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kariyer modunda çizilen hat bir proje olur: sunum kartı, deterministik meclis oylaması, günlük taksitle
yıllara yayılan inşaat ve halk desteği; serbest oyun bugünkü gibi kalır.

**Architecture:** İnşaattaki hat ağın içinde `LineStatus.Construction` durumlu bir hattır; talep, kapsama ve rota
yalnız açık hatları görür. Meclis (`Council`) ve halk desteği (`CareerState`) `Peron.Simulation` içinde saf ve
deterministiktir; `SimulationState.Career` serbest oyunda null'dır. Arayüz yalnız gösterir; kayıt formatı 1 → 2.

**Tech Stack:** Unity 6000.6.10f1, C#, UI Toolkit, NUnit EditMode, Unity Localization (strings.csv).

**Spec:** `docs/specs/2026-11-22-meclis-ve-proje-tasarim.md`

## Global Constraints

- `Peron.Simulation` motor bağımsız (noEngineReferences) ve deterministik: aynı durum → aynı oy, aynı destek.
- Tüm metinler `Loc` üzerinden, `Localization/strings.csv` tr + en.
- Serbest oyun (StartMode.Empty / Today) değişmez: Enter anında inşa eder, meclis/destek görünmez.
- Format 1 kayıtları açılmaya devam eder (geçiş: `career=false`, `support=55`, bütün hatlar Open, `totalCost=paidCost`).
- Mevcut kurallar aynen: coğrafya (800 m köprü dahil), `CostCalculator.LineCost`, depo/filo, %70 iade.
- Testler: `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Peron-plan9\tools\run-tests.ps1 [-Filter X]`
  (çıktı `TESTS total= passed=`); build + duman: `tools\build-windows.ps1`. Worktree'ye önce ana repodaki `Library`
  klasörü kopyalanır (`robocopy C:\Dev\Peron\Library C:\Dev\Peron-plan9\Library /E /NFL /NDL /NJH /NJS`; çıkış 1 = başarı).
- Commit sonu: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Kayıt inşaat ortasında alınıp yüklenince taksitler kaldığı yerden sürer; açılışta ödenen toplam tam `TotalCost`
   olur (yuvarlama kayması yok). → Task 4 `Save_MidConstruction_ResumesAndPaysExactTotal`.
2. İnşaattaki hattın durağı açık bir hatla paylaşılıyorsa o durak hizmete devam eder; inşaattaki hat rotaya,
   aktarmaya ve kalabalık listesine girmez. → Task 1 `Construction_SharedStation_StillServedByOpenLine`.
3. Reddedilen çizim 30 gün içinde aynen sunulamaz (yıl dönümünü geçen bekleme dahil), değiştirilmiş çizim hemen
   sunulabilir, iptal edilen çizimde bekleme yoktur. → Task 3 `Projects_Cooldown_SpansYearBoundary`,
   `Projects_Cancelled_NoCooldown`.
4. Serbest oyunda (Empty/Today) Enter bugünkü gibi anında inşa eder; destek/meclis UI'si yoktur; format 1 kaydı
   serbest oyun olarak açılır. → Task 5 `Input_FreePlay_CommitBuildsInstantly`, Task 4 `Migrate_Format1_IsFreePlay`.
5. Bütçe inşaat sırasında eksiye düşerse taksitler kesilmeden sürer, oyun çökmez, meclis borç etkenini uygular.
   → Task 1 `Construction_NegativeBalance_KeepsCharging`, Task 2 `Council_DebtAfterCommitments_Penalised`.

---

### Task 1: İnşaattaki hat ve günlük taksit (Simulation)

**Files:**
- Modify: `Assets/Peron/Simulation/Line.cs`, `TransitNetwork.cs`, `Construction.cs`, `Catchment.cs`, `DemandModel.cs`,
  `RoutePlanner.cs`, `Fleet.cs` (`Service`), `SimulationState.cs`, `YearReport.cs`
- Test: `Assets/Peron/Simulation.Tests/ConstructionProjectTests.cs`

**Interfaces:**
- Produces:
  - `public enum LineStatus { Open, Construction }`; `Line.Status`, `Line.BuildDaysTotal`, `Line.BuildDaysDone`,
    `Line.TotalCost` (long), `Line.ProjectName` (string, null = yok) — hepsi `{ get; internal set; }`; açık hat için
    `BuildDaysTotal = BuildDaysDone = 0`, `TotalCost = PaidCost`.
  - `Construction.BuildDays(TransitMode mode, Elevation e, double lengthMeters) -> int`:
    Ferry → 30; aksi halde `max(30, ceil(km × g))`, g: Underground 8, Viaduct 5, Surface 3.
  - `Construction.StartProject(TransitNetwork n, TransitMode mode, Elevation e, IReadOnlyList<StationId> stops,
    double targetHeadway, string projectName, out LineId id) -> long` (toplam maliyet): doğrular, para çekmeden
    `Status=Construction` hat ekler, `TotalCost = LineCost(...)`, `BuildDaysTotal = BuildDays(...)`, `PaidCost = 0`.
  - `Construction.DailyInstalment(Line l) -> long`: `TotalCost / BuildDaysTotal`; son gün kalan tamamı
    (`TotalCost − PaidCost`), böylece toplam tam tutar.
  - `TransitNetwork.OpenLines` (`IEnumerable<Line>`, id sırasıyla), `TransitNetwork.IsServed(StationId)` (açık bir
    hattın durağı mı), `internal void OpenLine(LineId)` (Status=Open, `Version++`).
  - `SimulationState`: `event Action<LineId> LineOpened`; `long YearInvestment` (internal get);
    `AdvanceDay` sırası: talep yenile → gelir/işletme gideri → **inşaat taksitleri** (`Treasury.Charge`, `PaidCost +=`,
    `BuildDaysDone++`, bitince `OpenLine` + `MarkNetworkDirty` + `LineOpened`) → gün/yıl.
  - `YearReport(int Year, long Revenue, long Expenses, long AverageDailyRiders, long EndBalance, long Investment = 0,
    CareerYear Career = null)`; Revenue/Expenses işletme sonucudur, taksitler yalnız Investment'ta.
  - `Construction.RemoveLine` (mevcut) inşaattaki hatta da çalışır: iade `Refund(line)` = ödenen taksitlerin %70'i.

- [ ] **Step 1: Başarısız testleri yaz** (`ConstructionProjectTests`):
  - `BuildDays_Formula`: metro yer altı 21,7 km → 174; yüzey tramvay 4 km → 30 (alt sınır); viyadük 10 km → 50;
    vapur 12 km → 30.
  - `StartProject_NoMoneyCharged_StatusConstruction`: bakiye değişmez; `Status == Construction`, `PaidCost == 0`,
    `TotalCost == CostCalculator.LineCost(...)`.
  - `Construction_LineCarriesNoRiders`: tek inşaattaki hat → `DemandModel.Compute(...).TotalDailyRiders == 0`,
    `RidersPerLine` içinde yok.
  - `Construction_SharedStation_StillServedByOpenLine`: A–B açık, B–C inşaatta; `Catchment.Compute` B'yi içerir,
    C'yi içermez; `RoutePlanner` rotalarının `LinesUsed` listesinde inşaattaki hat yok; kalabalık listesinde yok.
  - `Instalments_SumExactlyToTotal_ThenOpens`: maliyeti `BuildDaysTotal`'a tam bölünmeyen hat; `BuildDaysTotal`
    gün sonra `PaidCost == TotalCost`, bakiye tam `TotalCost` kadar azalmış (gelir/gider sıfır olan ızgarada),
    `Status == Open`, `LineOpened` bir kez tetiklendi; bir gün önce hâlâ Construction.
  - `Construction_NegativeBalance_KeepsCharging`: bakiye 0 ile başla; taksitler sürer, bakiye eksiye iner, açılış olur.
  - `YearReport_InvestmentSeparate`: yıl içinde taksit ödenen oturumda `report.Investment == ödenen toplam`,
    `report.Expenses` taksitleri içermez.
  - `Cancel_RefundsSeventyPercentOfPaid`: 10 gün sonra `RemoveLine` → iade `PaidCost*70/100`, kullanılmayan duraklar silinir.
  - `Construction_VehiclesAssigned_NotRunning`: depo + araç atanmış inşaattaki hat → `Fleet.Service(id).Running == false`,
    `Fleet.DailyCost()` araçları içerir.
- [ ] **Step 2:** `run-tests.ps1 -Filter ConstructionProjectTests` → derleme hatası (LineStatus yok).
- [ ] **Step 3:** Interfaces'taki üyeleri uygula. Catchment yalnız `IsServed` duraklarla; DemandModel ve RoutePlanner
  `OpenLines` ile; `Fleet.Service` inşaattaki hatta araç sayısını 0 raporlar (atama sayıları korunur).
- [ ] **Step 4:** Filtreli testler GREEN, ardından tüm suite yeşil (mevcut determinizm testleri dahil).
- [ ] **Step 5:** Commit `feat(simulation): inşaattaki hat ve günlük taksit`.

### Task 2: Meclis ve halk desteği (Simulation)

**Files:**
- Create: `Assets/Peron/Simulation/Career/Council.cs`, `CareerState.cs`, `ProjectForecast.cs`
- Modify: `SimulationState.cs` (Career), `YearReport.cs` (CareerYear)
- Test: `Assets/Peron/Simulation.Tests/CouncilTests.cs`, `CareerStateTests.cs`

**Interfaces:**
- Consumes: Task 1 (`OpenLines`, `IsServed`, `LineStatus`, `TotalCost`, `PaidCost`, `LineOpened`).
- Produces:
  - `public enum CouncilFactor { Value, Debt, Support, Load }`
  - `public sealed record CouncilVerdict(int Yes, int No, bool Passed, double Ratio, IReadOnlyList<CouncilFactor> Objections,
    bool StrongSupport)`
  - `public static class Council`: `const int Members = 31, Majority = 16; const double Base = 0.20, SupportWeight = 0.40,
    ValueWeight = 0.45, DebtPenalty = 0.30, DebtFloor = -10_000_000_000, LoadPerProject = 0.04, StrongRatio = 0.7,
    ObjectionThreshold = 0.05; const double ValueAnchor` (V*, Step 3'te ayarlanır).
  - `Council.Evaluate(double support, long expectedExtraRiders, long cost, long balance, long remainingCommitments,
    int constructionsIncludingThis) -> CouncilVerdict`:
    - valueTerm = `ValueWeight × clamp01((riders / (cost/1e9)) / ValueAnchor)` (cost ≤ 0 → tam puan)
    - debtTerm: after = `balance − remainingCommitments − cost`; ≥ 0 → 0; ≤ DebtFloor → −DebtPenalty; arası doğrusal
    - loadTerm = `−LoadPerProject × max(0, n − 2)`
    - ratio = clamp01(Base + SupportWeight×support/100 + valueTerm + debtTerm + loadTerm);
      Yes = `round(31 × ratio, AwayFromZero)`, No = 31 − Yes, Passed = Yes ≥ 16
    - eksikler: Support `0.40 − supportTerm`, Value `0.45 − valueTerm`, Debt `−debtTerm`, Load `−loadTerm`;
      Objections = eksiği > 0,05 olanların en büyük ikisi (eşitlikte enum sırası); StrongSupport = ratio ≥ 0,7 (o zaman Objections boş).
  - `ProjectForecast.ExtraRiders(CityGrid g, TransitNetwork n, TransitMode mode, Elevation e,
    IReadOnlyList<Float2> newStopPositions, IReadOnlyList<StationId?> existing) -> long`: ağın kopyasında (SaveState
    Capture/Restore) projeyi **açık** hat olarak ekleyip `DemandModel` toplamındaki artışı döndürür; asıl ağa dokunmaz.
  - `public sealed class CareerState`: `const double StartSupport = 55, DriftDays = 60, OpeningBonus = 3`;
    `double Support`; `double SupportTrend30` (bugün − 30 gün önce); `void AdvanceDay(CityGrid g, TransitNetwork n,
    RiderReport r, YearReport lastYear)`: `Support += (Target − Support) / 60`;
    `static double Target(double coverage, double crowdedShare, YearReport lastYear)` =
    clamp(20 + 60×coverage − 15×crowdedShare + (lastYear == null ? 0 : (Revenue − Expenses ≥ 0 ? +10 : −10)), 0, 100);
    `static double Coverage(CityGrid g, TransitNetwork n)` = açık-hat duraklarının `Catchment` nüfusu / toplam nüfus;
    `void OnLineOpened()` → `Support = min(100, Support + 3)`; yıl sayaçları `Opened, Approved, Rejected` ve
    `SupportAtYearStart`; `internal` restore kancaları.
  - `SimulationState.Career` (`CareerState`, null = serbest); AdvanceDay yeni günün sonunda `Career?.AdvanceDay(...)`;
    `LineOpened` → `Career?.OnLineOpened()`; yıl sonu raporuna
    `CareerYear(double SupportStart, double SupportEnd, int Opened, int Approved, int Rejected)` eklenir, sayaçlar sıfırlanır.

- [ ] **Step 1: Başarısız testleri yaz:**
  - `Council_WorthlessProject_FailsAtStartSupport`: support 55, riders 0, borçsuz, n=1 → Yes 13, Passed false,
    Objections[0] == Value.
  - `Council_ValuableProject_PassesAtZeroSupport`: support 0, riders = ValueAnchor × (cost/1e9), borçsuz → Yes 20, Passed.
  - `Council_DebtAfterCommitments_Penalised`: after = −5e9 → debtTerm −0,15 (Ratio farkı ile doğrula); ≤ −10e9 → −0,30;
    `remainingCommitments` bakiyeden düşülür.
  - `Council_Load_ThirdProjectOnward`: n=2 → 0; n=3 → −0,04; n=4 → −0,08.
  - `Council_StrongSupport_NoObjections`: ratio ≥ 0,7 → StrongSupport, Objections boş.
  - `Council_Deterministic`: aynı girdi iki kez → eşit kayıtlar.
  - `Council_ValueAnchor_MatchesIstanbulMedian` (Simulation.Tests, `CityPackage` ile İstanbul bugünkü ağı):
    açık hatların `riders/(LineCost/1e9)` medyanı ile `Council.ValueAnchor` arasındaki fark ≤ %10.
  - `Council_RealShortEfficientLine_PassesAtZeroSupport` (İstanbul bugünkü ağı): ağa eklenen 4–5 duraklı yüzey
    tramvay/metrobüs uzantısı (uygulayıcı yoğun bir bölgede seçer, test içinde koordinatları sabit), `ProjectForecast`
    ile riders, support 0, gerçek bakiye → Passed.
  - `Forecast_DoesNotMutateNetwork`: çağrı öncesi/sonrası `Version`, istasyon ve hat sayısı aynı.
  - `Career_Target_Formula`: coverage 0,5, crowded 0,2, kârlı yıl → 20+30−3+10 = 57; sınırlar 0 ve 100.
  - `Career_Drift_TowardTarget`: support 55, target 85 → bir gün sonra 55,5.
  - `Career_OpeningBonus_Capped`: 99 → 100.
  - `Career_YearReport_HasSummary`: kariyer oturumunda yıl raporunda `Career` dolu, sayaçlar sonraki yıl 0; serbest
    oturumda `Career == null`.
- [ ] **Step 2:** `-Filter "CouncilTests|CareerStateTests"` → derleme hatası.
- [ ] **Step 3:** Uygula. `ValueAnchor`ı medyan testinin yazdırdığı değerden (tam sayıya yuvarlanmış) sabit olarak gir;
  yuvarlamayı ledger'a `Ruling:` olarak yaz.
- [ ] **Step 4:** GREEN + tüm suite.
- [ ] **Step 5:** Commit `feat(simulation): meclis oylaması ve halk desteği`.

### Task 3: Proje sunma, bekleme listesi ve ilçe adları (Game)

**Files:**
- Create: `Assets/Peron/Game/ProjectDesk.cs`, `Assets/Peron/Game/DistrictMap.cs`
- Modify: `Assets/Peron/Game/LineEditor.cs`, `Assets/Peron/Game/CityPackage.cs`
- Test: `Assets/Peron/Simulation.Tests/ProjectDeskTests.cs`, `DistrictMapTests.cs`

**Interfaces:**
- Consumes: Task 1 `Construction.StartProject`, Task 2 `Council.Evaluate`, `ProjectForecast.ExtraRiders`, `CareerState`.
- Produces:
  - `DistrictMap`: `static DistrictMap Load(string cityId)` (`geometry.json` içindeki `districts` dizisi; JsonUtility iç
    içe dizileri okuyamaz — yalnız bu diziyi okuyan küçük bir ayrıştırıcı), `string At(Float2 p)` (çokgen içi; yoksa
    null), `IReadOnlyList<string> Along(IEnumerable<Float2> stops)` (sıralı, tekrarsız).
  - `public sealed record ProjectProposal(TransitMode Mode, Elevation Elevation, IReadOnlyList<DraftStop> Stops,
    double LengthMeters, long Cost, int BuildDays, long ExpectedRiders, IReadOnlyList<string> Districts, string NameKey,
    object[] NameArgs, string Key)`; Key = mod|kot|durak dizisi (var olan durak "s<id>", yeni durak metreye yuvarlı "x,y").
  - `LineEditor.Propose(DistrictMap d, CityGrid g, out ProjectProposal p) -> CommitResult`: Commit'in denetimleri
    (TooFewStops, Invalid, Geography) — **NotEnoughMoney yok**; ağa dokunmaz.
  - `LineEditor.CommitProject(ProjectProposal p, string displayName, out LineId id) -> CommitResult`: yeni durakları oluşturur,
    `Construction.StartProject`, taslağı temizler; dönüş `Built`.
  - `public enum SubmitOutcome { Approved, Rejected, CoolingDown }`
  - `ProjectDesk(SimulationState s, TransitNetwork n, Treasury t, LineEditor e)`:
    `CouncilVerdict Preview(ProjectProposal p)`; `SubmitOutcome Submit(ProjectProposal p, string displayName, out CouncilVerdict v, out LineId id)`
    — onayda `CommitProject` + `Career.Approved++`; retde `Career.Rejected++`, bekleme `Key → bugün + 30` (mutlak gün
    = `(Year−1)×365 + Day`), taslak korunur; `bool IsCoolingDown(string key, out int daysLeft)`; bekleme listesi
    `CareerState` içinde tutulur (kayda girer).
  - İsim Game katmanında Loc'suz taşınır: `ProjectProposal.NameKey` + `NameArgs` (object[]): ilk ve son durağın ilçesi
    farklıysa `project.name_two` [ilk, son, mode], aynıysa `project.name_one` [ilçe, mode], ilçe yoksa
    `project.name_none` [mode, sıra no]; mode TransitMode olarak verilir, Presentation `Loc` ile tür adına çevirir.
    Görünen ad `ProjectDesk.Submit(p, string displayName, ...)` ile gelir ve `Line.ProjectName`'e yazılır.

- [ ] **Step 1: Başarısız testleri yaz:**
  - `DistrictMap_Istanbul_KnownPoints`: Kadıköy ve Beşiktaş'ın bilinen bir noktası doğru ada döner; denizde null.
  - `DistrictMap_Along_OrderedUnique`.
  - `Propose_DoesNotTouchNetworkOrMoney`; `Propose_GeographyIssue_Rejected`; `Propose_IgnoresMoney` (bakiye 0 → Ok).
  - `Submit_Approved_StartsConstruction_NoCharge`: hat Construction, bakiye değişmedi, taslak boş, Approved 1.
  - `Submit_Rejected_KeepsDraft_StartsCooldown`: taslak aynı, Rejected 1, `IsCoolingDown` 30.
  - `Projects_Cooldown_SpansYearBoundary`: yılın 350. günü ret → ertesi yılın 14. gününde hâlâ bekliyor (1 gün kaldı),
    15. gün sunulabilir.
  - `Projects_ModifiedDraft_SubmitsImmediately`: bir durak ekle → yeni Key → oylama yapılır.
  - `Projects_Cancelled_NoCooldown`: onaylanıp iptal edilen çizim aynen hemen sunulabilir.
  - `Submit_CoolingDown_NoVote`: `CoolingDown` döner, sayaçlar değişmez.
- [ ] **Step 2:** `-Filter "ProjectDeskTests|DistrictMapTests"` → derleme hatası.
- [ ] **Step 3:** Uygula.
- [ ] **Step 4:** GREEN + tüm suite.
- [ ] **Step 5:** Commit `feat(game): proje sunma, bekleme ve ilçe adları`.

### Task 4: Kariyer başlangıcı ve kayıt formatı 2

**Files:**
- Modify: `Assets/Peron/Game/GameSettings.cs` (`StartMode`), `Assets/Peron/Presentation/GameSession.cs`,
  `Assets/Peron/Simulation/Save/SaveData.cs`, `SaveState.cs`, `Assets/Peron/Game/SaveFile.cs` (Steps[1])
- Test: `Assets/Peron/Simulation.Tests/SaveStateCareerTests.cs`, `Assets/Peron/Presentation.Tests/GameSessionCareerTests.cs`

**Interfaces:**
- Consumes: Task 1–3.
- Produces:
  - `enum StartMode { Empty, Today, Career }`; `LaunchRequest.ParseMode("career")`.
  - `GameSession.Create(city, StartMode.Career)`: bugünkü ağ + `Treasury.TodayStartingBalance` +
    `State.Career = new CareerState()`; `GameSession.Desk` (`ProjectDesk`, serbestte null), `GameSession.Districts`.
  - `SaveData.CurrentFormat = 2`; yeni alanlar: `career` (bool), `support`, `supportHistory` (double[] son 30 gün),
    `yearInvestment`, kariyer yıl sayaçları ve `supportAtYearStart`, `cooldowns` (`CooldownDto { string key; int untilDay; }[]`);
    `LineDto` + `status`, `buildDaysTotal`, `buildDaysDone`, `totalCost`, `projectName`; `YearReportDto` + `investment`
    ve kariyer özeti alanları (`hasCareer` bayrağıyla).
  - Geçiş `Steps[1]` (format 1 → 2): JSON'u format-2 `SaveData`ya oku, eksikleri doldur (status "Open",
    `totalCost = paidCost`, `career = false`, `support = 55`, diziler boş), `format = 2` yaz.
  - Restore denetimleri: status bilinmiyorsa Corrupt; Construction hat için `0 ≤ buildDaysDone < buildDaysTotal`,
    `0 ≤ paidCost ≤ totalCost`; Open hat için `buildDaysDone == buildDaysTotal == 0`; support NaN/aralık dışı → Corrupt.

- [ ] **Step 1: Başarısız testleri yaz:**
  - `Save_MidConstruction_ResumesAndPaysExactTotal`: 7 günlük inşaattan 3 gün sonra kaydet → dosyaya yaz/oku → geri
    kur; kalan günler sonunda iki oturumda `PaidCost == TotalCost`, bakiye ve `Support` eşit.
  - `Save_Career_RoundTrip`: support, trend geçmişi, cooldown, yıl sayaçları, projectName korunur.
  - `Migrate_Format1_IsFreePlay`: Plan 8 formatında elle yazılmış JSON → `career=false`, bütün hatlar Open,
    `totalCost == paidCost`; yüklenen oturumda `State.Career == null`.
  - `Restore_ConstructionInconsistent_Corrupt` (TestCaseSource): buildDaysDone ≥ total, paidCost > totalCost,
    bilinmeyen status, support NaN.
  - `Session_Career_StartsWithTodayNetworkAndSupport`: `Create("istanbul", Career)` → hat sayısı Today ile aynı,
    bakiye 70 milyar, `Career.Support == 55`, `Desk != null`.
  - `Session_FreePlay_NoCareer`: Empty ve Today → `State.Career == null`, `Desk == null`.
- [ ] **Step 2:** `-Filter "SaveStateCareerTests|GameSessionCareerTests"` → RED.
- [ ] **Step 3:** Uygula; mevcut Plan 8 kayıt testleri (`SaveFileTests` geçiş zinciri) güncel formata göre düzeltilir,
  düzeltmeler ledger'a.
- [ ] **Step 4:** GREEN + tüm suite.
- [ ] **Step 5:** Commit `feat: kariyer başlangıcı ve kayıt formatı 2`.

### Task 5: Sunum kartı ve meclis sonucu (UI)

**Files:**
- Create: `Assets/Peron/UI/ProjectCard.uxml`, `ProjectCard.uss`, `ProjectCardView.cs`
- Modify: `Assets/Peron/Presentation/GameInput.cs` (Commit), `Assets/Peron/UI/GameUi.cs`, `UiCatalog.cs`,
  `Editor/Setup/UiSetup.cs`, `UI/MenuViews.cs` + `MainMenu.uxml` (`menu-mode-career`), `Localization/strings.csv`
- Test: `Assets/Peron/Presentation.Tests/ProjectCardViewTests.cs`, `GameInputCareerTests.cs`

**Interfaces:**
- Consumes: Task 3 `ProjectDesk`, `ProjectProposal`, `SubmitOutcome`; Task 4 `GameSession.Desk`.
- Produces:
  - `ProjectCardView(VisualElement root)`: `Show(ProjectProposal p, CouncilVerdict preview, int cooldownDaysLeft)`,
    `ShowResult(SubmitOutcome o, CouncilVerdict v)`, `Hide()`, `bool Visible`; olaylar `SubmitRequested`,
    `EditRequested`, `CancelRequested`; öğe adları `project-card`, `project-name`, `project-stats`, `project-cost`,
    `project-build`, `project-riders`, `project-districts`, `project-trend-bar`, `project-trend-votes`,
    `project-objection`, `project-submit`, `project-edit`, `project-cancel`, `project-stamp`.
  - `GameInput.Commit`: `Desk == null` → bugünkü davranış; kariyerde `Propose` → kart açılır (oyun duraklar, kapanınca
    eski hıza döner); `event Action<ProjectProposal> ProjectProposed`.
  - Metin anahtarları (tr / en): `project.title` "Proje: {0}" / "Project: {0}"; `project.stats` "{0} durak · {1} · {2}";
    `project.cost` "Maliyet {0} · inşaat {1} gün" / "Cost {0} · {1} days to build"; `project.riders`
    "Beklenen yolcu: +{0}/gün" / "Expected riders: +{0}/day"; `project.districts` "Hizmet: {0}" / "Serves: {0}";
    `project.trend` "Meclis eğilimi: {0} – {1}" / "Council leaning: {0} – {1}"; `project.submit` "Meclise sun" /
    "Submit to council"; `project.edit` "Düzenle" / "Edit"; `project.cancel` "Vazgeç" / "Discard";
    `project.cooldown` "Bu proje {0} gün sonra yeniden sunulabilir" / "This project can be resubmitted in {0} days";
    `project.approved` "Kabul edildi · {0} – {1}" / "Approved · {0} – {1}"; `project.rejected` "Reddedildi · {0} – {1}" /
    "Rejected · {0} – {1}"; `council.objection.value` "Yatırıma göre az yolcu" / "Few riders for the investment";
    `council.objection.debt` "Belediye borca giriyor" / "The city would go into debt"; `council.objection.support`
    "Halk desteği düşük" / "Public support is low"; `council.objection.load` "Çok fazla süren inşaat" /
    "Too many projects under construction"; `council.strong` "Güçlü destek" / "Strong support";
    `project.name_two` "{0}–{1} {2}", `project.name_one` "{0} {2}", `project.name_none` "{2} {3}" (en aynı biçim);
    `menu.mode_career` "Kariyer" / "Career".

- [ ] **Step 1: Başarısız testleri yaz:**
  - `ProjectCard_Show_FillsFromProposal` (tr): ad, "16 durak", maliyet `Fmt.Money`, "inşaat 174 gün",
    "+410.000/gün", "Hizmet: Kadıköy, Maltepe, Kartal", "19 – 12", itiraz metni.
  - `ProjectCard_StrongSupport_ShowsReason`; `ProjectCard_CoolingDown_DisablesSubmit` (sayı metinde).
  - `ProjectCard_Result_StampsApprovedOrRejected`.
  - `Input_Career_CommitOpensCard_NoBuild`: kariyer oturumunda taslak + Commit → hat sayısı aynı, `ProjectProposed` tetiklendi.
  - `Input_FreePlay_CommitBuildsInstantly`: Today oturumunda Commit → hat eklendi, kart açılmadı.
  - `Ui_Career_SubmitApproved_LineUnderConstruction`: GameUi üzerinden kart → submit (onaylanacak girdi) → hat
    Construction, kart sonuç damgası; reddedilen girdi → taslak duruyor, editör çizim modunda.
  - `Menu_CareerMode_Selectable`: `menu-mode-career` → `Mode == StartMode.Career`.
- [ ] **Step 2:** RED (derleme).
- [ ] **Step 3:** Uygula; kart mevcut panel/dialog stili ve hareket diliyle; Esc kartı kapatır (Edit gibi).
- [ ] **Step 4:** GREEN + tüm suite.
- [ ] **Step 5:** Commit `feat(ui): proje sunum kartı ve meclis sonucu`.

### Task 6: İnşaat görünümü, destek göstergesi, rapor ve duman testi

**Files:**
- Modify: `Assets/Peron/Presentation/LineVisual.cs`, `LineLabel.cs`, `GameSession.cs` (SyncVisuals, açılış bildirimi),
  `Assets/Peron/UI/HudView.cs` + `Hud.uxml`, `LinePanelView.cs` + `LinePanel.uxml`, `YearReportView.cs` +
  `YearReport.uxml`, `GameUi.cs` (hat listesi rozeti), `Game/HudState.cs`, `Localization/strings.csv`,
  `Presentation/GameBootstrap.cs`, `tools/build-windows.ps1`
- Test: `Assets/Peron/Presentation.Tests/ConstructionVisualTests.cs`, `HudCareerTests.cs`, `YearReportCareerTests.cs`

**Interfaces:**
- Consumes: Task 1–5.
- Produces:
  - Inşaattaki hat görseli: soluk (alfa 0,45) + kesik malzeme, etiket `"{ad} · %{0}"` (`line.under_construction_badge`);
    açılışta normal görünüme geçiş animasyonu (mevcut `GrowSeconds`).
  - Açılış bildirimi `project.opened` "{0} hizmete açıldı" / "{0} is now open".
  - HUD (yalnız kariyer): `hud-support` "Halk desteği %{0}" / "Public support {0}%", ok `hud-support-trend`
    (▲ trend > 0,5, ▼ < −0,5, aksi halde yok); `HudState.Support` (double?, serbestte null), `SupportTrend`.
  - Hat paneli (inşaattaki hat): `line-construction` "İnşaat %{0} · {1} gün kaldı · kalan {2}" /
    "Construction {0}% · {1} days left · {2} to pay"; iptal düğmesi mevcut kaldırma düğmesi, metni
    `line.cancel_project` "Projeyi iptal et (iade {0})" / "Cancel project (refund {0})".
  - Hat listesi rozeti `line-list-construction` "İnşaatta %{0}" / "Building {0}%".
  - Yıl raporu: `report-investment` satırı ("Yatırım" / "Investment"); kariyerde `report-career` bloğu:
    `report.support` "Halk desteği %{0} → %{1}", `report.projects` "{0} açıldı · {1} kabul · {2} ret" /
    "{0} opened · {1} approved · {2} rejected".
  - Duman testi `-smoketest career <city>`: kariyer oturumu, bugünkü ağa kısa bir proje çizer (sabit koordinatlar),
    kartı açar, onaylanır, 4× hızda inşaat bitene kadar yürütür; `PERON_SMOKE_OK mode=career opened=1 support=<n>`;
    `build-windows.ps1` listesine `@('career', 'istanbul')`.

- [ ] **Step 1: Başarısız testleri yaz:**
  - `Visual_ConstructionLine_FadedWithPercent`, `Visual_Opening_SwitchesToNormal`.
  - `Hud_Career_ShowsSupportAndTrend`; `Hud_FreePlay_HidesSupport`.
  - `LinePanel_Construction_ShowsProgressAndCancelRefund` (tr metinleri, `Fmt.Money`).
  - `Report_Investment_ShownAlways`; `Report_Career_ShowsSupportAndProjects`; `Report_FreePlay_NoCareerBlock`.
  - `Session_LineOpened_NotifiesProjectName`.
- [ ] **Step 2:** RED.
- [ ] **Step 3:** Uygula; `Boot.cs` "career" argümanını Game sahnesine yönlendirir.
- [ ] **Step 4:** Tüm suite GREEN; `tools\build-windows.ps1` → build Succeeded, bütün dumanlar `ok=True` (yeni
  `SMOKE[career-istanbul]` dahil).
- [ ] **Step 5:** Commit `feat: inşaat görünümü, halk desteği ve kariyer raporu`.
