# Plan 6 — Hat kaldırınca iade ve 50 milyar başlangıç

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kaldırılan hattın ödenen inşaat parasının %70'i bütçeye döner; başlangıç bütçesi 50 milyar ₺ olur.

**Architecture:** `Line` açılırken ödenen tutarı (`PaidCost`) taşır. Kaldırma tek bir işlemde toplanır:
`Construction.RemoveLine` hattı siler, kullanılmayan durakları temizler, iadeyi öder ve tutarı döner. Hat paneli
(GameUi) ve Delete tuşu (LineEditor) bu işlemi çağırır; düğme ve bildirim iadeyi gösterir.

**Tech Stack:** Unity 6000.6.10f1, C# 9, UI Toolkit, NUnit EditMode.

**Spec:** `docs/specs/2026-11-21-hat-kaldirma-iade-tasarim.md`

## Global Constraints
- İade = `PaidCost * 70 / 100` (long, aşağı yuvarlanır). Bugünkü fiyattan yeniden hesaplanmaz.
- Ödeme yapılmadan `TransitNetwork.AddLine` ile eklenen hatlarda `PaidCost = 0`.
- Araçlar satılmaz, depoya boşta döner; depo kalır; depolu durak kalır (mevcut `RemoveLine`/`RemoveUnusedStations`).
- `Treasury.DefaultStartingBalance = 50_000_000_000`.
- Metinler: `line.delete` → "Hattı kaldır · +{0} ₺" / "Remove line · +{0} ₺"; `msg.line_removed` → "Hat kaldırıldı · +{0} ₺" / "Line removed · +{0} ₺". `{0}` = `Fmt.Count(refund, lang)`. Onay metni (`line.delete_confirm`) aynen kalır.
- Test: `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Peron\tools\run-tests.ps1`; build: `tools\build-windows.ps1` (9 duman testi).

## Review Focus
1. Delete tuşuyla kaldırma da iade verir (iki yol tek işlem) — Görev 1 `LineEditor_RemoveLatestLineAt_Refunds`.
2. Aynı hat iki kez kaldırılamaz / iade iki kez ödenmez — Görev 1 `RemoveLine_Twice_SecondFails`.
3. Araçlı hat kaldırılınca bütçe yalnız iade kadar artar (araç parası dönmez) — Görev 1 `RemoveLine_WithVehicles_OnlyRefund`.
4. Hat paneli kapalıyken gelen kaldırma onayı bir şey yapmaz — mevcut `Lines.Shown` korumasıyla kalır.
5. 50 milyar Hud bütçe göstergesine sığar — Görev 2 build ekran görüntüsünde kontrol.

---

### Task 1: Ödenen tutar, tek kaldırma işlemi, iade

**Files:**
- Modify: `Assets/Peron/Simulation/Line.cs`, `Simulation/Construction.cs`, `Game/LineEditor.cs`, `Game/LinePanelModel.cs`, `Presentation/GameInput.cs:107`, `UI/GameUi.cs:261-268`, `UI/LinePanelView.cs:212`, `Localization/strings.csv`
- Test: `Simulation.Tests/CostTests.cs`, `Simulation.Tests/LineEditorTests.cs`, `Simulation.Tests/LinePanelModelTests.cs`, `Presentation.Tests/LinePanelViewTests.cs`

**Interfaces:**
- Produces: `Line.PaidCost { get; internal set; }` (long); `Construction.RefundPercent = 70`;
  `Construction.Refund(Line l) -> long`; `Construction.RemoveLine(TransitNetwork n, Treasury t, LineId id) -> long?`
  (null = hat yok; değilse ödenen iade); `LineEditor.RemoveLatestLineAt(StationId s, out long refund) -> bool`;
  `LinePanelModel.Refund` (long).

- [ ] **Step 1: Kırmızı testler**
  - `CostTests.TryBuildLine_RecordsPaidCost`: `TryBuildLine` sonrası `GetLine(id).PaidCost == LineCost(...)` ve `== başlangıç − bakiye`.
  - `CostTests.RemoveLine_RefundsSeventyPercent`: build → `RemoveLine` dönüşü `cost * 70 / 100`; bakiye `başlangıç − cost + iade`; `HasLine` false; kullanılmayan duraklar silinmiş.
  - `CostTests.RemoveLine_WithVehicles_OnlyRefund`: build + `TestFleet.Equip(n, t, id, 3)`; kaldırmadan önceki bakiye + iade = sonraki bakiye; depoda 3 araç boşta.
  - `CostTests.RemoveLine_Twice_SecondFails`: ikinci çağrı `null`, bakiye değişmez.
  - `CostTests.AddLine_WithoutPayment_RefundZero`: `n.AddLine` hattı → `RemoveLine` 0 döner.
  - `LineEditorTests.LineEditor_RemoveLatestLineAt_Refunds`: editörle hat çiz/onayla, `RemoveLatestLineAt(hub, out r)` → true, `r == cost*70/100`, bakiye arttı. Mevcut iki `RemoveLatestLineAt_*` testi `out _` ile güncellenir.
  - `LinePanelModelTests.LinePanel_Refund`: ödenmiş hat için `Refund == PaidCost*70/100`.
  - `LinePanelViewTests.LinePanelView_DeleteShowsRefund`: model Refund=1_234_000_000 → `line-delete` metni "Hattı kaldır · +1.234.000.000 ₺"; onaylı (armed) hâlde onay metni değişmez.
  - `CostTests.StartingBalance_IsFiftyBillion`: `Treasury.DefaultStartingBalance == 50_000_000_000` (Görev 2'de yeşile döner; bu görevde yazılmaz — bkz. Görev 2).

- [ ] **Step 2: Çalıştır** — Expected: derleme hatası (`PaidCost`, `RemoveLine`, `Refund` yok).

- [ ] **Step 3: Uygula**
  - `Construction.TryBuildLine` ödemeden sonra `n.GetLine(id).PaidCost = cost`.
  - `Construction.RemoveLine`: `HasLine` değilse null; iadeyi hesapla, `n.RemoveLine`, `n.RemoveUnusedStations`, `t.Earn(iade)`, iadeyi dön.
  - `LineEditor.RemoveLatestLineAt` artık `Construction.RemoveLine(_network, _treasury, …)` kullanır (kendi `RemoveUnusedStations` çağrısı kalkar; taslak düzeltme döngüsü kalır). Doc yorumundaki "(iade yok)" düzeltilir.
  - `GameInput:107`: başarıda `Notify(TextKeys.LineRemoved, Fmt.Count(refund, Loc.Language))`.
  - `GameUi.DeleteShownLine`: `Construction.RemoveLine(...)`; null ise yalnız `Lines.Hide()`; değilse Hide + aynı bildirim.
  - `LinePanelModel.Refund = Construction.Refund(line)`; `LinePanelView` silme düğmesi `Loc.Get("line.delete", Fmt.Count(m.Refund, lang))`.
  - `strings.csv`: `line.delete` ve `msg.line_removed` Global Constraints'teki metinlere.

- [ ] **Step 4: Çalıştır** — Expected: `TESTS … failed=0`.

- [ ] **Step 5: Commit** — `feat: hat kaldırınca %70 iade`

### Task 2: 50 milyar başlangıç, build

**Files:** Modify `Assets/Peron/Simulation/Treasury.cs:8`; Test `Simulation.Tests/CostTests.cs`

- [ ] **Step 1:** `CostTests.StartingBalance_IsFiftyBillion` yaz; çalıştır — Expected: FAIL (20_000_000_000).
- [ ] **Step 2:** `DefaultStartingBalance = 50_000_000_000`; testler — Expected: `failed=0` (bakiyeye sabit değerle bağlı test kırılırsa sabiti değil `DefaultStartingBalance`'ı kullanacak şekilde düzelt, ledger'a yaz).
- [ ] **Step 3:** `tools\build-windows.ps1` — Expected: 9/9 `ok=True`, `PERON_UI_OK … missing=0` (tr, en). `Logs/shots/ui-tr-1920x1080.png`'de bütçe "50.000.000.000 ₺" kesilmeden görünür.
- [ ] **Step 4: Commit** — `feat: başlangıç bütçesi 50 milyar`
