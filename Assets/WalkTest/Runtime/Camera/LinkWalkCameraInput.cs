using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Zelda.WalkTest
{
    [DefaultExecutionOrder(-100)]
    public sealed class LinkWalkCameraInput : MonoBehaviour
    {
        public LinkWalkTuning tuning;
        public LinkPlayer player;
        private LinkPlayer resetSource;
        public Transform orbitTarget;
        public CinemachineThirdPersonFollow follow;
        private float yaw;
        private float pitch;
#if UNITY_EDITOR
        [System.NonSerialized] public bool IgnorePlayerInput;
#endif

        private void OnEnable()
        {
            resetSource = player;
            resetSource.Respawned += ResetView;
        }

        private void Start()
        {
            follow.CameraDistance = tuning.cameraDistance;
            follow.Damping = tuning.cameraDamping;
            var camera = GetComponent<CinemachineCamera>();
            camera.Lens.FieldOfView = tuning.cameraFieldOfView;
            ResetView();
        }
        public void ResetView()
        {
            yaw = 0;
            pitch = tuning.initialPitch;
            orbitTarget.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (IgnorePlayerInput) return;
#endif
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ReleaseCursor();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Application.isFocused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            Vector2 delta = Vector2.zero;
            if (mouse != null && (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed))
                delta += mouse.delta.ReadValue() * tuning.mouseDegreesPerPixel;
            if (Gamepad.current != null)
                delta += LinkStickFilter.Apply(Gamepad.current.rightStick.ReadUnprocessedValue(), tuning.stickDeadZone, tuning.analogResponsePower) * (tuning.stickLookDegreesPerSecond * Time.deltaTime);
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, tuning.pitchLimits.x, tuning.pitchLimits.y);
            orbitTarget.rotation = Quaternion.Euler(pitch, yaw, 0);
            float scroll = mouse == null ? 0f : mouse.scroll.ReadValue().y;
            if (scroll != 0f)
                follow.CameraDistance = Mathf.Clamp(follow.CameraDistance - scroll / 120f * 0.4f, 2f, 8f);
        }

        private void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }
        private void OnDisable()
        {
            resetSource.Respawned -= ResetView;
            resetSource = null;
            ReleaseCursor();
        }
        private static void ReleaseCursor() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
