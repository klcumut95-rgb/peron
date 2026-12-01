# Üçüncü taraf veri lisansları

Oyunun şehir paketleri (`Assets/StreamingAssets/Cities/*`) aşağıdaki açık verilerden üretilir.
Atıf metinleri her paketin `city.json` → `attribution` alanında da bulunur ve oyunun **Krediler**
ekranında ve harita köşesinde gösterilmelidir.

## OpenStreetMap — ODbL 1.0

- Kaynak: Geofabrik Türkiye çıktısı (`turkey-latest.osm.pbf`), https://download.geofabrik.de/
- Kullanılan katmanlar: kıyı çizgisi, su alanları, parklar, ilçe sınırları (admin_level 6), ana yollar,
  ilgi noktaları ve ticari/sanayi arazi kullanımı.
- Atıf: **© OpenStreetMap katkıda bulunanlar** — https://www.openstreetmap.org/copyright
- Paketler OSM'den türetilmiş bir veritabanıdır (ODbL "Derived Database"). Paket dosyaları
  (`geometry.json`, `grid.bin`) talep edildiğinde aynı lisansla paylaşılabilmelidir; oyunun kendisi
  ("Produced Work") yalnızca atıf yükümlülüğü taşır.

## GHSL nüfus ızgarası — CC BY 4.0

- Veri seti: GHS-POP R2023A, E2025 tahmini, 3 açı saniyesi (`GHS_POP_E2025_GLOBE_R2023A_4326_3ss`)
- Kaynak: European Commission, Joint Research Centre — https://human-settlement.emergency.copernicus.eu/
- Atıf: **GHSL GHS-POP R2023A, © European Union, CC BY 4.0**
- Değişiklik: oyunun 250 m'lik ızgarasına yeniden örneklendi; cazibe ızgarası türetilirken taban terim
  olarak kullanıldı.
- Atıf yükümlülüğü: Schiavina M., Freire S., Carioli A., MacManus K. (2023): GHS-POP R2023A — GHS
  population grid multitemporal (1975-2030). European Commission, Joint Research Centre (JRC).

## Inter yazı tipi — SIL Open Font License 1.1

- Sürüm 4.1, https://github.com/rsms/inter (© 2016 The Inter Project Authors)
- Dosyalar: `Assets/Peron/UI/Fonts/Inter-{Regular,SemiBold,Bold}.ttf`, lisans metni yanındaki `OFL.txt`.
- Ticari oyunda gömülü kullanım serbesttir; font tek başına satılamaz. Krediler ekranında anılır.

## Oyun sesleri ve müzik — özgün (Peron)

- Bütün efektler, ortam sesleri ve müzik çalışma anında kodla sentezlenir (`Assets/Peron/Game/Audio/Synth.cs`).
- Örnek, kayıt, ses paketi ya da yapay zekâ ile üretilmiş ses dosyası kullanılmaz; üçüncü taraf lisansı yoktur.
