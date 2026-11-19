# Metro Hattı Kurma Oyunu — Tasarım Belgesi

Tarih: 2026-11-19 · Durum: onaylandı (2026-11-19) · Çalışma adı: **"Peron"** (geçici)

## 1. Niyet ve neden

Gerçek Türk şehirlerinin sadeleştirilmiş, stilize 3D maketi üzerinde oyuncunun raylı sistem ve
toplu taşıma ağı kurduğu, Türkçe, **Steam'de satılacak** özgün bir strateji/yönetim oyunu.
Tür örneği metro.yumo.games (tarayıcı oyunu); bizim farkımız: 3D maket görünüm, profesyonel
motion graphics kalitesinde animasyon ve ses tasarımı, masaüstü ürün kalitesi.

Başarı: Steam'de satışa çıkabilecek, mağaza görsellerinde öne çıkan, oyuncunun saatlerce
oynayabileceği cilalı bir 1.0 sürümü.

## 2. Hedefler / hedef olmayanlar / kaçınılacaklar

**Hedefler**
- Gerçek şehir coğrafyası (kıyı, Boğaz, ilçeler, ana yollar) OSM'den sadeleştirilmiş, maket stili 3D.
- Hat çizme, durak/aktarma, tünel/viyadük/köprü, araç alma, sefer sıklığı, yıllık finans döngüsü.
- Akıcı, "motion graphics" hissi veren arayüz ve dünya animasyonları.
- Tam Türkçe arayüz ve çıkışta tam İngilizce çeviri.
- Windows masaüstü build'i, Steamworks entegrasyonu (başarımlar, bulut kayıt), Steam'e yüklemeye hazır.

**Hedef olmayanlar (1.0 için)**
- Gerçekçi bina/sokak detayı, birinci şahıs tren sürme.
- Çok oyunculu, mod desteği, mobil/konsol, macOS/Linux (sonra değerlendirilir).
- Rastgele kurgusal şehirler (1.0 sonrası "sonsuz mod" adayı).

**Kaçınılacaklar (çalışsa bile başarısızlık sayılır)**
- YUMO Games'in adı, görselleri, arayüzü veya metinlerinin kopyalanması.
- Ham OSM verisinin "ucuz" görünen doğrudan dökümü — her şey sadeleştirilip stilize edilir.
- Takılan, kare atlayan animasyon; orta seviye PC'de 60 FPS altına düşmek.
- Lisansı belirsiz ses/görsel/font kullanmak.

## 3. Kısıtlar

- **Motor:** Unity 6.6 (6000.6.10f1, kullanıcı kurdu), URP, C#.
- **Steam:** Steamworks partner hesabı (100 $ ücret), App ID, mağaza sayfası kullanıcıya ait.
  Biz SteamPipe betiklerini ve build'i hazırlarız; yükleme kullanıcının hesabıyla yapılır.
- **Harita verisi:** OpenStreetMap (ODbL) — oyun içi ve krediler ekranında atıf zorunlu.
  Nüfus/yoğunluk için açık veri (TÜİK mahalle nüfusları vb.) veya OSM tabanlı tahmin.
- **Varlıklar:** Tüm 3D model, ses, müzik, font ticari kullanıma uygun lisanslı veya özgün.
  Yapay zekâ ile üretilen varlık kullanılırsa Steam'in AI açıklama formu doldurulur.
- **Ekip:** Kullanıcı + Claude. Sanat ve ses ağırlıklı işler buna göre ölçeklenir
  (prosedürel/stilize geometri, az sayıda elle yapılmış simge yapı).
- **Performans hedefi:** GTX 1060 / 8 GB RAM sınıfı PC'de 1080p 60 FPS.

## 4. Yaklaşımlar (değerlendirilen)

| Yaklaşım | Özet | Artı | Eksi |
|---|---|---|---|
| **A — Stilize maket (SEÇİLDİ)** | OSM'den sadeleştirilmiş gerçek şehir, low-poly/maket 3D, elle yapılmış simge yapılar | Gerçek şehir çekiciliği, güçlü görsel kimlik, motion graphics'e uygun, küçük ekiple bitirilebilir | Gerçekçi detay yok |
| B — Gerçekçi 3D şehir | OSM binaları ekstrüde | Gerçekçilik | Veri işleme ve sanat maliyeti çok yüksek, performans, ucuz görünme riski |
| C — Kurgusal prosedürel şehir | Rastgele Türk şehirleri | Sınırsız tekrar oynanabilirlik, lisans yok | "Gerçek İstanbul" çekiciliği kaybolur |

Kullanıcı A'yı seçti. C ileride ek mod olarak düşünülebilir.

## 5. Oyun tasarımı

### 5.1 Çekirdek döngü
1. Haritada nüfus ve cazibe (iş, okul, AVM, turistik) katmanlarını incele.
2. Hat çiz: durakları yerleştir, güzergâhı belirle, yer altı/yerüstü/viyadük seç.
3. Araç al, depoya ata, sefer sıklığını ayarla.
4. Zamanı başlat: yolcular (soyut akış + görünür küçük figür/parçacık) hatlara dolar.
5. Yıl sonu: gelir, gider, günlük yolcu, şehir hedeflerine ilerleme.
6. Kazanılan bütçe ve itibarla yeni hatlar, yeni araç tipleri, yeni teknolojiler aç.

### 5.2 Taşıma türleri (1.0)
Metro, tramvay, metrobüs, banliyö, füniküler/teleferik, vapur. Her tür: kapasite, hız, inşaat
maliyeti (km başına, yer altı katsayısı), işletme gideri, eğim/viraj sınırı farklı.

### 5.3 Simülasyon
- Şehir hücrelere (ör. 250 m grid) bölünür; her hücrede nüfus ve cazibe değerleri.
- Yolculuk talebi: kaynak–hedef çiftleri, yerçekimi modeli (mesafe ↑ talep ↓).
- Rota seçimi: ağ üzerinde en kısa süre (yürüme + bekleme + yolculuk + aktarma cezası), A*/Dijkstra.
- Kapasite: araç doluluğu, peron kalabalığı, aşırı yükte memnuniyet düşer.
- Zaman ölçeği: oyun içi gün ~60 sn (1x), 2x/4x hızlandırma, duraklatma.
- Simülasyon görselden bağımsız, sabit adımlı (deterministik, test edilebilir).

### 5.4 İlerleme ve oyun modları
- **Kariyer:** şehir başına hedef zinciri (ör. "Kadıköy–Kartal hattını aç", "günlük 500 bin yolcu",
  "3 yıl zarar etmeden"). Hedefler yeni şehirleri ve araçları açar.
- **Serbest mod:** sınırsız/ayarlanabilir bütçe.
- **Eğitim:** ilk şehirde adım adım, etkileşimli öğretici.

### 5.5 Şehirler
Erken Erişim çıkışı: yalnızca **İstanbul**. 1.0 hedefi: İstanbul + **Ankara** + **İzmir**.

### 5.6 Kayıt
Birden çok slot, otomatik kayıt, sürüm numaralı kayıt formatı (geçiş/migration), Steam Cloud.

## 6. Görsel ve animasyon yönü

- **Stil:** yumuşak pastel zemin, beyaz/krem maket binalar (blok ekstrüzyon, yoğunluğa göre
  yükseklik), mavi su, hatlar canlı renkli kalın "tüp" çizgiler. Hafif tilt-shift, yumuşak gölge.
- **Simge yapılar:** Boğaz köprüleri, Galata, Kız Kulesi, Anıtkabir, Saat Kulesi vb. elle
  modellenmiş low-poly.
- **Motion graphics ilkeleri:** her durum değişikliği animasyonlu (easing'li, 150–400 ms);
  hat çizerken çizgi "akarak" uzar, durak yerleştirince pop + halka dalgası, tren yerine
  oturtma, yıl sonu raporunda sayıların sayarak artması ve grafiklerin çizilerek gelmesi;
  kamera geçişleri yumuşak (Cinemachine 3).
- **Arayüz:** UI Toolkit, Türkçe karakterleri tam destekleyen özgün/OFL font, koyu-açık tema yok
  (tek, tutarlı tema), 16:9 ve ultrawide destekli.
- **Gece/gündüz:** gün döngüsünde ışık değişimi, gece şehir ve tren ışıkları.

## 7. Ses tasarımı (Claude'un kararı)

- **Müzik:** sakin, ritmik lo-fi/ambient elektronik; Türk ezgisi esintili (bağlama/ney dokusu
  hafifçe). Planlama ekranında sade, şehir büyüdükçe katman eklenen **adaptif müzik**.
- **Ortam sesleri:** uzaklığa göre katmanlı şehir uğultusu, kıyıda martı + dalga, vapur düdüğü,
  gece cırcır böceği; kamera yakınlaşınca tren rayı ve istasyon anonsu sesleri.
- **Arayüz sesleri:** kısa, yumuşak, birbiriyle uyumlu "tık/pop/swoosh" seti; hat tamamlama
  ve hedef başarma için özel ödül sesi.
- **Geçişler:** sahne ve menü geçişlerinde müzik crossfade (0,5–1,5 sn), diyalog/anons sırasında
  müziği kısma (ducking), duraklatmada alçak geçiren filtre.
- **Mikser:** Master / Müzik / Ortam / Efekt / Arayüz bus'ları, ayarlarda ayrı ses sürgüleri (dB).
- **Kaynak:** lisanslı kütüphaneler (ör. ticari SFX paketleri) veya özgün üretim; her dosyanın
  lisansı `docs/lisanslar.md`'de kayıtlı.

## 8. Teknik mimari

- **Katmanlar:** `Simulation` (saf C#, Unity'den bağımsız, birim testli) → `Game` (MonoBehaviour,
  durum yönetimi) → `Presentation` (görsel, animasyon, ses) → `UI`.
- **Veri:** ScriptableObject ile araç tipleri, şehir tanımları, hedefler, dengeleme değerleri.
- **Harita hattı (pipeline):** OSM `.pbf` → Python ön işleme aracı (sadeleştirme, ilçe/kıyı/yol
  ayıklama, nüfus grid'i) → oyunun okuduğu ikili/JSON şehir paketi → Unity'de mesh üretimi.
- **Hat geometrisi:** spline tabanlı (Unity Splines), viraj yarıçapı sınırları, tünel/viyadük
  görselleştirmesi.
- **Performans:** binalar GPU instancing / birleştirilmiş mesh, yolcular parçacık veya
  DOTS'suz hafif havuzlu sistem, LOD.
- **Yerelleştirme:** Unity Localization paketi, tr-TR varsayılan.
- **Steam:** Steamworks.NET; başarımlar, Steam Cloud, overlay; `steam_appid.txt` yalnızca geliştirmede.
- **Build/CI:** komut satırından Windows build betiği, SteamPipe `app_build`/`depot_build` VDF
  şablonları, sürüm numaralandırma.
- **Test:** simülasyon için NUnit (EditMode) testleri; PlayMode duman testleri.

## 9. Teslim aşamaları

1. **Altyapı:** Unity projesi, klasör yapısı, sürüm kontrolü (git + LFS), build betiği.
2. **Dikey dilim (İstanbul):** harita, hat çizme, 2 araç tipi (metro, vapur), temel simülasyon,
   temel UI, birkaç animasyon ve ses — "oynanabilir ve hoş mu?" kontrolü.
3. **İçerik ve sistemler:** tüm araç tipleri, ekonomi, hedefler, kayıt, eğitim.
4. **Cila:** tam motion graphics geçişleri, ses tasarımı, gece/gündüz, performans.
5. **Şehirler:** Ankara, İzmir.
6. **Steam:** Steamworks entegrasyonu, mağaza materyalleri (kapsül görseller, ekran görüntüleri,
   fragman), SteamPipe yükleme, Coming Soon sayfası.

## 10. Kullanıcının kararları (bu belgede kesinleşenler)

- Unity ile, Türkçe, 3D, özgün, satılacak ürün, Steam için masaüstü (Windows).
- Görsel yaklaşım: A — gerçek şehirlerden stilize maket.
- Ses geçişleri ve arka plan sesleri: Claude belirler (Bölüm 7).
- **Varlıklar:** ses, müzik ve simge yapı modelleri için ticari lisanslı paketler satın alınır
  (tahmini 50–200 $); paket önerisi ve entegrasyon Claude'da, satın alma kullanıcıda.
  Maket binalar ve yollar koddan üretilir.
- **Çıkış modeli:** Steam **Erken Erişim** — yalnızca İstanbul ile, cilalı çekirdek;
  Ankara ve İzmir güncellemelerle. Bölüm 9'daki 5. aşama Erken Erişim sonrasına kayar.
- **Dil:** çıkışta **Türkçe + İngilizce** (Türkçe ana dil, İngilizce tam çeviri).

## 11. Claude'un kararları (kullanıcı itiraz edebilir)

- Unity 6.6 (kurulu: 6000.6.10f1) + URP, ilk platform yalnızca Windows.
- Çalışma adı "Peron"; şehirler İstanbul → Ankara → İzmir; altı taşıma türü.
- Kariyer + serbest mod + eğitim; yıllık finans döngüsü.
- Görsel stil ve ses yönü (Bölüm 6–7).
- Önce İstanbul dikey dilimi, sonra genişletme.

## 12. Uygulayıcıya bırakılanlar

Klasör yapısı, sınıf isimleri, simülasyon sayısal dengesi (ilk değerler; oyun testiyle ayarlanır),
shader detayları, UI düzeninin ayrıntıları, hangi ses paketlerinin seçileceği (lisans şartıyla).
