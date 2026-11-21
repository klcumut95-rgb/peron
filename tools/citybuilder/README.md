# citybuilder

OpenStreetMap (Geofabrik Türkiye dosyası) ve GHSL nüfus ızgarasından Peron şehir paketi üretir.

```powershell
tools/build-city.ps1 -City istanbul      # ya da ankara, izmir — venv kurar, indirir, üretir, doğrular
cd tools/citybuilder; .venv/Scripts/python -m pytest -q   # testler
cd tools/citybuilder; .venv/Scripts/python -m citybuilder network istanbul   # yalnız network.json
```

Çıktı: `Assets/StreamingAssets/Cities/<id>/{city.json, grid.bin, geometry.json, world.bin, network.json}`.
Ham veri `data/raw/`, ara veri `data/work/` (git'e girmez). Lisanslar: `docs/lisanslar.md`.

Yeni şehir: `cities/<id>.toml` ekleyin (bbox, kutuyu kapsayan GHSL parçası, `[validate]` kuralları,
`[network]` düzeltme listeleri: anahtar hat ref'i, ref'siz rotalarda ilişki adı; `exclude_refs` adsız rota
için `"rel:<osm ilişki id>"` da alır). Hatlar oyunun coğrafya kurallarını (GeographyRules) geçmeli;
`NetworkSeederTests.Seeder_RealCities_AllLinesValid` bunu denetler.
GHSL parçaları 10° değil ~0,9° kaymış sınırlara sahiptir (ör. R5 = 39,1°–49,1° K); yanlış parça seçilirse
üretim "kapsamıyor" hatasıyla durur. Doğrulama noktalarını haritada kesit alarak kontrol edin.
