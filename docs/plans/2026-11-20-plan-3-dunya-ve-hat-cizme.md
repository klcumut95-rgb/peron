# Plan 3 — Dünya Sunumu ve Hat Çizme

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Şehir paketinden pastel "maket" 3D dünyayı çizmek; oyuncunun kamerayla gezinip durak koyarak
hat çizebildiği, trenlerin hatlarda aktığı ve simülasyonun aktığı ilk oynanabilir sahne.

**Architecture:** Ağır geometri işi (üçgenleme, yol şeritleri, bina yerleşimi, kara maskesi) Python
`citybuilder`'da yapılır ve pakete `world.bin` olarak eklenir; Unity yalnızca okur ve çizer. Oyun mantığı
(coğrafya kuralları, hat düzenleyici, kamera durumu, araç takvimi) motor bağımsız, birim testli sınıflardır;
`Peron.Presentation` bunları mesh, spline tüp ve instanced çizime çevirir.

**Tech Stack:** Python (shapely 2.2 `constrained_delaunay_triangles`, numpy), Unity 6000.6.10f1 URP 17.6,
Splines 2.9.2 (`SplineMesh.Extrude`), Cinemachine 3 (6.6.0), Input System 1.20.1, C# 9.

**Spec:** `docs/specs/2026-11-19-metro-oyunu-tasarim.md` (Bölüm 2, 5.1, 6, 8)

## Global Constraints

- Koordinatlar: 1 Unity birimi = 1 m; şehir yerel metre `(x doğu, y kuzey)` → Unity `(x, yükseklik, z = y)`. Simülasyon (`Float2`), ızgara ve dünya aynı koordinatı kullanır.
- `Peron.Simulation` UnityEngine'e referans vermez; `Peron.Game` → Simulation; `Peron.Presentation` → Game + Simulation + Splines + Cinemachine + InputSystem + URP.
- C# 9 / .NET Standard 2.1 (record struct, PriorityQueue, IReadOnlySet yok).
- Stil (spec §6): yumuşak pastel zemin, beyaz/krem maket binalar (yoğunluğa göre yükseklik), mavi su, canlı renkli kalın "tüp" hatlar, hafif tilt-shift, yumuşak gölge.
- Animasyonlar easing'li **150–400 ms**; hat "akarak" uzar; durak yerleştirince pop + halka dalgası.
- Ham OSM dökümü görünümü yasak: her katman sadeleştirilmiş ve stilize (spec §2 "Kaçınılacaklar").
- Performans hedefi: GTX 1060 sınıfı, 1080p 60 FPS → binalar instanced (≤ 60 000/şehir), dünya mesh'leri katman başına tek mesh.
- Metinler bu planda Türkçe sabitler (`Texts` sınıfı); yerelleştirme Plan 4'te. Geçici HUD IMGUI (Plan 4'te UI Toolkit'e taşınır).
- Paketler deterministik kalır (Plan 2 kuralı); `world.bin` de bayt bayt tekrarlanabilir.
- Commit mesajları `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` ile biter.

## Review Focus

1. **Boğaz'ı yüzeyden geçen metro:** çökme değil, anlaşılır ret ("Yüzey hattı suyu geçemez") — tünel olursa kabul, viyadük 2 km'den uzun su geçişinde ret → Task 4 `SurfaceMetroAcrossWater_Rejected`, `UndergroundAcrossWater_Allowed`, `ViaductOverLongWater_Rejected`.
2. **Yan yana iki durak / aynı durağa iki kez tıklama:** en yakına yapışır; art arda aynı durak yok sayılır; ilk durağa dönmek (≥3 durak) halka hat kurar → Task 5 `Click_SnapsToNearestStation`, `Click_SameStationTwice_Ignored`, `Click_FirstStationAgain_ClosesLoop`.
3. **Para yetmiyor:** hat kurulmaz, çizim kaybolmaz, oyuncu durak geri alabilir → Task 5 `Commit_NotEnoughMoney_KeepsDraft`.
4. **Kamera sınırları ve dt=0 / dev dt:** şehir dışına çıkmaz, eğim/zoom sınırlı, NaN üretmez → Task 7 `Rig_ClampsToCityBounds`, `Rig_ZeroAndHugeDt_NoNaN`.
5. **Bozuk/eski world.bin:** anlaşılır `InvalidDataException`; dev boyut başlığı belleği tüketmez → Task 3 `Read_BadMagic_Throws`, `Read_Truncated_Throws`, `Read_HugeCount_ThrowsBeforeAllocating`.

---

## Dosya Yapısı

```
tools/citybuilder/citybuilder/
  world.py            # katman üçgenleme, yol/sınır şeritleri, kıyı halkaları, kara maskesi, world.bin yazıcı
  buildings.py        # maket bina yerleşimi
Assets/Peron/Simulation/TerrainMask.cs, GeographyRules.cs
Assets/Peron/Game/WorldFile.cs, WorldData.cs, LineEditor.cs, VehicleSchedule.cs, Texts.cs, Easing.cs
Assets/Peron/Presentation/                     # yeni asmdef Peron.Presentation
  Palette.cs  WorldBuilder.cs  BuildingRenderer.cs  HeatmapTexture.cs
  CameraRigState.cs  MapCameraRig.cs  MapPicking.cs  WorldStyle.cs
  LineVisual.cs  StationVisual.cs  VehicleRenderer.cs
  GameSession.cs  GameInput.cs  DebugHud.cs
Assets/Peron/Presentation.Tests/               # yeni asmdef (EditMode)
Assets/Peron/Editor/Setup/ScreenshotTool.cs, BuildScript.cs (Game sahnesi)
Assets/Peron/Scenes/Game.unity
tools/screenshot.ps1
```

---

### Task 1: world.bin — katman mesh'leri, kıyı halkaları, kara maskesi (Python)

**Files:**
- Create: `tools/citybuilder/citybuilder/world.py`, `tests/test_world.py`
- Modify: `citybuilder/build.py` (world.bin yazımı), `citybuilder/validate.py` (world.bin kontrolleri)

**Interfaces:**
- Produces **world.bin (sürüm 1, little-endian)**: `"PRNW"`, int32 version=1, int32 layerCount; her katman: `uint8 kind` (0 Mesh, 1 Rings, 2 Instances, 3 Bitmask), `uint8 idLen` + UTF-8 id, sonra:
  - Mesh: int32 nv, float32 xy[2·nv], int32 ni, int32 idx[ni] (üçgenler, saat yönünün tersi yukarıdan bakınca)
  - Rings: int32 nr, her halka int32 n + float32 xy[2·n] (kapalı, son nokta tekrarlanmaz)
  - Instances: int32 n, her biri float32 x, y, w, d, h, rotDeg
  - Bitmask: float32 cell, int32 w, int32 h, uint8[ceil(w·h/8)] (bit i = y·w+x, LSB önce; 1 = kara)
- Katman id'leri ve sırası: `land, water, parks, roads_major, roads_minor, district_borders, coast_rings, buildings, landmask`.
- Sabitler (`world.py`): yol şerit genişlikleri m: `motorway 44, trunk 36` (→ roads_major), `primary 24, secondary 16` (→ roads_minor) — maket abartısı; ilçe sınırı şeridi 14 m; `LANDMASK_CELL_M = 50`.
- Produces: `triangulate(geom) -> (verts: np.ndarray[n,2] float32, idx: np.ndarray[int32])` — `shapely.constrained_delaunay_triangles`, ardından üçgenler CCW'ye çevrilir, aynı köşe tekilleştirilir (koordinatlar 0,1 m'ye yuvarlanıp sözlükle).
- Produces: `ribbons(lines, width) -> MultiPolygon` (buffer `cap_style="flat", join_style="round"`, unary_union, sadeleştir 2 m).
- Produces: `landmask(land, w_m, h_m, cell) -> np.ndarray[bool] (h, w)` — hücre merkezi karada mı (shapely `contains_xy` vektörel).
- Produces: `write_world(path, layers: list[tuple[str, int, payload]])`, `read_world(path) -> dict[str, payload]`.

- [ ] **Step 1: Başarısız testleri yaz:**
  `test_triangulate_square_area` (100×100 kare → üçgen alan toplamı 10 000 ±0,01, hepsi CCW);
  `test_triangulate_hole_respected` (delikli kare → alan 10 000 − 400; delik merkezi hiçbir üçgende değil);
  `test_triangulate_concave` (L şekli alanı korunur);
  `test_ribbons_width` (1000 m düz çizgi, genişlik 20 → alan 20 000 ±1 %);
  `test_landmask_bits` (yarısı kara kutu → maskenin üst yarısı 1, alt yarısı 0);
  `test_world_roundtrip` (tüm katman türleri yaz/oku eşit);
  `test_world_header` (ilk 4 bayt `PRNW`, sürüm 1, katman sırası yukarıdaki gibi);
  `test_world_deterministic` (iki yazım bayt bayt eşit).
- [ ] **Step 2:** `pytest tests/test_world.py` → başarısız. **Step 3:** Yaz. `build.py`: paket yazımından sonra `world.bin`'i katmanlardan üret (binalar Task 2'ye kadar boş Instances katmanı). `validate.py`: `world.bin` var, ≤ 24 MB, `land` mesh alanı geometry.json kara alanının ±%0,5'i, maske kara oranı geometry oranının ±%2'si.
- [ ] **Step 4:** `pytest` → geçti. Üç şehri yeniden üret (`tools/build-city.ps1 -City istanbul|ankara|izmir`) → üçü de `VALIDATE OK`; iki üretim aynı hash.
- [ ] **Step 5:** Commit: `feat(citybuilder): world.bin — mesh katmanları, kıyı halkaları, kara maskesi`

### Task 2: Maket bina yerleşimi (Python)

**Files:**
- Create: `citybuilder/buildings.py`, `tests/test_buildings.py`
- Modify: `citybuilder/build.py`, `citybuilder/validate.py`

**Interfaces:**
- Produces: `place_buildings(pop: np.ndarray, cell, land, blockers, seed: int, max_count=60_000) -> np.ndarray[n,6] float32` (x, y, w, d, h, rotDeg).
  Kurallar (sabitler modülde): hücre başına aday sayısı `round(min(12, pop / 400))`; hücre RNG'si `np.random.default_rng([seed, cell_index])`; ayak izi w,d ∈ [28, 60] m; dönüş = hücredeki en yakın yolun açısı yoksa 0 (yol açısı: `roads_minor ∪ roads_major` şerit merkez çizgisi — basitlik için tüm hücrede rastgele {0, 90} + küçük ±8° sapma); yükseklik `h = 9 + 70 · sqrt(pop_cell / pop_p99)` (p99'a kırpılır) ± %20 gürültü; ayak izi köşelerinden biri karada değilse veya `blockers` (su, park, yol şeritleri) ile kesişiyorsa atılır. Toplam `max_count`'u aşarsa en düşük nüfuslu hücrelerden başlayarak atılır (deterministik).
- `seed` = şehir id'sinin crc32'si.

- [ ] **Step 1: Başarısız testleri yaz:** `test_no_building_in_water` (yarısı su sentetik şehir), `test_no_building_on_blocker`, `test_denser_cells_taller` (ortalama yükseklik yoğun > seyrek), `test_deterministic`, `test_cap_respected` (max_count=50 → 50, en yoğun hücreler kalır), `test_empty_population_no_buildings`.
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz; `build.py` `buildings` katmanını doldurur; `validate.py`: bina sayısı 1 000–60 000, hepsinin merkezi landmask'ta kara.
- [ ] **Step 4:** pytest geçti; üç şehri yeniden üret → `VALIDATE OK`, deterministik.
- [ ] **Step 5:** Commit: `feat(citybuilder): maket bina yerleşimi`

### Task 3: WorldFile okuyucu ve TerrainMask (C#)

**Files:**
- Create: `Assets/Peron/Simulation/TerrainMask.cs`, `Assets/Peron/Game/WorldData.cs`, `Assets/Peron/Game/WorldFile.cs`
- Create: `Assets/Peron/Simulation.Tests/TerrainMaskTests.cs`, `WorldFileTests.cs`, `Fixtures/tiny.world.bin` (Python `write_world` ile üretilir: 1 kare mesh "land", 1 halka, 2 bina, 4×2 maske)

**Interfaces:**
- Produces (Simulation): `public sealed class TerrainMask { TerrainMask(double cellSize, int width, int height, byte[] bits); bool IsLand(Float2 p); double CellSize; int Width, Height; static TerrainMask AllLand(double w, double h); }` — kutu dışı = su.
- Produces (Game): `public sealed class WorldMesh { float[] Xy; int[] Indices; }`, `public sealed class WorldRings { float[][] Rings; }`, `public readonly struct BuildingInstance { float X, Y, W, D, H, RotDeg; }`, `public sealed class WorldData { IReadOnlyDictionary<string, WorldMesh> Meshes; WorldRings CoastRings; BuildingInstance[] Buildings; TerrainMask Land; }`.
- Produces (Game): `public static class WorldFile { const string Magic = "PRNW"; const int Version = 1; static WorldData Read(Stream s); }` — hatalar `InvalidDataException`; her sayaç okunduktan sonra kalan akış uzunluğuyla karşılaştırılır (seekable ise) ve 50 M öğe üst sınırı → dev başlık bellek ayırmadan reddedilir; bilinmeyen kind → hata; bilinmeyen id'li katman → atlanır (ileri uyumluluk).
- Produces (Game): `public static class CityPackage { static string Dir(string cityId); static CityGrid LoadGrid(string cityId); static WorldData LoadWorld(string cityId); }` (`Application.streamingAssetsPath/Cities/<id>/`).

- [ ] **Step 1: Başarısız testleri yaz:** TerrainMask: `IsLand_ReadsBitsLsbFirst`, `OutsideBox_IsWater`, `AllLand_EverywhereInside`. WorldFile: `Read_TinyFixture` (mesh 4 köşe 6 indeks, 1 halka, 2 bina, maske bitleri), `Read_BadMagic_Throws`, `Read_Truncated_Throws`, `Read_HugeCount_ThrowsBeforeAllocating` (nv = int.MaxValue başlıklı 40 baytlık akış), `Read_UnknownLayerId_Skipped`, `IstanbulWorld_Loads` (gerçek paket: land mesh > 1 000 üçgen, bina ≥ 1 000, `Land.IsLand(Kadıköy)` true, `IsLand(Boğaz)` false — koordinatlar Plan 2 doğrulama noktalarının yerel karşılıkları, testte `city.json` projeksiyonuyla değil sabit yerel metre olarak yazılır: noktaları Python `LocalProjection` ile hesapla ve teste göm).
- [ ] **Step 2:** `tools/run-tests.ps1` → derleme hatası. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat: world.bin okuyucu ve kara maskesi`

### Task 4: Coğrafya kuralları (C#, Simulation)

**Files:**
- Create: `Assets/Peron/Simulation/GeographyRules.cs`, `Assets/Peron/Simulation.Tests/GeographyRulesTests.cs`

**Interfaces:**
- Produces: `public enum GeographyIssue { None, StationInWater, FerryStationNotCoastal, SurfaceCrossesWater, BridgeTooLong, FerryRouteOverLand }`
- Produces: `public static class GeographyRules { const double SampleStepMeters = 25; const double MaxBridgeWaterMeters = 2000; const double FerryCoastRadiusMeters = 300; const double FerryMinWaterShare = 0.6; static GeographyIssue Check(TransitMode mode, Elevation elevation, IReadOnlyList<Float2> stops, TerrainMask mask); }`
  - Feribot dışı: her durak karada; her segment `SampleStepMeters` aralıkla örneklenir: `Surface` herhangi su örneği → `SurfaceCrossesWater`; `Viaduct` ardışık su örnekleri toplamı > 2 000 m → `BridgeTooLong`; `Underground` serbest.
  - Feribot: her durak `FerryCoastRadiusMeters` içinde hem kara hem su örneği görmeli (8 yön × 3 halka örnekleme) → değilse `FerryStationNotCoastal`; tüm segment örneklerinin su oranı < 0,6 → `FerryRouteOverLand`.
  - İlk bulunan sorun döner (durak sırasıyla, sonra segment sırasıyla).
- Consumes: `TerrainMask` (Task 3), `TransitMode`, `Elevation` (Plan 1).

- [ ] **Step 1: Başarısız testleri yaz** (sentetik 4000×4000 m maske, x 1900–2100 arası 200 m su kanalı ve x 2500–5000 geniş deniz için ayrı maske):
  `SurfaceMetroOnLand_Ok`, `StationInWater_Rejected`, `SurfaceMetroAcrossWater_Rejected`, `UndergroundAcrossWater_Allowed`, `ViaductOverShortWater_Allowed` (200 m kanal), `ViaductOverLongWater_Rejected` (2,5 km su), `FerryBetweenCoasts_Ok`, `FerryStationInland_Rejected`, `FerryRouteOverLand_Rejected`.
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat: hat coğrafya kuralları (tünel, viyadük, vapur)`

### Task 5: Hat düzenleyici (C#, Game)

**Files:**
- Create: `Assets/Peron/Game/LineEditor.cs`, `Assets/Peron/Game/Texts.cs`, `Assets/Peron/Simulation.Tests/LineEditorTests.cs`

**Interfaces:**
- Consumes: `TransitNetwork`, `Treasury`, `Construction.TryBuildLine`, `CostCalculator.LineCost`, `TransitNetwork.MinHeadwayMinutes`, `GeographyRules.Check`.
- Produces: `public enum CommitResult { Built, TooFewStops, Geography, NotEnoughMoney, Invalid }`
- Produces: `public sealed class LineEditor`:
  - `LineEditor(TransitNetwork n, Treasury t, TerrainMask mask)`
  - `bool IsDrawing; TransitMode Mode; Elevation Elevation; IReadOnlyList<DraftStop> Draft;` (`readonly struct DraftStop { StationId? Existing; Float2 Position; }`)
  - `void Begin(TransitMode mode, Elevation elevation)`; `void Click(Float2 p, double snapRadiusMeters)` — yarıçap içindeki en yakın mevcut durağa (eşitlikte küçük id) ya da taslaktaki bir durağa yapışır; son durakla aynıysa yok sayılır; taslağın ilk durağıysa ve taslak ≥ 3 durak ise halkayı kapatır (son = ilk) ve çizim bitmeye hazırdır; taslakta başka bir durağı tekrar seçmek yok sayılır.
  - `void UndoLast()`, `void Cancel()`
  - `long PreviewCost` (yeni duraklar dahil `CostCalculator.LineCost` + yeni durak sayısı kadar `StationCost` zaten formülde; araç sayısı aşağıdaki kuralla), `GeographyIssue PreviewIssue`
  - `CommitResult Commit(out LineId id)` — durak < 2 → `TooFewStops`; coğrafya sorunu → `Geography`; bakiye yetmez → `NotEnoughMoney` (taslak korunur); başarıda yeni duraklar `AddStation` ile eklenir, hat kurulur, taslak temizlenir. Sefer aralığı varsayılanı **5 dk**, araç sayısı `ceil(MinHeadwayMinutes(mode, uzunluk, durakSayısı, 1) / 5)`, en az 1.
  - Para yetmezse duraklar ağa eklenmez (atomik): önce maliyet kontrolü, sonra ekleme.
  - `bool RemoveLatestLineAt(StationId s)` — o duraktan geçen en yüksek id'li hattı kaldırır (iade yok).
- Produces: `Texts` — `CommitResult` ve `GeographyIssue` için Türkçe ileti sabitleri (ör. `SurfaceCrossesWater` → "Yüzey hattı suyu geçemez — tünel ya da viyadük seçin").

- [ ] **Step 1: Başarısız testleri yaz:** `Click_CreatesDraftStops`, `Click_SnapsToNearestStation` (iki mevcut durak 100 m ve 150 m uzakta, yarıçap 200 → yakın olan), `Click_SameStationTwice_Ignored`, `Click_FirstStationAgain_ClosesLoop` (3 durak + ilk → 4 eleman, ilk==son; `Commit` → Built ve hat halka), `UndoLast_RemovesLastStop`, `Commit_OneStop_TooFewStops`, `Commit_AcrossWaterSurface_Geography` (taslak korunur), `Commit_NotEnoughMoney_KeepsDraft` (bakiye 1 → sonuç NotEnoughMoney, ağda durak yok, taslak duruyor), `Commit_Success_UsesExistingAndNewStations` (bir mevcut + iki yeni durak → ağda 3 durak, hat 3 durak), `PreviewCost_MatchesChargedAmount` (önizleme = bakiye farkı), `RemoveLatestLineAt_RemovesLine`, `Texts_CoverAllEnumValues` (her enum değeri için boş olmayan metin).
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat: hat düzenleyici (durak yapıştırma, halka, geri alma, maliyet önizleme)`

### Task 6: Dünya çizimi ve ekran görüntüsü aracı (Presentation)

**Files:**
- Create: `Assets/Peron/Presentation/Peron.Presentation.asmdef` (refs: Peron.Game, Peron.Simulation, Unity.Splines, Unity.Cinemachine, Unity.InputSystem, Unity.RenderPipelines.Universal.Runtime, Unity.RenderPipelines.Core.Runtime, Unity.Mathematics)
- Create: `Palette.cs`, `WorldBuilder.cs`, `BuildingRenderer.cs`, `HeatmapTexture.cs`, `WorldStyle.cs`
- Create: `Assets/Peron/Presentation.Tests/Peron.Presentation.Tests.asmdef`, `WorldBuilderTests.cs`, `HeatmapTextureTests.cs`
- Create: `Assets/Peron/Editor/Setup/ScreenshotTool.cs` (EditorTools asmdef'e Peron.Presentation ref), `tools/screenshot.ps1`
- Modify: `Assets/Peron/Editor/SetupUrp/UrpSetup.cs` (gölge mesafesi 6 000 m, 4 kademe, yumuşak gölge, MSAA 4×), `tools/run-tests.ps1` gerekmez (tüm EditMode testleri zaten koşar)
- Modify: ProjectSettings (Unity'nin URP normalleştirmeleri bu commit'e girer)

**Interfaces:**
- Produces: `Palette` (sRGB, Claude'un kararı): zemin/kara `#EFE6D2`, kıyı duvarı `#D9CCB0`, deniz `#8EC5E0`, iç su `#7FB8D6`, park `#BFD9A8`, ana yol `#FFFFFF` (%85), tali yol `#F7F2E6`, ilçe sınırı `#D8C9AE`, bina `#FBF8F1`, gökyüzü/arka plan `#F4EFE4`; hat renkleri (12): `#E4572E #2E86AB #F2A541 #3BB273 #7768AE #E15A97 #1B998B #ED6A5A #4C6EF5 #9C6644 #F25F5C #2D3047`.
- Produces: `public static class WorldBuilder { static GameObject Build(WorldData world, CityGrid grid, Transform parent); const float SeaY = -18f, LandY = 0f, WaterY = 0.4f, ParkY = 0.6f, RoadMinorY = 0.9f, RoadMajorY = 1.1f, BorderY = 1.3f; }` — her katman bir `MeshRenderer` çocuğu (adlar katman id'leri), `IndexFormat.UInt32`, normaller yukarı; `coast_rings`'ten 18 m yüksekliğinde kıyı duvarı ("maket kesiti"); ızgara kutusunun 3 km dışına taşan deniz düzlemi; `BuildingRenderer` bileşeni.
- Produces: `BuildingRenderer : MonoBehaviour` — birim küp mesh, `Graphics.RenderMeshInstanced` ile 1 023'lük parçalar; `int InstanceCount`; matrisleri `Init(BuildingInstance[])`'te bir kez hesaplar (taban y = LandY).
- Produces: `public static class HeatmapTexture { static Color32[] Build(double[] values, int w, int h, Color32 hot); }` — değer / p99 (kırpılmış) → alfa 0–200, renk sabit; `values` tümü 0 → tamamen saydam.
- Produces: `WorldStyle.Apply(Camera cam)` — URP Volume: Depth of Field (Bokeh, odak = kamera hedef mesafesi, Task 7 her karede günceller), hafif Bloom 0,15, Tonemapping Neutral, renk ayarı hafif sıcak; yön ışığı (açı 50°, 35°, yumuşak gölge), ortam ışığı gradient.
- Produces: `Peron.EditorTools.ScreenshotTool.Capture()` — komut satırı `-city <id> -view overview|district -out <png>`: boş sahne kurar, `WorldBuilder.Build`, `WorldStyle.Apply`, sabit kamera pozu (overview: şehrin tamamı, eğim 55°; district: Kadıköy/Kızılay/Konak üstü 3 km yükseklik… şehir başına sabit poz `ScreenshotTool` içinde), 1920×1080 PNG yazar, `PERON_SHOT ok` loglar.
- `tools/screenshot.ps1 -City istanbul -View overview` → `Logs/shots/<city>-<view>.png`.

- [ ] **Step 1: Başarısız testleri yaz:** `Build_TinyWorld_CreatesLayerChildren` (fixture → land, coast wall, sea, buildings çocukları; land mesh 4 köşe 2 üçgen; bounds doğru), `Build_IstanbulWorld_MeshCountsMatchFile` (her katman vertex sayısı dosyadakiyle aynı; `BuildingRenderer.InstanceCount` = bina sayısı), `CoastWall_HasQuadPerRingEdge`, `Heatmap_ZeroIsTransparent`, `Heatmap_P99Saturates`.
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** `run-tests.ps1` → geçti.
- [ ] **Step 5:** `tools/screenshot.ps1` ile üç şehir × iki görünüm al; görüntüleri incele. Beklenen: kıyı ve Boğaz net, pastel palet, binalar yoğunlukla yükseliyor, ham OSM gibi görünmüyor (ince kırpık çizgiler, z-fighting, siyah yüzey yok). Sorun varsa düzelt ve tekrar çek; kararları ledger'a yaz.
- [ ] **Step 6:** Commit: `feat: maket dünya çizimi, bina instancing, ekran görüntüsü aracı`

### Task 7: Kamera, seçim ve tilt-shift (Presentation)

**Files:**
- Create: `CameraRigState.cs`, `MapCameraRig.cs`, `MapPicking.cs`, `Assets/Peron/Presentation.Tests/CameraRigStateTests.cs`, `MapPickingTests.cs`

**Interfaces:**
- Produces: `public struct CameraRigState { Vector2 Target; float Yaw, Pitch, Distance; }` ve `public static class CameraRig { const float MinDistance = 400, MaxDistanceFactor = 1.1f, MinPitch = 30, MaxPitch = 80; static CameraRigState Step(CameraRigState current, CameraRigState goal, float dt, float smoothTime = 0.18f); static CameraRigState ApplyInput(CameraRigState goal, Vector2 panScreen, float zoomSteps, float yawDelta, float pitchDelta, Rect cityBounds); static Pose ToPose(CameraRigState s); }`
  - Pan hızı mesafeyle orantılı (`Distance · 0.0015` m/piksel); zoom üstel (`Distance *= 0.85^steps`); `MaxDistance = MaxDistanceFactor · max(şehirGenişliği, şehirYüksekliği)`; hedef şehir kutusuna kırpılır; `Step` kritik sönümlü yumuşatma (exp(−dt/smoothTime)), dt ≤ 0 → değişiklik yok, dt > 0,25 → 0,25'e kırpılır.
- Produces: `MapCameraRig : MonoBehaviour` — Main Camera'da `CinemachineBrain`, ayrı `CinemachineCamera` (prosedürel bileşen yok; pozu her karede `ToPose`'dan); girdi `GameInput`'tan (Task 9): sağ tık sürükle / WASD = pan, tekerlek = zoom, orta tık sürükle / Q-E = döndür, R-F = eğim. DoF odak mesafesi = `Distance`.
- Produces: `public static class MapPicking { static bool RayToGround(Ray ray, float groundY, out Vector2 local); static float SnapRadiusMeters(Camera cam, float distance, float pixels = 28); }` — yere paralel ışın → false.

- [ ] **Step 1: Başarısız testleri yaz:** `Rig_ZoomClampsMinMax`, `Rig_PitchClamped`, `Rig_ClampsToCityBounds` (büyük pan → hedef kutu içinde), `Rig_PanScalesWithDistance`, `Rig_StepConvergesToGoal` (1 sn sonra fark < %1), `Rig_ZeroAndHugeDt_NoNaN` (dt 0, −1, 1e6), `Picking_RayDown_HitsPoint`, `Picking_ParallelRay_False`, `SnapRadius_GrowsWithDistance`.
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat: harita kamerası, zemin seçimi, tilt-shift`

### Task 8: Hat, durak ve araç görselleri (Presentation)

**Files:**
- Create: `Assets/Peron/Game/Easing.cs`, `Assets/Peron/Game/VehicleSchedule.cs`, `Assets/Peron/Simulation.Tests/EasingTests.cs`, `VehicleScheduleTests.cs`
- Create: `Assets/Peron/Presentation/LineVisual.cs`, `StationVisual.cs`, `VehicleRenderer.cs`, `Assets/Peron/Presentation.Tests/LineVisualTests.cs`

**Interfaces:**
- Produces (Game): `public static class Easing { static float OutCubic(float t); static float OutBack(float t, float overshoot = 1.70158f); static float InOutCubic(float t); }` — girdi [0,1]'e kırpılır.
- Produces (Game): `public static class VehicleSchedule { const float VisualSpeedFactor = 50f; const float DwellSeconds = 0.6f; static (float distance, int direction) PositionAt(float[] stopDistances, int vehicles, int vehicleIndex, float timeSeconds, float speedMps); }` — tek yön süresi `T = L/speed + (n−1)·Dwell`; döngü 2T (halka hatta T, tek yön); araç ofseti `index · döngü / vehicles`; durakta Dwell kadar bekler; dönüş `[0, L]` içinde. Hız = `ModeSpec.SpeedKmh / 3.6 · VisualSpeedFactor` (görsel ölçek; simülasyondan bağımsız, Claude'un kararı).
- Produces (Presentation): `LineVisual : MonoBehaviour` — `Init(Line line, IReadOnlyList<Float2> stopPositions, Color color)`; `Spline` düğümleri durak konumlarında, köşe yumuşatma `TangentMode.AutoSmooth` yerine kısa düz segment + 120 m yarıçaplı yay (keskin olmayan maket hissi: köşe başına 2 ek düğüm); tüp yarıçapı **45 m**, 10 kenar; yükseklik: Surface 6 m, Viaduct 40 m (her 400 m'de 6 m genişliğinde krem sütun), Underground 6 m + %45 saydam ve doygunluğu düşük renk; büyüme animasyonu `SplineMesh.Extrude(..., range: (0, OutCubic(t)))` 400 ms; `float GrowProgress`; `void Tick(float dt)` (Update bunu `Time.deltaTime` ile çağırır; testler doğrudan çağırır).
- Produces: `StationVisual : MonoBehaviour` — beyaz silindir (çap 140 m, yükseklik 14 m) + hat rengi halka; yerleştirmede pop (`OutBack`, 250 ms, ölçek 0→1) + halka dalgası (300 ms, yarıçap 1→2,2, alfa 1→0). Aktarma durağı (≥2 hat) daha büyük (çap 180 m).
- Produces: `VehicleRenderer : MonoBehaviour` — hat başına araçları `VehicleSchedule` ile konumlar; instanced kapsül benzeri kutu (90×28×24 m, hat renginin açığı); yön tüp teğetinden.

- [ ] **Step 1: Başarısız testleri yaz:** Easing: `Easing_Endpoints` (0→0, 1→1 üçü için), `OutBack_Overshoots`. VehicleSchedule: `Vehicle0_StartsAtFirstStop`, `Positions_WithinLine`, `Vehicles_EvenlySpaced` (t=0'da 4 araç, döngü çeyreği ofset), `DwellsAtStops` (durak varışından sonra Dwell boyunca mesafe sabit), `ReturnsBackwards` (T < t < 2T'de yön −1). LineVisual: `Init_KnotsIncludeEveryStop`, `ViaductHigherThanSurface`, `GrowProgress_ReachesOneAfter400ms` (EditMode'da `Tick(dt)` ile).
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Ekran görüntüsü aracına `-demoLines` seçeneği: İstanbul'da 3 örnek hat (yüzey tramvay, viyadük metrobüs, Boğaz altından metro) kurulu görünüm al; incele (tüpler okunaklı, kesişimler ve duraklar net, yer altı hattı ayırt ediliyor).
- [ ] **Step 6:** Commit: `feat: hat tüpleri, durak animasyonları, araç akışı`

### Task 9: Oyun sahnesi ve uçtan uca duman testi

**Files:**
- Create: `Assets/Peron/Presentation/GameSession.cs`, `GameInput.cs`, `DebugHud.cs`, `Assets/Peron/Presentation.Tests/GameSessionTests.cs`
- Modify: `Assets/Peron/Editor/Setup/BuildScript.cs` (Game sahnesini oluştur ve build'e ekle), `Assets/Peron/Game/Boot.cs` (normal açılışta Game sahnesine geç; `-city <id>`), `tools/build-windows.ps1` (`-smoketest play istanbul` duman testi)

**Interfaces:**
- Consumes: `CityPackage`, `WorldBuilder`, `MapCameraRig`, `LineEditor`, `LineVisual`, `StationVisual`, `VehicleRenderer`, `SimulationState`, `SimulationClock`, `Texts`.
- Produces: `public sealed class GameSession : MonoBehaviour` — `static GameSession Create(string cityId)`; alanlar `TransitNetwork Network`, `Treasury Treasury`, `SimulationState State`, `SimulationClock Clock`, `LineEditor Editor`; her karede `Clock.Tick(Time.deltaTime)` kadar `State.AdvanceDay()`; ağ değişince görselleri senkronlar (`SyncVisuals()` — yeni hat → `LineVisual` + büyüme; kaldırılan → yok et; durak → `StationVisual` pop); renkler `Palette.LineColors[(lineId-1) % 12]`. `H` tuşu ısı haritasını döngüler (kapalı → nüfus → cazibe): ızgara boyutunda `HeatmapTexture` dokulu, ızgara kutusunu kaplayan düzlem (y = 1,6, Point filtre değil Bilinear), geçiş 200 ms alfa.
- Produces: `GameInput` — Input System `InputActionMap` kodda tanımlı: `Click` (sol tık), `Pan` (sağ tık sürükle + WASD), `Zoom` (tekerlek), `Rotate` (orta tık + Q/E), `Tilt` (R/F), `Undo` (Backspace), `Commit` (Enter / çift tık), `Cancel` (Esc), `ModeNext` (Tab), `Elevation` (1 Yüzey, 2 Viyadük, 3 Yer altı), `Speed` (Boşluk duraklat, `+`/`-`), `Heatmap` (H), `Delete` (Delete: imleçteki duraktan son hattı sil).
- Produces: `DebugHud` (IMGUI, geçici): bakiye (₺, binlik ayraçlı, Türk kültürü), gün/yıl, hız, günlük yolcu, seçili tür + seviye, çizimde önizleme maliyeti ve sorun metni (kırmızı), son işlem iletisi 3 sn.
- Smoke: `-smoketest play <city>` → `GameSession.Create`, betikli girdi: şehrin en yoğun hücresi ve 3–6 km uzaktaki ikincisi arasına (Plan 2 `RunCity` seçimiyle aynı) **yer altı metro** + bir **vapur** hattı (İstanbul: Kadıköy ↔ Karaköy iskele noktaları, sabit yerel koordinatlar; Ankara/İzmir'de vapur atlanır, İzmir'de Konak ↔ Karşıyaka), 4x hızda 30 oyun günü, ekran görüntüsü `Logs/shots/play-<city>.png`, yolcu > 0 ve hat sayısı beklenen → `PERON_SMOKE_OK`; ortalama kare süresini logla (`frame_ms=`).

- [ ] **Step 1: Başarısız testleri yaz:** `Create_LoadsCityAndWorld` (EditMode, İstanbul: dünya çocukları var, ağ boş, bakiye başlangıç), `EditorCommit_CreatesLineVisualAndStations` (iki tıklama + Commit → 1 `LineVisual`, 2 `StationVisual`), `RemoveLine_DestroysVisual`, `Tick_AdvancesDays` (Clock hız 4, 60 sn → 4 gün).
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** `run-tests.ps1` → hepsi geçti.
- [ ] **Step 5:** `tools/build-windows.ps1` → mevcut 4 duman testine ek olarak `play istanbul`, `play ankara`, `play izmir` → hepsi `PERON_SMOKE_OK`; `play-*.png` görüntülerini incele.
- [ ] **Step 6:** Commit: `feat: oynanabilir harita sahnesi ve uçtan uca duman testi`
