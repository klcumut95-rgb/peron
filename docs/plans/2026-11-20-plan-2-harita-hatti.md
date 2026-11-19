# Plan 2 — Harita Hattı (OSM + GHSL → Şehir Paketi)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Gerçek İstanbul verisinden (OpenStreetMap + GHSL nüfus ızgarası) oyunun okuyacağı bir şehir
paketi üreten, testli ve tekrarlanabilir bir Python aracı; paketin Unity tarafında okunması.

**Architecture:** `tools/citybuilder/` altında bir Python paketi: indir → OSM'den ayıkla (pyosmium) →
yerel metrik projeksiyon → kıyı çizgisinden kara poligonu → sadeleştir/kırp → nüfus ve cazibe ızgarası →
paket yaz → doğrula. Çıktı `Assets/StreamingAssets/Cities/istanbul/` altına gider. C# tarafında
`Peron.Simulation.GridFile` ikili ızgara dosyasını `CityGrid`'e okur.

**Tech Stack:** Python 3.12, pyosmium 4.3.2, shapely 2.2.0, pyproj 3.8.0, rasterio 1.5.2, numpy 2.5.5,
pytest; Unity 6000.6.10f1 (C# 9) EditMode testleri.

**Spec:** `docs/specs/2026-11-19-metro-oyunu-tasarim.md` (Bölüm 3 "Harita verisi", 5.3, 5.5, 8 "Harita hattı")

## Global Constraints

- Harita verisi: OpenStreetMap (ODbL) — oyun içi ve krediler ekranında atıf zorunlu; atıf metni `city.json` → `attribution` ve `docs/lisanslar.md`'de.
- Nüfus: GHSL `GHS_POP_E2025_GLOBE_R2023A_4326_3ss` (CC BY 4.0, © European Union) — atıf aynı yerlerde.
- Ham ve ara veri (`data/raw/`, `data/work/`) git'e girmez; yalnızca üretilen şehir paketi girer.
- Her şey deterministik: aynı ham veri + aynı config → bayt bayt aynı paket (sıralı çıktılar, sabit yuvarlama).
- Hücre boyu **250 m** (Plan 1 `CityGrid`). Koordinatlar metre, şehir sınır kutusunun güneybatı köşesi (0,0).
- Simülasyon assembly'si (`Peron.Simulation`) UnityEngine'e referans vermez (Plan 1 kuralı).
- C# 9 / .NET Standard 2.1 (record struct, PriorityQueue, IReadOnlySet yok).
- Python betikleri `-I` ile değil, kendi venv'inden çalışır: `tools/citybuilder/.venv` (gitignore'da).
- Commit mesajları Plan 1'deki biçimde, `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` ile biter.

## Review Focus

1. **Boğaz ve adalar:** kara/su ayrımı yanlışsa oyun anlamsızlaşır — Boğaz'daki bir nokta su, Büyükada kara olmalı → Task 7 `validate` kontrolleri + Task 2 ada testi.
2. **Kıyı çizgisinin kutu sınırında kesilmesi:** sınırı birden çok kez kesen kıyı parçaları yanlış yüz sınıflandırmasına yol açabilir → Task 2 `test_coast_crossing_box_twice`.
3. **Nüfus kaybı/çift sayım:** yeniden örneklemede toplam nüfus korunmalı (±%0,5) → Task 4 `test_total_population_preserved`.
4. **Bozuk/eski paket dosyası:** yanlış sihirli sayı, sürüm veya boyut → anlaşılır hata, çökme değil → Task 6 C# `Read_BadMagic_Throws`, `Read_Truncated_Throws`.
5. **Türkçe karakterli ilçe adları:** UTF-8 bozulmadan (ör. "Üsküdar", "Şile") pakete ve C#'a ulaşmalı → Task 6 `test_district_names_utf8` + Task 7 validate.

---

## Dosya Yapısı

```
tools/citybuilder/
  pyproject.toml  requirements.txt  README.md
  cities/istanbul.toml           # sınır kutusu, kaynak URL'ler, sadeleştirme toleransları
  citybuilder/
    __init__.py  __main__.py     # CLI: python -m citybuilder build|validate <şehir>
    config.py                    # CityConfig (toml okur)
    projection.py                # LocalProjection: WGS84 <-> yerel metre
    land.py                      # kıyı çizgisinden kara poligonu
    osm_extract.py               # pyosmium ile ayıklama
    population.py                # GHSL -> hücre nüfusu
    attraction.py                # POI/arazi kullanımı -> hücre cazibesi
    package.py                   # grid.bin, city.json, geometry.json yazıcıları
    download.py                  # ham veriyi indirir (önbellekli)
    validate.py                  # gerçek veri üzerinde mantık kontrolleri
    build.py                     # uçtan uca boru hattı
  tests/                         # pytest
tools/build-city.ps1             # venv kurar (yoksa) ve şehri üretir
data/raw/  data/work/            # gitignore
Assets/StreamingAssets/Cities/istanbul/{city.json,grid.bin,geometry.json}
Assets/Peron/Simulation/GridFile.cs
Assets/Peron/Simulation.Tests/GridFileTests.cs, CityPackageTests.cs, Fixtures/tiny.grid.bin
docs/lisanslar.md
```

---

### Task 1: Python projesi, config ve yerel projeksiyon

**Files:**
- Create: `tools/citybuilder/pyproject.toml`, `requirements.txt`, `README.md`, `cities/istanbul.toml`, `citybuilder/__init__.py`, `config.py`, `projection.py`, `tests/test_projection.py`, `tests/test_config.py`, `tools/build-city.ps1`
- Modify: `.gitignore` (`/data/`, `tools/citybuilder/.venv/`, `__pycache__/`, `.pytest_cache/`)

**Interfaces:**
- Produces: `requirements.txt` sabit: `osmium==4.3.2`, `shapely==2.2.0`, `pyproj==3.8.0`, `rasterio==1.5.2`, `numpy==2.5.5`, `pytest>=8`.
- Produces: `cities/istanbul.toml`:
  ```toml
  id = "istanbul"
  name_tr = "İstanbul"
  name_en = "Istanbul"
  bbox = [28.50, 40.83, 29.45, 41.28]      # min_lon, min_lat, max_lon, max_lat (WGS84)
  cell_size_m = 250
  osm_url = "https://download.geofabrik.de/europe/turkey-latest.osm.pbf"
  ghsl_url = "https://jeodpp.jrc.ec.europa.eu/ftp/jrc-opendata/GHSL/GHS_POP_GLOBE_R2023A/GHS_POP_E2025_GLOBE_R2023A_4326_3ss/V1-0/tiles/GHS_POP_E2025_GLOBE_R2023A_4326_3ss_V1_0_R5_C21.zip"
  simplify_m = { coast = 10, water = 15, park = 20, district = 30, road = 15 }
  road_classes = ["motorway", "trunk", "primary", "secondary"]
  ```
- Produces: `config.load(city_id: str) -> CityConfig` (frozen dataclass, alanlar toml ile aynı adlarla; `bbox: tuple[float,float,float,float]`). Bilinmeyen şehir → `FileNotFoundError`; min ≥ max olan bbox → `ValueError`.
- Produces: `class LocalProjection(bbox)`: kutu merkezinde Transverse Mercator (`+proj=tmerc +lat_0=<orta> +lon_0=<orta> +k=1 +x_0=0 +y_0=0 +datum=WGS84 +units=m`), ardından kutunun projekte güneybatı köşesi (0,0) olacak şekilde kaydırma. Metodlar: `to_local(lon, lat) -> (x, y)` (numpy dizileri de kabul eder), `to_wgs84(x, y)`, `proj_string -> str`, `width_m`, `height_m` (kutunun 4 köşesinin projekte zarfı). `grid_size(cell) -> (w, h)` = `ceil(width_m / cell), ceil(height_m / cell)`.
- Produces: `tools/build-city.ps1 [-City istanbul]` — `.venv` yoksa `python -m venv` + `pip install -r requirements.txt`; sonra `.venv\Scripts\python -m citybuilder build <city>` ve `validate <city>`.

- [ ] **Step 1: Başarısız testleri yaz:**
  `test_roundtrip_under_1mm` (kutu içindeki 100 rastgele nokta → yerel → WGS84, fark < 1e-8°);
  `test_southwest_corner_is_origin` (`to_local(28.50, 40.83)` ≈ (0, y≥0) ve tüm köşeler x,y ≥ -1e-6);
  `test_distance_matches_geodesic` (Sirkeci (28.9770, 41.0150) – Kadıköy iskelesi (29.0230, 40.9920) yerel öklid mesafesi pyproj `Geod(ellps="WGS84")` mesafesinden < %0,1 farklı);
  `test_istanbul_grid_size` (`grid_size(250)` → w 320–330, h 198–204);
  `test_load_istanbul_config`, `test_bad_bbox_raises`.
- [ ] **Step 2:** venv'i kur, `pytest tools/citybuilder/tests -q` → başarısız (modül yok).
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** `pytest` → geçti.
- [ ] **Step 5:** Commit: `feat(citybuilder): proje iskeleti, config ve yerel projeksiyon`

### Task 2: Kıyı çizgisinden kara poligonu

**Files:**
- Create: `citybuilder/land.py`, `tests/test_land.py`

**Interfaces:**
- Produces: `build_land(coast_lines: list[LineString], box: Polygon) -> MultiPolygon` — girdiler yerel metrede. OSM kuralı: kıyı çizgisinde kara **solda**, su sağda.
  Algoritma (sabitler modülde):
  ```
  1. lines = linemerge(coast_lines); kapalı halkalar (adalar) ayrı tutulur
  2. açık çizgileri kutuyla kes (intersection); kutu sınırıyla birlikte noded union → polygonize → yüzler
  3. her yüz için: yüzün içindeki temsil noktasına en yakın kıyı segmentini bul; noktanın o segmentin
     soluna (çapraz çarpım > 0) düşüyorsa yüz KARA
  4. kapalı halkalar: saat yönünün tersi (CCW) halka = ada → Polygon(halka) ∩ kutu karaya eklenir;
     CW halka = kara içi su (göl kıyısı olarak işaretlenmişse) → karadan çıkarılır
  5. hiç AÇIK kıyı çizgisi yoksa: halka da yoksa tüm kutu kara; yalnız halkalar varsa kutunun
     geri kalanı su, CCW halkalar kara (açık deniz + adalar)
  6. sonuç: unary_union, geçerli (make_valid), alanı < 1 m² parçalar atılır
  ```
- Kararsız durum: yüze en yakın segment yüzün sınırında değilse (mesafe > 1 m) komşu yüzün etiketini devral (BFS ile kenar komşuluğundan).

- [ ] **Step 1: Başarısız testleri yaz** (sentetik, 1000×1000 kutu):
  `test_straight_coast_land_on_left` (çizgi (0,500)→(1000,500): kara üst yarı → alan 500_000 ±1, (500,750) karada, (500,250) suda);
  `test_reversed_coast_flips_side` (aynı çizgi ters yön → kara alt yarı);
  `test_island_ring_ccw_is_land` (yalnız CCW kare halka (400,400)-(600,600), açık kıyı yok → kara = ada, alan 40_000);
  `test_island_beside_open_coast` (düz kıyı (0,500)→(1000,500) + su tarafında CCW halka (400,100)-(600,300) → kara alanı 500_000 + 40_000);
  `test_coast_crossing_box_twice` (Boğaz benzeri: iki ayrı kıyı çizgisi, aralarında 100 m su kanalı, kara iki yanda → iki kara parçası, kanal ortası su);
  `test_no_coast_all_land` (boş liste → alan 1_000_000);
  `test_result_is_valid` (tüm testlerde `is_valid`).
- [ ] **Step 2:** `pytest tests/test_land.py` → başarısız.
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat(citybuilder): kıyı çizgisinden kara poligonu`

### Task 3: OSM ayıklama (pyosmium)

**Files:**
- Create: `citybuilder/osm_extract.py`, `tests/test_osm_extract.py`, `tests/fixtures/mini.osm` (elle yazılmış küçük OSM XML)

**Interfaces:**
- Produces: `@dataclass OsmLayers: coast: list[LineString]; water: list[Polygon]; parks: list[Polygon]; districts: list[tuple[str, MultiPolygon]]; roads: list[tuple[str, LineString]]; pois: list[tuple[str, Point]]; landuse: list[tuple[str, Polygon]]` — hepsi WGS84 (lon, lat).
- Produces: `extract(pbf_path: Path, bbox) -> OsmLayers` — `osmium.FileProcessor(...).with_locations().with_areas()`; yalnızca bbox ile kesişen nesneler.
  Seçim kuralları:
  - coast: `natural=coastline` yolları
  - water: alanlar `natural=water`, `waterway=riverbank`, `landuse=reservoir`
  - parks: alanlar `leisure=park|garden|nature_reserve`, `landuse=forest|grass|recreation_ground`, `natural=wood`
  - districts: `boundary=administrative` + `admin_level=6` alanları; ad `name` (yoksa atla)
  - roads: yollar `highway ∈ config.road_classes` (+ `_link` sürümleri aynı sınıfa), sınıf = `_link` atılmış değer
  - pois: düğümler ve alan merkezleri, tür anahtarı `attraction.WEIGHTS`'teki eşleşmeyle (`shop=mall` → "mall", `amenity=university` → "university" ...); eşleşmeyen atlanır
  - landuse: alanlar `landuse=commercial|retail|industrial|office`
- Çıktılar deterministik sıralı (OSM id'ye göre).

- [ ] **Step 1: Başarısız testleri yaz** (`mini.osm`: 1 kıyı yolu, 1 göl alanı, 1 park, "Üsküdar" adlı admin_level=6 multipolygon ilişkisi, 1 primary + 1 primary_link + 1 residential yol, 1 `shop=mall` düğümü, 1 `amenity=cafe` düğümü, 1 bbox dışı park):
  `test_coast_extracted`, `test_district_name_and_area` (ad "Üsküdar", alan > 0),
  `test_roads_filtered_and_links_folded` (2 yol, ikisi de "primary"; residential yok),
  `test_pois_typed` ({"mall", "cafe"}), `test_outside_bbox_dropped`, `test_output_sorted_deterministic` (iki çalıştırma eşit).
- [ ] **Step 2:** Başarısız.
- [ ] **Step 3:** Yaz.
- [ ] **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat(citybuilder): OSM katmanlarını ayıkla`

### Task 4: Nüfus ızgarası (GHSL)

**Files:**
- Create: `citybuilder/population.py`, `tests/test_population.py`

**Interfaces:**
- Consumes: `LocalProjection`.
- Produces: `rasterize_population(tif_path: Path, proj: LocalProjection, cell: float, w: int, h: int) -> np.ndarray` (float64, şekil (h, w), satır 0 = güney). Yöntem: rasterio ile bbox penceresini (+1 piksel pay) oku; nodata ve negatifleri 0 say; her pikselin merkezini `to_local` ile projekte et; `ix = floor(x/cell)`, `iy = floor(y/cell)`; ızgara içindekileri `np.add.at` ile topla. (Piksel ≈ 70×90 m < 250 m hücre, merkez ataması yeterli.)

- [ ] **Step 1: Başarısız testleri yaz** (rasterio ile `tmp_path`'e küçük sentetik GeoTIFF: 0.01° kutu, 3″ piksel, bilinen değerler, bir nodata pikseli):
  `test_total_population_preserved` (ızgara toplamı = kutu içindeki piksel toplamı, göreli fark < 0,005);
  `test_nodata_ignored`; `test_row0_is_south` (yalnız en güney piksel satırı dolu → yalnız `grid[0]` > 0);
  `test_shape` (h, w).
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat(citybuilder): GHSL nüfusunu ızgaraya aktar`

### Task 5: Cazibe ızgarası

**Files:**
- Create: `citybuilder/attraction.py`, `tests/test_attraction.py`

**Interfaces:**
- Produces: `WEIGHTS: dict[str, tuple[str, str, float]]` — tür → (OSM anahtarı, değeri, ağırlık). İlk değerler (Claude'un kararı, oyun testinde ayarlanır):
  `mall (shop=mall) 80`, `university (amenity=university) 60`, `hospital (amenity=hospital) 40`,
  `office (office=*) 15`, `school (amenity=school) 10`, `attraction (tourism=attraction) 15`,
  `museum (tourism=museum) 15`, `marketplace (amenity=marketplace) 10`, `supermarket (shop=supermarket) 5`,
  `shop (shop=*) 2`, `restaurant (amenity=restaurant) 2`, `cafe (amenity=cafe) 1`.
  Özel değerler genel `*`'dan önce eşleşir.
- Produces: `LANDUSE_WEIGHT_PER_HA = {"commercial": 20, "retail": 20, "office": 30, "industrial": 8}`.
- Produces: `attraction_grid(pois, landuse, proj, cell, w, h, population: np.ndarray) -> np.ndarray` — POI ağırlıkları hücreye; arazi kullanımı alanı (ha) × ağırlık, poligonun hücrelerle kesişim oranında dağıtılır; ardından `+ 0.2 * population / population.mean()` (konut bölgeleri de küçük çekim yapar; nüfus sıfırsa terim 0); son olarak **toplam cazibe = toplam nüfus** olacak şekilde ölçekle (talep modelinin ölçeği Plan 1'deki gibi kalsın). Toplam ham cazibe 0 ise sıfır dizi.

- [ ] **Step 1: Başarısız testleri yaz:**
  `test_mall_outweighs_cafe`, `test_specific_before_wildcard` (`shop=mall` → mall, `shop=bakery` → shop),
  `test_landuse_split_by_overlap` (iki hücreye yarı yarıya taşan 2 ha ticari alan → iki hücre eşit),
  `test_sum_equals_population_sum`, `test_all_zero_inputs_zero_output` (NaN yok).
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti.
- [ ] **Step 5:** Commit: `feat(citybuilder): cazibe ızgarası`

### Task 6: Paket biçimi (Python yazıcı + C# okuyucu)

**Files:**
- Create: `citybuilder/package.py`, `tests/test_package.py`
- Create: `Assets/Peron/Simulation/GridFile.cs`, `Assets/Peron/Simulation.Tests/GridFileTests.cs`, `Assets/Peron/Simulation.Tests/Fixtures/tiny.grid.bin` (Python yazıcının ürettiği)

**Interfaces:**
- **grid.bin (sürüm 1, little-endian):** `byte[4] magic = "PRNG"`, `int32 version = 1`, `int32 width`, `int32 height`, `float32 cellSize`, sonra `float32 population[width*height]`, `float32 attraction[width*height]`; indeks `y*width + x`, y=0 güney (Plan 1 `CityGrid.Index` ile aynı).
- **city.json (UTF-8, LF, anahtarlar sıralı, 2 boşluk girinti):**
  `{ "schema": 1, "id", "name": {"tr","en"}, "bbox_wgs84": [..4], "projection": "<proj string>", "origin_wgs84": [lon, lat], "cell_size_m", "width", "height", "total_population", "attribution": ["© OpenStreetMap katkıda bulunanlar (ODbL)", "GHSL GHS-POP R2023A, © European Union, CC BY 4.0"], "source_dates": {"osm": "<pbf tarihi>", "ghsl": "E2025 R2023A"} }`
- **geometry.json (UTF-8):** `{ "schema": 1, "land": [poly...], "water": [poly...], "parks": [poly...], "districts": [{"name": str, "polygons": [poly...]}], "roads": [{"class": str, "points": [[x,y],...]}] }`; `poly` = `[[dış halka [[x,y],...]], [iç halka...], ...]`; koordinatlar metre, 1 ondalık; diziler deterministik sıralı (districts ada göre, roads sınıf sonra ilk noktaya göre).
- Produces (Python): `write_grid(path, pop, attr, cell)`, `write_city_json(path, cfg, proj, w, h, total_pop, osm_date)`, `write_geometry(path, layers_local)`, `read_grid(path) -> (pop, attr, cell)` (test ve validate için).
- Produces (C#): `public static class GridFile { const string Magic = "PRNG"; const int Version = 1; static CityGrid Read(System.IO.Stream s); static void Write(System.IO.Stream s, CityGrid g); }` — hatalı magic/sürüm/negatif boyut/eksik veri → `System.IO.InvalidDataException` (anlaşılır mesajla). float32 → `CityGrid.Population/Attraction` (double).

- [ ] **Step 1: Python başarısız testleri yaz:**
  `test_grid_roundtrip` (3×2 bilinen değerler), `test_grid_header_bytes` (ilk 4 bayt `b"PRNG"`, sonraki int32 1),
  `test_city_json_deterministic` (iki yazım bayt bayt eşit), `test_district_names_utf8` ("Üsküdar", "Şile" dosyada UTF-8 olarak, `\u` kaçışı yok),
  `test_geometry_coordinates_rounded`.
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** Geçti. `tiny.grid.bin`'i üret: 3×2, cell 250, pop `[1,2,3,4,5,6]`, attr `[6,5,4,3,2,1]`.
- [ ] **Step 5: C# başarısız testleri yaz:**
  `Read_TinyFixture_MatchesPythonWriter` (Fixtures/tiny.grid.bin: Width 3, Height 2, CellSize 250, Population[g.Index(2,1)] == 6, Attraction[g.Index(0,0)] == 6);
  `WriteRead_Roundtrip`; `Read_BadMagic_Throws`; `Read_WrongVersion_Throws`; `Read_Truncated_Throws` (son 4 bayt kesik).
  Fixture yolu test içinde `Path.Combine(Application.dataPath, "Peron/Simulation.Tests/Fixtures/tiny.grid.bin")`.
- [ ] **Step 6:** `tools/run-tests.ps1` → derleme hatası (GridFile yok). **Step 7:** `GridFile`'ı yaz. **Step 8:** Geçti.
- [ ] **Step 9:** Commit: `feat: şehir paketi biçimi (Python yazıcı, C# okuyucu)`

### Task 7: İndirme, uçtan uca İstanbul üretimi ve doğrulama

**Files:**
- Create: `citybuilder/download.py`, `citybuilder/build.py`, `citybuilder/validate.py`, `citybuilder/__main__.py`, `tests/test_validate.py`, `docs/lisanslar.md`
- Create (üretilen): `Assets/StreamingAssets/Cities/istanbul/{city.json,grid.bin,geometry.json}`

**Interfaces:**
- Produces: `download.fetch(url, dest_dir) -> Path` — dosya varsa ve boyutu sunucudaki `Content-Length` ile eşitse atla; `.part` dosyasına indir, bitince yeniden adlandır; GHSL zip'i açıp `.tif`'i döndür. `User-Agent: PeronCityBuilder/0.1`.
- Produces: `build.build_city(city_id) -> Path` — Task 1–6 adımlarını sırayla çalıştırır, katman başına sadeleştirme (`simplify_m`, `preserve_topology=True`), kutuya kırpma, yolları kara ile sınırlamaz (köprüler).
- Produces: `validate.check(package_dir) -> list[str]` (boş liste = geçti). Kontroller:
  - toplam nüfus 10M–18M; NaN/negatif yok; cazibe toplamı = nüfus toplamı (±%0,1)
  - kara oranı (kara alanı / kutu alanı) 0,40–0,85
  - nokta testleri: Boğaz (29.056, 41.085) **su**; Marmara (28.95, 40.90) **su**; Kadıköy (29.03, 40.99) **kara**; Büyükada (29.12, 40.86) **kara**; Fatih (28.95, 41.015) **kara**
  - ilçe sayısı ≥ 25 ve şu adlar var: Kadıköy, Beşiktaş, Fatih, Üsküdar, Şişli, Bakırköy
  - en yoğun hücre karada; boyutlar: `geometry.json` ≤ 8 MB, `grid.bin` = 20 + 8·w·h bayt
- CLI: `python -m citybuilder build istanbul` → `validate` otomatik çalışır; hata varsa çıkış kodu 1 ve listeyi yazar.

- [ ] **Step 1: Başarısız `test_validate.py` yaz** (sentetik paket: tam doğru bir paket → `[]`; nüfusu 5M olan paket → nüfus hatası içerir; Boğaz noktası kara olan paket → "Boğaz" hatası).
- [ ] **Step 2:** Başarısız. **Step 3:** `validate.py`, `download.py`, `build.py`, `__main__.py`'yi yaz. **Step 4:** pytest → geçti.
- [ ] **Step 5:** `tools/build-city.ps1 -City istanbul` → indirir (~654 MB + ~124 MB), üretir, doğrular. Beklenen: `VALIDATE OK`, çıkış 0. Başarısızsa nedeni bul (systematic-debugging), eşikleri gevşetme — veriyi veya algoritmayı düzelt.
- [ ] **Step 6:** `docs/lisanslar.md`: OSM (ODbL, atıf metni, https://www.openstreetmap.org/copyright), GHSL (CC BY 4.0, atıf, değişiklik notu: "250 m ızgaraya yeniden örneklendi").
- [ ] **Step 7:** Commit: `feat: İstanbul şehir paketi ve uçtan uca üretim`

### Task 8: Paketin Unity'de okunması

**Files:**
- Create: `Assets/Peron/Simulation.Tests/CityPackageTests.cs`
- Modify: `Assets/Peron/Game/SmokeTest.cs` (yeni `RunCity(string gridPath)`), `Assets/Peron/Game/Boot.cs` (`-smoketest istanbul`)

**Interfaces:**
- Consumes: `GridFile.Read`, `SimulationState`, `Construction`.
- Produces: `SmokeTest.RunCity(string gridPath) -> YearReport` — gerçek ızgarayı okur; ızgara merkezinin 3 km batısı ve 3 km doğusuna iki durak koyup aralarında tek yer altı metro hattı (sefer aralığı 4 dk, `TransitNetwork.MinHeadwayMinutes`'i sağlayan en az araç) kurar, 365 gün çalıştırır. (Merkez Boğaz'a düşebilir; durakların karada olması bu testte gerekmez.)
- `Boot`: `-smoketest istanbul` → `Path.Combine(Application.streamingAssetsPath, "Cities/istanbul/grid.bin")` ile `RunCity`; yalnız `-smoketest` → eski davranış.

- [ ] **Step 1: Başarısız testleri yaz:**
  `IstanbulGrid_LoadsWithPlausiblePopulation` (`Assets/StreamingAssets/Cities/istanbul/grid.bin`: genişlik 320–330, yükseklik 198–204, toplam nüfus 10M–18M);
  `IstanbulSmoke_ProducesRiders` (`RunCity(...).AverageDailyRiders > 0`).
- [ ] **Step 2:** Başarısız. **Step 3:** Yaz. **Step 4:** `tools/run-tests.ps1` → hepsi geçti.
- [ ] **Step 5:** `tools/build-windows.ps1`'i `-smoketest istanbul` ile de çalıştıracak şekilde genişlet (iki duman testi sırayla) → ikisi de `PERON_SMOKE_OK`.
- [ ] **Step 6:** Commit: `feat: İstanbul paketi Unity'de okunuyor`
