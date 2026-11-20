# Plan 5 — Depo ve Filo

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Hat inşasını araç alımından ayırmak: istasyona bağlı, paylaşılan depolar; tür başına 3 araç modeli
(kapasite, hız, fiyat, gider); depodan hatlara atama/kaydırma; hattın hızı, kapasitesi ve sefer aralığının
filodan türetilmesi; haritada depo binası, depo paneli ve hat panelinde özet.

**Architecture:** Filo verisi ve kuralları Simulation'da saf C#: `VehicleCatalog`/`DepotCatalog` statik
kataloglar, `Fleet` (depolar + depo×model×hat sayaçları) `TransitNetwork.Fleet` olarak ağın parçası; filo
değişince `TransitNetwork.Version` artar, böylece talep, görseller ve paneller mevcut sürüm mekanizmasıyla
yenilenir. Hattın gerçek çalışma değerleri (`LineService`: araç sayısı, en yavaş hız, ortalama kapasite, en kısa
ve gerçekleşen sefer aralığı) filodan hesaplanır; `Line` artık araç sayısı değil **hedef** sefer aralığı taşır.
Game katmanında panel modelleri, Presentation'da depo görseli ve tıklama, UI'da depo paneli.

**Tech Stack:** Unity 6000.6.10f1, C# 9, NUnit EditMode, UI Toolkit (UXML/USS), mevcut Loc/strings.csv.

**Spec:** `docs/specs/2026-11-20-depo-ve-filo-tasarim.md` (ana belge: `docs/specs/2026-11-19-metro-oyunu-tasarim.md` §5.1–5.3)

## Global Constraints

- Katmanlar: Simulation → Game → Presentation → UI. Filo kuralları Simulation'da, Unity'siz.
- Model adları özgün (gerçek üretici/model adı yok). Adlar `strings.csv`'de `vehicle.<model id>` anahtarıyla; tr ve en aynı ad.
- Oyuncuya görünen her metin `strings.csv`'den (tr + en, aynı yer tutucular); C# kodunda Türkçe literal yok.
- Para tam ₺ (`long`); harcama `Treasury.TrySpend` (yetmezse hiçbir şey değişmez), iade `Treasury.Earn`, günlük gider `Treasury.Charge`.
- Satış ve boş depo kaldırma: **fiyatın yarısı** iade (tamsayı bölme, aşağı yuvarlama).
- Hattın hızı = hattaki en yavaş modelin hızı. Kapasite (günlük, iki yön) = `ServiceHoursPerDay*60/gerçekleşenAralık * ortalamaKapasite * 2`.
- Gerçekleşen sefer aralığı = `max(hedef, enKısa)`; enKısa = tur süresi(en yavaş hız) / araç sayısı; araç yoksa hat çalışmaz.
- Yeni hattın hedef sefer aralığı **2 dk** (`LinePanelModel.HeadwaySteps[0]`).
- Depo: istasyon başına tür başına en fazla bir; seviye 1–3; kapasite(seviye) = `round(taban * 1.5^(seviye-1))`; büyütme ücreti = kurulum/2; günlük bakım = seviye × `UpkeepPerLevelPerDay`; kot çarpanı yok.
- Boşta araçlar da günlük gider öder.
- Arayüz düğmeleri `focusable = false`; paneller kalıcı pencere değil (oyun akar), `PointerBlocked`'a katılır, Esc kapatır.
- Testler: `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Peron\tools\run-tests.ps1`; build + duman: `tools\build-windows.ps1`.
- Commit mesajları `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` ile biter.

## Review Focus

1. **Hat silinince araçlar kaybolmaz:** hattaki araçlar kendi depolarına boşta döner; bütçe değişmez. Test: Task 3 `Fleet_LineRemoved_VehiclesReturnIdle`.
2. **Depo dolu ya da bütçe yetmez:** satın alma reddedilir, bütçe ve sayaçlar değişmez; panel nedenini bildirir. Test: Task 2 `Fleet_Buy_DepotFull_NoChange`, `Fleet_Buy_NotEnoughMoney_NoChange`.
3. **Araç azalınca ya da yavaş model eklenince:** gerçekleşen aralık hedefin üstüne çıkar, oyuncunun hedefi korunur; araç geri gelince hedefe döner. Test: Task 3 `Service_SlowerModelAdded_RaisesMinHeadway_TargetKept`.
4. **Depolu istasyon:** üzerinden geçen son hat silinse de istasyon (ve depo) kalır; aynı istasyona sonradan çizilen aynı türdeki hat depodan araç alabilir; başka türdeki hat alamaz. Test: Task 3 `RemoveUnusedStations_KeepsDepotStation`, `Fleet_Assign_WrongModeOrNotPassing_Rejected`.
5. **Araçsız hat:** yolcu taşımaz ve hiçbir rota onu kullanmaz (aktarma dahil); araç gelince yolcu başlar. Test: Task 4 `Demand_LineWithoutVehicles_CarriesNoOne`.

---

### Task 1: Araç ve depo katalogları

**Files:**
- Create: `Assets/Peron/Simulation/VehicleCatalog.cs`, `Assets/Peron/Simulation/DepotCatalog.cs`
- Modify: `Assets/Peron/Localization/strings.csv` (18 `vehicle.*` satırı)
- Test: `Assets/Peron/Simulation.Tests/VehicleCatalogTests.cs`

**Interfaces:**
- Produces:
  - `public enum VehicleTier { Economy, Standard, Large, Fast }`
  - `public sealed record VehicleModelSpec(string Id, TransitMode Mode, VehicleTier Tier, int Capacity, double SpeedKmh, long Price, long OperatingCostPerDay)` — `NameKey => "vehicle." + Id`
  - `public static class VehicleCatalog { IReadOnlyList<VehicleModelSpec> All; VehicleModelSpec Get(string id); IReadOnlyList<VehicleModelSpec> ForMode(TransitMode m) /* 3, Tier sırasıyla */; VehicleModelSpec Standard(TransitMode m); }`
  - `public sealed record DepotSpec(TransitMode Mode, long BuildCost, int BaseCapacity, long UpkeepPerLevelPerDay)` — `const int MaxLevel = 3`; `int CapacityAt(int level)`; `long UpgradeCost => BuildCost / 2`
  - `public static class DepotCatalog { DepotSpec Get(TransitMode m); }`

Değerler (Standard = bugünkü `ModeCatalog` değerleri):

| Id | Tür | Tier | Kapasite | km/sa | Fiyat ₺ | Gider ₺/gün |
|---|---|---|---|---|---|---|
| metro.lodos | Metro | Economy | 1000 | 35 | 80_000_000 | 40_000 |
| metro.poyraz | Metro | Standard | 1500 | 40 | 120_000_000 | 60_000 |
| metro.karayel | Metro | Large | 2200 | 38 | 175_000_000 | 90_000 |
| tram.serce | Tram | Economy | 200 | 18 | 28_000_000 | 10_000 |
| tram.kumru | Tram | Standard | 300 | 20 | 40_000_000 | 15_000 |
| tram.leylek | Tram | Large | 420 | 19 | 58_000_000 | 22_000 |
| metrobus.imbat | Metrobus | Economy | 100 | 32 | 5_500_000 | 4_000 |
| metrobus.meltem | Metrobus | Standard | 150 | 35 | 8_000_000 | 6_000 |
| metrobus.kible | Metrobus | Large | 200 | 33 | 11_500_000 | 8_500 |
| rail.turna | CommuterRail | Economy | 1400 | 45 | 110_000_000 | 50_000 |
| rail.kartal | CommuterRail | Standard | 2000 | 50 | 150_000_000 | 70_000 |
| rail.dogan | CommuterRail | Fast | 2000 | 62 | 220_000_000 | 95_000 |
| funicular.keklik | Funicular | Economy | 140 | 13 | 21_000_000 | 7_000 |
| funicular.guvercin | Funicular | Standard | 200 | 15 | 30_000_000 | 10_000 |
| funicular.akbaba | Funicular | Large | 280 | 14 | 42_000_000 | 14_000 |
| ferry.marti | Ferry | Economy | 700 | 23 | 42_000_000 | 17_000 |
| ferry.karabatak | Ferry | Standard | 1000 | 25 | 60_000_000 | 25_000 |
| ferry.albatros | Ferry | Large | 1500 | 24 | 90_000_000 | 37_000 |

Depo: BuildCost = 1.5 × Standard fiyat; BaseCapacity 20 (Ferry, Funicular: 8); UpkeepPerLevelPerDay = Standard gider / 2.
Adlar CSV'de: Lodos, Poyraz, Karayel, Serçe, Kumru, Leylek, İmbat, Meltem, Kıble, Turna, Kartal, Doğan, Keklik, Güvercin, Akbaba, Martı, Karabatak, Albatros (en sütununda Türkçe karaktersiz yazım: Serce, Imbat, Kible, Dogan, Guvercin, Marti).

- [ ] **Step 1: Write the failing tests** — `VehicleCatalogTests`
  - `Catalog_ThreeModelsPerMode`: her `TransitMode` için `ForMode(m).Count == 3`, Tier sırası Economy, Standard, Large (CommuterRail: Economy, Standard, Fast).
  - `Catalog_StandardMatchesModeCatalog`: `Standard(m)` kapasite/hız/fiyat/gider = `ModeCatalog.Get(m)` değerleri (bu task'ta ModeCatalog henüz duruyor).
  - `Catalog_TradeoffsHold`: her tür için Economy.Price < Standard.Price < Large/Fast.Price; Economy.Capacity < Standard.Capacity; Large.Capacity > Standard.Capacity; `rail.dogan.SpeedKmh > rail.kartal.SpeedKmh`.
  - `Catalog_IdsUnique_AndNamesInStrings`: Id'ler benzersiz; her `NameKey` `strings.csv`'de (StringCatalog ile) tr ve en dolu.
  - `Depot_CapacityAndCosts`: `DepotCatalog.Get(Metro)` BuildCost 180_000_000, `CapacityAt(1..3)` = 20, 30, 45; Ferry 8, 12, 18; `UpgradeCost` = 90_000_000; `CapacityAt(0)` ve `CapacityAt(4)` → `ArgumentOutOfRangeException`.
- [ ] **Step 2: Run** — Expected: derleme hatası (`VehicleCatalog` yok).
- [ ] **Step 3: Implement** kataloglar ve CSV satırları (`vehicle.metro.lodos,Lodos,Lodos,araç modeli` biçiminde).
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0.
- [ ] **Step 5: Commit** `feat(sim): araç modeli ve depo katalogları`

---

### Task 2: Depolar, satın alma ve satış (`Fleet`)

**Files:**
- Create: `Assets/Peron/Simulation/Fleet.cs`, `Assets/Peron/Simulation/Depot.cs`
- Modify: `Assets/Peron/Simulation/Ids.cs` (`DepotId`), `Assets/Peron/Simulation/TransitNetwork.cs` (`Fleet` özelliği; filo değişince `Version++`)
- Test: `Assets/Peron/Simulation.Tests/FleetTests.cs`

**Interfaces:**
- Consumes: Task 1 kataloglar.
- Produces:
  - `public readonly struct DepotId` (StationId ile aynı biçim, `ToString() => "D"+Value`).
  - `public sealed class Depot { DepotId Id; StationId Station; TransitMode Mode; int Level; int Capacity /* DepotCatalog */; }`
  - `public enum FleetResult { Ok, NotEnoughMoney, DepotFull, AlreadyExists, NotFound, NotEmpty, MaxLevel, NotIdle, WrongMode, NotServed, InvalidCount }`
  - `TransitNetwork.Fleet` (`public Fleet Fleet { get; }`, ctor'da kurulur; `Fleet` her başarılı değişiklikte ağın `Version`'ını artırır).
  - `Fleet`: `IReadOnlyCollection<Depot> Depots`; `Depot GetDepot(DepotId)`; `bool TryGetDepotAt(StationId, TransitMode, out Depot)`;
    `FleetResult BuildDepot(StationId, TransitMode, Treasury, out DepotId)`; `FleetResult UpgradeDepot(DepotId, Treasury)`;
    `FleetResult RemoveDepot(DepotId, Treasury)` (yalnız `Count(depot)==0`; BuildCost/2 iade);
    `FleetResult Buy(DepotId, string modelId, int count, Treasury)`; `FleetResult Sell(DepotId, string modelId, int count, Treasury)` (yalnız boşta; Price/2 × adet iade);
    `int Count(DepotId)` (boşta + atanmış); `int Idle(DepotId, string modelId)`; `long DailyCost()` (tüm araçların gideri + depoların seviye × bakım).

- [ ] **Step 1: Write the failing tests** — `FleetTests` (istasyon `net.AddStation`, `new Treasury(10_000_000_000)`)
  - `Fleet_BuildDepot_ChargesAndRegisters`: Metro depo → Ok, bakiye −180_000_000, `TryGetDepotAt` bulur; aynı istasyon+tür ikinci kez → AlreadyExists, bakiye aynı; aynı istasyonda Tram deposu → Ok.
  - `Fleet_BuildDepot_UnknownStation_NotFound`.
  - `Fleet_Buy_AddsIdle_AndCharges`: Poyraz × 3 → Ok, `Idle==3`, bakiye −360_000_000; başka türün modeli (`tram.kumru`) → WrongMode; count 0 → InvalidCount.
  - `Fleet_Buy_DepotFull_NoChange`: 20 al Ok, 1 daha → DepotFull, bakiye ve sayaç aynı; `UpgradeDepot` → Ok (−90_000_000), sonra 10 daha Ok; seviye 3'ten sonra → MaxLevel.
  - `Fleet_Buy_NotEnoughMoney_NoChange`: bakiye 100_000_000 iken Poyraz × 1 → NotEnoughMoney, sayaç 0, bakiye aynı.
  - `Fleet_Sell_RefundsHalf`: 2 al, 1 sat → bakiye +60_000_000, Idle 1; boşta olmayandan fazlası → NotIdle.
  - `Fleet_RemoveDepot_OnlyWhenEmpty`: araçlı → NotEmpty; boşken → Ok, +90_000_000, `Depots` boş.
  - `Fleet_DailyCost_IncludesIdleAndUpkeep`: Metro depo (seviye 1) + 2 Poyraz → `DailyCost == 2*60_000 + 30_000`.
  - `Fleet_Change_BumpsNetworkVersion`: başarılı Buy sonrası `net.Version` artar; başarısız sonrası artmaz.
- [ ] **Step 2: Run** — Expected: derleme hatası (`Fleet` yok).
- [ ] **Step 3: Implement.** Sayaçlar: `Dictionary<(int depot, string model), int>` boşta; atama sayaçları Task 3'te eklenir.
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0.
- [ ] **Step 5: Commit** `feat(sim): depolar, araç satın alma ve satış`

---

### Task 3: Atama ve hat hizmeti; araç parasının hattan ayrılması

**Files:**
- Create: `Assets/Peron/Simulation/LineService.cs`, `Assets/Peron/Simulation.Tests/TestFleet.cs` (test yardımcısı)
- Modify: `Simulation/Fleet.cs`, `Simulation/Line.cs`, `Simulation/TransitNetwork.cs`, `Simulation/Construction.cs`, `Simulation/CostCalculator.cs`, `Simulation/ModeSpec.cs`, `Simulation/ModeCatalog.cs`, `Game/LineEditor.cs`, `Game/LinePanelModel.cs`, `Game/SmokeTest.cs`, `Presentation/VehicleRenderer.cs`, `Editor/Setup/ScreenshotTool.cs`, mevcut testler (`TransitNetworkTests`, `CostTests`, `DemandModelTests`, `RoutePlannerTests`, `SimulationStateTests`, `LinePanelModelTests`, `LineVisualTests`, `LinePanelViewTests`)
- Test: `Assets/Peron/Simulation.Tests/FleetAssignmentTests.cs`

**Interfaces:**
- Consumes: Task 2 `Fleet`, `Depot`, `FleetResult`.
- Produces:
  - `Line`: `Vehicles` kalkar; `HeadwayMinutes` → `TargetHeadwayMinutes` (internal set).
  - `TransitNetwork.AddLine(TransitMode, Elevation, IReadOnlyList<StationId> stops, double targetHeadwayMinutes)`; `ValidateLine(mode, elevation, stops, targetHeadwayMinutes)` (araç/en kısa aralık denetimi yok); `SetHeadway(LineId, double)` hedefi yazar (yalnız `>0` denetimi); `RemoveLine` → `Fleet.OnLineRemoved(id)`; `RemoveUnusedStations` depolu istasyonu silmez.
  - `public static double TransitNetwork.MinHeadwayMinutes(double speedKmh, double lengthMeters, int stopCount, int vehicles)` (formül aynı).
  - `public readonly struct LineService { int Vehicles; bool Running => Vehicles > 0; double SpeedKmh; double AverageCapacity; double MinHeadwayMinutes; double HeadwayMinutes /* max(hedef, min); araç yoksa +∞ */; IReadOnlyDictionary<string,int> Models; }`
  - `Fleet`: `FleetResult Assign(DepotId, LineId, string modelId, int delta)` (+ boşta→hat, − hat→boşta; hat aynı türde olmalı → WrongMode, hat depo istasyonundan geçmeli → NotServed, yetersiz → NotIdle); `FleetResult Move(DepotId, LineId from, LineId to, string modelId, int count)`; `LineService Service(LineId)`; `IEnumerable<DepotId> DepotsServing(LineId)` (hattın duraklarındaki aynı türde depolar); `int OnLine(DepotId, LineId, string modelId)`; `internal void OnLineRemoved(LineId)`.
  - `CostCalculator.LineCost(TransitMode, Elevation, double lengthMeters, int stationCount)` (araç kalemi yok); `DailyOperatingCost(TransitNetwork n) => n.Fleet.DailyCost()`.
  - `Construction.TryBuildLine(n, t, mode, e, stops, targetHeadway, out LineId)`.
  - `ModeSpec`: `SpeedKmh`, `VehicleCapacity`, `VehiclePrice`, `VehicleOperatingCostPerDay` kalkar (tek kaynak VehicleCatalog). Task 1'in `Catalog_StandardMatchesModeCatalog` testi sabit değerlere çevrilir.
  - `LineEditor.DefaultHeadwayMinutes = 2`; `VehiclesFor` kalkar.
  - `TestFleet.Equip(TransitNetwork n, Treasury t, LineId line, int vehicles, string modelId = null)`: hattın ilk durağında (yoksa) depo kurar, gerekirse büyütür, Standard modelden `vehicles` alır ve atar. Mevcut testler eski `AddLine(..., headway, vehicles)` yerine `AddLine(..., headway)` + `TestFleet.Equip` kullanır; beklenen sayılar aynı kalır.
  - `SmokeTest.RunCity`: hattı kurar, s1'e Metro deposu, gereken Standard araçları (en kısa aralık ≤ 4 dk) alıp atar.
  - `VehicleRenderer`: araç sayısı ve hız `n.Fleet.Service(line.Id)`'den; ağ sürümü değişince kayıtlı hatların değerleri yenilenir; `Running == false` hatta araç çizilmez.

- [ ] **Step 1: Write the failing tests** — `FleetAssignmentTests`
  - `Fleet_Assign_MovesIdleToLine`: depo + 4 Poyraz, Assign +3 → `Idle 1`, `Service(line).Vehicles 3`, `Models["metro.poyraz"]==3`; Assign −1 → Idle 2.
  - `Fleet_Assign_WrongModeOrNotPassing_Rejected`: Tram hattına metro deposundan → WrongMode; depo istasyonundan geçmeyen metro hattına → NotServed; boşta yetmezse → NotIdle; hiçbirinde sayaç değişmez.
  - `Fleet_Move_BetweenLinesOfSameDepot`: M1'de 4, Move(M1→M2, 2) → 2/2; M2 depodan geçmiyorsa → NotServed, değişiklik yok.
  - `Service_SpeedIsSlowest_CapacityIsAverage`: 2 Poyraz (1500, 40) + 2 Karayel (2200, 38) → SpeedKmh 38, AverageCapacity 1850.
  - `Service_SlowerModelAdded_RaisesMinHeadway_TargetKept`: hedef 2; yalnız Poyraz ile MinHeadway m1; Lodos (35) eklenince MinHeadway > m1·(n/(n+1)) olacak biçimde hızdan büyür (beklenen değeri `MinHeadwayMinutes(35, L, s, n+1)` ile hesapla), `HeadwayMinutes == max(2, min)`, `line.TargetHeadwayMinutes == 2`.
  - `Service_NoVehicles_NotRunning`: araçsız hat → `Running false`, `HeadwayMinutes` +∞.
  - `Fleet_LineRemoved_VehiclesReturnIdle`: hatta 3 araç, `RemoveLine` → Idle 3, bütçe aynı.
  - `RemoveUnusedStations_KeepsDepotStation`: depolu istasyondaki tek hat silinip `RemoveUnusedStations` → istasyon ve depo durur; aynı istasyondan yeni metro hattı → Assign Ok.
  - `Cost_LineCostExcludesVehicles` (`CostTests`'e): `LineCost` = altyapı + istasyon × kot çarpanı, araç parası yok.
- [ ] **Step 2: Run** — Expected: derleme hatası (`Assign`, `Service`, yeni `AddLine` imzası yok).
- [ ] **Step 3: Implement** Simulation değişiklikleri; çağıranları (Game, Presentation, Editor, mevcut testler) yeni API'ye taşı. DemandModel/RoutePlanner bu task'ta derlenecek kadar değişir: hız ve sefer aralığı `n.Fleet.Service(l.Id)`'den, kapasite `AverageCapacity`'den (davranış testi Task 4'te).
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0; mevcut talep/rota testleri `TestFleet.Equip` ile aynı sayıları verir.
- [ ] **Step 5: Commit** `feat(sim): araç atama, hat hizmeti; araç parası hattan ayrıldı`

---

### Task 4: Talep ve rota filodan; ekonomi denetimi

**Files:**
- Modify: `Simulation/DemandModel.cs`, `Simulation/RoutePlanner.cs`, gerekirse `Simulation/VehicleCatalog.cs`/`DepotCatalog.cs` (denge)
- Test: `Simulation.Tests/DemandModelTests.cs`, `Simulation.Tests/RoutePlannerTests.cs`, `Simulation.Tests/EconomyTests.cs` (yeni)

**Interfaces:**
- Consumes: Task 3 `Fleet.Service`, `SmokeTest.RunCity(string gridPath)`.
- Produces: `RoutePlanner` çalışmayan hatları (`!Running`) graf'a almaz; bekleme = gerçekleşen aralık/2; yolculuk hızı = `Service.SpeedKmh`. `DemandModel` kapasitesi = `ServiceHoursPerDay*60/Service.HeadwayMinutes * Service.AverageCapacity * 2`; çalışmayan hat `perLine` = 0.

- [ ] **Step 1: Write the failing tests**
  - `Demand_LineWithoutVehicles_CarriesNoOne`: iki yoğun hücre arasında araçsız metro hattı → `TotalDailyRiders == 0`, `perLine[line] == 0`; aynı ağda aktarma yolu olarak araçsız hattı gerektiren bir rota da sayılmaz (A–B araçlı, B–C araçsız: C'ye giden yolcu 0); `TestFleet.Equip` ile araç verilince > 0.
  - `Demand_LargeModel_RaisesCapacity`: aşırı yüklü hatta Poyraz yerine aynı sayıda Karayel → `perLine` 2200/1500 oranında artar (±%1).
  - `Route_SlowerModel_LongerTrip`: aynı hat, Lodos ile yolculuk süresi Poyraz'dan uzun.
  - `Economy_IstanbulFirstMetroLine_FirstYearNotDeepLoss` (`EconomyTests`, `StreamingAssets/Cities/istanbul/grid.bin` ile `SmokeTest.RunCity`): yıl sonu `Revenue - Expenses >= -0.05 * Expenses` (hafif zarar sınırı); dosya yoksa `Assert.Ignore`.
- [ ] **Step 2: Run** — Expected: yeni testler FAIL (araçsız hat hâlâ graf'ta / kapasite ModeCatalog'tan ise ilgili mesaj).
- [ ] **Step 3: Implement**; ekonomi testi düşerse önce depo bakımı ve boşta gider değil, **model fiyat/gider değerlerini** Task 1 tablosundaki oranları koruyarak ayarla; ayarı ledger'a ruling olarak yaz.
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0.
- [ ] **Step 5: Commit** `feat(sim): talep ve rota filodan; ekonomi denetimi`

---

### Task 5: Panel modelleri (Game)

**Files:**
- Create: `Assets/Peron/Game/DepotPanelModel.cs`
- Modify: `Assets/Peron/Game/LinePanelModel.cs`, `Assets/Peron/Game/TextKeys.cs` (FleetResult → anahtar)
- Test: `Simulation.Tests/LinePanelModelTests.cs`, `Simulation.Tests/DepotPanelModelTests.cs` (yeni)

**Interfaces:**
- Consumes: Task 3 `Fleet`, `LineService`.
- Produces:
  - `LinePanelModel`: `Vehicles`, `SpeedKmh`, `TargetHeadway`, `EffectiveHeadway` (araç yoksa `double.PositiveInfinity`), `Running`, `IReadOnlyList<(string modelId, int count)> Models` (Tier sırası), `bool HasServingDepot`, `IReadOnlyList<StationId> DepotCandidates` (hattın benzersiz durakları, sırasıyla), `bool HeadwayLimitedByFleet => Running && EffectiveHeadway > TargetHeadway + 1e-9`. `StepHeadway(current, dir)` artık `min` almaz (2…30 basamakları).
  - `DepotPanelModel.From(Fleet f, TransitNetwork n, DepotId id)`: `Id`, `Mode`, `Number` (Id.Value+1), `Level`, `Count`, `Capacity`, `CanUpgrade`, `UpgradeCost`, `IReadOnlyList<DepotLineRow> Lines` (bu istasyondan geçen aynı türdeki hatlar: `LineId`, `IReadOnlyList<(string modelId,int count)>`), `IReadOnlyList<DepotModelRow> Models` (katalogdaki 3 model: spec + `Idle`), `bool CanRemove`.
  - `TextKeys.For(FleetResult r)` → `"fleet." + Snake(r)`.

- [ ] **Step 1: Write the failing tests**
  - `LinePanel_NoVehicles_ShowsCandidatesAndNotRunning`: yeni hat → `Running false`, `HasServingDepot false`, `DepotCandidates` = duraklar (halkada tekrar yok).
  - `LinePanel_FleetLimited_FlagsIt`: hedef 2, 1 araç → `HeadwayLimitedByFleet true`, `EffectiveHeadway == Service.HeadwayMinutes`.
  - `LinePanel_Models_InTierOrder`: Karayel 1 + Poyraz 2 → `[(poyraz,2),(karayel,1)]`.
  - `LinePanel_StepHeadway_NoMinimum`: `StepHeadway(2,-1)==2`, `StepHeadway(2,+1)==3`, `StepHeadway(30,+1)==30`.
  - `DepotPanel_ListsServedLinesAndModels`: depolu istasyondan 2 metro + 1 tramvay hattı geçer → `Lines` yalnız 2 metro; `Models.Count==3`, Idle doğru; doluyken `CanUpgrade` seviye<3 iken true.
  - `TextKeys_EveryFleetResultHasString`: her `FleetResult` (Ok hariç) için anahtar `strings.csv`'de.
- [ ] **Step 2: Run** — Expected: derleme hatası.
- [ ] **Step 3: Implement**; `strings.csv`'ye `fleet.*` anahtarları (tr/en): not_enough_money, depot_full, already_exists, not_found, not_empty, max_level, not_idle, wrong_mode, not_served, invalid_count.
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0.
- [ ] **Step 5: Commit** `feat(game): hat ve depo panel modelleri`

---

### Task 6: Haritada depo ve tıklama (Presentation)

**Files:**
- Create: `Assets/Peron/Presentation/DepotVisual.cs`
- Modify: `Presentation/GameSession.cs` (depo görselleri `SyncVisuals`'ta; `bool TryFindDepot(Float2 p, double radius, out DepotId)`), `Presentation/GameInput.cs` (`event Action<DepotId> DepotClicked`; çizim yokken `HandleClick` önce depoyu dener), `Game/SmokeTest.cs` gerekirse
- Test: `Presentation.Tests/DepotVisualTests.cs`

**Interfaces:**
- Consumes: Task 3 `Fleet.Depots`.
- Produces: `DepotVisual.Init(Depot d, Vector3 stationWorldPos, Color modeColor)`; `public static Float2 DepotVisual.Center(Float2 station, TransitMode mode)` (istasyondan `StationRadius + 60` m uzakta, her tür için `(int)mode * 60°` açıyla); `public const float DepotVisual.HalfSize = 40f`; `GameSession.TryFindDepot(Float2 p, double radius, out DepotId)` = en yakın `Center` ≤ `HalfSize + radius`; `GameInput.DepotClicked`.

- [ ] **Step 1: Write the failing tests**
  - `DepotVisual_PlacedBesideStation_NotOnTop`: `Center` ile istasyon arası > istasyon yarıçapı + `HalfSize`; aynı istasyondaki iki türün `Center`'ları arası > 2 × `HalfSize`.
  - `DepotVisual_HitTest`: `Center`'dan 30 m uzak nokta isabet, 200 m uzak nokta isabet değil (saf fonksiyon `DepotVisual.Hits(Float2 center, Float2 p, double radius)`).
- [ ] **Step 2: Run** — Expected: derleme hatası.
- [ ] **Step 3: Implement**; tıklama önceliği: çizim yokken depo > durak; çizim varken depo yok sayılır (durak koyma bozulmasın).
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0.
- [ ] **Step 5: Commit** `feat(presentation): haritada depo binası ve tıklama`

---

### Task 7: Depo paneli, hat paneli özeti ve oyun bağlantısı (UI)

**Files:**
- Create: `Assets/Peron/UI/DepotPanel.uxml`, `Assets/Peron/UI/DepotPanel.uss`, `Assets/Peron/UI/DepotPanelView.cs`
- Modify: `UI/LinePanel.uxml`/`.uss`, `UI/LinePanelView.cs`, `UI/GameUi.cs`, `UI/UiCatalog.cs` (+`DepotPanel`), `Editor/Setup/UiSetup.cs`, `UI/UiSmokeTest.cs`, `Localization/strings.csv`
- Test: `Presentation.Tests/DepotPanelViewTests.cs`, `Presentation.Tests/LinePanelViewTests.cs`

**Interfaces:**
- Consumes: Task 5 modeller, Task 6 `DepotClicked`.
- Produces:
  - `DepotPanelView(VisualElement root)`: `Show(DepotPanelModel)`, `Hide()`, `IsOpen`, `Press(string)`, `BlocksScreenPoint`, `PointerBlockers`; olaylar `Buy(string modelId, int count)`, `Sell(string modelId)`, `Assign(LineId, string modelId, int delta)`, `Upgrade()`, `Remove()`, `Closed`. Düğme adları: `depot-close`, `depot-upgrade`, `depot-remove`, `depot-buy-<modelId>`, `depot-sell-<modelId>`, `depot-line-<lineId>-<modelId>-plus|minus`.
  - `LinePanelView`: `line-vehicles` özet ("Poyraz × 8 · Karayel × 4"), `line-speed`, `line-headway` "Hedef {0} · şu an {1}", `line-no-vehicles` uyarısı, `line-depot-open` (servis eden depo), `line-depot-build-<stationId>` düğmeleri; olaylar `DepotOpenRequested(DepotId)`, `DepotBuildRequested(StationId)`.
  - `GameUi`: hat açılınca hat paneli açılır ve `commit.built_needs_vehicles` bildirimi; depo olaylarını `Fleet`'e bağlar, sonucu `TextKeys.For(FleetResult)` ile bildirir; gerçekleşen aralık hedefin üstüne çıkınca bir kez `line.headway_limited`.
  - Yeni metin anahtarları (tr/en): `depot.title` ("{0} deposu {1}" / "{0} depot {1}"), `depot.count` ("{0}/{1} araç" / "{0}/{1} vehicles"), `depot.upgrade` ("Büyüt · {0}"), `depot.remove`, `depot.idle`, `depot.buy`, `depot.sell`, `depot.model_stats` ("{0} kişi · {1} km/sa · {2}/gün"), `depot.built`, `fleet.bought`, `fleet.sold`, `line.speed`, `line.headway_target` ("Hedef {0} · şu an {1}"), `line.no_vehicles`, `line.open_depot`, `line.build_depot_at` ("Depo kur: {0}. durak"), `line.headway_limited`, `commit.built_needs_vehicles`.

- [ ] **Step 1: Write the failing tests**
  - `DepotPanelView_ShowsCountsAndModels_TrEn`: başlık "Metro deposu 1" / "Metro depot 1", "3/20 araç", 3 model satırı adlarıyla.
  - `DepotPanelView_BuyAndAssignRaiseEvents`: `Press("depot-buy-metro.poyraz")` → `Buy("metro.poyraz",1)`; `Press("depot-line-0-metro.poyraz-plus")` → `Assign(L0,"metro.poyraz",+1)`.
  - `DepotPanelView_ButtonsNotFocusable`.
  - `LinePanelView_NoVehicles_ShowsWarningAndBuildButtons`: araçsız hat → `line-no-vehicles` görünür, her aday durak için `line-depot-build-<id>`; `Press` → `DepotBuildRequested`.
  - `LinePanelView_FleetLimited_ShowsTargetAndActual`: "Hedef 2 dk · şu an 6 dk" (tr).
- [ ] **Step 2: Run** — Expected: derleme hatası.
- [ ] **Step 3: Implement**; UiSmokeTest: oyuna girince ilk hattı/depoyu API ile kurup depo panelini açar, eksik metin sayımına depo panelini de katar.
- [ ] **Step 4: Run** tüm testler — Expected: EXIT=0.
- [ ] **Step 5: Run** `tools\build-windows.ps1` — Expected: EXIT=0; 9 duman testi `ok=True`; `PERON_UI_OK ... missing=0 shots=4`; oynanış duman testleri `lines=` satırında araçlı hatlar.
- [ ] **Step 6: Commit** `feat(ui): depo paneli, hat paneli filo özeti`
