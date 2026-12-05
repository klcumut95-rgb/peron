# Steam'e hazırlık — senin yapacakların

Kod tarafı hazır (Plan 14). Aşağıdakiler Steamworks hesabıyla yapılır; sırasıyla:

## 1. App ID
1. Steamworks'te uygulamayı oluştur (100 $), App ID ve Depot ID'yi al (Depot genelde App ID + 1).
2. `Assets/Peron/Resources/steam.json` → `{ "appId": <App ID> }` yap, build al.
   - 480 (Spacewar) kaldıkça oyun Steam üzerinden yeniden başlatılmaz; geliştirme için.
   - Gerçek App ID ile Steam dışından açılan oyun kendini Steam üzerinden yeniden başlatır.
3. Steam açıkken build'i Steam'siz denemek için `Builds/Windows/steam_appid.txt` içine App ID yaz
   (bu dosya yüklenmez, git'e de girmez).

## 2. Başarımlar
Steamworks → Uygulama → Stats & Achievements → Achievements; `basarimlar.md`'deki her satırı gir
(API Name birebir aynı olmalı). Simgeleri (64×64 açık + gri kilitli) yükle. **Publish** etmeyi unutma.

## 3. Steam Cloud (Auto-Cloud)
Steamworks → Cloud:
- Byte quota: 100 MB, dosya sayısı: 50.
- Root Paths (iki satır; şirket adı Unity Player Settings'te "Peron Studio"):
  - Root = `WinAppDataLocalLow`, Subdirectory = `Peron Studio/Peron/saves`, Pattern = `*.json`, OS = Windows, Recursive = hayır
    (kayıtlar; .tmp/.bak yedekleri bilerek dışarıda).
  - Root = `WinAppDataLocalLow`, Subdirectory = `Peron Studio/Peron`, Pattern = `career-profile.json`, OS = Windows,
    Recursive = hayır (kariyer ilerlemesi: açılan şehirler).
- Kayıt dosyaları atomik yazılıyor; kodda ek iş yok.

## 4. Yükleme (SteamPipe)
1. steamcmd'yi indir (Steamworks SDK `tools/ContentBuilder/builder/steamcmd.exe` ya da Valve'ın sitesi).
2. `powershell -File tools\build-windows.ps1` (16 duman testi geçmeli). `-Version` verdiysen değişen
   `ProjectSettings/ProjectSettings.asset`'i commit'le.
3. `powershell -File tools\steam-upload.ps1 -AppId <App> -DepotId <Depot> -User <hesap> -SteamCmd <steamcmd.exe> -Preview`
   - `-Preview` yalnız dener, yüklemez; `Builds/steam/output` altındaki listede `*_DoNotShip*` /
     `*_ButDontShipItWithYourGame*` klasörlerinin olmadığını kontrol et, sonra `-Preview`'suz çalıştır.
   - Build Steamworks → Builds'te görünür; `default` dalına sen alırsın (SetLive boş bırakıldı).
4. Sürüm: `tools\build-windows.ps1 -Version 0.2.0` sürümü ayarlar; menünün sol altında "Erken Erişim 0.2.0" görünür.

## 5. Mağaza (sende)
Kapsül görseller ve ekran görüntüleri hazır: [magaza/](magaza/README.md) (hangi dosya hangi alana). Kalan: fragman, açıklama,
AI içerik açıklama formu (sesler ve görseller kodla üretildi; yapay zekâ ile üretilmiş varlık yok), Coming Soon sayfası.
