# citybuilder

OpenStreetMap (Geofabrik Türkiye dosyası) ve GHSL nüfus ızgarasından Peron şehir paketi üretir.

```powershell
tools/build-city.ps1 -City istanbul      # ya da ankara, izmir — venv kurar, indirir, üretir, doğrular
cd tools/citybuilder; .venv/Scripts/python -m pytest -q   # testler
```

Çıktı: `Assets/StreamingAssets/Cities/<id>/{city.json, grid.bin, geometry.json}`.
Ham veri `data/raw/`, ara veri `data/work/` (git'e girmez). Lisanslar: `docs/lisanslar.md`.

Yeni şehir: `cities/<id>.toml` ekleyin (bbox, kutuyu kapsayan GHSL parçası, `[validate]` kuralları).
GHSL parçaları 10° değil ~0,9° kaymış sınırlara sahiptir (ör. R5 = 39,1°–49,1° K); yanlış parça seçilirse
üretim "kapsamıyor" hatasıyla durur. Doğrulama noktalarını haritada kesit alarak kontrol edin.
