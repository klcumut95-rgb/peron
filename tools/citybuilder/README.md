# citybuilder

OpenStreetMap (Geofabrik Türkiye dosyası) ve GHSL nüfus ızgarasından Peron şehir paketi üretir.

```powershell
tools/build-city.ps1 -City istanbul      # venv kurar, indirir, üretir, doğrular
cd tools/citybuilder; .venv/Scripts/python -m pytest -q   # testler
```

Çıktı: `Assets/StreamingAssets/Cities/<id>/{city.json, grid.bin, geometry.json}`.
Ham veri `data/raw/`, ara veri `data/work/` (git'e girmez). Lisanslar: `docs/lisanslar.md`.
