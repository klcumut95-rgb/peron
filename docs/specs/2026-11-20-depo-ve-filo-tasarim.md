# Depo ve Filo — Tasarım Belgesi

Tarih: 2026-11-20 · Ana belge: `docs/specs/2026-11-19-metro-oyunu-tasarim.md` (§5.1 adım 3: "Araç al, depoya
ata, sefer sıklığını ayarla"; §5.2 türler; §5.3 simülasyon).

## 1. Niyet ve neden

Bugün hat açılınca araç sayısı otomatik hesaplanıp parası inşaat maliyetine gömülüyor; oyuncu araç seçmiyor,
depo yok. Kullanıcı, hat çizildikten sonra **depo kurmayı** ve **Metro, Tramvay, Metrobüs, Banliyö, Vapur (ve
Füniküler)** için **filo satın almayı** istiyor; araç modelleri **kapasite ve azami hıza göre** ayrışmalı.

Amaç (kullanıcının onayladığı): **her hatta anlamlı bir araç seçimi** — pahalı/hızlı ile ucuz/kalabalık
arasında bilinçli karar; ve **paylaşılan depoların haritada nereye kurulacağı** gerçek bir planlama kararı
olsun. Ağır bir işletme simülasyonu (rötar, bakım, tek tek araç ajanları) **değil**.

## 2. Hedefler / hedef olmayanlar / kaçınılacaklar

**Hedefler**
- Hat inşası ile araç alımı ayrılır; araçsız hat yolcu taşımaz.
- Depolar istasyona bağlıdır, bir türe aittir, o istasyondan geçen aynı türdeki hatlara araç verir;
  araçlar o depoya bağlı hatlar arasında kaydırılabilir.
- Her tür için 3 model; kapasite, azami hız, fiyat, günlük gider farklı. Hepsi baştan açık.
- Bir hatta modeller karışık çalışabilir.
- Model ve araç sayısı yolcu sonucunu doğrudan etkiler (hız → en kısa sefer aralığı ve yolculuk süresi;
  kapasite → taşınabilen yolcu).

**Hedef olmayanlar (bu iş için)**
- Modellerin yıl/hedefle açılması (kariyer sistemi gelince; şimdi hepsi açık).
- Tek tek araç simülasyonu, rötar, bakım, araç yaşı/eskime.
- Depolar arası araç transferi (yalnız aynı deponun hatları arasında kaydırma).
- Kayıt/yükleme (henüz yok; veri modeli kaydedilebilir olacak biçimde kurulur).

**Kaçınılacaklar (çalışsa bile başarısızlık sayılır)**
- Gerçek üretici/model adları (Alstom, Hyundai Rotem, Mercedes, Bombardier vb.) — ana belge §3: yalnız
  lisanslı/özgün içerik.
- Oyuncunun ilk hattında ne yapacağını bilememesi: araçsız hat sessizce durmamalı; uyarı ve "Depo kur" yolu
  açık olmalı.
- Model seçiminin hissedilmemesi (değerler o kadar yakın ki seçim fark etmiyor).

## 3. Kısıtlar

- Katman sırası: Simulation → Game → Presentation → UI. Filo verisi ve kuralları **Simulation**'da, saf C#,
  Unity'siz, EditMode testli.
- Oyuncuya görünen her metin `strings.csv`'den (tr + en), kodda Türkçe literal yok (NoHardcodedTextTests).
- Arayüz UI Toolkit, mevcut tema (Theme.uss), Inter; düğmeler odak almaz (Enter çakışması).
- Para tam ₺ (`long`); tüm maliyetler Treasury'den.

## 4. Yaklaşımlar

1. **Filo simülasyon katmanında (seçilen).** `Depot`, araç modeli (`VehicleModelSpec`) ve atamalar
   `TransitNetwork`'ün yanında bir filo durumu olarak Simulation'da; hattın hızı/kapasitesi/en kısa sefer
   aralığı atamalardan türetilir. Artısı: talep ve rota modeli gerçek değerleri görür, deterministik ve
   test edilebilir, kayda hazır. Eksisi: mevcut `Line.Vehicles` ve maliyet kodunun yeniden düzenlenmesi.
2. **Yalnız arayüzde defter.** `Line.Vehicles` kalır, depolar UI'da tutulan bir defter. Hızlı ama model
   hızı/kapasitesi simülasyona yamalarla taşınır; elendi.
3. **Tek tek araç ajanları.** En gerçekçi; "ağır simülasyon olmasın" hedefine aykırı, performans riski; elendi.

Seçim: 1 (kullanıcı nasıl yapılacağını uygulayıcıya bıraktı; bu Claude'un kararı).

## 5. Oyun kuralları (kullanıcının kararları + işaretli öneriler)

### 5.1 Hat inşası
- Hat çizip açmak yalnız altyapı + istasyon maliyetidir; araç parası yoktur (`CostCalculator.LineCost`'tan
  araç kalemi çıkar).
- Yeni hat **0 araçla** açılır. Araçsız hat rota/talep hesabına girmez (yolcu taşımaz), haritada araç
  animasyonu yoktur. *(Claude'un önerisi, kullanıcı itiraz etmedi.)*
- Açıldığında hat paneli açılır ve "Araç yok" uyarısı + yol gösterir: hattın bir durağında aynı türde depo
  varsa "Depodan araç ata", yoksa "Depo kur…". Bildirim: "Hat açıldı — araç ata".

### 5.2 Depo
- Bir **istasyona** kurulur ve bir **türe** aittir (ör. "Kadıköy metro deposu"). Bir istasyonda her türden en
  fazla bir depo.
- **Hizmet kuralı (kullanıcının kararı):** depo, o istasyondan geçen **aynı türdeki her hatta** araç
  verebilir. Bir hatta araç vermek için hattın en az bir depolu istasyondan geçmesi gerekir.
- **Kapasite:** depoya kayıtlı tüm araçlar (boşta + hatlarda) kapasiteye sayılır. Depo **büyütülebilir**
  (seviye başına kapasite artar, ücretli). Başlangıç değerleri §5.5.
- **Kurulum yeri seçimi (UI):** hat panelindeki "Depo kur…" hattın duraklarını listeler; seçilen durağa
  o hattın türünde depo kurulur. Ayrıca depo panelinde/haritada ayrı bir "depo kur" modu bu iş için
  gerekmez.
- Depo silme: yalnız boşken (hiç araç yokken), ücretin yarısı iade. *(Claude'un önerisi.)*
- Bir hat silinince o hattaki araçlar kendi depolarına **boşta** döner (kaybolmaz).
- Bir depo istasyonu, üzerinden geçen son hat silinince sahipsiz kalır; mevcut "kullanılmayan istasyonları
  temizle" kuralı **depolu istasyonu silmez**.

### 5.3 Araç satın alma, atama, satış
- Araç bir **depoya** satın alınır (model seç → adet). Depo kapasitesi ve bütçe sınırlar.
- Atama: depodaki boşta araçlar o depoya bağlı hatlara verilir/geri alınır; **aynı deponun hatları arasında
  kaydırma** (↔) tek adımda.
- Satış: boşta araç satılır, **fiyatın yarısı** geri gelir. *(Claude'un önerisi.)*
- Bir hatta birden fazla depodan araç olabilir (hat birden çok depolu istasyondan geçiyorsa).

### 5.4 Karışık modeller ve hesap (kullanıcı: karışık olabilsin; hesap Claude'un önerisi)
- **Hattın hızı = hattaki en yavaş modelin azami hızı** (araçlar aynı yolda birbirini geçemez).
- **En kısa sefer aralığı** = tur süresi(en yavaş hız) / hattaki araç sayısı (bugünkü
  `MinHeadwayMinutes` formülü, hız artık hattan gelir).
- **Kapasite** (günlük, iki yön): `ServiceHoursPerDay*60/headway * ortalamaKapasite * 2`; ortalama kapasite
  = hattaki araçların kapasite toplamı / araç sayısı.
- Rota modelindeki yolculuk süresi hattın hızını kullanır (bugün tür hızını kullanıyor).
- **Sefer aralığı hedef + gerçekleşen** *(Claude'un kararı)*: oyuncunun +/− ile ayarladığı değer bir
  **hedeftir**; hat `max(hedef, en kısa aralık)` ile çalışır. Araç eklemek, çıkarmak ya da daha yavaş model
  eklemek en kısa aralığı değiştirir; gerçekleşen aralık kendiliğinden izler, oyuncunun hedefi kaybolmaz.
  Yeni hattın hedefi **"en sık"** (en kısa basamak, 2 dk): böylece ilk araçlar alınır alınmaz sefer sıklaşır
  ve model/adet seçimi hemen hissedilir. Hat paneli ikisini gösterir: "Hedef 4 dk · şu an 6 dk (araç yetersiz)".
  Gerçekleşen aralık hedefin üstüne çıkınca bir kez bildirim.
- **Gider:** sahip olunan her araç (boşta dahil) modelinin günlük giderini öder; depo seviye başına
  günlük bakım gideri öder. *(Claude'un önerisi: boşta araç bedava olursa satmanın anlamı kalmaz.)*

### 5.5 Başlangıç değerleri (uygulayıcı dengeler; oran ve sıralama korunur)

Her tür için 3 model: **Ekonomik** (ucuz, küçük, biraz yavaş, düşük gider), **Standart** (bugünkü
ModeCatalog değerleri), **Yüksek kapasiteli** (pahalı, büyük, biraz yavaş ya da aynı, yüksek gider). İstisna:
Banliyö'de üçüncü model **Hızlı** (pahalı, hızlı, kapasite ≈ Standart) — en az bir türde hız ekseninin de
seçim olduğunu göstermek için. Hedef aralık: kapasite ±%30–50, hız ±%10–25, fiyat ±%25–60 Standart'a göre.

Model adları **özgün** olur; Claude'un önerisi: Türkçe rüzgâr/kuş adları (ör. Metro: Lodos/Poyraz/Karayel;
Vapur: Martı/Karabatak/Albatros). Ad bir görünen metindir, `strings.csv`'de anahtarla (en karşılığı aynı ad).

Depo (tür başına): kurulum ücreti ≈ o türün 1,5 Standart araç fiyatı; seviye 1 kapasite ≈ 20 araç
(vapur/füniküler 8), her büyütme +%50 kapasite, ücret ≈ kurulumun yarısı; en fazla 3 seviye. Günlük bakım: seviye başına ≈ bir
Standart aracın günlük giderinin yarısı *(Claude'un kararı: küçük kalsın)*. Depoya kot çarpanı uygulanmaz
(depo yüzeyde kabul edilir; yer altı hattın deposu da aynı ücret) *(Claude'un kararı: basitlik)*.

**Ekonomi denetimi (uygulayıcıya şart):** araç parası hattan çıkıp depo ve boşta araç gideri eklendiği için
mevcut denge kayar. İstanbul'da başlangıç bütçesiyle açılan tipik ilk metro hattı (depo + makul filo ile)
ilk yıl sonunda **zarar etmemeli ya da hafif zararda kalmalı**; bunu doğrulayan bir simülasyon testi (ya da
duman testi ölçüsü) eklenir ve değerler buna göre ayarlanır.

Katalog yeri: modeller ve depo değerleri bugünkü `ModeCatalog` gibi **statik C#** katalogda durur
(Simulation saf kalsın); ana belgedeki "ScriptableObject" notu bu iş için uygulanmaz *(Claude'un kararı)*.

## 6. Arayüz (kullanıcı: yerleşim C)

- **Haritada depo binası:** depolu istasyonun yanında küçük, türün renginde bir bina; tıklanınca **depo
  paneli** açılır. Bina tıklaması durak tıklamasından önce yakalanır (çizim yokken).
- **Depo paneli** (sol üst, hat listesinin altında ya da yerine): başlık "<İstasyon> <tür> deposu",
  doluluk "15/30"; bağlı hatlar listesi (renk çipi, hat adı, model dağılımı, ↔ kaydırma, +/− ata/geri al);
  boşta araç sayısı ve sat; model listesi (ad, kapasite, hız, fiyat, günlük gider, "Al" + adet); "Depoyu
  büyüt (ücret)"; boşken "Depoyu kaldır".
- **Hat paneli:** "Araçlar" satırı özet ("Poyraz × 8 · Karayel × 4"), hattın hızı ve kapasitesi; araç yoksa
  kırmızı "Araç yok" + duruma göre "Depodan araç ata" (ilgili depo panelini açar) ya da "Depo kur…" (durak
  listesi).
- **Bildirimler:** depo kuruldu, araç alındı/satıldı, yetersiz bütçe, depo dolu, sefer aralığı uzadı.
- Kalıcı pencere değildir: oyun akarken açılabilir; harita tıklamasını engelleme (`PointerBlocked`) ve
  Esc ile kapanma hat paneli gibi.

Görsel referans: tarayıcı taslağı "C · Haritada depoya tıkla + hat panelinde özet"
(`.superpowers/brainstorm/*/content/filo-yerlesimi.html`, git'e girmez).

## 7. Etkilenen kod (bugünkü durum)

- `ModeSpec`/`ModeCatalog`: tek araç değerleri → tür değerleri + model listesi.
- `Line.Vehicles`, `TransitNetwork.AddLine/ValidateLine/MinHeadwayMinutes/SetHeadway`,
  `Construction.TryBuildLine`, `CostCalculator.LineCost/DailyOperatingCost`, `DemandModel` kapasite,
  `RoutePlanner` hız, `LineEditor.Commit` (`VehiclesFor`), `LinePanelModel`, `VehicleRenderer`
  (araç sayısı/hızı), `GameSession` (hat görselleri), `SmokeTest` (hat kurup araç veriyor — depo + araç
  kurmalı), `RemoveUnusedStations`.
- Yeni: depo/filo verisi ve işlemleri (Simulation), depo paneli (UXML/USS/View), harita depo görseli
  (Presentation), metin anahtarları.

## 8. Uygulayıcıya bırakılanlar

- Veri yapısı ve API adları; atamanın nasıl tutulduğu (depo×model×hat sayaçları önerilir).
- Kesin denge değerleri (§5.5 aralıkları içinde) ve model adları (özgün kalmak şartıyla).
- Depo binasının 3B görünümü (mevcut maket stiline uygun basit bir kutu yeterli).
- Depo panelinin tam yerleşimi ve animasyonu (tema ve 150–400 ms geçiş kuralı).
- Oyun testi ve duman testlerinin yeni akışa uyarlanması.
