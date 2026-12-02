# Steam hazırlığı — Tasarım (Plan 14)

## Niyet
Ana tasarım §8–9: Steamworks.NET; başarımlar, Steam Cloud, overlay; `steam_appid.txt` yalnız geliştirmede;
SteamPipe `app_build`/`depot_build` VDF şablonları; sürüm numaralandırma. Kararlar Claude'un ("kararları sen ver").
Partner hesabı, App ID, mağaza sayfası ve yükleme kullanıcının; burada yalnız kod ve betikler hazırlanır.

## Kararlar
- **Steamworks.NET**, UPM git URL'siyle sabit sürüm etiketinden (MIT). Steam yoksa (istemci kapalı, test, -batchmode)
  oyun sessizce Steam'siz çalışır; hiçbir oyun akışı Steam'e bağlı değil.
- **App ID** tek yerde: `Assets/Peron/Resources/steam.json` → `{ "appId": 480 }` (480 = Valve'ın Spacewar test
  uygulaması). Gerçek App ID gelince yalnız bu dosya değişir. `RestartAppIfNecessary` yalnız appId ≠ 480 iken.
  `steam_appid.txt` build'e konmaz; geliştirmede proje köküne betik yazar (.gitignore'da).
- **Başarımlar** (saf kurallar `Game/Achievements.cs`, Steam'e `IAchievementSink` ile; Steam yoksa yerel no-op):
  | Kimlik | Koşul |
  |---|---|
  | `FIRST_LINE` | oyuncunun kurduğu bir hat hizmete açıldı |
  | `TEN_LINES` | boş şehirde aynı anda 10 açık hat |
  | `RIDERS_100K` / `RIDERS_1M` | boş şehirde günlük yolcu 100 bin / 1 milyon |
  | `TUTORIAL_DONE` | eğitim atlanmadan bitti |
  | `FIRST_YEAR` | bir yıl tamamlandı |
  | `FIRST_PROMISE` | ilk vaat tutuldu (kariyer) |
  | `ALL_PROMISES_CHAPTER` | bir bölümü 3/3 vaatle kapat |
  | `TERM_DONE` | bir şehirde 4. bölüm kapandı (şehir tamamlandı) |
  | `ISTANBUL_DONE` / `ANKARA_DONE` / `IZMIR_DONE` | kariyer şehri tamamlandı |
  Eşik başarımları yalnız boş şehirde (bugünkü ağ 30+ hat ve yüz binlerce yolcuyla hazır gelir).
  Adlar ve açıklamalar (tr+en) `docs/steam/basarimlar.md`'de; Steamworks panosuna kullanıcı girer.
- **Steam Cloud:** Auto-Cloud; kök `WinAppDataLocalLow`, alt yol `Peron Studio/Peron/saves` (`*.json`) ve
  `Peron Studio/Peron` (`career-profile.json`).
  Ayar panoda yapılır (belgede adım adım). Kod tarafında değişiklik yok (kayıtlar zaten atomik yazılıyor).
- **Overlay:** Steam açıkken overlay açılınca oyun duraklar (`GameOverlayActivated_t`), kapanınca eski hıza döner.
- **Sürüm:** `PlayerSettings.bundleVersion` = `0.1.0` (Erken Erişim). Ana menünün köşesinde küçük sürüm etiketi.
  `build-windows.ps1 -Version a.b.c` (Unity'ye `-peronVersion` olarak geçer); verilmezse var olanı korur.
- **SteamPipe:** `tools/steam/app_build.vdf.template`, `depot_build.vdf.template`, `tools/steam-upload.ps1
  -AppId -DepotId -User [-Preview]` (şablonları doldurur, `steamcmd +run_app_build` çağırır; steamcmd yolu parametre).
  Betik yükleme yapmaz, yalnız kullanıcı çalıştırınca yapar.

## Yaklaşımlar
1. **Steamworks.NET + saf başarım kuralları (seçilen)** — test edilebilir, Steam'siz çalışır.
2. Facepunch.Steamworks — daha rahat API ama Unity 6'da bakım belirsiz.
3. Steam'siz çıkış, sonra ekleme — Erken Erişimde başarımlar ve bulut kayıt beklenir; elendi.

## Test
EditMode: başarım kuralları (her koşul, tekrar açılmaz, eşikler), steam.json okuma/varsayılan, overlay duraklatma/geri
alma, sürüm etiketi. Duman: mevcut 16 duman testi Steam'siz geçmeye devam eder; `-smoketest ui` sürüm etiketini görür.
