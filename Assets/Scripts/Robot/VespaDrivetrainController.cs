using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Game;

namespace BioBuzzSim.Robot
{
    /// <summary>
    /// Realistic FTC Mecanum drivetrain controller tuned to Team 19705 VESPA specifications:
    /// 10.2 kg mass, 41x35x40 cm footprint, 461 RPM wheel speed (~2.25 m/s top speed).
    /// Supports both PS5 DualSense / standard Gamepad and Keyboard fallback simultaneously.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VespaDrivetrainController : MonoBehaviour
    {
        [Header("VESPA 19705 Drivetrain Specs")]
        [SerializeField] private float maxForwardSpeed = 2.28f;      // m/s (~461 RPM on 96mm Mecanum)
        [SerializeField] private float maxStrafeSpeed = 1.98f;       // m/s (Mecanum lateral efficiency)
        [SerializeField] private float maxTurnSpeedDeg = 320f;       // deg/s
        [SerializeField] private float linearAccelRate = 11.5f;      // m/s^2 responsive grip on EVA foam
        [SerializeField] private float linearDecelRate = 13.5f;      // m/s^2 active motor braking
        [SerializeField] private float angularAccelRate = 28f;       // rad/s^2 snappy Mecanum yaw response
        [SerializeField] private float angularDecelRate = 36f;       // rad/s^2 active yaw braking
        [SerializeField] private float slowModeMultiplier = 0.38f;   // R1 / Shift precision mode
        [SerializeField] private float stickDeadzone = 0.08f;

        [Header("Drive Mode")]
        [SerializeField] private bool fieldCentric = true;
        [SerializeField] private float driverHeadingOffsetDeg = 90f; // Red Driver Station faces +X (90 deg yaw)

        private Rigidbody rb;
        private Vector3 currentHorizontalVel;
        private float currentYawRateRad;
        private Vector3 initialPosition;
        private Quaternion initialRotation;

        public bool IsFieldCentric => fieldCentric;
        public bool IsSlowMode { get; private set; }
        public Vector3 HorizontalVelocity => currentHorizontalVel;
        public bool InputLocked { get; set; }

        public float SlowModeMultiplier
        {
            get => slowModeMultiplier;
            set => slowModeMultiplier = Mathf.Clamp(value, 0.20f, 0.70f);
        }

        public float StickDeadzone
        {
            get => stickDeadzone;
            set => stickDeadzone = Mathf.Clamp(value, 0.02f, 0.25f);
        }

        public void SetFieldCentric(bool enabled)
        {
            fieldCentric = enabled;
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = 10.2f;
            rb.centerOfMass = new Vector3(0f, 0.12f, 0f);
            // Explicitly set upright principal inertia axes so asymmetric intake colliders
            // can NEVER tilt the PhysX inertia tensor or pitch the robot while turning!
            rb.inertiaTensorRotation = Quaternion.identity;
            rb.inertiaTensor = new Vector3(0.32f, 0.35f, 0.28f);
            rb.constraints = RigidbodyConstraints.FreezePositionY |
                             RigidbodyConstraints.FreezeRotationX |
                             RigidbodyConstraints.FreezeRotationZ;
            rb.maxAngularVelocity = 15f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Vector3 p = transform.position;
            p.y = 0.002f;
            transform.position = p;
            initialPosition = p;
            initialRotation = transform.rotation;
        }

        private void Update()
        {
            if (InputLocked) return;
            HandleModeToggles();
        }

        private void FixedUpdate()
        {
            if (InputLocked)
            {
                currentHorizontalVel = Vector3.zero;
                currentYawRateRad = 0f;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                IsSlowMode = false;
                return;
            }

            ReadDriveInputs(out Vector2 moveInput, out float turnInput, out bool slowHeld);
            IsSlowMode = slowHeld;

            float speedScale = slowHeld ? slowModeMultiplier : 1f;

            // Compute desired world-space horizontal velocity
            Vector3 desiredVel;
            if (fieldCentric)
            {
                Quaternion driverFrame = Quaternion.Euler(0f, driverHeadingOffsetDeg, 0f);
                Vector3 fieldForward = driverFrame * Vector3.forward;
                Vector3 fieldRight = driverFrame * Vector3.right;
                Vector3 worldDir = fieldForward * moveInput.y + fieldRight * moveInput.x;
                if (worldDir.sqrMagnitude > 1f) worldDir.Normalize();

                // Project onto robot local forward/right to apply realistic Mecanum strafe speed ratio
                float localFwd = Vector3.Dot(worldDir, transform.forward);
                float localRight = Vector3.Dot(worldDir, transform.right);
                desiredVel = (transform.forward * (localFwd * maxForwardSpeed) +
                              transform.right * (localRight * maxStrafeSpeed)) * speedScale;
            }
            else
            {
                Vector2 clamped = moveInput.sqrMagnitude > 1f ? moveInput.normalized : moveInput;
                desiredVel = (transform.forward * (clamped.y * maxForwardSpeed) +
                              transform.right * (clamped.x * maxStrafeSpeed)) * speedScale;
            }

            Vector3 actualHoriz = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            float accel = desiredVel.sqrMagnitude > 0.01f ? linearAccelRate : linearDecelRate;
            currentHorizontalVel = Vector3.MoveTowards(actualHoriz, desiredVel, accel * Time.fixedDeltaTime);

            rb.linearVelocity = new Vector3(currentHorizontalVel.x, 0f, currentHorizontalVel.z);

            // Smooth rotational control (integrated cleanly so floor contact cannot lock yaw at zero)
            float targetYawRad = turnInput * maxTurnSpeedDeg * Mathf.Deg2Rad * speedScale;
            float angRate = Mathf.Abs(targetYawRad) > 0.01f ? angularAccelRate : angularDecelRate;
            currentYawRateRad = Mathf.MoveTowards(currentYawRateRad, targetYawRad, angRate * Time.fixedDeltaTime);
            rb.angularVelocity = new Vector3(0f, currentYawRateRad, 0f);

            // Hard safety clamp: keep chassis strictly flat on the EVA foam tiles
            Vector3 curEuler = rb.rotation.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(0f, curEuler.x)) > 0.1f || Mathf.Abs(Mathf.DeltaAngle(0f, curEuler.z)) > 0.1f)
            {
                rb.rotation = Quaternion.Euler(0f, curEuler.y, 0f);
            }
            if (Mathf.Abs(rb.position.y - 0.002f) > 0.003f)
            {
                rb.position = new Vector3(rb.position.x, 0.002f, rb.position.z);
            }
        }

        public void ResetToStart()
        {
            ResetPose(initialPosition, initialRotation);
        }

        public void ResetPose(Vector3 position, Quaternion rotation)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            currentHorizontalVel = Vector3.zero;
            currentYawRateRad = 0f;
            position.y = 0.002f;
            rb.position = position;
            rb.rotation = rotation;
        }

        private void HandleModeToggles()
        {
            Gamepad gp = Gamepad.current;

            bool toggleFieldCentric = (gp != null && gp.buttonNorth.wasPressedThisFrame) ||
                                      BioBuzzKeybinds.WasPressedThisFrame(BioBuzzKeybinds.ActionId.ToggleDriveMode);
            if (toggleFieldCentric)
            {
                fieldCentric = !fieldCentric;
            }

            bool zeroImu = (gp != null && gp.startButton.wasPressedThisFrame);
            if (zeroImu)
            {
                driverHeadingOffsetDeg = transform.eulerAngles.y;
            }
        }

        private void ReadDriveInputs(out Vector2 move, out float turn, out bool slow)
        {
            move = Vector2.zero;
            turn = 0f;
            slow = false;

            // Scan all connected gamepads so USB/Bluetooth DualSense or XInput always responds
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad gp = pads[i];
                if (gp == null) continue;

                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.magnitude > stickDeadzone)
                {
                    Vector2 curved = ApplyDeadzone(ls, stickDeadzone);
                    if (curved.sqrMagnitude > move.sqrMagnitude)
                    {
                        move = curved;
                    }
                }

                Vector2 rs = gp.rightStick.ReadValue();
                float rx = Mathf.Abs(rs.x) >= Mathf.Abs(gp.rightStick.x.ReadValue())
                    ? rs.x
                    : gp.rightStick.x.ReadValue();
                if (Mathf.Abs(rx) > stickDeadzone)
                {
                    float curvedTurn = ApplyScalarDeadzone(rx, stickDeadzone);
                    if (Mathf.Abs(curvedTurn) > Mathf.Abs(turn))
                    {
                        turn = curvedTurn;
                    }
                }

                if (gp.rightShoulder.isPressed)
                {
                    slow = true;
                }
            }

            // Optional user-configured keyboard bindings (all default to empty / Key.None)
            Vector2 km = Vector2.zero;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveForward)) km.y += 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveBackward)) km.y -= 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveRight)) km.x += 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveLeft)) km.x -= 1f;
            if (km.sqrMagnitude > 0.01f)
            {
                move = km.normalized;
            }

            float kt = 0f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.TurnRight)) kt += 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.TurnLeft)) kt -= 1f;
            if (Mathf.Abs(kt) > 0.01f)
            {
                turn = kt;
            }

            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.SlowMode))
            {
                slow = true;
            }
        }

        private static Vector2 ApplyDeadzone(Vector2 input, float dz)
        {
            float mag = input.magnitude;
            if (mag <= dz) return Vector2.zero;
            float scaled = Mathf.Clamp01((mag - dz) / (1f - dz));
            // Gentle cubic-linear blend for crisp low-speed FTC precision
            float curved = Mathf.Lerp(scaled, scaled * scaled, 0.35f);
            return input.normalized * curved;
        }

        private static float ApplyScalarDeadzone(float val, float dz)
        {
            float abs = Mathf.Abs(val);
            if (abs <= dz) return 0f;
            float scaled = Mathf.Clamp01((abs - dz) / (1f - dz));
            float curved = Mathf.Lerp(scaled, scaled * scaled, 0.4f);
            return Mathf.Sign(val) * curved;
        }
    }
}
