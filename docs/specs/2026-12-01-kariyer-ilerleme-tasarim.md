# Kariyer ilerlemesi: başkanlık dönemi (Plan 10)

Tarih: 2026-12-01 · Durum: taslak, kullanıcı onayı bekliyor
Önceki: `2026-11-22-meclis-ve-proje-tasarim.md` (Plan 9: meclis, proje, inşaat, halk desteği)

## 1. Amaç ve neden

Kullanıcının isteği şuydu: oyuncu kariyerde "kendini belediye başkanı gibi hissetsin". Plan 9 oyuncuya
proje sunup meclisten geçirmeyi verdi, ama kariyerin bir **yönü** yok: oyuncu ne yapması gerektiğini ve
neden ilerlediğini bilmiyor. Plan 10 kariyere bir hikâye ekler. Kullanıcı ilerlemenin bir yapılacaklar
listesi gibi değil **hikâye** gibi hissettirmesini seçti, ayrıntıları da önerilen biçimiyle onayladı.

**Hikâye: başkanlık dönemi.** Oyuncu şehrin yeni seçilmiş belediye başkanıdır. Kariyer şehir başına
**4 bölüme** ayrılır. Her bölüm bir gazete manşeti ve danışman notuyla açılır, 3 **seçim vaadi** getirir.
Tutulan vaatler halk desteğini artırır, bölümler yeni taşıma türlerinin ve araç modellerinin kilidini
açar. Bir şehrin dönemi bitince sıradaki şehirden teklif gelir (İstanbul → Ankara → İzmir).

## 2. Hedefler / hedef olmayanlar / kaçınılacaklar

**Hedefler**
- Kariyerde oyuncu her an hangi vaatleri tuttuğunu, hangilerinin ne kadar kaldığını görür.
- Her bölüm kısa bir sahneyle açılır (manşet + danışman notu, tr ve en).
- Kariyer kısıtlı bir türler/modeller kümesiyle başlar; bölümler yenilerini açar.
- Şehirler kariyerde sırayla açılır; bu ilerleme kayıtlardan bağımsız, oyun genelinde kalıcıdır.
- Menüde **Kariyer** ve **Serbest** ayrı seçeneklerdir.

**Hedef olmayanlar (bu plan)**
- Seçim kaybetme, görevden alınma, oyun sonu (kullanıcı kararı: kaybetme yok).
- Eğitim / öğretici (ayrı plan). Steam başarımları (sonra; vaat ve bölüm olayları buna uygun yazılır).
- Seslendirme, animasyonlu ara sahne, karakter portreleri.
- Ankara ve İzmir için ayrı oyun kuralları; aynı sistem, farklı içerik.

**Kaçınılacaklar (çalışsa bile başarısızlık)**
- **Takılıp kalma:** oyuncunun bir vaadi tutamadığı için hikâyenin ilerlemediği durum. Süre dolunca
  bölüm her koşulda kapanır ve ödülü verir.
- **Bedava tik:** oyuncu hiçbir şey yapmadan tutulan vaat (başlangıçta zaten tutulmuş ya da yalnız
  beklemekle tutulan). Test, o şehrin taze kariyerinde hiç hat yapmadan bölümün tamamını (730 gün)
  yürütür ve vaatlerin tutulmadığını doğrular. *(Claude'un kararı: beklemek de bedava sayılır.)*
- Ne yapılacağı belirsiz vaat. Her vaat ölçülebilir ve ilerlemesi sayıyla görünür ("%12 / %25").
- Serbest oyunun, mevcut kayıtların ya da bugünkü ağdaki hatların bozulması. Kilit, mevcut hatları
  ve araçları asla durdurmaz ya da silmez.

## 3. Kısıtlar

- Unity 6000.6, URP, UI Toolkit; simülasyon deterministik ve Unity'siz test edilebilir (Peron.Simulation).
- Oyuncuya görünen her metin `strings.csv`'de (tr + en); kodda Türkçe literal yok (NoHardcodedTextTests).
- Kayıt formatı 2'den **3**'e çıkar; 2 → 3 geçişi zorunlu, eski kayıtlar açılmalı.
- Serbest oyun (Boş şehir / Bugünkü ağ) bugünkü gibi kalır: kilit yok, vaat yok, meclis yok.
- Kariyer her şehirde o şehrin bugünkü ağıyla başlar (Plan 9 kararı).

## 4. Yaklaşımlar (içeriğin nerede durduğu)

1. **Kod içinde katalog (seçilen).** Bölümler ve vaatler, `VehicleCatalog` gibi bir C# tablosu
   (`CareerCatalog`); metinler `strings.csv`'de anahtarla. Yanlış ilçe adı, eksik metin anahtarı,
   başlangıçta zaten tutulmuş vaat testte yakalanır. Projedeki diğer kataloglarla aynı düzen.
   İçerik değişikliği derleme ister.
2. Şehir paketinde `career.json`. İçerik koddan ayrılır, ileride mod desteğine açık; hatalar oyun
   açılınca çıkar, ayrı doğrulama testi gerekir.
3. ScriptableObject varlıkları. Editörde düzenlenebilir; testler editöre bağımlı, projede hiç
   kullanılmamış bir düzen.

Kullanıcı 1'i seçti: ~36 vaatlik içerik için testle yakalanan hatalar esneklikten değerli; içerik
büyürse 2'ye geçiş kolay.

## 5. Tasarım

### 5.1 Bölüm ve vaat

- **Bölüm:** sıra no (1–4), sahne metin anahtarları (manşet, danışman notu), 3 vaat, ödül listesi.
- **Süre:** bölüm başladığı günden itibaren **2 oyun yılı (730 gün)** sürer. Kariyerin 1. bölümü
  oyunun ilk günü başlar.
- **Vaat bir kez tutulunca tutulmuş kalır** (sonradan değer düşse de geri alınmaz).
- **Erken geçiş:** 3 vaatten **2'si** tutulunca vaat listesinde **"Yeni döneme geç"** düğmesi çıkar.
  Oyuncu isterse üçüncüyü (bonus) beklemeye devam eder, isterse hemen geçer. 3'ü de tutulursa bölüm
  kendiliğinden kapanır.
- **Süre dolunca:** bölüm her koşulda kapanır (takılıp kalma yok).
- **Kapanışta:** ödüller **her durumda** verilir (bir sonraki bölümün vaatleri ödüllere dayanabilir).
  Tutulan her vaat kapanışta değil **tutulduğu an** desteğe **+5** verir; kapanışta tutulmamış her vaat
  **−3**. Destek 0–100 arasında kırpılır (Plan 9'daki `CareerState.Support`).
- Kapanan bölüm bir sonrakini başlatır: sahne kartı açılır, yeni süre o günden sayılır.
- 4. bölüm kapanınca şehir **tamamlanır**: "dönem sonu" sahnesi, sıradaki şehir oyun genelinde açılır
  (5.5). Kayıt serbestçe oynanmaya devam eder: meclis ve destek sürer, yeni vaat gelmez.

### 5.2 Vaat türleri

Hepsi simülasyonun zaten ölçtüğü değerlerden; her gün sonunda (`SimulationState.AdvanceDay` sonrası)
ve yıl sonunda değerlendirilir. Gösterilen ilerleme "şu an / hedef" biçimindedir.

| Tür | Tutulma koşulu | İlerleme metni |
|---|---|---|
| **İlçe** (ilçe, oran) | ilçe nüfusunun açık hatların durak etki alanındaki payı ≥ oran | "%12 / %25" |
| **Yolcu** (sayı) | `LastRiders.TotalDailyRiders` ≥ sayı | "0,95 / 1,2 milyon" |
| **Mali** (₺) | bölüm içinde biten bir yılın işletme kârı (gelir − gider) ≥ hedef | "Geçen yıl 1,2 / 3 milyar ₺" |
| **Destek** (oran) | halk desteği ≥ oran | "%58 / %65" |
| **Tür** (tür) | bölüm içinde bu türde bir proje **meclisten geçer** | "Henüz yok" |
| **Proje** (adet) | bölüm içinde meclisten geçen proje sayısı ≥ adet | "1 / 3" |

Mali vaat bir kâr **hedefidir** *(Claude'un kararı)*: bugünkü İstanbul ağı işletmede zaten kârda (duman
testinde 31 günde ≈ +106 milyon ₺), "zarar etme" beklemekle tutulurdu; yatırımı düşmek de proje
yapılmayan yılda işe yaramaz. Hedef, taze ağın bekleme kârının belirgin üstünde seçilir (yolcu artırmak gerekir).
Destek vaatlerinin eşiği taze ağın destek hedefinin (Plan 9 `CareerState.Target`) üstünde seçilir.
Tür ve Proje vaatleri **meclis kabulünde** sayılır, açılışta değil *(Claude'un kararı)*: inşaat 30–160+
gün sürer; açılışa bağlamak geç kabul edilen projeyi kendi bölümünden kaçırır ve önceki bölümün
projesini sonrakine yazar. Kabul oyuncunun eylemidir ve hemen geri bildirim verir.

İlçe kapsaması Plan 9'daki `CareerState.Coverage` ile aynı yöntemi ilçe hücreleriyle sınırlar
(hücre merkezi ilçe sınırı içinde). "Açık hat" yalnız açık hatlardır; inşaattaki hat sayılmaz.

### 5.3 Kilitler

- **Kariyer başlangıç kümesi:** türler Metro, Metrobüs, Banliyö, Vapur; modeller her türün Ekonomik ve
  Standart modeli.
- **Tür kilidi** yalnız **yeni hat çizmeyi** engeller. Bugünkü ağdan gelen tramvay ve füniküler hatları
  çalışmaya devam eder; depoları, araçları, sefer ayarı kullanılabilir.
- **Model kilidi** yalnız **satın almayı** engeller. Elde olan araç kullanılır, atanır, satılabilir.
  Bugünkü ağla bedava gelen araçlar kilitli modelden olsa da çalışır.
- Arayüz: kilitli tür düğmesi araç çubuğunda soluk + kilit simgesi; tıklanınca bildirim "Bu tür
  {bölüm adı} ile açılır". Depo panelinde kilitli modelin "Al" düğmesi kapalı, yanında aynı açıklama.
- Kural oyun katmanında da uygulanır (yalnız arayüzde değil): kilitli türle çizim başlamaz, kilitli
  model alınmaz.
- Kilitler kayıt başınadır. Her şehrin kariyeri başlangıç kümesiyle başlar.

### 5.4 İçerik (İstanbul; Ankara ve İzmir aynı kalıpla)

Bugünkü ağda durağı olmayan ilçeler (ilçe vaatleri bunlardan ya da kapsaması düşük ilçelerden seçilir):
İstanbul: Adalar, Beykoz, Gebze, Çatalca, Çayırova, Şile. Ankara: Akyurt, Elmadağ, Gölbaşı,
Kahramankazan, Pursaklar. İzmir: Foça, Güzelbahçe, Menderes, Seferihisar, Urla, Yunusemre.

İstanbul taslağı (bugünkü ağda günlük yolcu ≈ 950 bin):

| Bölüm | Sahne | Vaatler | Ödül |
|---|---|---|---|
| 1 · Yeni başkan | "Yeni başkan göreve başladı" | Beykoz'u ağa bağla (%25) · Günde 1,0 milyon yolcu · Yıllık kâr 3 milyar ₺ | Tramvay |
| 2 · Doğu yakası | "Doğu yakası raylı sistem bekliyor" | İlk tramvay projesini meclisten geçir · Gebze'yi ağa bağla (%20) · Halk desteği %65 | Büyük modeller |
| 3 · Karadeniz kıyısı | "Kıyı ilçeleri sırada" | Şile'yi ağa bağla (%20) · Günde 1,3 milyon yolcu · Halk desteği %70 | Füniküler + hızlı banliyö (Doğan) |
| 4 · Büyük İstanbul | "Batı ucu unutulmasın" | Çatalca'yı ağa bağla (%20) · Bu dönemde 3 projeyi meclisten geçir · Günde 1,6 milyon yolcu | Dönem sonu; Ankara açılır |

Yeni araç modeli eklenmez *(Claude'un kararı)*: katalogda tek "hızlı" model banliyö Doğan'dır; tek başına
zayıf bir ödül olduğu için füniküler ile birlikte verilir, Büyük modeller 2. bölüme kayar.

Sayılar ilk tahmindir; denge oyunla ayarlanır. (2026-12-01 denge ayarı: Ankara ve İzmir hedefleri İstanbul'la aynı
orana çekildi — bugünkü yolcunun ~+%6/+%35/+%70'i, bugünkü yıllık kârın ~2,3 katı. Izgarada nüfusu olmayan Elmadağ,
Foça, Menderes, Urla yerine Kahramankazan, Menemen, Buca, Karabağlar; her ilçe vaadinde ilçe nüfusu en az 5000.)
Ankara ve İzmir'in 4'er bölümü aynı vaat türleriyle
yazılır, o şehrin boş ilçelerini ve ağ büyüklüğünü kullanır. İzmir'in son bölümü kariyerin sonudur
(teşekkür sahnesi).

### 5.5 Kariyer profili (oyun geneli)

- `persistentDataPath/career-profile.json`: sürüm + tamamlanan şehirler listesi.
- Kariyerde açık şehirler: İstanbul her zaman; tamamlanan her şehrin sıradaki şehri.
- Şehir tamamlanınca profile yazılır (kayıt kaydedilmemiş olsa da).
- Dosya yok ya da bozuksa: yalnız İstanbul açık sayılır, hata loglanır, oyun sürer.
- Serbest oyunda her şehir her zaman açıktır (bugünkü gibi).

### 5.6 Arayüz

**Bölüm kartı (sahne):** yıl sonu raporu gibi ortada açılır ve oyunu durdurur. İçinde manşet, danışman
notu ve vaatler var, altında "Göreve başla" düğmesi. Yıl sonu raporuyla aynı anda düşerse önce rapor,
sonra kart.

```
┌─ KENT GAZETESİ · 3. yıl ───────────────────┐
│  "Doğu yakası raylı sistem bekliyor"       │
│  Danışman: Sancaktepe ve Sultanbeyli hâlâ  │
│  otobüse mahkûm. Bu dönem oraya uzanalım.  │
│                                            │
│  Vaatler                                   │
│  ☐ Gebze'yi ağa bağla                      │
│  ☐ Halk desteği %65                        │
│  ☐ İlk tramvay projesini aç                │
│                           [ Göreve başla ] │
└────────────────────────────────────────────┘
```

**Vaat listesi (HUD, yalnız kariyer):** daraltılabilir küçük panel: bölüm adı, kalan süre, her vaat için
☐/☑ ve ilerleme metni; 2 vaat tutulunca "Yeni döneme geç" düğmesi. Vaat tutulunca bildirim
"Vaat tutuldu: … (+5 destek)". Yeri hat listesi ve araç çubuğuyla çakışmayacak biçimde kurucunun kararı.

**Yıl sonu raporu:** kariyer bloğuna "Vaatler: 2 / 3 tutuldu" satırı.

**Ana menü:**
```
  Yeni oyun:  [ Kariyer ]  [ Serbest ]

  Kariyer:  İstanbul ✓ tamamlandı   Ankara        İzmir 🔒
  Serbest:  şehir seçimi + [ Bugünkü ağ ] [ Boş şehir ]
```
Plan 9'un geçici "Kariyer" mod düğmesi kalkar. Kayıt listesinde kariyer kaydı "Kariyer · 2. bölüm"
gösterir.

### 5.7 Kayıt (format 3)

- Yeni alanlar: bölüm no, bölüm başlangıç günü (mutlak gün), vaatlerin tutuldu bayrakları, bölüm içi
  sayaçlar (açılan proje, açılan türler, kârlı yıl), açık türler ve modeller, şehir tamamlandı mı.
- **2 → 3 geçişi:** serbest kayıtta yeni alanlar boş. Plan 9 kariyer kayıtları kilitsiz oynandığı için
  **her şey açık** kabul edilir ve 1. bölüm kaydın günüyle başlar.
- Bozuk değerler (bölüm no aralık dışı, bilinmeyen tür/model) kaydı "bozuk" yapar (Plan 8 kuralı).

### 5.8 Duman testi

`-smoketest career <city>` (Plan 9) genişler: kariyer başlar, bölüm kartı açılır ve kapatılır, vaat listesi
görünür, kilitli türle çizim reddedilir. Bir vaadin tutulmasını ve bölüm geçişini doğrulayan ayrı bir
simülasyon testi yazılır (oyuncu yerine test kodu tutar).

## 6. Kurucuya kalanlar

- Vaat listesinin HUD'daki yeri ve görünümü; bölüm kartının stili (Theme.uss içinde).
- Sahne metinlerinin yazımı (tr ve en), Ankara ve İzmir'in 8 bölümünün içeriği (5.4 kuralıyla).
- Vaat sayılarının dengesi (5.4 tablosu başlangıç noktasıdır).
- Katalog sınıflarının adları ve kodun hangi assembly'de duracağı (değerlendirme Simulation'da, metin
  ve arayüz Game/UI'de, mevcut düzene uygun).
