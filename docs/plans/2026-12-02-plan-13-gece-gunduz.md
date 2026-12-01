# Plan 13 — Gece/gündüz

**Goal:** Her oyun günü sabah–akşam–gece döngüsü; gece bina ve hat ışıkları; ayardan kapatılabilir.
**Spec:** `docs/specs/2026-12-02-gece-gunduz-tasarim.md`
**Global Constraints:** Öğle görünümü bugünkü sahneyle birebir aynı; ayrı ışık kaynağı yok (performans);
emisyon varyantı build'e Resources/PeronMaterials/Lit.mat üzerinden girer; metinler strings.csv'de (tr+en).

## Review Focus
1. DayCycle.Evaluate sürekli (0 ve 1 aynı), NaN yok, öğle = bugünkü değerler.
2. Duraklatınca döngü durur; ayar kapalıyken sabit öğle.
3. Emisyon yalnız bina ve hat (Glow) malzemelerinde; zemin/deniz aynı renkte olsa da parlamaz.
4. Her kare ortam SH'si yalnız görünüm değişince kurulur.

### Task 1: Game — DayCycle, SimulationClock.DayFraction, GameSettings.DayNight
- `Game/DayCycle.cs`: `DayLook` (güneş/dolgu/ortam/gök rengi, Night 0–1), `Evaluate(frac)`, `Noon`, anahtar kareler.
- Tests `Simulation.Tests/DayCycleTests.cs`.

### Task 2: Presentation — WorldStyle.ApplyLook, Materials.Glow/Windows + SetNight, DayNight sürücüsü, ses
- `Presentation/DayNight.cs` (GameSession bileşeni), AudioDirector.SetNight (uğultu %30 kısılır).
- Tests `Presentation.Tests/DayNightTests.cs`.

### Task 3: Ayar düğmesi, metinler, `-smoketest night istanbul`, build-windows.ps1
