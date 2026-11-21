# Kayıt sistemi — Tasarım

Durum: kullanıcı onayladı (2026-11-22). Ana tasarım belgesi: `2026-11-19-metro-oyunu-tasarim.md` §5.6.
Önkoşul: Plan 7 (bugünkü ağ, PR #6) main'e birleşmiş olmalı — kayıt, devralınan hat/depo/araç bilgisini de taşır.

## 1. Niyet ve neden
Oyun şu an hiç kaydedilmiyor: çıkınca kurulan ağ kaybolur. Steam'de satılacak, saatlerce oynanacak bir oyun için kayıt
zorunlu. Başarı: oyuncu istediği an kaydeder, oyunu kapatıp açınca "Devam et" ile kaldığı yerden, birebir aynı durumla sürer;
kayıt dosyası bozulmaz, oyunun sonraki sürümleri eski kayıtları açar.

## 2. Hedefler / hedef olmayanlar / kaçınılacaklar
Hedefler
- 5 elle kayıt yeri + 1 otomatik kayıt yeri.
- Otomatik kayıt: her yıl sonunda (rapor kuyruğa girdiğinde) ve ana menüye dönerken.
- Ana menü: "Devam et" (en yeni kayıt; kayıt yoksa gizli) ve "Yükle". Duraklatma menüsü: "Kaydet" ve "Yükle".
- Kayıt listesi satırı: şehir, mod (Bugünkü ağ / Boş şehir), oyun yılı ve günü, bütçe, gerçek tarih-saat; otomatik kayıt etiketli.
- Dolu yere kaydetmek onay ister; yüklemek kaydedilmemiş ilerlemeyi atar (onay ister).
- tr + en metinler (strings.csv, Loc); NoHardcodedTextTests geçer.

Hedef olmayanlar (bu plan)
- Steam Cloud bağlantısı (Steam planında; klasör buna uygun seçildi).
- Kayıtta küçük resim, kayıt adı yazma, kayıt silme arayüzü.
- Kayıtları oyunlar/sürümler arası paylaşma, bulut çakışma çözümü.

Kaçınılacaklar (çalışsa bile başarısızlık sayılır)
- Yükleme sonrası durumun kaydedilen andan farklı olması (ör. istasyon/hat kimliklerinin kayması, devralınan aracın ücretli
  sayılması, yıl içi gelir toplamlarının sıfırlanması, sonraki günün gelirinin farklı çıkması).
- Yarım yazılmış dosyanın eski sağlam kaydı silmesi.
- Bozuk ya da yeni sürümden gelen kaydın oyunu çökertmesi; sessizce boş oyun açılması.

## 3. Kısıtlar
- Katmanlar: serileştirme modeli ve geri kurma `Simulation`/`Game` katmanında saf C# (Unity'siz test edilebilir); dosya
  yolu (`Application.persistentDataPath`) yalnız sunum katmanında.
- JSON: proje `JsonUtility` kullanıyor; sözlük/tuple serileştirmediği için kayıt DTO'su düz diziler (class, `record` yok).
- Kayıt şehir haritasını içermez: `CityGrid`/`WorldData` yüklemede şehir paketinden gelir. Kayıt şehir kimliğini ve
  paketin sürüm/özetini tutar; paket değişmişse yükleme yine denenir (istasyonlar metre koordinatında saklı).
- Devralınan hatlar yüklemede `network.json`'dan yeniden tohumlanmaz; kayıttaki durum esastır.

## 4. Yaklaşımlar
- **A. Anlık durum (snapshot) — seçildi.** Ağ, filo, bütçe, takvim ve yıl içi sayaçlar sürümlü JSON'a yazılır, yüklemede
  doğrudan geri kurulur. Hızlı, denge değişikliklerinden etkilenmez, sürüm geçişi alan bazında yapılır.
- B. Komut günlüğü + yeniden oynatma: her oyuncu hamlesi kaydedilir, yüklemede baştan oynatılır. Uzun oyunlarda yavaş, her
  denge/kural değişikliği eski kayıtları bozar. Elendi.
- C. Unity ikili serileştirme / PlayerPrefs: sürümlenemez, okunamaz, Steam Cloud'a uygun değil. Elendi.

## 5. Tasarım
### 5.1 Kaydedilen durum (format 1)
- Üst bilgi: `format` (int, 1), `gameVersion` (Application.version), `savedAtUtc` (ISO 8601), `cityId`, `mode`.
- Takvim: `year`, `day`, yıl içi `yearRevenue`, `yearExpenses`, `yearRiders`.
- Bütçe: `balance`.
- Ağ: istasyonlar (`id`, `x`, `y`), hatlar (`id`, `mode`, `elevation`, `stops[]`, `targetHeadwayMinutes`, `paidCost`, `name`,
  `colorHex`), sayaçlar `nextStation`, `nextLine`.
- Filo: depolar (`id`, `station`, `mode`, `level`, `inherited`), `nextDepot`, düz listeler: boşta (`depot`, `model`, `count`),
  hatta (`depot`, `model`, `line`, `count`), devralınan (`depot`, `model`, `count`).
- Yıl sonu rapor geçmişi (son 10, rapor grafiği için) — Claude'un kararı.
- Kaydedilmeyenler (yüklemede yeniden hesaplanır): `LastRiders` (talep), `Version`, görseller, kamera, saat hızı (yükleme
  duraklatılmış açılır), açık rapor/bildirim kuyrukları.

### 5.2 Geri kurma
- `TransitNetwork`/`Fleet`/`SimulationState`/`Treasury`'ye kimlikleri ve sayaçları koruyarak durum kuran dar, `internal`
  "restore" giriş noktaları (oyun kurallarını atlayan ama tutarlılığı doğrulayan). Hatlar `ValidateLine` ile doğrulanır;
  coğrafya kuralı yüklemede tekrar uygulanmaz (oyuncu kaydettiği ağa sahip olmalı; kural sonradan değişse bile).
- Tutarsızlık (bilinmeyen durak, depo, model; negatif sayı) → yükleme `SaveError.Corrupt` ile reddedilir, oyun değişmez.
- `GameSession.Create` yanına `GameSession.Load(SaveData)`: şehir paketini yükler, ağı kayıttan kurar, görselleri eşitler.

### 5.3 Dosya ve yazma
- Klasör: `persistentDataPath/saves/`; dosyalar `slot-1.json` … `slot-5.json`, `auto.json`.
- Atomik yazma: `<ad>.tmp`'ye yaz → flush → eskisini `<ad>.bak` yapıp tmp'yi yerine taşı (`File.Replace`); okuma ana dosya
  bozuksa `.bak`'ı dener.
- Liste için yalnız üst bilgi + takvim + bütçe okunur (tam geri kurma yok).

### 5.4 Sürüm geçişi
- `format` < güncel → sıralı geçiş fonksiyonları (`1→2`, `2→3` …) JSON düzeyinde çalışır; format 1 ilk sürüm, geçiş zinciri
  boş ama altyapı ve testi var (sahte format 0 → 1 örneğiyle).
- `format` > güncel → `SaveError.NewerVersion` ("Bu kayıt oyunun daha yeni bir sürümüyle yapılmış").
- Okunamayan JSON → `SaveError.Corrupt`. Hata metinleri Loc'tan, toast/diyalog ile gösterilir.

### 5.5 Arayüz
- Ana menü: "Devam et" (en yeni `savedAtUtc`'li kayıt), "Yükle" → kayıt listesi paneli.
- Duraklatma menüsü: "Kaydet" → 5 yerli liste (dolu yer üzerine yazma onayı), "Yükle" → aynı liste (otomatik dahil).
- Boş yer "Boş" yazar. Kaydetme sonrası toast "Kaydedildi". Mevcut UI Toolkit desenleri ve Theme.uss kullanılır.

### 5.6 Test
- Gidiş-dönüş: Empty ve Today oturumları kaydet → yükle → ağ/filo/bütçe/takvim/yıl sayaçları eşit; sonraki `AdvanceDay`
  gelir-gideri ve yıl sonu raporu kayıtsız oturumla aynı.
- Kimlikler: kayıttan sonra eklenen istasyon/hat/depo kimliği, kaydetmeden devam eden oturumdakiyle aynı.
- Devralınan: yükledikten sonra devralınan hattı kaldırmak/aracı satmak iade 0 vermeye devam eder.
- Dosya: atomik yazma (tmp kalıntısı ana dosyayı bozmaz), `.bak` yedeğine düşme, bozuk JSON, yeni format, geçiş zinciri.
- Otomatik kayıt yıl sonunda tetiklenir; "Devam et" en yeni kaydı seçer.
- Duman: build'de yeni oyun → kaydet → ana menü → Devam et çalışır.

## 6. Kararlar
Kullanıcının: anlık durum yaklaşımı; 5 elle + 1 otomatik yer; yıl sonu ve ana menüye dönüşte otomatik kayıt;
`persistentDataPath/saves`; atomik yazma; sürüm numaralı format ve geçiş; menülerdeki düğmeler; Steam Cloud bu planda yok.

Claude'un (itiraz edilebilir): yükleme duraklatılmış açılır; yüklemede coğrafya kuralı yeniden uygulanmaz; `.bak` yedeği;
dosya adları; liste için hafif üst bilgi okuma.

### 5.7 Sınır durumları (Claude'un kararları, builder check sonrası)
- **Kaydedilmemiş ilerleme:** son kayıt/yüklemeden beri gün ilerlediyse ya da `Network.Version` değiştiyse oturum "kirli"dir;
  otomatik kayıt da kayıt sayılır. Yalnız kirliyken yükleme onay ister.
- **Negatif bütçe geçerlidir** (işletme gideri bakiyeyi eksiye düşürebilir); negatiflik denetimi yalnız sayılar, seviye ve
  kimlikler içindir.
- **Şehir paketi yok** → yeni `SaveError.CityMissing`; listede satır soluk ve yüklenemez. Paket var ama istasyon sınır dışı /
  suda kalıyorsa yükleme yine yapılır (kural yüklemede uygulanmaz).
- **Pause menüsünden yükleme:** ana menüyle aynı yol. Önce yeni durum kayıttan tamamen kurulur ve doğrulanır; ancak başarılıysa
  eski oturum yok edilip yenisi açılır. Başarısızsa mevcut oyun hiç değişmez.
- **Otomatik kayıt zamanı:** yıl sonu, `AdvanceDay` döngüsü bittikten sonra (o karede) yazılır; bekleyen yıl sonu raporu
  kayda girmez (yüklemede rapor tekrar gösterilmez — kabul). Ana menüye dönüşte yalnız oturum kirliyse yazılır (sıfır
  ilerlemeli yeni oyun iyi otomatik kaydı ezmez).
- **Yazma hatası** (disk dolu, izin): toast "Kaydedilemedi", eski dosya sağlam kalır; otomatik kayıtta da aynı toast.
- **Günün yarım kalan kesri** (`SimulationClock` biriktirdiği <1 gün) kaydedilmez — kabul edilen kayıp, "birebir aynı" gün
  sınırında geçerlidir.
- **Bilinmeyen araç modeli** (sonraki sürümde kalkmış): sürüm geçişleri yeniden adlandırmayı çözer; geçişten sonra hâlâ
  bilinmeyen model → `SaveError.Corrupt`. Model kaldıran bir güncelleme kendi geçiş adımını yazmak zorundadır.

## 7. Uygulayıcıya bırakılanlar
DTO sınıf adları, restore API'sinin tam imzaları, kayıt listesi panelinin yerleşimi (mevcut panellerle uyumlu), toast süreleri.
