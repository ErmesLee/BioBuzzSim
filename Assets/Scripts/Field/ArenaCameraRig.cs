using UnityEngine;
using UnityEngine.InputSystem;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Multi-angle competition arena camera rig supporting Driver Station, Broadcast,
    /// Overhead, and Free Orbit views via keys 1-5 and mouse drag/scroll.
    /// </summary>
    public class ArenaCameraRig : MonoBehaviour
    {
        public enum CameraPreset
        {
            Broadcast = 0,
            RedDriverStation = 1,
            BlueDriverStation = 2,
            TopDown = 3,
            FreeOrbit = 4,
            RobotFollow = 5
        }

        [Header("Current Mode")]
        [SerializeField] private CameraPreset activePreset = CameraPreset.RedDriverStation;
        [SerializeField] private Transform followTarget;

        [Header("Transition")]
        [SerializeField] private float positionSmoothTime = 0.25f;
        [SerializeField] private float rotationLerpSpeed = 8f;
        [SerializeField] private float fovLerpSpeed = 8f;

        [Header("Free Orbit Settings")]
        [SerializeField] private Vector3 orbitTarget = new Vector3(0f, 0.55f, 0f);
        [SerializeField] private float orbitDistance = 4.9f;
        [SerializeField] private float orbitYaw = -38f;
        [SerializeField] private float orbitPitch = 32f;
        [SerializeField] private float minOrbitDistance = 1.6f;
        [SerializeField] private float maxOrbitDistance = 11f;
        [SerializeField] private float orbitSensitivity = 0.28f;
        [SerializeField] private float zoomSensitivity = 0.004f;
        [SerializeField] private float panSpeed = 2.5f;

        private Vector3 positionVelocity;
        private Camera cachedCamera;

        private static readonly Vector3 BroadcastPos = new Vector3(-3.72f, 2.52f, -3.92f);
        private static readonly Vector3 BroadcastLook = new Vector3(0.04f, 0.45f, 0.04f);

        private static readonly Vector3 RedDriverPos = new Vector3(-3.18f, 2.02f, 0f);
        private static readonly Vector3 RedDriverLook = new Vector3(0.05f, 0.30f, 0f);

        private static readonly Vector3 BlueDriverPos = new Vector3(3.18f, 2.02f, 0f);
        private static readonly Vector3 BlueDriverLook = new Vector3(-0.05f, 0.30f, 0f);

        private static readonly Vector3 TopDownPos = new Vector3(0f, 5.85f, -0.02f);
        private static readonly Vector3 TopDownLook = new Vector3(0f, 0f, 0f);

        public CameraPreset ActivePreset => activePreset;

        public void SetPreset(CameraPreset preset)
        {
            activePreset = preset;
        }

        private void Awake()
        {
            cachedCamera = GetComponent<Camera>();
        }

        private void Start()
        {
            SnapToPreset(activePreset);
        }

        private void Update()
        {
            HandleKeyboardShortcuts();

            if (activePreset == CameraPreset.FreeOrbit)
            {
                HandleFreeOrbitInput();
            }

            GetTargetPose(activePreset, out Vector3 targetPos, out Quaternion targetRot, out float targetFov);
            transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref positionVelocity, positionSmoothTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationLerpSpeed);
            if (cachedCamera != null)
            {
                cachedCamera.fieldOfView = Mathf.Lerp(cachedCamera.fieldOfView, targetFov, Time.deltaTime * fovLerpSpeed);
            }
        }

        public void SnapToPreset(CameraPreset preset)
        {
            activePreset = preset;
            if (cachedCamera == null)
            {
                cachedCamera = GetComponent<Camera>();
            }
            GetTargetPose(preset, out Vector3 pos, out Quaternion rot, out float fov);
            transform.position = pos;
            transform.rotation = rot;
            if (cachedCamera != null)
            {
                cachedCamera.fieldOfView = fov;
            }
            positionVelocity = Vector3.zero;
        }

        private void HandleKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame) SetPreset(CameraPreset.Broadcast);
            else if (kb.digit2Key.wasPressedThisFrame) SetPreset(CameraPreset.RedDriverStation);
            else if (kb.digit3Key.wasPressedThisFrame) SetPreset(CameraPreset.BlueDriverStation);
            else if (kb.digit4Key.wasPressedThisFrame) SetPreset(CameraPreset.TopDown);
            else if (kb.digit5Key.wasPressedThisFrame) SetPreset(CameraPreset.FreeOrbit);
            else if (kb.digit6Key.wasPressedThisFrame) SetPreset(CameraPreset.RobotFollow);
        }

        private void HandleFreeOrbitInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    orbitYaw += delta.x * orbitSensitivity;
                    orbitPitch = Mathf.Clamp(orbitPitch - delta.y * orbitSensitivity, 6f, 84f);
                }

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    orbitDistance = Mathf.Clamp(orbitDistance - scrollY * zoomSensitivity, minOrbitDistance, maxOrbitDistance);
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                Vector3 forward = Quaternion.Euler(0f, orbitYaw, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, orbitYaw, 0f) * Vector3.right;
                Vector3 move = Vector3.zero;

                if (kb.wKey.isPressed) move += forward;
                if (kb.sKey.isPressed) move -= forward;
                if (kb.dKey.isPressed) move += right;
                if (kb.aKey.isPressed) move -= right;

                if (move.sqrMagnitude > 0.001f)
                {
                    orbitTarget += move.normalized * (panSpeed * Time.deltaTime);
                    orbitTarget.x = Mathf.Clamp(orbitTarget.x, -2.5f, 2.5f);
                    orbitTarget.z = Mathf.Clamp(orbitTarget.z, -2.5f, 2.5f);
                }
            }
        }

        private void GetTargetPose(CameraPreset preset, out Vector3 position, out Quaternion rotation, out float fov)
        {
            switch (preset)
            {
                case CameraPreset.RedDriverStation:
                    position = RedDriverPos;
                    rotation = Quaternion.LookRotation(RedDriverLook - RedDriverPos, Vector3.up);
                    fov = 58f;
                    break;

                case CameraPreset.BlueDriverStation:
                    position = BlueDriverPos;
                    rotation = Quaternion.LookRotation(BlueDriverLook - BlueDriverPos, Vector3.up);
                    fov = 58f;
                    break;

                case CameraPreset.TopDown:
                    position = TopDownPos;
                    rotation = Quaternion.LookRotation(TopDownLook - TopDownPos, Vector3.forward);
                    fov = 48f;
                    break;

                case CameraPreset.FreeOrbit:
                    Quaternion orbitRot = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
                    position = orbitTarget - (orbitRot * Vector3.forward) * orbitDistance;
                    rotation = Quaternion.LookRotation(orbitTarget - position, Vector3.up);
                    fov = 46f;
                    break;

                case CameraPreset.RobotFollow:
                    if (followTarget != null)
                    {
                        position = followTarget.position - followTarget.forward * 1.45f + Vector3.up * 0.92f;
                        rotation = Quaternion.LookRotation((followTarget.position + Vector3.up * 0.28f) - position, Vector3.up);
                        fov = 52f;
                    }
                    else
                    {
                        position = RedDriverPos;
                        rotation = Quaternion.LookRotation(RedDriverLook - RedDriverPos, Vector3.up);
                        fov = 58f;
                    }
                    break;

                case CameraPreset.Broadcast:
                default:
                    position = BroadcastPos;
                    rotation = Quaternion.LookRotation(BroadcastLook - BroadcastPos, Vector3.up);
                    fov = 42f;
                    break;
            }
        }
    }
}
