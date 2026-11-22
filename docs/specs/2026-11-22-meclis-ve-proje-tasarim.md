# Meclis ve proje — tasarım (Plan 9)

Tarih: 2026-11-22 · Durum: taslak, kullanıcı onayı bekliyor

## 1. Amaç ve neden

Kariyer modunda oyuncu kendini **belediye başkanı** gibi hissetmeli: hat çizmek bir **proje hazırlamak**,
inşa etmek bir **projeyi meclisten geçirip hayata geçirmek** olmalı (kullanıcı: "kendini belediye başkanı
gibi hissetsin, proje sunsun, onları hayata geçirsin, hatlar oluştursun"). Bugün hat çizildiği anda kurulur
ve parası tek seferde düşer; bu tasarım çizim ile açılış arasına **sunum → meclis oylaması → yıllara yayılan
inşaat** adımlarını koyar.

Kariyerin ikinci parçası olan **ilerleme listesi** (şehir hedefleri, araç/tür/şehir kilitleri, menüde
Kariyer/Serbest) ayrı bir plandır (Plan 10) ve bu sistemin üstüne kurulur.

## 2. Hedefler / hedef olmayanlar / kaçınılacaklar

**Hedefler**
- Kariyerde çizilen hat bir **proje taslağı** olur; sunum kartında maliyet, inşaat süresi, beklenen
  günlük yolcu, hizmet ettiği ilçeler ve **meclis eğilimi** görünür.
- Meclis oylar; sonuç **açıklamalıdır** ("Kabul 18 – Ret 13 · İtiraz: km başına maliyet yüksek").
- Kabul edilen proje **inşaata** girer: haritada inşaat halinde görünür, yolcu taşımaz, parası inşaat
  süresince günlük taksitle ödenir, süre dolunca açılır.
- **Halk desteği** (0–100) hizmet kalitesine göre zamanla iner çıkar ve meclisi etkiler.
- Serbest oyun (Boş şehir / Bugünkü ağ) bugünkü gibi kalır: meclis yok, anında inşaat.

**Hedef olmayanlar (bu plan)**
- Hedef listesi, kilitler, şehir açma (Plan 10). Eğitim (ayrı plan).
- Seçimler, görevden alınma, kariyer kaybı (kullanıcı kararı: kaybetme yok).
- Meclis üyelerinin kişilikleri, parti dağılımı, pazarlık/ikna mini oyunu.
- Mevcut hatları uzatma/değiştirme projesi (bugün de yok).

**Kaçınılacaklar (çalışsa bile başarısızlık)**
- **Sürpriz ret:** oyuncunun önceden göremediği, rastgele ya da açıklanamayan sonuç. Sunum kartındaki
  eğilim gerçek sonucu söyler; oylama deterministiktir.
- Reddedilen projede paranın ya da çizimin kaybolması.
- Desteğin düşük kalıp oyuncuya hiçbir çıkış bırakmaması (en az bir ucuz, verimli proje geçebilmeli).
- Serbest oyunun ya da mevcut kayıtların bozulması.

## 3. Kısıtlar

- Simülasyon katmanı (`Peron.Simulation`, motor bağımsız, deterministik) meclisin ve desteğin hesabını taşır;
  arayüz yalnız gösterir. Aynı durum → aynı oy, test edilebilir.
- Kayıt formatı **1 → 2**: Plan 8'deki geçiş zinciri ilk kez kullanılır; format 1 kayıtları açılmaya devam
  eder (bütün hatlar "açık", destek başlangıç değeri, proje yok).
- Tüm metinler `Loc` üzerinden, tr + en.
- Mevcut kurallar aynen geçerli: coğrafya (800 m köprü dahil), maliyet formülü, depo/filo.

## 4. Yaklaşımlar

1. **İnşaattaki hat ağın içinde, durumu "inşaatta" olan bir hat** — *seçilen.* Kabulde ağa girer; durak
   paylaşımı, aktarma, depo kurma bugünkü kurallarla çalışır; talep modeli ve gelir onu yok sayar.
2. Projeler ağın dışında ayrı bekleme listesinde, açılışta ağa eklenir — durak paylaşımı, inşaat sırasında
   depo kurma, çakışan yeni hatlar için her şeyi iki kez yazmak gerekir; reddedildi.
3. Meclis yalnız arayüzde (betikli olay) — kaydedilemez, test edilemez, "sürpriz ret" riskli; reddedildi.

Meclis türü için kullanıcı **belediye meclisi oylaması**nı seçti (bakanlık/kredi başvurusu ve seçim
döngüsü yerine). Kaybetme için kullanıcı Claude'un önerisini seçti: görevden alınma yok, düşük destek
meclisi zorlaştırır.

## 5. Tasarım

### 5.1 Oyun kuralı: kariyer açık mı
- Oturumun bir kuralı olur: `Career` (açık/kapalı). Bu planda menüdeki başlangıç seçimine üçüncü seçenek
  eklenir: **"Kariyer"** = şehrin bugünkü ağıyla ve bugünkü ağın başlangıç bütçesiyle (70 milyar ₺) başlar
  + meclis açık. (Plan 10 bu seçeneği gerçek kariyer
  menüsüne dönüştürür.) Boş şehir ve Bugünkü ağ = serbest, meclis kapalı.
- Kural kayda girer.

### 5.2 Proje akışı
1. Oyuncu hattı bugünkü gibi çizer. Kariyerde "İnşa et" düğmesi **"Proje olarak sun"** olur ve
   **sunum kartını** açar (düzenlemeye dönülebilir).
2. Sunum kartı (bkz. 5.6): ad (otomatik: "<ilk durak ilçesi>–<son durak ilçesi> <tür>"), durak sayısı,
   uzunluk, kot, **maliyet**, **inşaat süresi**, **beklenen günlük yolcu**, **hizmet ettiği ilçeler**,
   **meclis eğilimi** (tahmini oy ve başlıca itirazlar), düğmeler: *Meclise sun* / *Düzenle* / *Vazgeç*.
3. *Meclise sun* → oylama hemen yapılır, sonuç kartta animasyonla gösterilir ve bildirim olur.
4. **Kabul:** hat ağa "inşaatta" durumuyla eklenir (yeni duraklar dahil); taksit başlar.
5. **Ret:** hiçbir şey ödenmez, çizim taslak olarak kalır ve düzenleme moduna dönülür. Aynı çizim
   (aynı durak dizisi, tür, kot) **30 gün** yeniden sunulamaz; değiştirilmiş çizim hemen sunulabilir.
6. Bütçe kontrolü sunumda yapılmaz, meclis kararına girer (5.4).
7. Aynı anda birden çok proje inşaatta olabilir. Taslak tektir (bugünkü çizim editörü): sunulmuş ya da
   reddedilmiş taslak dışında bekleyen ikinci bir taslak tutulmaz.

### 5.3 İnşaat
- **Süre** (oyun günü) = `max(30, ceil(uzunluk_km × gün/km))`, gün/km: yer altı 8, viyadük 5, yüzey 3;
  vapur hattı 30 gün sabit (iskele). Oyun günü 1× hızda ~60 sn olduğundan (yıl ≈ 6 saat) gerçek süreler
  kullanılamaz; 20 km'lik bir metro ≈ 160 gün ≈ 1× hızda 2,7 saat, 4× hızda 40 dk. Değerler ilk denge.
- **Ödeme:** toplam maliyet inşaat süresine bölünür, her gün bir taksit `Charge` edilir (bütçe eksiye
  düşebilir, bugünkü kural). `PaidCost` ödenen taksitlerin toplamıdır.
- İnşaattaki hat: haritada soluk + kesik çizgi ve "%NN" etiketi; **yolcu taşımaz, gelir getirmez**;
  durakları yalnız açık bir hattan da geçiyorsa hizmet verir. Depo kurulabilir, araç atanabilir; araçlar
  açılışa kadar çalışmaz ama işletme giderini öder (bugünkü filo gideri kuralı). *(Claude'un kararı — araç
  erken alınırsa gider erken başlar, bu oyuncunun tercihi.)*
- **Açılış:** son taksit ödendiği gün hat "açık" olur; bildirim "<ad> hizmete açıldı", halk desteğine
  tek seferlik **+3**.
- **İptal:** inşaattaki hat kaldırılabilir; ödenen taksitlerin %70'i döner (Plan 6 iade kuralı), kalan
  taksitler kesilir, kullanılmayan duraklar bugünkü hat kaldırma kuralıyla silinir. İptal edilen çizim için
  30 günlük bekleme yoktur (bekleme yalnız ret içindir).
- **Taksitler işletme gideri değildir:** yıl raporunda ayrı bir "Yatırım" satırı olarak görünür; halk
  desteğindeki kâr/zarar etkeni (5.5) ve rapordaki kâr/zarar **işletme** sonucudur
  (gelir − işletme gideri). Böylece çok inşaat yapılan yıl desteği düşürmez. Bütçe bakiyesi elbette
  taksitleri de içerir.
- **Talep ve kapsama yalnız açık hatlarla hesaplanır:** yalnızca inşaattaki hatlara ait duraklar
  `Catchment` / `DemandModel` hesabına girmez.
- Hat paneli inşaattaki hatta ilerleme, kalan gün ve kalan tutarı gösterir.

### 5.4 Meclis
- **31 üye.** Kabul için en az 16 oy.
- Her proje için 0–1 arası bir **onay oranı** hesaplanır; `kabul oyu = round(31 × oran)`. Deterministik:
  sunum kartındaki eğilim gerçek sonuçtur.
- Oran etkenlerin toplamıdır, 0–1'e kırpılır (ilk denge değerleri):
  - **Taban:** 0,20
  - **Halk desteği:** `0,40 × destek/100`
  - **Değer:** milyar ₺ başına beklenen ek günlük yolcu (`yolcu / (maliyet/1e9)`); 0 → 0, ≥ `V*` → +0,45,
    arası doğrusal. `V*` gerçek oyun verisinden ayarlanır: İstanbul bugünkü ağındaki açık hatların
    "milyar ₺ başına yolcu" değerlerinin medyanı (uygulayıcı hesaplar ve sabit olarak yazar).
  - **Mali durum:** bakiye − bu proje ve süren inşaatların kalan taksitleri ("taahhüt sonrası bakiye");
    ≥ 0 → 0; −10 milyar ₺ ve altı → −0,30; arası doğrusal.
  - **Yük:** `−0,04 × max(0, n − 2)`; n = oylanan proje dahil inşaattaki proje sayısı (üç proje
    aynı anda inşaatta olursa −0,04, dört olursa −0,08).
- **İtirazlar:** en çok eksi yazan iki etken metin olarak gösterilir (ör. `council.objection.value`
  "Yatırıma göre az yolcu", `council.objection.debt` "Belediye borca giriyor",
  `council.objection.support` "Halk desteği düşük", `council.objection.load` "Çok fazla süren inşaat").
  Oran ≥ 0,7 ise itiraz yerine destek gerekçesi gösterilir ("Güçlü destek").
- **Kabul testleri (denge bu iki koşulu sağlamak zorunda):**
  - *Çıkış her zaman var:* destek 0, borçsuz, değeri ≥ `V*` olan proje geçer (`0,20 + 0,45 = 0,65 → 20 oy`);
    İstanbul'da gerçek bir kısa, verimli hat (ör. bugünkü ağa eklenen 4–5 duraklı bir tramvay/metrobüs
    uzantısı) bu koşulda geçmelidir.
  - *Değersiz proje geçmez:* destek 55, yolcusu 0 olan proje reddedilir (`0,20 + 0,22 = 0,42 → 13 oy`).
- **Beklenen yolcu:** projenin açık ağa eklendiği varsayımıyla talep modelinden hesaplanan **ek** günlük
  yolcu (ağın toplam yolcusundaki artış). Kart açılırken bir kez hesaplanır; çizim değişince yenilenir.

### 5.5 Halk desteği
- 0–100, kariyer başında **55**. Kayda girer, HUD'da gösterilir (yalnız kariyerde).
- Her gün hedef değere doğru yavaşça kayar: `destek += (hedef − destek) / 60`.
- **Hedef** (0–100'e kırpılır):
  - `20 + 60 × kapsama` — kapsama: şehir nüfusunun açık hatların durak etki alanında kalan payı
    (`Catchment`), 0–1.
  - `− 15 × kalabalık payı` — talebi kapasitesini aşan açık hatların (`OvercrowdedLines`) açık hatlara oranı.
  - `+ 10` geçen yıl **işletme** kârı ettiyse, `− 10` işletme zararı ettiyse (ilk yıl 0; taksitler dahil değil).
  - Kapsama, açık hatların duraklarının etki alanlarının birleşimidir (çakışan hücre bir kez sayılır).
- Olaylar: hat açılışı +3 (tek seferlik). Ret desteği etkilemez.
- Kariyer "Bugünkü ağ" ile başladığı için başlangıç hedefi gerçek ağın kapsamasından gelir.

### 5.6 Arayüz
```
┌ Proje: Kadıköy–Kartal Metrosu ─────────────┐
│ 16 durak · 21,7 km · yer altı              │
│ Maliyet 38,4 milyar ₺ · inşaat 174 gün     │
│ Beklenen yolcu: +410 bin/gün               │
│ Hizmet: Kadıköy, Maltepe, Kartal           │
│ Meclis eğilimi: ████████████░░░ 19 – 12    │
│ İtiraz: Belediye borca giriyor             │
│      [ Meclise sun ] [ Düzenle ] [ Vazgeç ]│
└────────────────────────────────────────────┘
```
- Sonuç animasyonu: oy çubuğu dolar, "Kabul edildi" / "Reddedildi" damgası (mevcut hareket diliyle).
- HUD: kariyerde "Halk desteği %NN" ve yön oku (son 30 günün eğilimi).
- Yıl sonu raporu: "Yatırım" satırı (yıl içinde ödenen taksitler; serbest oyunda da gösterilir, orada 0);
  kariyerde destek değişimi ve yıl içinde açılan/kabul edilen/reddedilen proje sayısı.
- Hat listesinde inşaattaki hatlar "İnşaatta %NN" rozetiyle.

### 5.7 Kayıt (format 2)
- Yeni alanlar: `career` (bool), `support` (double), hat başına `status` (Open/Construction),
  `buildDaysTotal`, `buildDaysDone`, `totalCost`; reddedilen projelerin bekleme listesi (durak dizisi
  anahtarı + bitiş günü); destek eğilimi için son 30 günün değerleri.
- Geçiş 1 → 2: `career = false`, `support = 55`, bütün hatlar Open, `totalCost = paidCost`,
  bekleme listesi boş.

## 6. Uygulayıcıya bırakılanlar
- Sınıf/dosya adları; ilçe bilgisinin oyunda nasıl okunacağı (ilçe çokgenleri şehir paketindeki
  `geometry.json` içinde var, oyun şu an okumuyor — hücre → ilçe tablosu önerilir). İlçeler **yalnız ad
  için** kullanılır (kart, otomatik proje adı); oylamaya ya da desteğe ilçe bazında etki etmez.
- Etiketlerin ve animasyonların ayrıntısı (mevcut UI Toolkit dili ve renkleriyle).
- Denge sayıları ilk değerdir; testler formülü sabitler, sayılar oyun testinde ayarlanır.

## 7. Claude'un kararları (kullanıcı itiraz edebilir)
- Bu plan yalnız meclis + proje + inşaat + destek; hedef listesi ve kilitler Plan 10.
- Kariyer başlangıcı bugünkü ağ; menüye geçici "Kariyer" seçeneği.
- Oylama deterministik ve önceden gösterilir; 31 üye, 16 oyla kabul.
- Ödeme inşaat boyunca günlük taksit; reddedilen projeden para kesilmez; aynı çizim 30 gün bekler.
- İnşaat süreleri ve meclis/destek formüllerindeki sayılar (ilk denge).
- İnşaattaki hatta araç atanabilir ve gider öder.
- Taksitler işletme gideri sayılmaz, yıl raporunda ayrı "Yatırım" satırı; destekteki kâr/zarar işletme sonucu.
- Meclis değer eşiği `V*` gerçek İstanbul hatlarından ayarlanır; iki kabul testi dengeyi bağlar.
- Kariyer bütçesi bugünkü ağın bütçesi (70 milyar ₺); birden çok inşaat aynı anda, tek taslak.
- İptalde 30 gün bekleme yok; ilçeler yalnız ad için.
