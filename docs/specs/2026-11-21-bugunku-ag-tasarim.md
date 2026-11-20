# Bugünkü ağ — tasarım

**Durum:** taslak (2026-11-21), kullanıcı onayı bekliyor. Builder check yapıldı.

## Amaç ve neden
Oyuncu İstanbul, Ankara ve İzmir'in **bugün işleyen** raylı/deniz/metrobüs ağını devralır, onu işletir, büyütür ve üstüne
yeni hatlar geliştirir. Boş şehirden kurmak isteyen için mevcut oyun aynen kalır.

## Hedefler
- Şehir seçerken iki mod: **"Bugünkü ağ"** ve **"Boş şehir"**.
- "Bugünkü ağ"da şehrin işleyen hatları gerçek ad, resmî renk, gerçek durak yerleriyle ilk günden çalışır (araç + depo hazır).
- Veri OpenStreetMap'ten, şehir paketi üretilirken çıkarılır; oyun çevrimdışı kalır.

## Hedef olmayanlar
- Otobüs hatları (metrobüs hariç), hızlı tren/şehirlerarası tren, teleferik, inşaat hâlindeki hatlar.
- Gerçek eğri güzergâh çizimi: duraklar arası oyundaki gibi düz parça.
- Oyun içinde ağ verisini düzenleme; veri ancak paket yeniden üretilince değişir.
- Kayıt/yükleme (oyunda henüz yok).

## Anti-hedefler
- "Bugünkü ağ" ilk gün yolcu taşımıyorsa (araçsız/çalışmayan hat) başarısızdır.
- Boş şehir modunun davranışı, ekonomisi ya da testleri değişirse başarısızdır.
- Gerçek ağdan bariz eksik ana hat (ör. İstanbul M2, Marmaray, Metrobüs; Ankara M1, Ankaray; İzmir M1, İZBAN) başarısızdır.

## Kararlar (kullanıcı)
- Bugünkü ağı devralıp büyütmek ve yeni hatlar geliştirmek.
- İki mod: "Bugünkü ağ" ve "Boş şehir".
- Veri yolu: şehir paketi üretilirken OSM'den çıkarma (+ şehir başına düzeltme listesi).
- "Bugünkü ağ" başlangıç bütçesi **70 milyar ₺**. Boş şehir 50 milyar ₺ kalır.
- **Ekonomi: gerçekçi sıklık, zarara izin var.** Hatlar bugünkü sıklığa yakın çalışır; bazı hatlar zarar edebilir, 70 milyar ilk yılları karşılar. Zarar eden hattı kısmak / kârlıyı büyütmek oyunun parçası. Bilet, araç ve depo fiyatları değişmez (boş şehirle ortak).

## Kararlar (Claude'un önerisi, kullanıcıya sunuldu)
- Devralınan hat gerçek kısa adı (M2, T1, Marmaray, Metrobüs, …) ve resmî rengiyle görünür; oyuncunun çizdiği hatlar bugünkü gibi "Metro 1" ve paletten renk alır.
- Durak yerleri gerçek; kot türe göre varsayılan: metro/füniküler yer altı, tramvay/metrobüs/banliyö yüzey, vapur yüzey (su).
- Her hatta bugünkü sıklığa yakın çalışacak kadar araç (türün Standart modeli) ve uç durağında depo hazır gelir; bedava. Depo kapasitesi (45) yetmezse ikinci uçta ikinci depo; o da yetmezse araç sayısı iki depo kapasitesine kırpılır ve sıklık ona göre açılır (ör. Metrobüs).
- Devralınan hatta oyuncu her şeyi yapabilir (araç, sıklık, kaldırma). Ödenmediği için kaldırınca iade 0 (`PaidCost = 0`, mevcut kural).

## Kararlar (Claude'un kararı, inceleme sonrası)
- **Coğrafya kuralları devralınan hatlara da uygulanır** (`ValidateLine` + `GeographyRules.Check`); devralınan hat istisna olmaz. Suyu geçen hatlar düzeltme listesinde hat başına kot alır: Marmaray yer altı, Metrobüs viyadük (köprü). Kuralı geçemeyen hat üretimde/yükleme testinde yakalanır, düzeltme listesiyle giderilir.
- **Harita sınırını aşan hatlar** (İZBAN, Marmaray–Gebze) sınır içindeki duraklara kırpılır.
- **Oyuncunun hatları kendi sayacıyla numaralanır:** devralınan hatlar gerçek adıyla görünür; oyuncunun ilk metrosu yine "Metro 1". Numara = o türde oyuncunun çizdiği hatların sırası. Boş şehirde sonuç bugünküyle aynıdır.

## Approaches
1. **Şehir paketi üretilirken OSM'den çıkar (seçilen):** `citybuilder` her şehir için `network.json` yazar; şehir başına düzeltme listesi dağınıklığı giderir. Gerçek, tekrar üretilebilir; ilk temizlik uğraştırır.
2. Elle yazılmış hat listesi: tam kontrol; yüzlerce durak elle, hataya açık, güncellemesi zor.
3. Oyun açılırken internetten çekme: oyun çevrimdışı, her açılış farklı veri — reddedildi.

## Veri (keşif bulguları, 2026-11-21, `data/raw/turkey-latest.osm.pbf`)
`type=route` ilişkileri: subway 44, tram 81, light_rail 6, funicular 4, train 103, ferry 54, bus (metrobüs ağı) 10.
Dağınıklık: gidiş/dönüş ayrı ilişki, varyantlar (34, 34AS, 34BZ…), bazı hatlarda `network` boş (M14, M5 Ankara), trenlerin
çoğu şehirlerarası/YHT. Şehir sınırına (bbox) göre süzülür.

## Yapı
### citybuilder (Python)
- Yeni modül: route ilişkilerinden hat çıkarma. Her hat için sıralı durak listesi (`public_transport=stop_position`/`platform` üyeleri, rol sırasıyla), tür, kısa ad, renk (`colour`), varsa `interval`.
- Gidiş/dönüş ve varyantlar tek hatta birleşir (en uzun varyant temel alınır).
- Duraklar istasyonlara birleştirilir: aynı ada sahip ya da aynı `stop_area`'daki duraklar tek istasyon; farklı türler aynı istasyonu paylaşabilir (aktarma).
- Şehir başına düzeltme listesi `tools/citybuilder/cities/<id>.toml` içinde `[network]` bölümü: alınacak/atlanacak ref'ler, birleştirme, ad ve renk düzeltmeleri, tür eşlemesi (light_rail → Metro ya da Tram, train → CommuterRail, bus+metrobüs → Metrobus, funicular → Funicular, ferry → Ferry).
- Çıktı: `Assets/StreamingAssets/Cities/<id>/network.json` — duraklar yerel metre koordinatında (diğer dosyalarla aynı projeksiyon), hatlar: ref, ad, tür, kot, renk, durak sırası, hedef sıklık.
- Doğrulama: her şehirde zorunlu hat listesi (Anti-hedefler'deki ana hatlar) yoksa üretim başarısız. Python testleri `tools/citybuilder/tests`.

### Oyun (C#)
- `Line`'a görünen ad ve renk (ikisi de isteğe bağlı; yoksa bugünkü davranış).
- `CityPackage.LoadNetwork(cityId)` network.json'u okur; yeni bir kurucu ağı kurar: istasyonları ekler, hatları `AddLine` ile ekler (ödemesiz → `PaidCost = 0`), depo kurar, araç alır ve atar — bedava.
- Ağ oyunun geometri kurallarını (`ValidateLine`) geçmeli; geçmeyen hat üretimde (Python tarafı aynı kuralları uygulayamıyorsa oyun tarafındaki yükleme testinde) yakalanır ve düzeltme listesiyle giderilir — oyun açılışında sessizce atlanmaz.
- Mod: `LaunchRequest`'e mod alanı; ana menüde şehir listesinin altında iki seçenek. `GameSession.Create(cityId, mode)`: "Bugünkü ağ" → bütçe 70 milyar + ağ yüklenir; "Boş şehir" → bugünkü davranış.
- Hat çipleri, hat paneli, depo paneli devralınan hatlarda gerçek adı ve rengi gösterir.

## Kısıtlar
- Unity 6000.6.10f1, C# 9, Game derlemesinde record yok. Gerçek üretici/marka adı yok (araç modelleri bugünkü katalogdan).
- OSM atıfı zaten oyunda (ODbL); değişmez.
- Depo kapasitesi en fazla 45 araç (seviye 3); büyük hatlar birden çok depo (iki uç) kullanabilir.

## Testler
- Python: süzme, varyant birleştirme, istasyon birleştirme, zorunlu hatların varlığı; üç şehir için network.json üretimi.
- C#: network.json okuma; kurulan ağda zorunlu hatlar, her hatta araç > 0, `PaidCost = 0`, bütçe 70 milyar; boş şehir modunda ağ boş, bütçe 50 milyar.
- Ekonomi: üç şehirde "Bugünkü ağ" ilk yıl boyunca yolcu > 0 ve bütçe hiç eksiye düşmez (kâr şartı yok).
- Duman testleri: her şehir için "Bugünkü ağ" oynanış dumanı (yolcu > 0) eklenir; mevcut 9 duman aynen geçer.

## Builder'a bırakılanlar
- Türe göre varsayılan sıklık (OSM `interval` yoksa) ve araç sayısı formülü (tur süresi / sıklık, `MinHeadwayMinutes` ile tutarlı).
- İstasyon birleştirme mesafe eşiği, varyant seçimi ayrıntısı.
- Ana menüde mod seçiminin görünümü (mevcut menü stiliyle).
