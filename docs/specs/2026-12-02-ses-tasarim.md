# Ses — Tasarım (Plan 12)

## Niyet
Ana tasarım §7 sesi Claude'a bıraktı; oyunda bugün hiç ses yok. Kullanıcı "kararları sen ver, oyunu bitir" dedi.
Satın alınacak paket olmadığından ve lisans riskini sıfırlamak için **bütün sesler kodla, çalışma anında
sentezlenir** (özgün; `docs/lisanslar.md`'ye "Peron ses sentezi, özgün" diye yazılır).

## Hedefler
- **Mikser:** Master / Müzik / Ortam / Efekt / Arayüz. Ayarlarda dört sürgü (Master, Müzik, Ortam, Efekt+Arayüz
  tek "Efekt" sürgüsü). Değer 0–100 %, dB'ye `20·log10(v)` ile çevrilir (0 → sessiz). PlayerPrefs'te saklanır.
- **Arayüz sesleri:** tık (düğme), pop (durak koyma), swoosh (panel/ekran açılması), ödül (hat açıldı, vaat
  tutuldu, bölüm kapandı), hata (yetersiz para, kilitli). Her biri kısa (40–600 ms), yumuşak zarflı.
- **Ortam:** şehir uğultusu (alçak geçiren gürültü, yakınlaştıkça yükselir) + kıyı dalgası (yavaş genlik
  dalgalanmalı gürültü, kamera yükseldikçe azalır). Döngü, tıklamasız.
- **Müzik:** sakin, ritmik ambient — 4 akorluk döngü (pad + yumuşak arpej + hafif ritim), 72 BPM. **Adaptif**:
  katman sayısı ağ büyüdükçe artar (0 hat: pad; ≥1: +arpej; ≥4: +ritim). Duraklatmada alçak geçiren filtre
  (müzik "uzaklaşır"), yıl raporu/bölüm kartı açıkken müzik −6 dB (ducking).
- **Geçişler:** sahne değişiminde müzik 1 sn içinde söner/gelir.

## Hedef olmayanlar
Konuşma/anons, gerçek enstrüman kaydı, 3B konumlu ses, Ses bus'larının Unity AudioMixer asset'i
(kodla ayarlanan AudioSource ses düzeyi yeterli; mikser mantığı test edilebilir saf C#).

## Yaklaşımlar
1. **Saf C# sentez + ses düzeyi mantığı (seçilen):** `Game/Audio/Synth.cs` örnek dizisi üretir (deterministik,
   test edilebilir); `AudioMix` hesapları; Presentation'da `AudioDirector` AudioClip'leri bir kez üretip çalar.
2. Unity AudioMixer asset'i + kayıtlı dosyalar: dosya ve lisans gerektirir; reddedildi.
3. OnAudioFilterRead ile gerçek zamanlı sentez: CPU ve iş parçacığı riski; müzik için gereksiz (önceden
   üretilmiş döngü yeter); reddedildi.

## Ayrıntılar (Claude'un kararı)
- Örnekleme 44 100 Hz, mono. Müzik döngüsü 4 ölçü × 4 vuruş @72 BPM ≈ 13,3 sn; her katman ayrı clip,
  aynı anda başlatılır (`PlayScheduled`) ve ses düzeyiyle açılır/kapanır (0,8 sn rampa).
- Akorlar (Re dorian, hafif "makam" tadı için 2. derece yarım ton düşük renk notası arpejde): Dm9 – Bbmaj7 – C6 – Am7.
- Tepe sınırı: her clip −3 dBFS'yi aşmaz (test), clip başı/sonu 5 ms yumuşatma (tık yok — test).
- Olay eşleşmesi: `GameInput`/`GameUi` olayları → `Sfx.Click` vb. Toast türünden: hata toast'ı → `Error`.

## Test
EditMode: sentezin tepe ve uç değerleri, döngü uzunluğu, dB dönüşümü, adaptif katman kuralı, ducking/pause
hedef düzeyleri, ayarların saklanması, ayar ekranı sürgüleri tr/en. Duman: `-smoketest audio` — müzik çalıyor,
en az bir efekt çaldı, NaN yok.
