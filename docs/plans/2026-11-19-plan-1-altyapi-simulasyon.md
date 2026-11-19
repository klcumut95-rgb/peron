# Plan 1 — Proje Altyapısı ve Simülasyon Çekirdeği

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Komut satırından açılan, paketleri ve URP'si kurulu bir Unity projesi; Unity'den bağımsız, testli
bir toplu taşıma simülasyon çekirdeği (şehir grid'i, ağ, maliyet, rota, talep, saat/yıl sonu); ve
duman testinden geçen bir Windows build'i.

**Architecture:** Simülasyon `Peron.Simulation` assembly'sinde saf C# (`noEngineReferences: true`),
EditMode NUnit testleriyle. Editör araçları (`Peron.EditorTools`) paket kurulumu, URP yapılandırması ve
build'i komut satırından yapar. Oyun tarafı bu planda yalnızca bir Boot sahnesi + duman testi.

**Tech Stack:** Unity 6000.6.10f1, URP, Unity Test Framework (NUnit), C#, PowerShell betikleri, git + LFS.

**Spec:** `docs/specs/2026-11-19-metro-oyunu-tasarim.md` (repo içine Task 1'de kopyalanır;
kaynak: `C:\Users\Umut Kılıç\Desktop\MetroOyunu\docs\2026-11-19-metro-oyunu-tasarim.md`)

**Sonraki planlar (bu planın kapsamı dışında):** Plan 2 harita hattı (OSM → şehir paketi, Python),
Plan 3 dünya sunumu + hat çizme, Plan 4 UI + yerelleştirme (tr/en), Plan 5 ses, Plan 6 kayıt +
kariyer/eğitim, Plan 7 cila + performans, Plan 8 Steamworks + SteamPipe.

## Global Constraints

- Unity sürümü: **6000.6.10f1**, editör yolu `C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe`.
- Proje kökü: **`C:\Dev\Peron`** (ASCII yol — kullanıcı klasöründeki `ı/ç` karakterleri ve Windows
  8.3 kısa yolları Unity/IL2CPP/Burst araçlarında sorun çıkarabildiği için; Claude'un kararı).
- İlk platform yalnızca Windows (StandaloneWindows64). Render: URP.
- `Peron.Simulation` UnityEngine'e referans vermez; tüm sayısal değerler `double`/`long`, para birimi tam ₺ (`long`).
- Simülasyon deterministik: rastgelelik yok; aynı girdi → aynı çıktı.
- Kod tanımlayıcıları İngilizce, oyuncuya görünen metin bu planda yok (Plan 4).
- Lisansı belirsiz hiçbir varlık repoya girmez.
- Her task sonunda commit; commit mesajları `feat:`/`chore:`/`test:` önekli, sonunda
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Bağlantısız ağ:** iki ayrı hat aktarmasız ise aralarındaki yolculuk "ulaşılamaz" olmalı, çökme ya da sonsuz süre değil → Task 6 testi `Unreachable_ReturnsNull`.
2. **Geçersiz hat girdisi:** < 2 durak, aynı durak art arda, headway ≤ 0 → `ArgumentException`, ağ değişmeden kalmalı → Task 4 testleri.
3. **Yetersiz bütçe:** inşaat bütçeyi aşarsa hiçbir şey kurulmamalı, bütçe değişmemeli → Task 5 `Build_InsufficientFunds_NoChange`.
4. **Sıfır nüfus / boş şehir:** yolcu 0, NaN/∞ yok → Task 7 `ZeroPopulation_ZeroRiders`.
5. **Kapasite aşımı:** talep kapasiteyi aşınca yolcu kapasiteyle sınırlanmalı ve hat "aşırı kalabalık" işaretlenmeli → Task 7 `OverCapacity_IsCappedAndFlagged`.

---

## Dosya Yapısı

```
C:\Dev\Peron\
  .gitignore  .gitattributes  README.md
  docs/specs/  docs/plans/
  tools/unity.ps1            # Unity.exe yolu + ortak bayraklar
  tools/run-tests.ps1        # EditMode testleri, sonuç XML + çıkış kodu
  tools/build-windows.ps1    # Windows build + duman testi
  Assets/Peron/
    Simulation/              # Peron.Simulation.asmdef (noEngineReferences)
      Float2.cs  CityGrid.cs
      TransitMode.cs  Elevation.cs  ModeSpec.cs  ModeCatalog.cs
      TransitNetwork.cs  Station.cs  Line.cs
      Treasury.cs  CostCalculator.cs  Construction.cs
      RoutePlanner.cs
      Catchment.cs  DemandModel.cs  RiderReport.cs
      SimulationClock.cs  SimulationState.cs  YearReport.cs
    Simulation.Tests/        # Peron.Simulation.Tests.asmdef (Editor, UNITY_INCLUDE_TESTS)
      *Tests.cs
    Game/                    # Peron.Game.asmdef
      Boot.cs  SmokeTest.cs
    Scenes/Boot.unity
    Editor/
      Setup/                 # Peron.EditorTools.asmdef
        PackageSetup.cs  BuildScript.cs
      SetupUrp/              # Peron.EditorTools.Urp.asmdef (versionDefines → PERON_URP)
        UrpSetup.cs
```

---

### Task 1: Repo ve boş Unity projesi

**Files:**
- Create: `C:\Dev\Peron\` (Unity projesi), `.gitignore`, `.gitattributes`, `README.md`, `tools/unity.ps1`
- Create: `docs/specs/2026-11-19-metro-oyunu-tasarim.md`, `docs/plans/2026-11-19-plan-1-altyapi-simulasyon.md` (kopya)

**Interfaces:**
- Produces: `tools/unity.ps1` — `Invoke-Unity -Args <string[]> -LogFile <string>`; Unity'yi `-batchmode -nographics -projectPath C:\Dev\Peron` ile çalıştırır, çıkış kodunu döndürür ve log dosyasının son 40 satırını yazar.

- [ ] **Step 1:** Projeyi oluştur:
  `& "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe" -batchmode -nographics -createProject C:\Dev\Peron -quit -logFile C:\Dev\create.log`
  Beklenen: çıkış kodu 0, `C:\Dev\Peron\Assets` ve `ProjectSettings` var. Log'da lisans hatası varsa DUR ve kullanıcıdan Hub → Preferences → Licenses'tan lisansı etkinleştirmesini iste.
- [ ] **Step 2:** `.gitignore` = GitHub'ın standart Unity şablonu + `Builds/`, `TestResults/`, `*.log`. `.gitattributes`: `*.png *.jpg *.psd *.tga *.exr *.hdr *.fbx *.blend *.wav *.ogg *.mp3 *.ttf *.otf` → `filter=lfs diff=lfs merge=lfs -text`; `*.unity *.prefab *.asset *.mat` → `merge=unityyamlmerge eol=lf`.
- [ ] **Step 3:** `tools/unity.ps1` yaz (Interfaces'teki imza). Spec ve planı `docs/` altına kopyala. README: projenin adı, Unity sürümü, `tools/` betiklerinin kullanımı.
- [ ] **Step 4:** Doğrula: `. tools/unity.ps1; Invoke-Unity -Args @('-quit') -LogFile Logs/open.log` → çıkış 0.
- [ ] **Step 5:** `git init -b main; git lfs install; git add -A; git commit -m "chore: boş Unity projesi ve repo altyapısı"`

### Task 2: Paketler ve URP

**Files:**
- Create: `Assets/Peron/Editor/Setup/Peron.EditorTools.asmdef` (Editor only), `PackageSetup.cs`
- Create: `Assets/Peron/Editor/SetupUrp/Peron.EditorTools.Urp.asmdef`, `UrpSetup.cs`
- Modify: `Packages/manifest.json` (Unity yazar)

**Interfaces:**
- Produces: `Peron.EditorTools.PackageSetup.InstallAll()` — `UnityEditor.PackageManager.Client.AddAndRemove(packagesToAdd: …)` ile şu paketleri sürümsüz ekler (Unity önerilen sürümü seçer): `com.unity.render-pipelines.universal`, `com.unity.test-framework`, `com.unity.inputsystem`, `com.unity.localization`, `com.unity.splines`, `com.unity.cinemachine`. İstek bitene kadar `EditorApplication.update` ile bekler; başarıda `Debug.Log("PERON_PACKAGES_OK")` + `EditorApplication.Exit(0)`, hatada hata mesajı + `Exit(1)`.
- Produces: `Peron.EditorTools.UrpSetup.Configure()` — `Assets/Peron/Settings/PeronURP.asset` (+ renderer) oluşturur, `GraphicsSettings.defaultRenderPipeline` ve tüm kalite seviyelerinin `renderPipeline` alanına atar, Player Settings: company `Peron Studio` (geçici), product `Peron`, renk uzayı Linear, aktif Input Handling "Input System Package (New)"; `PERON_URP_OK` loglar, `Exit(0)`.
- `Peron.EditorTools.Urp.asmdef`: `defineConstraints: ["PERON_URP"]`, `versionDefines: [{ name: "com.unity.render-pipelines.universal", expression: "", define: "PERON_URP" }]` — URP kurulmadan derlenmez, böylece Step 1 derleme hatası vermez.

- [ ] **Step 1:** İki asmdef ve iki sınıfı yaz.
- [ ] **Step 2:** `Invoke-Unity -Args @('-executeMethod','Peron.EditorTools.PackageSetup.InstallAll') -LogFile Logs/packages.log` → log'da `PERON_PACKAGES_OK`, çıkış 0, `manifest.json` altı paketi içeriyor.
- [ ] **Step 3:** `Invoke-Unity -Args @('-executeMethod','Peron.EditorTools.UrpSetup.Configure') -LogFile Logs/urp.log` → `PERON_URP_OK`, `Assets/Peron/Settings/PeronURP.asset` var.
- [ ] **Step 4:** Commit: `chore: paketler ve URP yapılandırması`

### Task 3: Simülasyon assembly'si, test koşucusu, `Float2` ve `CityGrid`

**Files:**
- Create: `Assets/Peron/Simulation/Peron.Simulation.asmdef` (`noEngineReferences: true`, `autoReferenced: true`)
- Create: `Assets/Peron/Simulation.Tests/Peron.Simulation.Tests.asmdef` (includePlatforms `Editor`, references `Peron.Simulation`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, precompiled `nunit.framework.dll`, defineConstraints `UNITY_INCLUDE_TESTS`)
- Create: `Float2.cs`, `CityGrid.cs`, `tools/run-tests.ps1`, `Simulation.Tests/CityGridTests.cs`

**Interfaces:**
- Produces: `public readonly struct Float2 { double X, Y; Float2(double x, double y); static double Distance(Float2 a, Float2 b); }` — birim: metre.
- Produces: `public sealed class CityGrid { CityGrid(int width, int height, double cellSizeMeters); int Width; int Height; double CellSize; int CellCount; int Index(int x, int y); Float2 CellCenter(int index); double[] Population; double[] Attraction; int? CellAt(Float2 p); }` — `CellCenter(Index(x,y)) == ((x+0.5)*CellSize, (y+0.5)*CellSize)`; grid dışı nokta → `CellAt` null; negatif/sıfır boyut → `ArgumentOutOfRangeException`.
- Produces: `tools/run-tests.ps1` — `-runTests -testPlatform EditMode -testResults TestResults/editmode.xml` (bu bayrakla `-quit` KULLANILMAZ); XML'den toplam/geçen/kalan sayısını yazar; Unity çıkış kodunu döndürür (0 = hepsi geçti, 2 = başarısız test).

- [ ] **Step 1: Başarısız testleri yaz** (`CityGridTests`):
```csharp
[Test] public void CellCenter_IsMiddleOfCell() {
    var g = new CityGrid(4, 3, 250);
    var c = g.CellCenter(g.Index(2, 1));
    Assert.AreEqual(625, c.X, 1e-9); Assert.AreEqual(375, c.Y, 1e-9);
}
[Test] public void CellAt_OutsideGrid_ReturnsNull() {
    var g = new CityGrid(4, 3, 250);
    Assert.IsNull(g.CellAt(new Float2(-1, 10)));
    Assert.IsNull(g.CellAt(new Float2(1000, 10)));   // x == width*size → dışarıda
    Assert.AreEqual(g.Index(3, 2), g.CellAt(new Float2(999, 749)));
}
[Test] public void InvalidSize_Throws() =>
    Assert.Throws<ArgumentOutOfRangeException>(() => new CityGrid(0, 3, 250));
[Test] public void Distance_IsEuclidean() =>
    Assert.AreEqual(5, Float2.Distance(new Float2(0,0), new Float2(3,4)), 1e-9);
```
- [ ] **Step 2:** `tools/run-tests.ps1` → derleme hatası/başarısız (tipler yok).
- [ ] **Step 3:** `Float2` ve `CityGrid`'i yaz.
- [ ] **Step 4:** `tools/run-tests.ps1` → 4/4 geçti, çıkış 0.
- [ ] **Step 5:** Commit: `feat(sim): şehir grid'i ve test koşucusu`

### Task 4: Taşıma türleri ve ağ

**Files:**
- Create: `TransitMode.cs`, `Elevation.cs`, `ModeSpec.cs`, `ModeCatalog.cs`, `Station.cs`, `Line.cs`, `TransitNetwork.cs`
- Test: `Simulation.Tests/TransitNetworkTests.cs`, `ModeCatalogTests.cs`

**Interfaces:**
- Produces: `enum TransitMode { Metro, Tram, Metrobus, CommuterRail, Funicular, Ferry }`; `enum Elevation { Surface, Viaduct, Underground }`.
- Produces: `public sealed record ModeSpec(TransitMode Mode, double SpeedKmh, int VehicleCapacity, long BuildCostPerKm, long StationCost, long VehiclePrice, long VehicleOperatingCostPerDay, IReadOnlyList<Elevation> AllowedElevations)`.
- Produces: `public static class ModeCatalog { static ModeSpec Get(TransitMode m); static IReadOnlyList<ModeSpec> All; }` — ilk denge değerleri (₺; oyun testinde ayarlanacak):

| Mode | km/h | kapasite | km başı inşaat | durak | araç | araç/gün işletme | izinli kot |
|---|---|---|---|---|---|---|---|
| Metro | 40 | 1500 | 600_000_000 | 150_000_000 | 120_000_000 | 60_000 | Surface, Viaduct, Underground |
| Tram | 20 | 300 | 150_000_000 | 20_000_000 | 40_000_000 | 15_000 | Surface |
| Metrobus | 35 | 150 | 80_000_000 | 15_000_000 | 8_000_000 | 6_000 | Surface, Viaduct |
| CommuterRail | 50 | 2000 | 250_000_000 | 60_000_000 | 150_000_000 | 70_000 | Surface, Viaduct, Underground |
| Funicular | 15 | 200 | 400_000_000 | 50_000_000 | 30_000_000 | 10_000 | Surface, Underground |
| Ferry | 25 | 1000 | 20_000_000 | 40_000_000 | 60_000_000 | 25_000 | Surface |

- Produces: `readonly record struct StationId(int Value)`, `readonly record struct LineId(int Value)`.
- Produces: `public sealed class Station { StationId Id; Float2 Position; }`; `public sealed class Line { LineId Id; TransitMode Mode; Elevation Elevation; IReadOnlyList<StationId> Stops; double HeadwayMinutes; int Vehicles; double LengthMeters; }` (uzunluk = ardışık durak mesafeleri toplamı).
- Produces: `public sealed class TransitNetwork { StationId AddStation(Float2 p); LineId AddLine(TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops, double headwayMinutes, int vehicles); void RemoveLine(LineId id); void SetHeadway(LineId id, double minutes); IReadOnlyCollection<Station> Stations; IReadOnlyCollection<Line> Lines; Station GetStation(StationId); Line GetLine(LineId); IEnumerable<LineId> LinesAt(StationId); }` — Id'ler 0'dan artan, silinen id yeniden kullanılmaz. Geçersiz girdi → `ArgumentException` ve ağ değişmez: < 2 durak, art arda aynı durak, bilinmeyen durak, headway ≤ 0, vehicles < 1, izinli olmayan kot.

- [ ] **Step 1: Başarısız testleri yaz:**
  `AddLine_ComputesLength` (durak (0,0),(3000,0),(3000,4000) → LengthMeters 7000);
  `AddLine_TooFewStops_Throws_AndNetworkUnchanged` (Lines.Count 0 kalır);
  `AddLine_RepeatedConsecutiveStop_Throws`; `AddLine_NonPositiveHeadway_Throws` (0 ve -5);
  `AddLine_TramUnderground_Throws`; `LinesAt_ReturnsAllLinesThroughStation` (iki hat ortak durak → 2);
  `RemoveLine_IdsNotReused` (sil + ekle → yeni id ≠ eski);
  `ModeCatalog_HasAllSixModes` (`ModeCatalog.All.Count == 6`, her enum değeri için `Get` döner).
- [ ] **Step 2:** Testleri çalıştır → başarısız.
- [ ] **Step 3:** Tipleri ve `TransitNetwork`'ü yaz.
- [ ] **Step 4:** `tools/run-tests.ps1` → hepsi geçti.
- [ ] **Step 5:** Commit: `feat(sim): taşıma türleri ve ağ modeli`

### Task 5: Hazine ve inşaat maliyeti

**Files:**
- Create: `Treasury.cs`, `CostCalculator.cs`, `Construction.cs`
- Test: `Simulation.Tests/CostTests.cs`

**Interfaces:**
- Consumes: `ModeCatalog.Get`, `Line`, `Elevation`.
- Produces: `public static class CostCalculator { static double ElevationMultiplier(Elevation e); static long LineCost(TransitMode mode, Elevation e, double lengthMeters, int stationCount, int vehicles); static long DailyOperatingCost(TransitNetwork n); }` — çarpanlar Surface 1.0, Viaduct 1.6, Underground 2.5; `LineCost = round((BuildCostPerKm * km + StationCost * stationCount) * çarpan) + VehiclePrice * vehicles` (araç fiyatı kota bağlı değil). `DailyOperatingCost = Σ hat.Vehicles * VehicleOperatingCostPerDay`.
- Produces: `public sealed class Treasury { Treasury(long startingBalance); long Balance; bool TrySpend(long amount); void Earn(long amount); }` — `TrySpend` bakiye yetmezse false döner ve bakiyeyi değiştirmez; negatif tutar → `ArgumentOutOfRangeException`. Başlangıç bütçesi sabiti: `Treasury.DefaultStartingBalance = 20_000_000_000`.
- Produces: `public static class Construction { static bool TryBuildLine(TransitNetwork n, Treasury t, TransitMode mode, Elevation e, IReadOnlyList<StationId> stops, double headway, int vehicles, out LineId id); }` — önce doğrular ve maliyeti hesaplar; bütçe yetmezse hat eklenmez.

- [ ] **Step 1: Başarısız testleri yaz:**
  `LineCost_MetroUnderground` (10 km, 5 durak, 4 araç → `(600M*10 + 150M*5)*2.5 + 120M*4 = 16_875_000_000 + 480_000_000 = 17_355_000_000`);
  `LineCost_TramSurface` (2 km, 3 durak, 2 araç → `(300M + 60M)*1.0 + 80M = 440_000_000`);
  `Build_InsufficientFunds_NoChange` (bakiye 1_000, metro hattı → false, Lines.Count 0, Balance 1_000);
  `Build_Success_DeductsCost`; `DailyOperatingCost_SumsVehicles` (metro 4 araç + tram 2 araç → 270_000).
- [ ] **Step 2:** Çalıştır → başarısız.
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** Çalıştır → geçti.
- [ ] **Step 5:** Commit: `feat(sim): hazine ve inşaat maliyeti`

### Task 6: Rota planlayıcı

**Files:**
- Create: `RoutePlanner.cs`
- Test: `Simulation.Tests/RoutePlannerTests.cs`

**Interfaces:**
- Consumes: `TransitNetwork`, `ModeCatalog`.
- Produces: `public sealed class RoutePlanner { RoutePlanner(TransitNetwork n); RouteResult? Plan(StationId from, StationId to); }` ve `public sealed record RouteResult(double Minutes, IReadOnlyList<LineId> LinesUsed, int Transfers)`.
- Kurallar (sabitler `RoutePlanner` içinde public const): ilk binişte bekleme = headway/2; durak arası yolculuk = mesafe / hız; her ara durakta bekleme süresi `DwellMinutes = 0.5`; hat değiştirme = `TransferPenaltyMinutes = 5` + yeni hattın headway/2. Aynı durak → `Minutes 0`, boş hat listesi. Ulaşılamaz → `null`. Durum = (durak, hat) çiftleri üzerinde Dijkstra (ikili yığın — `PriorityQueue<,>`).

- [ ] **Step 1: Başarısız testleri yaz:**
  `SingleLine_TimeIncludesWaitRideDwell` (metro, durak 0→4000 m→8000 m, headway 4: 0'dan 2'ye = 2 + (8 km / 40 km/h = 12 dk) + 0.5 = 14.5);
  `Transfer_AddsPenaltyAndWait` (A hattı 0→1, B hattı 1→2, ikisinde ortak durak 1; sonuç Transfers 1, LinesUsed [A,B], süre = A beklemesi + A yolculuğu + 5 + B headway/2 + B yolculuğu);
  `Unreachable_ReturnsNull` (iki ayrık hat);
  `SameStation_ZeroMinutes`;
  `PrefersFasterLine` (aynı iki durak arası tram ve metro → LinesUsed [metro]).
- [ ] **Step 2:** Çalıştır → başarısız.
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** Çalıştır → geçti.
- [ ] **Step 5:** Commit: `feat(sim): aktarmalı rota planlayıcı`

### Task 7: Etki alanı, talep ve yolcu raporu

**Files:**
- Create: `Catchment.cs`, `DemandModel.cs`, `RiderReport.cs`
- Test: `Simulation.Tests/DemandModelTests.cs`

**Interfaces:**
- Consumes: `CityGrid`, `TransitNetwork`, `RoutePlanner`, `RouteResult`.
- Produces: `public static class Catchment { const double RadiusMeters = 800; const double WalkMetersPerMinute = 80; static IReadOnlyDictionary<StationId, (double Population, double Attraction)> Compute(CityGrid g, TransitNetwork n); }` — her hücre, merkezine en yakın ve 800 m içindeki tek istasyona atanır (eşitlikte küçük id); hiçbir istasyona yakın değilse sayılmaz.
- Produces: `public sealed record RiderReport(long TotalDailyRiders, IReadOnlyDictionary<LineId, long> RidersPerLine, IReadOnlySet<LineId> OvercrowdedLines)`.
- Produces: `public static class DemandModel { static RiderReport Compute(CityGrid g, TransitNetwork n); }` — sabitler public const:
  `TripsPerPersonPerDay = 1.2`, `LongTripShare = 0.5`, `DistanceDecayPerKm = 0.1`, `RoadDetourFactor = 1.3`,
  `CarSpeedKmh = 25`, `CarOverheadMinutes = 10`, `LogitScaleMinutes = 10`, `ServiceHoursPerDay = 18`.
  Algoritma:
```
etki = Catchment.Compute
her i istasyonu: T_i = Pop_i * 1.2 * 0.5
  ağırlık w_ij = Attr_j * exp(-0.1 * d_ij_km)  (j ≠ i), normalize: Σ_j w_ij = 1 (Σ=0 ise atla)
  rota = planner.Plan(i, j); null ise atla
  transitDk = rota.Minutes + yürüme (her iki uçta RadiusMeters/2 / 80)
  arabaDk = d_ij_km * 1.3 / 25 * 60 + 10
  pay = 1 / (1 + exp((transitDk - arabaDk) / 10))
  yolcu_ij = T_i * w_ij * pay  → rotanın kullandığı her hatta yük += yolcu_ij
hat kapasitesi/gün = (18*60 / headway) * VehicleCapacity * 2
hat yükü > kapasite → oran_L = kapasite / yük, hat OvercrowdedLines'a eklenir (aksi halde oran_L = 1)
RidersPerLine[L] = min(yük_L, kapasite_L)
TotalDailyRiders = round(Σ_ij yolcu_ij * min(oran_L : L ∈ rota_ij))
```
  Hiçbir değer NaN/∞ olmaz; tüm yolcular `long`'a `Math.Round` ile çevrilir.

- [ ] **Step 1: Başarısız testleri yaz** (10×10 grid, 250 m hücre, tek tip yardımcı `TestCities.Uniform(pop, attr)`):
  `NoLines_ZeroRiders`; `ZeroPopulation_ZeroRiders` (NaN yok: `Assert.That(double.IsFinite(...))`);
  `SingleLine_PositiveRiders`;
  `FasterLine_MoreRiders` (aynı güzergâh, metro vs tram → metro yolcu > tram yolcu, ayrı ağlarda);
  `OverCapacity_IsCappedAndFlagged` (tram, headway 60, yüksek nüfus → RidersPerLine ≤ (18*60/60)*300*2 = 10_800 ve hat OvercrowdedLines'ta);
  `Catchment_CellAssignedToNearestOnly` (iki istasyon arası hücre bir kez sayılır: toplam nüfus ≤ grid toplamı).
- [ ] **Step 2:** Çalıştır → başarısız.
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** Çalıştır → geçti.
- [ ] **Step 5:** Commit: `feat(sim): talep modeli ve yolcu raporu`

### Task 8: Saat, gün döngüsü ve yıl sonu raporu

**Files:**
- Create: `SimulationClock.cs`, `SimulationState.cs`, `YearReport.cs`
- Test: `Simulation.Tests/SimulationStateTests.cs`

**Interfaces:**
- Consumes: `CityGrid`, `TransitNetwork`, `Treasury`, `CostCalculator`, `DemandModel`.
- Produces: `public sealed class SimulationClock { SimulationClock(double secondsPerDay = 60); int Speed {get;set;} /* 0,1,2,4 */ int Tick(double realSeconds); }` — biriken süre / secondsPerDay kadar tam gün döndürür, kalan biriktirilir; Speed 0 → 0 gün; başka hız değeri → `ArgumentOutOfRangeException`.
- Produces: `public sealed record YearReport(int Year, long Revenue, long Expenses, long AverageDailyRiders, long EndBalance)`.
- Produces: `public sealed class SimulationState { SimulationState(CityGrid g, TransitNetwork n, Treasury t); const long FarePerTrip = 20; const int DaysPerYear = 365; int Day; int Year; RiderReport LastRiders; event Action<YearReport> YearEnded; void AdvanceDay(); void MarkNetworkDirty(); }` — `AdvanceDay`: ağ kirli ise `DemandModel.Compute` yeniden hesaplar (aksi halde önbellek); gelir = riders * 20, gider = günlük işletme; hazineye işler (gider bakiyeyi eksiye düşürebilir — iflas kuralı Plan 6'da); 365. günden sonra `YearEnded` tetiklenir, sayaçlar sıfırlanır, Year++. Yıl 1'den, gün 0'dan başlar.

- [ ] **Step 1: Başarısız testleri yaz:**
  `Clock_AccumulatesPartialDays` (60 sn/gün, Speed 1: Tick(30) → 0, Tick(30) → 1; Speed 4: Tick(30) → 2);
  `Clock_Paused_NoDays`; `Clock_InvalidSpeed_Throws` (3);
  `YearEnds_After365Days_WithTotals` (bir hatlı ağ: 365 × AdvanceDay → event bir kez, Revenue = Σ günlük riders*20, Expenses = 365*DailyOperatingCost, Year 2);
  `Deterministic_SameInputsSameReport` (aynı kurulumla iki state → YearReport eşit).
- [ ] **Step 2:** Çalıştır → başarısız.
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** Çalıştır → geçti.
- [ ] **Step 5:** Commit: `feat(sim): saat, gün döngüsü ve yıl sonu raporu`

### Task 9: Boot sahnesi, duman testi ve Windows build

**Files:**
- Create: `Assets/Peron/Game/Peron.Game.asmdef` (refs `Peron.Simulation`), `Boot.cs`, `SmokeTest.cs`, `Assets/Peron/Scenes/Boot.unity`
- Create: `Assets/Peron/Editor/Setup/BuildScript.cs`, `tools/build-windows.ps1`

**Interfaces:**
- Consumes: `SimulationState`, `Construction`, `CityGrid`, `TransitNetwork`, `Treasury`.
- Produces: `SmokeTest.Run() -> YearReport` — sabit 20×20 grid (nüfus 5_000, cazibe 1/hücre), 2 metro hattı + 1 aktarma, 365 gün ilerletir.
- Produces: `Boot` (MonoBehaviour, Boot sahnesinde): komut satırında `-smoketest` varsa `SmokeTest.Run()` çağırır; `AverageDailyRiders > 0` ise `PERON_SMOKE_OK riders=<n>` loglayıp `Application.Quit(0)`, aksi halde `PERON_SMOKE_FAIL` ve `Quit(1)`. Bayrak yoksa hiçbir şey yapmaz (oyun Plan 3'te).
- Produces: `Peron.EditorTools.BuildScript.BuildWindows()` — sahneyi yoksa kodla oluşturur (`Boot.unity`, içinde `Boot` bileşenli GameObject), Build Settings'e tek sahne, `BuildPipeline.BuildPlayer` → `Builds/Windows/Peron.exe`, StandaloneWindows64, scripting backend IL2CPP (IL2CPP modülü yoksa Mono'ya düşer ve uyarı loglar); sonuç `Succeeded` değilse `Exit(1)`.
- Produces: `tools/build-windows.ps1` — BuildWindows'u çalıştırır, sonra `Builds/Windows/Peron.exe -batchmode -nographics -smoketest -logFile Logs/smoke.log` çalıştırıp bekler; log'da `PERON_SMOKE_OK` ve çıkış 0 ise başarılı.

- [ ] **Step 1:** `SmokeTest` için EditMode testi yaz: `SmokeTest_ProducesRiders` (`SmokeTest.Run().AverageDailyRiders > 0`) — test assembly'sine `Peron.Game` referansı ekle. Çalıştır → başarısız.
- [ ] **Step 2:** `SmokeTest`, `Boot`, asmdef'i yaz. Testler → geçti.
- [ ] **Step 3:** `BuildScript` ve `tools/build-windows.ps1`'i yaz.
- [ ] **Step 4:** `tools/build-windows.ps1` → `Builds/Windows/Peron.exe` oluştu, `Logs/smoke.log` içinde `PERON_SMOKE_OK`, çıkış 0.
- [ ] **Step 5:** Tüm testler son kez: `tools/run-tests.ps1` → hepsi geçti.
- [ ] **Step 6:** Commit: `feat: boot sahnesi, duman testi ve Windows build betiği`
