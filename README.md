# Peron (çalışma adı)

Gerçek Türk şehirlerinin stilize 3D maketinde toplu taşıma ağı kurma oyunu.

- Unity: **6000.6.10f1** (URP), hedef: Windows / Steam
- Tasarım: `docs/specs/`, planlar: `docs/plans/`

## Betikler (PowerShell)

| Komut | İş |
|---|---|
| `. tools/unity.ps1; Invoke-Unity -UnityArgs @('-quit') -LogFile Logs/open.log` | Projeyi batch modda açar |
| `tools/run-tests.ps1` | EditMode testlerini çalıştırır (`TestResults/editmode.xml`) |
| `tools/build-windows.ps1` | Windows build + duman testi (`Builds/Windows/Peron.exe`) |
