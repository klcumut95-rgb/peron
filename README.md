# Peron

Gerçek Türk şehirlerinin stilize 3D maketinde toplu taşıma ağı kurma oyunu.

**Tarayıcıda oyna:** https://umutkılıç.com/portfoy/peron/

- Unity: **6000.7.0f1 LTS** (URP), hedef: Windows / Steam ve web (WebGL)
- Tasarım: `docs/specs/`, planlar: `docs/plans/`
- Lisans: kod ve özgün varlıklar [MIT](LICENSE). Üçüncü taraf veriler MIT kapsamında değildir, kendi lisanslarıyla gelir: şehir paketleri OpenStreetMap (ODbL 1.0) ve GHSL (CC BY 4.0) verisinden türetilir, Inter yazı tipi SIL OFL 1.1'dir. Ayrıntılar ve atıflar: [docs/lisanslar.md](docs/lisanslar.md)

## Kendin aç

1. Repoyu klonla. Büyük dosyalar Git LFS ile tutuluyor; Git for Windows LFS'yi zaten içerir.
2. Unity Hub'a **6000.7.0f1 LTS** sürümünü kur ve projeyi **Add → Add project from disk** ile ekle.
3. `Assets/Peron/Scenes/Boot.unity` sahnesini açıp ▶ Play'e bas.

## Betikler (PowerShell)

| Komut | İş |
|---|---|
| `. tools/unity.ps1; Invoke-Unity -UnityArgs @('-quit') -LogFile Logs/open.log` | Projeyi batch modda açar |
| `tools/run-tests.ps1` | EditMode testlerini çalıştırır (`TestResults/editmode.xml`) |
| `tools/build-windows.ps1` | Windows build + duman testi (`Builds/Windows/Peron.exe`) |

Web sürümü: editörde **Peron → Web Sürümünü Derle** (çıktı `Builds/WebGL`), ya da komut satırında
`-executeMethod Peron.EditorTools.BuildScript.BuildWebGLBatch`.
