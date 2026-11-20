# Plan 7 — Bugünkü ağ

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Şehir seçerken "Bugünkü ağ" seçilince İstanbul/Ankara/İzmir'in işleyen ağı gerçek ad, renk ve duraklarla, araç ve depolarıyla ilk günden çalışır; "Boş şehir" bugünkü oyundur.

**Architecture:** `citybuilder` OSM route ilişkilerinden hatları çıkarır, şehir başına `[network]` düzeltme listesiyle temizler ve
`network.json` yazar (yerel metre koordinatı). Oyunda `NetworkFile` okur, `NetworkSeeder` ağı kurar (istasyon → hat → depo → araç,
ödemesiz). Mod `LaunchRequest.Mode` ile `GameSession.Create`'e gelir. Devralınan hat `Line.Name/ColorHex` taşır; oyuncu hatları
tür başına kendi sırasıyla numaralanır.

**Tech Stack:** Python 3.12 (osmium, shapely, pytest) — `tools/citybuilder`; Unity 6000.6.10f1, C# 9, UI Toolkit, NUnit EditMode.

**Spec:** `docs/specs/2026-11-21-bugunku-ag-tasarim.md`

## Global Constraints
- Modlar: `StartMode.Today` ("Bugünkü ağ" / "Today's network"), `StartMode.Empty` ("Boş şehir" / "Empty city"). Boş şehrin davranışı ve mevcut testleri değişmez.
- `Treasury.TodayStartingBalance = 70_000_000_000`; `DefaultStartingBalance = 50_000_000_000` kalır.
- Bilet, araç, depo fiyatları değişmez. Devralınan hat, depo ve araç bedava; `PaidCost = 0` (kaldırınca iade 0).
- Alınan türler: subway/light_rail → Metro (düzeltme listesi Tram'a çevirebilir), tram → Tram, train (banliyö; `service` high_speed/long_distance hariç) → CommuterRail, bus + metrobüs ağı → Metrobus, funicular → Funicular, ferry → Ferry. Teleferik, diğer otobüsler, YHT/şehirlerarası alınmaz.
- Varsayılan kot: Metro/Funicular Underground, diğerleri Surface; düzeltme listesi hat başına değiştirir (Marmaray Underground, Metrobüs Viaduct).
- Devralınan hat `ValidateLine` + `GeographyRules.Check` kurallarını geçmeli; geçmeyen hat yükleme testinde yakalanır, düzeltme listesiyle giderilir. Oyun açılışında sessiz atlama yok.
- Harita sınırını (bbox) aşan hat sınır içindeki duraklara kırpılır; kırpınca 2 duraktan az kalan hat atılır.
- Zorunlu hatlar: istanbul `M2`, `Marmaray`, `Metrobüs`; ankara `M1`, `Ankaray`; izmir `M1`, `İZBAN` (görünen ad). Yoksa üretim başarısız.
- Depo: hattın ilk durağında Standart modelli depo; araç > depo kapasitesi (seviye 3: 45) ise son durağa ikinci depo; o da yetmezse araç 90'a kırpılır.
- Araç sayısı = `ceil(MinHeadwayMinutes(Standard.SpeedKmh, LengthMeters, Stops.Count, 1) / hedefSıklık)`; hedef sıklık OSM `interval` (dk) yoksa tür varsayılanı: Metro 5, Tram 6, CommuterRail 10, Metrobus 3, Funicular 5, Ferry 20.
- Oyuncu hattı etiketi: tür adı + o türdeki oyuncu (adsız) hatları içinde sıra (1'den). Devralınan hat etiketi = `Line.Name`.
- Test: `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Peron\tools\run-tests.ps1`; Python: `cd tools/citybuilder; .venv/Scripts/python -m pytest -q`; build: `tools\build-windows.ps1`.
- Game derlemesinde record yok (class kullan). Gerçek araç üreticisi adı yok.

## Review Focus
1. Aynı istasyonu paylaşan farklı türdeki hatlar (aktarma, ör. Yenikapı: M1, M2, Marmaray) tek istasyonda birleşir — Görev 1 `test_merge_stations_shares_transfer`.
2. Gidiş/dönüş ilişkileri iki ayrı hat olarak gelmez — Görev 1 `test_merge_variants_direction_pair_one_line`.
3. Devralınan hatlı oturumda oyuncunun ilk metrosu "Metro 1" — Görev 3 `LineLabel_PlayerNumbering_SkipsInherited`.
4. Devralınan hattı kaldırmak bütçeyi değiştirmez, araçları depoya döndürür — Görev 4 `Seeder_InheritedLine_RemoveRefundsZero`.
5. "Bugünkü ağ" ilk yıl bütçe hiç eksiye düşmez — Görev 5 `Economy_Today_FirstYearNeverNegative`.

---

### Task 1: citybuilder — hat çıkarma ve birleştirme (saf fonksiyonlar)

**Files:** Create `tools/citybuilder/citybuilder/transit.py`, `tools/citybuilder/tests/test_transit.py`; Modify `citybuilder/osm_extract.py` (route ilişkileri ve durak düğümleri için ikinci geçiş).

**Interfaces — Produces:**
- `@dataclass Stop(osm_id:int, name:str, lon:float, lat:float, stop_area:int|None)`
- `@dataclass Route(rel_id:int, route:str, ref:str, name:str, network:str, colour:str|None, interval_min:float|None, service:str|None, stops:list[Stop])`
- `extract_routes(pbf:Path, bbox) -> list[Route]` (osm_extract; `type=route`, `route ∈ {subway,light_rail,tram,train,bus,funicular,ferry}`; bus yalnız ad/ağında "metrob" geçen; durak = rolü `stop*`/`platform*` olan üyeler, sıra korunur, platform ile stop_position aynı yerdeyse biri)
- `NetworkRules` (Task 2'nin `[network]` bölümünden): `include_refs`, `exclude_refs`, `rename:{ref:name}`, `mode:{ref:mode}`, `elevation:{ref:elev}`, `colour:{ref:hex}`, `required:list[str]`
- `select(routes, rules) -> list[Route]` — tür eşleme, YHT/şehirlerarası, teleferik, exclude.
- `@dataclass LineDraft(key:str, name:str, mode:str, elevation:str, colour:str, interval_min:float|None, stops:list[Stop])`
- `merge_variants(routes, rules) -> list[LineDraft]` — aynı (tür, ref|ad) grubu tek hat; en çok duraklı varyant temel.
- `clip(lines, proj, w_m, h_m) -> list[LineDraft]` — sınır dışı uç durakları atar; <2 durak kalırsa hattı atar.
- `merge_stations(lines, proj, merge_m=250.0) -> tuple[list[dict], list[dict]]` — aynı `stop_area` ya da aynı ad + ≤ merge_m olan duraklar tek istasyon; istasyon `{id, name, x, y}` (ortalama), hat `{name, mode, elevation, colour, interval_min, stops:[id…]}`; art arda aynı istasyon tekilleşir.

- [ ] **Step 1: Testler** (`test_transit.py`, sentetik `Route`'larla):
  - `test_select_maps_modes_and_drops_intercity`: subway→Metro, train service=high_speed atılır, bus "Metrobüs" ağı→Metrobus, aerialway yok.
  - `test_merge_variants_direction_pair_one_line`: aynı ref'li gidiş (A,B,C) ve dönüş (C,B,A) → 1 hat, 3 durak.
  - `test_merge_variants_longest_wins`: 34 (5 durak) ve 34 (3 durak) → 5 durak.
  - `test_rules_rename_colour_elevation`: rename/colour/elevation uygulanır; colour yoksa OSM `colour`, o da yoksa `""`.
  - `test_clip_drops_outside_and_short`: sınır dışı uçlar atılır; 1 durak kalan hat yok.
  - `test_merge_stations_shares_transfer`: M2 ve Marmaray'ın "Yenikapı" adlı 120 m arayla duran durakları → aynı istasyon id'si; farklı adlı 120 m'lik duraklar ayrı.
- [ ] **Step 2:** `pytest tests/test_transit.py -q` — Expected: FAIL (modül yok).
- [ ] **Step 3:** Uygula.
- [ ] **Step 4:** `pytest -q` — Expected: tümü PASS.
- [ ] **Step 5: Commit** `feat(citybuilder): OSM hat çıkarma ve birleştirme`

### Task 2: citybuilder — düzeltme listeleri, network.json, üç şehir

**Files:** Modify `citybuilder/config.py` (`network: NetworkRules`), `citybuilder/build.py`, `citybuilder/package.py` (`write_network`), `cities/{istanbul,ankara,izmir}.toml` (`[network]`); Test `tests/test_config.py`, `tests/test_package.py`; Create `Assets/StreamingAssets/Cities/<id>/network.json` ×3.

**Interfaces — Produces:** `network.json`:
```json
{ "version": 1,
  "stations": [ { "id": 0, "name": "Yenikapı", "x": 12345.6, "y": 7890.1 } ],
  "lines": [ { "name": "M2", "mode": "Metro", "elevation": "Underground", "colour": "#00A650",
               "headway_min": 5.0, "stops": [0, 4, 9] } ] }
```
`mode`/`elevation` C# enum adlarıyla (`Metro, Tram, Metrobus, CommuterRail, Funicular, Ferry`; `Surface, Viaduct, Underground`). `headway_min` = OSM interval ya da tür varsayılanı (Global Constraints).

- [ ] **Step 1: Testler:** `test_config_network_rules` (toml `[network]` okunur; yoksa boş kurallar); `test_write_network_roundtrip` (yazılan JSON şemaya uyar); `test_required_lines_missing_fails` (`build_network` zorunlu ad yoksa `ValueError` mesajında eksik ad).
- [ ] **Step 2:** pytest — Expected: FAIL.
- [ ] **Step 3:** Uygula: `build_network(pbf, cfg, proj, w_m, h_m) -> dict` (extract → select → merge_variants → clip → merge_stations → zorunlu kontrol); `build_city` sonunda `network.json` yazar. Ayrıca `python -m citybuilder network <id>` alt komutu yalnız ağı yeniden üretir (tüm paketi değil).
- [ ] **Step 4:** pytest — Expected: PASS.
- [ ] **Step 5:** Üç şehir için `network` komutunu çalıştır; çıktı listesini (hat adı, tür, durak sayısı) oku, düzeltme listelerini doldur (Marmaray Underground, Metrobüs Viaduct, eksik ağ etiketli M14/M5, varyant/ad düzeltmeleri) ta ki zorunlu hatlar var ve listede bariz yanlış yok. Expected: üç dosya yazıldı; istanbul ≥ 15, ankara ≥ 5, izmir ≥ 4 hat.
- [ ] **Step 6: Commit** `feat(citybuilder): bugünkü ağ verisi (network.json)`

### Task 3: Hat adı, rengi ve oyuncu numaralandırması

**Files:** Modify `Simulation/Line.cs`, `Simulation/TransitNetwork.cs` (`SetLineIdentity`), `Presentation/Palette.cs`, `Presentation/GameSession.cs:133,163`, `UI/GameUi.cs:144,239,248`, `UI/LinePanelView.cs:219` (+ başlık), `Editor/Setup/ScreenshotTool.cs:118`; Create `Game/LineLabel.cs`; Test `Simulation.Tests/LineLabelTests.cs`, `Presentation.Tests/LineVisualTests.cs`.

**Interfaces — Produces:** `Line.Name` (string, null = oyuncu hattı), `Line.ColorHex` (string, null); `TransitNetwork.SetLineIdentity(LineId, string name, string colorHex)`;
`LineLabel.For(Line line, TransitNetwork n) -> string` (ad varsa ad; yoksa `Loc.Get(TextKeys.For(mode)) + " " + sıra`);
`LineLabel.PlayerNumber(Line, TransitNetwork) -> int`; `Palette.ColorOf(Line) -> Color` (ColorHex parse, yoksa `LineColor(id)`).

- [ ] **Step 1: Testler:**
  - `LineLabel_PlayerNumbering_SkipsInherited`: 3 adlı metro + 1 adsız metro + 1 adsız tramvay → adsız metro `PlayerNumber` 1, tramvay 1; adlı hat etiketi adı.
  - `LineLabel_EmptyCity_MatchesOldNumbering`: yalnız adsız hatlar (id 0,1,2 metro) → 1,2,3 (eski `Id+1` ile aynı).
  - `LineLabel_RemovedPlayerLine_Renumbers`: oyuncunun 1. metrosu silinince 2. metro "1" olur (tanımlı davranış).
  - `Palette_ColorOf_UsesHex`: `"#00A650"` → (0, 0.65, 0.31); geçersiz/null → `LineColor(id)`.
- [ ] **Step 2:** run-tests — Expected: derleme hatası.
- [ ] **Step 3:** Uygula; tüm `Id.Value + 1` etiketleri ve `LineColor(line.Id.Value)` çağrıları `LineLabel.For` / `Palette.ColorOf`'a geçer. `LineChip`'e etiket metni eklenir.
- [ ] **Step 4:** run-tests — Expected: `failed=0` (mevcut panel/çip testleri değişmeden geçer).
- [ ] **Step 5: Commit** `feat: hat adı ve rengi, oyuncu hat numarası`

### Task 4: network.json okuma ve ağı kurma

**Files:** Create `Game/NetworkFile.cs`, `Game/NetworkSeeder.cs`; Modify `Game/CityPackage.cs` (`LoadNetwork`); Test `Simulation.Tests/NetworkSeederTests.cs`.

**Interfaces — Produces:** `NetworkFile.Parse(string json) -> NetworkData` (class; `Stations`, `Lines`); `CityPackage.LoadNetwork(string cityId) -> NetworkData` (dosya yoksa `FileNotFoundException`);
`NetworkSeeder.Seed(TransitNetwork n, NetworkData data, TerrainMask land) -> SeedReport` (class: `Lines`, `Vehicles`, `Depots`, `Failures: IReadOnlyList<string>`). Bedava: yerel sınırsız `Treasury` ile depo/araç alır, oturumun hazinesine dokunmaz.

- [ ] **Step 1: Testler:**
  - `NetworkFile_Parse_Roundtrip`: örnek JSON (Görev 2 şeması) → 2 istasyon, 1 hat, enumlar doğru.
  - `Seeder_SmallNetwork_LinesRunWithDepots`: sentetik 3 istasyon/2 hat (biri aktarmalı) → her hatta `Service.Running`, `PaidCost == 0`, `Name`/`ColorHex` set, depo hattın ilk durağında.
  - `Seeder_LargeFleet_SecondDepotAndCap`: 120 araç gerektiren hat → 2 depo, araç 90.
  - `Seeder_GeographyFailure_Reported`: suyu geçen Surface metro → `Failures` içinde hat adı, hat eklenmez.
  - `Seeder_InheritedLine_RemoveRefundsZero`: `Construction.RemoveLine` → 0, bütçe aynı, araçlar depoda boşta.
  - `Seeder_RealCities_AllLinesValid` (istanbul/ankara/izmir paketleri; yoksa Ignore): `Failures` boş; zorunlu adlar var; her hatta araç > 0. Hat/araç/depo sayısını `TestContext.WriteLine` ile yaz.
- [ ] **Step 2:** run-tests — Expected: derleme hatası.
- [ ] **Step 3:** Uygula (Global Constraints'teki araç/depo kuralları; geografi `GeographyRules.Check(mode, elev, stopPositions, land) != None` → Failures).
- [ ] **Step 4:** run-tests — Expected: `failed=0`. Gerçek şehir testi kırmızıysa düzeltme listesini (Görev 2 toml) düzelt, `network` komutunu yeniden çalıştır; ledger'a yaz.
- [ ] **Step 5: Commit** `feat(game): bugünkü ağı yükleme`

### Task 5: Mod seçimi, 70 milyar, ekonomi ve duman

**Files:** Modify `Game/GameSettings.cs` (`StartMode`, `LaunchRequest.Mode`), `Simulation/Treasury.cs`, `Presentation/GameSession.cs:49-62`, `Presentation/GameBootstrap.cs` (`-mode today`; play dumanı Today'de mevcut ağı doğrular), `Game/SmokeTest.cs` (`RunToday(string cityId)`), `UI/MainMenu.uxml`, `UI/MenuViews.cs`, `UI/MenuUi.cs`, `UI/Menu.uss`, `UI/UiSmokeTest.cs`, `Localization/strings.csv`, `tools/build-windows.ps1`; Test `Simulation.Tests/EconomyTests.cs`, `Presentation.Tests/GameSessionTests.cs`, `Presentation.Tests/MenuViewsTests.cs`.

**Interfaces — Produces:** `enum StartMode { Empty, Today }`; `LaunchRequest.Mode` (varsayılan `Today`); `GameSession.Create(string cityId, StartMode mode = StartMode.Empty)`; `Treasury.TodayStartingBalance`; `SmokeTest.RunToday(string cityId) -> (YearReport report, long minBalance)`.
Menü: şehir listesinin altında `menu-mode-today` / `menu-mode-empty` düğmeleri (seçili olan `btn--active`), metinler `menu.mode_today` "Bugünkü ağ"/"Today's network", `menu.mode_empty` "Boş şehir"/"Empty city".

- [ ] **Step 1: Testler:**
  - `StartingBalance_Today_SeventyBillion` (CostTests): `TodayStartingBalance == 70_000_000_000`.
  - `Session_Today_LoadsNetworkAndBudget` / `Session_Empty_Unchanged` (GameSessionTests): Today → `Network.Lines.Count > 0`, bütçe 70 milyar; Empty → ağ boş, 50 milyar.
  - `MenuViews_ModeButtons_Select`: varsayılan Today aktif; Empty'ye basınca `Mode == Empty`, sınıflar değişir.
  - `Economy_Today_FirstYearNeverNegative` (her şehir, paket yoksa Ignore): `RunToday` → `report.AverageDailyRiders > 0`, `minBalance >= 0`; gelir/gider/yolcu yazdırılır.
- [ ] **Step 2:** run-tests — Expected: derleme hatası.
- [ ] **Step 3:** Uygula. `build-windows.ps1` duman listesine `@('play','istanbul','today')`, `ankara`, `izmir` eklenir; Today play dumanı hat çizmeden ağı yükler, birkaç gün ilerletir, `riders>0` ve `lines=N` yazar, `PERON_SMOKE_OK` basar.
- [ ] **Step 4:** run-tests — Expected: `failed=0`. Ekonomi testi kırmızıysa ilk önce araç varsayılan sıklıklarını (Global Constraints tablosu) ayarla; fiyatlara dokunma; ledger'a yaz.
- [ ] **Step 5:** build-windows — Expected: 12/12 `ok=True`, UI `missing=0` (tr, en). `Logs/shots/play-istanbul-today.png` gerçek adlı çipleri gösterir.
- [ ] **Step 6: Commit** `feat: bugünkü ağ modu, 70 milyar başlangıç`
