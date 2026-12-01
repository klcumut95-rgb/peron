# Gece/gündüz — Tasarım (Plan 13)

## Niyet
Ana tasarım §6: "Gece/gündüz: gün döngüsünde ışık değişimi, gece şehir ve tren ışıkları." Kararlar Claude'un
("kararları sen ver").

## Kararlar
- **Döngü = bir oyun günü.** Gün sayacıyla anlamca tutarlı olsun diye her oyun günü bir sabah–akşam–gece geçer.
  Gece günün %25'i (oyuncu çoğunlukla aydınlık haritada çalışır); şafak ve alacakaranlık %10'ar.
  1×'te gün 60 sn, gece ~15 sn; 4×'te gece ~4 sn. Hızlı akış rahatsız ederse ayarlardan kapatılır.
- **Ayar:** "Gece/gündüz döngüsü: Açık/Kapalı" (varsayılan açık). Kapalıyken öğle ışığında sabit kalır.
- **Duraklatınca** döngü de durur (saat duruyor). Gün kesri `SimulationClock.DayFraction`.
- **Görünüm anahtar kareleri** (`DayCycle.Evaluate(kesir)` saf, Game katmanında):
  öğle (bugünkü ayarlar), akşam (turuncu-pembe güneş, alçak açı), gece (lacivert ortam, güneş %8,
  ay rengi soğuk dolgu), şafak (pembe-altın). Sis ve gökyüzü rengi aynı eğriyle.
- **Gece ışıkları:** bina malzemesine sıcak sarı emisyon (gece miktarıyla, binalar "pencere ışığı" gibi yanar),
  hat tüplerine kendi renklerinde emisyon (bloom ile parlar). Araç/istasyon ayrı ışık kaynağı yok (performans).
- **Ses bağlantısı:** gece miktarı ortam sesinde şehir uğultusunu %30 kısar (şehir sakinleşir).

## Yaklaşımlar
1. **Saf anahtar kare eğrisi + sürücü (seçilen)** — test edilebilir, malzeme ve ışık her karede yazılır.
2. Gerçek zamanlı gökyüzü/atmosfer shader'ı — stil (pastel, düz zemin) ile uyumsuz, pahalı.
3. Önceden pişirilmiş ışık haritaları — çalışma anında üretilen sahnede uygulanamaz.

## Test
EditMode: eğri sürekliliği (0 ve 1 aynı), öğlenin bugünkü değerlere eşitliği, gece aralığı ve süresi,
emisyon gece en yüksek, ayar kapalıyken sabit öğle, DayFraction duraklatmada sabit. Duman: `-smoketest night istanbul`
(gece ekran görüntüsü, NaN yok).
