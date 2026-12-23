using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Game;

namespace BioBuzzSim.Robot
{
    /// <summary>
    /// Realistic FTC Mecanum drivetrain controller calibrated directly from Team 19705 VESPA's
    /// real TeleOp code (VespaDriveSubsystem.java + pedro/Constants.java):
    ///   - Exact 4-wheel Mecanum L1 power normalization denominator = max(|rotY| + |rotX| + |rotate|, 1.0)
    ///   - Real Pedro-calibrated forward velocity 55.88 in/s (1.42 m/s), lateral 1.28 m/s, yaw 225 deg/s
    ///   - Smooth ZeroPowerBehavior.BRAKE acceleration/deceleration on EVA foam tiles.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VespaDrivetrainController : MonoBehaviour
    {
        [Header("VESPA 19705 Real-Code Calibrated Drivetrain Specs")]
        [SerializeField] private float maxForwardSpeed = 1.42f;      // m/s (55.88 in/s from pedro/Constants.java)
        [SerializeField] private float maxStrafeSpeed = 1.28f;       // m/s (Mecanum lateral efficiency)
        [SerializeField] private float maxTurnSpeedDeg = 225f;       // deg/s (real 350x340mm wheelbase spin rate)
        [SerializeField] private float linearAccelRate = 5.8f;       // m/s^2 realistic traction ramp on EVA foam
        [SerializeField] private float linearDecelRate = 7.2f;       // m/s^2 DcMotor ZeroPowerBehavior.BRAKE
        [SerializeField] private float angularAccelRate = 18f;       // rad/s^2
        [SerializeField] private float angularDecelRate = 24f;       // rad/s^2
        [SerializeField] private float slowModeMultiplier = 0.38f;   // R1 precision mode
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

            // Exact replica of VespaDriveSubsystem.driveFieldCentric / driveRobotCentric:
            //   forward = -left_stick_y, strafe = left_stick_x, rotate = right_stick_x
            //   rotX = strafe * cos(-h) - forward * sin(-h)
            //   rotY = strafe * sin(-h) + forward * cos(-h)
            //   denominator = max(|rotY| + |rotX| + |rotate|, 1.0)
            //   lf = (rotY + rotX + rotate) / denominator, etc.
            float forward = Mathf.Clamp(moveInput.y, -1f, 1f);
            float strafe = Mathf.Clamp(moveInput.x, -1f, 1f);
            float rotate = Mathf.Clamp(turnInput, -1f, 1f);

            float rotY;
            float rotX;
            if (fieldCentric)
            {
                Quaternion driverFrame = Quaternion.Euler(0f, driverHeadingOffsetDeg, 0f);
                Vector3 fieldForward = driverFrame * Vector3.forward;
                Vector3 fieldRight = driverFrame * Vector3.right;
                Vector3 fieldCmd = fieldForward * forward + fieldRight * strafe;

                // Project onto robot local forward (+Z) and right (+X), exact 2D rotation by -heading
                rotY = Vector3.Dot(fieldCmd, transform.forward);
                rotX = Vector3.Dot(fieldCmd, transform.right);
            }
            else
            {
                rotY = forward;
                rotX = strafe;
            }

            float denominator = Mathf.Max(Mathf.Abs(rotY) + Mathf.Abs(rotX) + Mathf.Abs(rotate), 1f);
            float normFwd = rotY / denominator;
            float normStrafe = rotX / denominator;
            float normTurn = rotate / denominator;

            Vector3 desiredVel = (transform.forward * (normFwd * maxForwardSpeed) +
                                  transform.right * (normStrafe * maxStrafeSpeed)) * speedScale;

            Vector3 actualHoriz = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            float accel = desiredVel.sqrMagnitude > 0.01f ? linearAccelRate : linearDecelRate;
            currentHorizontalVel = Vector3.MoveTowards(actualHoriz, desiredVel, accel * Time.fixedDeltaTime);

            rb.linearVelocity = new Vector3(currentHorizontalVel.x, 0f, currentHorizontalVel.z);

            // Smooth rotational control using the exact L1-normalized turn power from VespaDriveSubsystem
            float targetYawRad = normTurn * maxTurnSpeedDeg * Mathf.Deg2Rad * speedScale;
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
            Gamepad gp = Gamepad.current ?? (Gamepad.all.Count > 0 ? Gamepad.all[0] : null);

            // Toggle Field / Robot Centric (matches VespaGoBildaTeleOp: gamepad1.back -> PS5 Create/Share)
            bool toggleFieldCentric = (gp != null && gp.selectButton.wasPressedThisFrame) ||
                                      BioBuzzKeybinds.WasPressedThisFrame(BioBuzzKeybinds.ActionId.ToggleDriveMode);
            if (toggleFieldCentric)
            {
                fieldCentric = !fieldCentric;
            }

            // L3 resets driver forward heading (matches VespaGoBildaTeleOp L3 pose/heading reset; Options strictly pauses)
            bool zeroImu = (gp != null && gp.leftStickButton.wasPressedThisFrame && !gp.rightStickButton.isPressed);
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
            // Linear scaling matching VespaGoBildaTeleOp.handleDrive direct stick mapping
            float scaled = Mathf.Clamp01((mag - dz) / (1f - dz));
            return input.normalized * scaled;
        }

        private static float ApplyScalarDeadzone(float val, float dz)
        {
            float abs = Mathf.Abs(val);
            if (abs <= dz) return 0f;
            float scaled = Mathf.Clamp01((abs - dz) / (1f - dz));
            return Mathf.Sign(val) * scaled;
        }
    }
}
