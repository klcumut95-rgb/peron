# Hat kaldırınca iade ve 50 milyar başlangıç — kısa tasarım

**Durum:** onaylandı (2026-11-21). Küçük değişiklik.

## Amaç ve neden
Kullanıcı bir hattı belirledikten sonra onu "komple kaldırabilmek" ve parasının bir kısmını geri almak istiyor;
yanlış ya da gereksiz hat bütçeyi kalıcı yakmasın. Başlangıç bütçesi de daha rahat bir başlangıç için büyüyor.

## Kararlar (kullanıcı)
- Hat kaldırılınca hattın inşaat parasının **%70'i** bütçeye eklenir.
- Hattaki araçlar satılmaz, **kendi depolarına boşta döner** (bugünkü davranış). Depo yerinde kalır.
- Başlangıç bütçesi **20 milyar → 50 milyar ₺**.
- Hat paneli "sekmeleri" şimdilik olduğu gibi kalır (yeni sekme yok).

## Kararlar (Claude'un önerisi, onaylandı)
- Hat açılırken **ödenen** inşaat parası hatta kaydedilir; iade bunun %70'i (tamsayı, aşağı yuvarlanır). Kaldırırken
  bugünkü fiyattan yeniden hesaplanmaz (fiyat ayarı değişince iade kaymasın). Ödeme yapılmadan eklenen hatların
  (testler, araç demo ağı) kayıtlı tutarı 0'dır.
- Kaldırmanın iki yolu (hat panelindeki "Hattı kaldır" ve Delete tuşu) **tek işlemi** kullanır; ikisi de iade verir.
  Kullanılmayan duraklar bugünkü gibi silinir (depolu durak kalır).
- Düğme iadeyi önceden gösterir: "Hattı kaldır · +1.234.000.000 ₺"; iki tıklamalı onay aynen kalır. Bildirim:
  "Hat kaldırıldı · +1.234.000.000 ₺".
- Göstergede 50 milyarlık bütçenin sığdığı denetlenir.

## Approaches
- **Ödenen tutarı hatta kaydet (seçilen):** iade her zaman gerçek harcamaya bağlı.
- Kaldırırken bugünkü fiyattan yeniden hesapla: daha az durum ama fiyat ayarı değişince iade de değişir.

## Kapsam dışı
- Hat yönetim sekmesi; mevcut şehir ulaşım ağlarının eklenmesi (ayrı iş, sonra konuşulacak).
- Araçların ya da deponun otomatik satışı.

## Testler
%70 iadenin hesaplanması; Delete yoluyla kaldırmanın da iade vermesi; araçların depoya dönmesi ve bütçenin yalnız iade
kadar artması; yeni başlangıç bütçesi; düğme/bildirim metinleri tr/en. Sonra build + 9 duman testi.
