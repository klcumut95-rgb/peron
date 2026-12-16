using Unity.Cinemachine;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>
    /// Harita kamerası: Main Camera'da CinemachineBrain, ayrı bir CinemachineCamera (prosedürel bileşen yok;
    /// poz her karede CameraRig.ToPose'dan). Girdiyi kendisi okumaz; GameInput <see cref="Feed"/> ile besler.
    /// Tilt-shift odağı ve sis uzaklığa göre güncellenir.
    /// </summary>
    public sealed class MapCameraRig : MonoBehaviour
    {
        Camera _camera;
        CinemachineCamera _vcam;
        WorldStyle _style;
        Rect _bounds;

        public CameraRigState State { get; private set; }
        public CameraRigState Goal { get; private set; }
        public Camera Camera => _camera;

        public static MapCameraRig Create(Camera main, WorldStyle style, Rect cityBounds)
        {
            if (main.GetComponent<CinemachineBrain>() == null) main.gameObject.AddComponent<CinemachineBrain>();
            var go = new GameObject("MapCamera");
            var vcam = go.AddComponent<CinemachineCamera>();
            var lens = LensSettings.Default;
            lens.FieldOfView = main.fieldOfView;
            lens.NearClipPlane = main.nearClipPlane;
            lens.FarClipPlane = main.farClipPlane;
            vcam.Lens = lens;

            var rig = go.AddComponent<MapCameraRig>();
            rig._camera = main;
            rig._vcam = vcam;
            rig._style = style;
            rig._bounds = cityBounds;
            var start = new CameraRigState
            {
                Target = cityBounds.center,
                Yaw = 0,
                Pitch = 55,
                Distance = 0.5f * CameraRig.MaxDistanceFactor * Mathf.Max(cityBounds.width, cityBounds.height),
            };
            rig.State = rig.Goal = CameraRig.ApplyInput(start, Vector2.zero, 0, 0, 0, cityBounds);
            rig.ApplyPose();
            return rig;
        }

        public void Feed(Vector2 panScreen, float zoomSteps, float yawDelta, float pitchDelta)
        {
            Goal = CameraRig.ApplyInput(Goal, panScreen, zoomSteps, yawDelta, pitchDelta, _bounds);
        }

        public void JumpTo(Vector2 target, float distance)
        {
            var g = Goal;
            g.Target = target;
            g.Distance = distance;
            Goal = CameraRig.ApplyInput(g, Vector2.zero, 0, 0, 0, _bounds);
        }

        void LateUpdate()
        {
            State = CameraRig.Step(State, Goal, Time.unscaledDeltaTime);
            ApplyPose();
        }

        void ApplyPose()
        {
            var pose = CameraRig.ToPose(State);
            _vcam.transform.SetPositionAndRotation(pose.position, pose.rotation);
            // Yakın kırpma düzlemi uzaklıkla büyür: harita katmanları (kara, su, park, yol) birbirinden yalnızca
            // 20-30 cm yukarıda. Sabit 5 m'lik yakın düzlem ve on kilometrelerce uzak kamerayla 24 bit derinlik
            // tamponunda (web/WebGL) katmanlar birbirine karışıp çizgili görünür (z-fighting). Kameranın zemine en
            // yakın noktası en az Distance·sin(MinPitch) = Distance/2 uzakta olduğundan Distance·0.05 güvenlidir.
            var lens = _vcam.Lens;
            float near = Mathf.Max(5f, State.Distance * 0.05f);
            if (!Mathf.Approximately(lens.NearClipPlane, near))
            {
                lens.NearClipPlane = near;
                _vcam.Lens = lens;
            }
            if (_style != null) _style.SetFocus(State.Distance);
        }

        public float SnapRadiusMeters() => MapPicking.SnapRadiusMeters(_camera, State.Distance);

        public bool ScreenToGround(Vector2 screen, out Vector2 local) =>
            MapPicking.RayToGround(_camera.ScreenPointToRay(screen), 0, out local);
    }
}
