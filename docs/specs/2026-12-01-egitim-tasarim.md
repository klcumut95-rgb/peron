# Eğitim (öğretici) — Tasarım (Plan 11)

## Niyet
Ana tasarım §5.4: "Eğitim: ilk şehirde adım adım, etkileşimli öğretici". Yeni oyuncu ilk hattını çizip
araç atayana ve ilk yolcusunu görene kadar elinden tutulur. Kullanıcı kararları Claude'a bıraktı
("kararları sen ver"); aşağıdakiler Claude'un kararlarıdır.

## Hedefler / hedef olmayanlar
- Hedef: menüde **Eğitim** düğmesi; İstanbul boş şehirde (50 milyar) 10 adımlık, koşulla ilerleyen rehber.
  Her adım bir eylem ister ve oyuncu o eylemi yapınca kendiliğinden ilerler; yalnız bilgi adımlarında "Devam".
- Hedef: ilgili düğme vurgulanır (`tutorial-highlight` sınıfı, ad önekiyle bulunur).
- Hedef: "Eğitimi atla" her an; bitince "Serbest oyuna devam" ya da "Ana menü".
- Hedef olmayan: kariyer/meclis öğretimi (kariyer bölüm kartı ve danışman zaten anlatıyor), seslendirme.
- Kaçınılacak: oyuncuyu kilitlemek. Eğitim girdiyi engellemez; yalnız yol gösterir.

## Yaklaşımlar
1. **Koşul tabanlı adım listesi (seçilen):** Game katmanında saf veri — adım = metin anahtarı + tamamlanma
   koşulu (`TutorialFacts` üzerinde yüklem) + vurgulanacak ad öneki. Test edilebilir, motorsuz.
2. Olay tabanlı (her eylem olay yayınlar): her sisteme kanca gerekir, dağınık.
3. Senaryolu sahne (kayıtlı durum): esnek değil, oyuncu sapınca kırılır.

## Adımlar
| # | Anahtar | Tamamlanma | Vurgu |
|---|---|---|---|
| 1 | welcome | Devam | — |
| 2 | camera | Devam (kamera: sürükle/tekerlek/WASD anlatılır) | — |
| 3 | heatmap | ısı haritası açık | `heatmap-btn` |
| 4 | mode | çizim başladı ve tür Metro | `tool-mode-metro` |
| 5 | stations | taslakta ≥ 3 durak | — |
| 6 | build | ağda ≥ 1 hat | — |
| 7 | depot | ≥ 1 depo | `line-depot-build-` |
| 8 | buy | depolarda ≥ 1 araç | `depot-buy-` |
| 9 | assign | hatlarda ≥ 1 araç | `depot-line-` |
| 10 | run | hız > 0 ve günlük yolcu > 0 | `hud-speed-1` |
| 11 | done | bitiş ekranı | — |

Koşullar geriye düşmez: adım bir kez tamamlanınca ilerlenir (oyuncu sonra hattı silse de).
Bir koşul baştan sağlanıyorsa adım atlanır (ör. ısı haritası zaten açık).

## Arayüz
`Tutorial.uxml`: ekranın üst ortasında küçük panel — "Eğitim · 4/11", başlık, gövde metni, "Devam"
(yalnız bilgi adımlarında), "Atla". Bitişte "Serbest oyuna devam" ve "Ana menü". Panel tıklamayı
haritaya geçirmez (PointerBlockers). Eğitim bitince/atlanınca `PlayerPrefs` `tutorial.done=1`.

## Başlatma
`StartMode.Tutorial` (İstanbul, boş ağ, 50 milyar, kariyer yok). Kayıt modu "Tutorial" yüklenebilir ama
eğitim paneli yalnız yeni oturumda açılır. Menüde `menu-tutorial` düğmesi.

## Test ve duman
EditMode: adım ilerlemesi, atlama, geriye düşmeme, baştan sağlanan koşul, metin anahtarları tr+en.
Duman: `-smoketest tutorial istanbul` — eylemleri programla yapar, bütün adımlar tamamlanmalı.
