using System;
using System.Linq;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Peron.Presentation
{
    /// <summary>
    /// Kodda tanımlı Input System eylemleri → kamera, hat düzenleyici ve oturum komutları.
    /// Sol tık durak, çift tık / Enter hattı aç, Backspace geri al, Esc iptal, Tab tür, 1-2-3 kot,
    /// Boşluk duraklat, +/- hız, H ısı haritası, Delete imleçteki duraktan son hattı sil.
    /// Kamera: sağ tık sürükle / WASD pan, tekerlek zoom, orta tık / Q-E döndür, R-F eğim.
    /// </summary>
    public sealed class GameInput : MonoBehaviour
    {
        public const float KeyPanPixelsPerSecond = 900f, KeyYawDegPerSecond = 90f, KeyTiltDegPerSecond = 45f;
        public const float DragYawDegPerPixel = 0.25f, DoubleClickSeconds = 0.3f, DoubleClickPixels = 8f;
        public const float MaxZoomStepsPerFrame = 3f;

        /// <summary>Tekerlek değeri → zoom adımı. Input System 1.20 varsayılanı çentik başına ±1; eski ±120 davranışı kırpılır.</summary>
        public static float ScrollToZoomSteps(float scrollY) =>
            float.IsNaN(scrollY) ? 0f : Mathf.Clamp(scrollY, -MaxZoomStepsPerFrame, MaxZoomStepsPerFrame);

        public static bool IsDoubleClick(float secondsSinceLast, Vector2 lastPos, Vector2 pos) =>
            secondsSinceLast < DoubleClickSeconds && Vector2.Distance(lastPos, pos) <= DoubleClickPixels;

        GameSession _session;
        InputActionMap _map;
        InputAction _click, _point, _delta, _panDrag, _panKeys, _zoom, _rotateDrag, _rotateKeys, _tilt,
            _undo, _commit, _cancel, _modeNext, _elev1, _elev2, _elev3, _pause, _faster, _slower, _heatmap, _delete;
        float _lastClickTime = -10f;
        Vector2 _lastClickPos;
        int _lastSpeed = 1;

        public void Init(GameSession session)
        {
            _session = session;
            _map = new InputActionMap("Peron");
            _click = _map.AddAction("Click", binding: "<Mouse>/leftButton");
            _point = _map.AddAction("Point", InputActionType.PassThrough, "<Pointer>/position");
            _delta = _map.AddAction("Delta", InputActionType.PassThrough, "<Pointer>/delta");
            _panDrag = _map.AddAction("PanDrag", InputActionType.PassThrough, "<Mouse>/rightButton");
            _panKeys = _map.AddAction("Pan", InputActionType.PassThrough);
            _panKeys.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _panKeys.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _zoom = _map.AddAction("Zoom", InputActionType.PassThrough, "<Mouse>/scroll/y");
            _rotateDrag = _map.AddAction("RotateDrag", InputActionType.PassThrough, "<Mouse>/middleButton");
            _rotateKeys = _map.AddAction("Rotate", InputActionType.PassThrough);
            _rotateKeys.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/q").With("Positive", "<Keyboard>/e");
            _tilt = _map.AddAction("Tilt", InputActionType.PassThrough);
            _tilt.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/f").With("Positive", "<Keyboard>/r");
            _undo = _map.AddAction("Undo", binding: "<Keyboard>/backspace");
            _commit = _map.AddAction("Commit", binding: "<Keyboard>/enter");
            _commit.AddBinding("<Keyboard>/numpadEnter");
            _cancel = _map.AddAction("Cancel", binding: "<Keyboard>/escape");
            _modeNext = _map.AddAction("ModeNext", binding: "<Keyboard>/tab");
            _elev1 = _map.AddAction("Elevation1", binding: "<Keyboard>/1");
            _elev2 = _map.AddAction("Elevation2", binding: "<Keyboard>/2");
            _elev3 = _map.AddAction("Elevation3", binding: "<Keyboard>/3");
            _pause = _map.AddAction("Pause", binding: "<Keyboard>/space");
            _faster = _map.AddAction("Faster", binding: "<Keyboard>/equals");
            _faster.AddBinding("<Keyboard>/numpadPlus");
            _slower = _map.AddAction("Slower", binding: "<Keyboard>/minus");
            _slower.AddBinding("<Keyboard>/numpadMinus");
            _heatmap = _map.AddAction("Heatmap", binding: "<Keyboard>/h");
            _delete = _map.AddAction("Delete", binding: "<Keyboard>/delete");
            _map.Enable();
        }

        void OnDestroy() => _map?.Dispose();

        void Update()
        {
            if (_session == null || _map == null) return;
            if (Suspended != null && Suspended()) return;
            float dt = Time.unscaledDeltaTime;
            var rig = _session.CameraRig;
            var editor = _session.Editor;

            // Kamera
            var pan = _panKeys.ReadValue<Vector2>() * KeyPanPixelsPerSecond * dt;
            var delta = _delta.ReadValue<Vector2>();
            if (_panDrag.IsPressed()) pan -= delta;
            float yaw = _rotateKeys.ReadValue<float>() * KeyYawDegPerSecond * dt;
            if (_rotateDrag.IsPressed()) yaw += delta.x * DragYawDegPerPixel;
            float tilt = _tilt.ReadValue<float>() * KeyTiltDegPerSecond * dt;
            float zoom = ScrollToZoomSteps(_zoom.ReadValue<float>());
            if (pan != Vector2.zero || zoom != 0 || yaw != 0 || tilt != 0) rig.Feed(pan, zoom, yaw, tilt);

            // Çizim
            if (_click.WasPressedThisFrame()) HandleClick(_point.ReadValue<Vector2>());
            if (_commit.WasPressedThisFrame()) Commit();
            if (_undo.WasPressedThisFrame()) editor.UndoLast();
            if (_cancel.WasPressedThisFrame()) editor.Cancel();
            if (_modeNext.WasPressedThisFrame()) NextMode();
            if (_elev1.WasPressedThisFrame()) SetElevation(Elevation.Surface);
            if (_elev2.WasPressedThisFrame()) SetElevation(Elevation.Viaduct);
            if (_elev3.WasPressedThisFrame()) SetElevation(Elevation.Underground);
            if (_delete.WasPressedThisFrame() && rig.ScreenToGround(_point.ReadValue<Vector2>(), out var at)
                && _session.TryFindStation(new Float2(at.x, at.y), rig.SnapRadiusMeters(), out var station))
            {
                if (editor.RemoveLatestLineAt(station, out var refund))
                    _session.Notify(TextKeys.LineRemoved, Fmt.Count(refund, Loc.Language));
                else
                    _session.Notify(TextKeys.NoLineHere);
            }

            // Oturum
            if (_pause.WasPressedThisFrame()) TogglePause();
            if (_faster.WasPressedThisFrame()) Step(+1);
            if (_slower.WasPressedThisFrame()) Step(-1);
            if (_heatmap.WasPressedThisFrame()) _session.CycleHeatmap();
        }

        /// <summary>
        /// Arayüz bu ekran noktasını kaplıyorsa true (UI katmanı bağlar). Kaplanan noktaya tıklama haritaya geçmez.
        /// </summary>
        public Func<Vector2, bool> PointerBlocked { get; set; }

        /// <summary>True iken harita girdisi tamamen yok sayılır (ör. kalıcı pencere açıkken).</summary>
        public Func<bool> Suspended { get; set; }

        /// <summary>Taslak hat olarak açıldı (henüz araçsız).</summary>
        public event Action<LineId> LineBuilt;

        /// <summary>Kariyerde Enter/çift tık: taslak hat kurulmaz, proje kartı için öneri üretilir.</summary>
        public event Action<ProjectProposal> ProjectProposed;

        /// <summary>Çizim yokken haritadaki depo binasına tıklandı.</summary>
        public event Action<DepotId> DepotClicked;

        /// <summary>Ekran noktasına (sol alt orijin) sol tık: arayüz kaplıyorsa yok sayılır; çift tık hattı açar.
        /// Çizim yokken depo binası duraktan önce gelir; çizim sürerken depolar yok sayılır.</summary>
        public bool HandleClick(Vector2 pointer)
        {
            if (PointerBlocked != null && PointerBlocked(pointer)) return false;
            var rig = _session.CameraRig;
            if (!rig.ScreenToGround(pointer, out var ground)) return false;
            bool doubleClick = IsDoubleClick(Time.unscaledTime - _lastClickTime, _lastClickPos, pointer);
            _lastClickTime = doubleClick ? -10f : Time.unscaledTime;
            _lastClickPos = pointer;
            var at = new Float2(ground.x, ground.y);
            if (doubleClick && _session.Editor.IsDrawing) Commit();
            else if (!_session.Editor.IsDrawing && _session.TryFindDepot(at, rig.SnapRadiusMeters() * 0.25, out var depot))
            {
                _lastClickTime = -10f;
                DepotClicked?.Invoke(depot);
            }
            else _session.Editor.Click(at, rig.SnapRadiusMeters());
            return true;
        }

        public void SelectMode(TransitMode mode)
        {
            if (!CareerRules.CanDraw(_session.State, mode))
            {
                _session.Notify(TextKeys.LockedMode, Loc.Get(TextKeys.For(mode)), CareerRules.UnlockChapter(_session.State, mode));
                return;
            }
            var allowed = ModeCatalog.Get(mode).AllowedElevations;
            var elevation = allowed.Contains(_session.Editor.Elevation) ? _session.Editor.Elevation : allowed[0];
            _session.Editor.SetMode(mode, elevation);
            _session.Notify(TextKeys.ModeSelected, Loc.Get(TextKeys.For(mode)), Loc.Get(TextKeys.For(elevation)));
        }

        public void SetSpeed(int speed)
        {
            if (speed == 0 && _session.Clock.Speed != 0) _lastSpeed = _session.Clock.Speed;
            _session.Clock.Speed = speed;
        }

        /// <summary>Serbest oyunda taslağı hemen kurar; kariyerde (Desk varsa) öneri üretip ProjectProposed'ı tetikler.</summary>
        public void Commit()
        {
            if (_session.Desk != null)
            {
                var r = _session.Desk.Propose(out var p);
                if (r == CommitResult.Built) ProjectProposed?.Invoke(p);
                else _session.Notify(r == CommitResult.Geography ? TextKeys.For(_session.Editor.PreviewIssue) : TextKeys.For(r));
                return;
            }
            var result = _session.Editor.Commit(out var id);
            if (result == CommitResult.Built)
            {
                _session.Notify(TextKeys.BuiltNeedsVehicles);
                LineBuilt?.Invoke(id);
                return;
            }
            var issue = _session.Editor.PreviewIssue;
            _session.Notify(result == CommitResult.Geography ? TextKeys.For(issue) : TextKeys.For(result));
        }

        /// <summary>Sıradaki türe geçer; kariyerde kilitli türleri atlar.</summary>
        public void NextMode()
        {
            var modes = (TransitMode[])Enum.GetValues(typeof(TransitMode));
            int at = Array.IndexOf(modes, _session.Editor.Mode);
            for (int k = 1; k <= modes.Length; k++)
            {
                var m = modes[(at + k) % modes.Length];
                if (!CareerRules.CanDraw(_session.State, m)) continue;
                SelectMode(m);
                return;
            }
        }

        public void SetElevation(Elevation e)
        {
            if (!ModeCatalog.Get(_session.Editor.Mode).AllowedElevations.Contains(e))
            {
                _session.Notify(TextKeys.For(CommitResult.Invalid));
                return;
            }
            _session.Editor.SetMode(_session.Editor.Mode, e);
            _session.Notify(TextKeys.ModeSelected, Loc.Get(TextKeys.For(_session.Editor.Mode)), Loc.Get(TextKeys.For(e)));
        }

        void TogglePause()
        {
            var clock = _session.Clock;
            if (clock.Speed == 0) clock.Speed = _lastSpeed;
            else { _lastSpeed = clock.Speed; clock.Speed = 0; }
        }

        void Step(int dir)
        {
            int[] speeds = { 1, 2, 4 };
            int i = Array.IndexOf(speeds, _session.Clock.Speed);
            if (i < 0) i = Array.IndexOf(speeds, _lastSpeed);
            _session.Clock.Speed = speeds[Mathf.Clamp(i + dir, 0, speeds.Length - 1)];
        }
    }
}
