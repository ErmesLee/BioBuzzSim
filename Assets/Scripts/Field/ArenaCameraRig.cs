using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Multi-angle competition arena camera rig supporting Driver Station, Broadcast,
    /// Overhead, Free Orbit, Robot Follow, Main Menu Showcase, and Robot Setup Showcase views.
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
            RobotFollow = 5,
            MainMenuShowcase = 6,
            RobotShowcase = 7
        }

        [Header("Current Mode")]
        [SerializeField] private CameraPreset activePreset = CameraPreset.MainMenuShowcase;
        [SerializeField] private Transform followTarget;

        [Header("Transition")]
        [SerializeField] private float positionSmoothTime = 0.25f;
        [SerializeField] private float rotationLerpSpeed = 8f;
        [SerializeField] private float fovLerpSpeed = 8f;
        [SerializeField] private float driverStationFov = 58f;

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
        private bool followFromBlueSide;

        public void SetFollowTarget(Transform target, bool isBlueAlliance = false)
        {
            followTarget = target;
            followFromBlueSide = isBlueAlliance;
        }

        private static readonly Vector3 BroadcastPos = new Vector3(-3.72f, 2.52f, -3.92f);
        private static readonly Vector3 BroadcastLook = new Vector3(0.04f, 0.45f, 0.04f);

        private static readonly Vector3 RedDriverPos = new Vector3(-3.18f, 2.02f, 0f);
        private static readonly Vector3 RedDriverLook = new Vector3(0.05f, 0.30f, 0f);

        private static readonly Vector3 BlueDriverPos = new Vector3(3.18f, 2.02f, 0f);
        private static readonly Vector3 BlueDriverLook = new Vector3(-0.05f, 0.30f, 0f);

        private static readonly Vector3 TopDownPos = new Vector3(0f, 5.85f, -0.02f);
        private static readonly Vector3 TopDownLook = new Vector3(0f, 0f, 0f);

        // Sweeping elevated gymnasium corner view matching MoSim's live main menu showcase
        private static readonly Vector3 MainMenuPos = new Vector3(-3.55f, 2.86f, -4.42f);
        private static readonly Vector3 MainMenuLook = new Vector3(0.14f, 0.30f, 0.08f);

        public CameraPreset ActivePreset => activePreset;
        public bool InputLocked { get; set; }

        public float DriverStationFov
        {
            get => driverStationFov;
            set => driverStationFov = Mathf.Clamp(value, 45f, 75f);
        }

        public void SetPreset(CameraPreset preset)
        {
            activePreset = preset;
        }

        private void Awake()
        {
            cachedCamera = GetComponent<Camera>();
            ResolveFollowTarget();
        }

        private void Start()
        {
            ResolveFollowTarget();
            SnapToPreset(activePreset);
        }

        private void Update()
        {
            if (!InputLocked)
            {
                HandleKeyboardShortcuts();

                if (activePreset == CameraPreset.FreeOrbit)
                {
                    HandleFreeOrbitInput();
                }
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            GetTargetPose(activePreset, out Vector3 targetPos, out Quaternion targetRot, out float targetFov);
            transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref positionVelocity, positionSmoothTime, Mathf.Infinity, dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * rotationLerpSpeed);
            if (cachedCamera != null)
            {
                cachedCamera.fieldOfView = Mathf.Lerp(cachedCamera.fieldOfView, targetFov, dt * fovLerpSpeed);
            }
        }

        public void SnapToPreset(CameraPreset preset)
        {
            activePreset = preset;
            if (cachedCamera == null)
            {
                cachedCamera = GetComponent<Camera>();
            }
            ResolveFollowTarget();
            GetTargetPose(preset, out Vector3 pos, out Quaternion rot, out float fov);
            transform.position = pos;
            transform.rotation = rot;
            if (cachedCamera != null)
            {
                cachedCamera.fieldOfView = fov;
            }
            positionVelocity = Vector3.zero;
        }

        private void ResolveFollowTarget()
        {
            if (followTarget != null) return;
            VespaDrivetrainController drive = FindAnyObjectByType<VespaDrivetrainController>();
            if (drive != null)
            {
                followTarget = drive.transform;
            }
        }

        private void HandleKeyboardShortcuts()
        {
            if (BioBuzzSim.Game.BioBuzzKeybinds.IsListeningForRebind) return;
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
            if (BioBuzzSim.Game.BioBuzzKeybinds.IsListeningForRebind) return;
            Mouse mouse = Mouse.current;
            bool rmbHeld = mouse != null && mouse.rightButton.isPressed;
            if (mouse != null)
            {
                if (rmbHeld)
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

            // Require RMB held for WASD pan so keyboard drivers don't pan the camera while driving
            Keyboard kb = Keyboard.current;
            if (kb != null && rmbHeld)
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
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    orbitTarget += move.normalized * (panSpeed * dt);
                    orbitTarget.x = Mathf.Clamp(orbitTarget.x, -2.5f, 2.5f);
                    orbitTarget.z = Mathf.Clamp(orbitTarget.z, -2.5f, 2.5f);
                }
            }
        }

        private void GetTargetPose(CameraPreset preset, out Vector3 position, out Quaternion rotation, out float fov)
        {
            switch (preset)
            {
                case CameraPreset.MainMenuShowcase:
                {
                    float sway = Mathf.Sin(Time.unscaledTime * 0.22f);
                    float lift = Mathf.Cos(Time.unscaledTime * 0.16f);
                    position = MainMenuPos + new Vector3(sway * 0.24f, lift * 0.08f, -sway * 0.16f);
                    rotation = Quaternion.LookRotation(MainMenuLook - position, Vector3.up);
                    fov = 44f;
                    break;
                }

                case CameraPreset.RobotShowcase:
                {
                    ResolveFollowTarget();
                    if (followTarget != null)
                    {
                        Vector3 anchor = followTarget.position;
                        // Position camera at a heroic 3/4 angle so the entire VESPA 19705 robot
                        // sits completely unobstructed above the Quick Tips card and beside Match Settings.
                        position = anchor + new Vector3(1.12f, 0.78f, -1.20f);
                        Vector3 lookPoint = anchor + new Vector3(0.26f, -0.06f, -0.14f);
                        rotation = Quaternion.LookRotation(lookPoint - position, Vector3.up);
                        fov = 40f;
                    }
                    else
                    {
                        position = BroadcastPos;
                        rotation = Quaternion.LookRotation(BroadcastLook - BroadcastPos, Vector3.up);
                        fov = 42f;
                    }
                    break;
                }

                case CameraPreset.RedDriverStation:
                    position = RedDriverPos;
                    rotation = Quaternion.LookRotation(RedDriverLook - RedDriverPos, Vector3.up);
                    fov = driverStationFov;
                    break;

                case CameraPreset.BlueDriverStation:
                    position = BlueDriverPos;
                    rotation = Quaternion.LookRotation(BlueDriverLook - BlueDriverPos, Vector3.up);
                    fov = driverStationFov;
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
                    ResolveFollowTarget();
                    if (followTarget != null)
                    {
                        // Fixed-heading third-person follow aligned with the local driver station (+X Red / -X Blue):
                        // Tracks robot position smoothly WITHOUT rotating when the chassis spins!
                        float sideSign = followFromBlueSide ? 1f : -1f;
                        position = followTarget.position + new Vector3(sideSign * 1.55f, 1.18f, 0f);
                        rotation = Quaternion.LookRotation((followTarget.position + new Vector3(-sideSign * 0.18f, 0.24f, 0f)) - position, Vector3.up);
                        fov = 54f;
                    }
                    else
                    {
                        position = followFromBlueSide ? BlueDriverPos : RedDriverPos;
                        rotation = Quaternion.LookRotation((followFromBlueSide ? BlueDriverLook : RedDriverLook) - position, Vector3.up);
                        fov = driverStationFov;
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
