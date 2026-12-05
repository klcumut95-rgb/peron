# Mağaza görselleri

Hepsi oyunun kendi görüntüsünden üretildi: harita ve hatlar oyun motorunda çizildi, logo Inter yazı tipiyle kodla
oluşturuldu. **Üretken yapay zekâ kullanılmadı** (Steamworks İçerik Anketi'nde "hayır").

Yeniden üretmek için:

```powershell
# 1) Kaynak görüntüler (Unity Hub açık olmalı). Bugünkü ağ, gündüz/gece, İstanbul tarihi yarımada + Boğaz.
tools\store-shot.ps1 -Out C:\Dev\Peron\Logs\store\src-wide.png  -X 42000 -Y 21300 -Alt 6000 -Pitch 36 -Yaw 18 -W 3840 -H 2160 -Today
tools\store-shot.ps1 -Out C:\Dev\Peron\Logs\store\src-hero.png  -X 42000 -Y 21300 -Alt 5200 -Pitch 30 -Yaw 18 -W 3840 -H 1240 -Today
tools\store-shot.ps1 -Out C:\Dev\Peron\Logs\store\src-night.png -X 42000 -Y 21300 -Alt 6000 -Pitch 36 -Yaw 18 -Look night -Today
# 2) Oyun içi ekran görüntüleri: tools\build-windows.ps1 (duman testleri Logs\shots'a yazar)
# 3) Birleştir
python tools\steam\store_art.py
```

## Steamworks'te nereye

| Dosya | Steamworks alanı |
|---|---|
| `capsule/header_capsule_920x430.png` | Mağaza Varlıkları › Başlık kapsülü |
| `capsule/small_capsule_462x174.png` | Mağaza Varlıkları › Küçük kapsül |
| `capsule/main_capsule_1232x706.png` (`_en` İngilizce) | Mağaza Varlıkları › Ana kapsül |
| `capsule/vertical_capsule_748x896.png` | Mağaza Varlıkları › Dikey kapsül |
| `capsule/page_background_1438x810.jpg` | Mağaza Varlıkları › Sayfa arka planı (isteğe bağlı) |
| `library/library_capsule_600x900.png` | Kütüphane Varlıkları › Kapsül |
| `library/library_header_920x430.png` | Kütüphane Varlıkları › Başlık |
| `library/library_hero_3840x1240.jpg` | Kütüphane Varlıkları › Hero (yazısız) |
| `library/library_logo_1280x720.png` | Kütüphane Varlıkları › Logo (saydam; sol alta yerleştir) |
| `event/event_cover_800x450.png`, `event/event_header_1920x622.png` | Etkinlikler ve Duyurular (0.9.0 duyurusu) |
| `screenshots/01…09` | Ekran görüntüleri (Türkçe ve varsayılan) |
| `screenshots/en/` | İngilizce mağaza için arayüzlü görüntüler (Türkçe arayüzlüleri bunlarla değiştir) |
| `screenshots/simge/` | Simge yapı yakın çekimleri (isteğe bağlı ek görüntüler) |

Sıra önerisi: 01 (Boğaz, gündüz) → 03 (bugünkü ağ) → 02/04 (gece) → 05 (kariyer) → 08 (depo/filo) → 06/07 (İzmir, Ankara) → 09 (menü).

Henüz yok: fragman. Oyunun 30–60 sn kaydı OBS ile alınabilir (Steam en az bir video önerir, zorunlu değil).
