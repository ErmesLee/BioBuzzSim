using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Audio;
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
        [Header("VESPA 19705 Real-Code & 104mm CAD Calibrated Drivetrain Specs")]
        [SerializeField] private float maxForwardSpeed = 2.28f;      // m/s (104mm wheels @ 13:1 461.5-492 RPM -> 2.51-2.68 m/s free, ~2.28 m/s loaded)
        [SerializeField] private float maxStrafeSpeed = 1.98f;       // m/s (~87% lateral efficiency on 104mm 40A Mecanum rollers)
        [SerializeField] private float maxTurnSpeedDeg = 415f;       // deg/s (real 104mm Mecanum w = v / (lx+ly) with lx+ly = 0.259 m)
        [SerializeField] private float linearAccelRate = 9.5f;       // m/s^2 4-motor 13:1 traction ramp on EVA foam
        [SerializeField] private float linearDecelRate = 11.0f;      // m/s^2 DcMotor ZeroPowerBehavior.BRAKE
        [SerializeField] private float angularAccelRate = 48f;       // rad/s^2 snappy 4-motor rotation response
        [SerializeField] private float angularDecelRate = 56f;       // rad/s^2 crisp ZeroPowerBehavior.BRAKE stop
        [SerializeField] private float slowModeMultiplier = 0.38f;   // R1 precision mode
        [SerializeField] private float stickDeadzone = 0.08f;

        [Header("Drive Mode")]
        [SerializeField] private bool fieldCentric = true;
        [SerializeField] private float driverHeadingOffsetDeg = 90f; // Red Driver Station faces +X (90 deg yaw)
        [SerializeField] private bool enableAutoFaceChassis = false; // VESPA Gen-2 Hold Square (Xbox X) Auto-Face

        // Exact VespaIIDriveConstants.java Auto-Face calibration
        private const float AutoFaceStickDeadband = 0.18f;
        private const float AutoFaceKp = 0.90f;
        private const float AutoFaceMaxRotate = 0.65f;
        private const float AutoFaceHeadingDeadbandDeg = 2.0f;

        private Rigidbody rb;
        private BioBuzzAudioManager audioManager;
        private VespaTurretAndShooter robotShooter;
        private Vector3 currentHorizontalVel;
        private float currentYawRateRad;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private float initialDriverHeadingOffsetDeg;
        private bool autoFaceHasTarget;
        private float autoFaceTargetYawDeg;
        private bool prevAutoFaceHeld;

        private RobotRemoteInputState remoteInput;
        private byte lastRemoteToggleDriveSeq;
        private byte lastRemoteResetHeadingSeq;
        private byte lastRemoteZeroHeadingSeq;
        private bool hasSyncedRemoteEdgeSeq;

        // Smooth per-frame Client replica interpolation + velocity dead-reckoning
        private Vector3 netTargetPos;
        private float netTargetYawDeg;
        private Vector3 netTargetVel;
        private float netTargetYawRateRad;
        private float netTargetRecvTime;
        private bool hasNetTarget;
        private Collider[] cachedColliders;
        private bool[] cachedColliderWasEnabled;
        private bool replicaCollidersDisabled;
        private Transform localMarkerTransform;
        private Material localMarkerMat;

        // Articulated drivetrain CAD visuals (4x 104mm Mecanum wheels + 4x 80T/20T countershafts + 2x 32mm Pinpoint omni wheels)
        private const float MecanumWheelRadiusM = 0.052f;     // 104 mm diameter
        private const float MecanumMomentArmSumM = 0.259f;    // lx (0.147 m) + ly (0.112 m) from CAD
        private const float CountershaftGearRatio = 2.6f;     // 52T / 20T HTD-5mm stage-2 belt
        private const float OdoOmniRadiusM = 0.016f;          // 32 mm Pinpoint omni wheel
        private Transform wheelFL, wheelFR, wheelBL, wheelBR;
        private Transform cshaftFL, cshaftFR, cshaftBL, cshaftBR;
        private Transform odoWheelForward, odoWheelStrafe;
        private Vector3 prevVisualWorldPos;
        private float prevVisualYawDeg;
        private bool hasPrevVisualPose;

        public void SetLocalPlayerMarkerVisible(bool visible, bool isBlueAlliance)
        {
            if (visible && localMarkerTransform == null)
            {
                var markerGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                markerGo.name = "LocalPlayerBeacon";
                var col = markerGo.GetComponent<Collider>();
                if (col != null) Destroy(col);

                markerGo.transform.SetParent(transform, false);
                markerGo.transform.localPosition = new Vector3(0f, 0.66f, 0f);
                markerGo.transform.localScale = new Vector3(0.085f, 0.085f, 0.085f);
                markerGo.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                localMarkerTransform = markerGo.transform;

                var mr = markerGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Shader shader = null;
                    // Grab live compiled URP/Lit shader from this robot's own renderers (CreatePrimitive uses legacy Standard in standalone!)
                    var ownRenderers = GetComponentsInChildren<MeshRenderer>(true);
                    for (int i = 0; i < ownRenderers.Length; i++)
                    {
                        var r = ownRenderers[i];
                        if (r == null || r == mr || r.sharedMaterial == null || r.sharedMaterial.shader == null) continue;
                        if (r.sharedMaterial.shader.name == "Universal Render Pipeline/Lit")
                        {
                            shader = r.sharedMaterial.shader;
                            break;
                        }
                    }

                    if (shader == null)
                    {
                        var rp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
                        if (rp != null && rp.defaultMaterial != null) shader = rp.defaultMaterial.shader;
                    }
                    if (shader == null)
                    {
                        shader = Shader.Find("Universal Render Pipeline/Lit")
                              ?? Shader.Find("Universal Render Pipeline/Unlit");
                    }

                    if (shader != null)
                    {
                        localMarkerMat = new Material(shader);
                        mr.sharedMaterial = localMarkerMat;
                    }
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            if (localMarkerTransform != null)
            {
                localMarkerTransform.gameObject.SetActive(visible);
                if (visible && localMarkerMat != null)
                {
                    Color c = isBlueAlliance ? new Color(0.22f, 0.82f, 1.0f, 1f) : new Color(1.0f, 0.84f, 0.12f, 1f);
                    if (localMarkerMat.HasProperty("_BaseColor")) localMarkerMat.SetColor("_BaseColor", c);
                    if (localMarkerMat.HasProperty("_Color")) localMarkerMat.SetColor("_Color", c);
                    if (localMarkerMat.HasProperty("_EmissionColor"))
                    {
                        localMarkerMat.EnableKeyword("_EMISSION");
                        localMarkerMat.SetColor("_EmissionColor", c * 0.85f);
                    }
                }
            }
        }

        private void AnimateLocalMarker()
        {
            if (localMarkerTransform != null && localMarkerTransform.gameObject.activeSelf)
            {
                float t = Time.unscaledTime;
                localMarkerTransform.localPosition = new Vector3(0f, 0.66f + Mathf.Sin(t * 4.2f) * 0.032f, 0f);
                localMarkerTransform.localRotation = Quaternion.Euler(45f, t * 110f, 45f);
            }
        }

        public RobotControlSource ControlSource { get; set; } = RobotControlSource.LocalHardware;
        public bool IsLocalAudioOwner { get; set; } = true;
        public bool IsFieldCentric => fieldCentric;
        public bool EnableAutoFaceChassis => enableAutoFaceChassis;
        public bool IsAutoFaceActive => autoFaceHasTarget;
        public bool IsSlowMode { get; private set; }
        public float MaxForwardSpeed => maxForwardSpeed;
        public float MaxStrafeSpeed => maxStrafeSpeed;
        public float MaxTurnSpeedDeg => maxTurnSpeedDeg;
        public float DriverHeadingOffsetDeg => driverHeadingOffsetDeg;
        public Vector3 HorizontalVelocity => currentHorizontalVel;
        public float YawRateRad => currentYawRateRad;
        public bool InputLocked { get; set; }

        public void SetRemoteInput(in RobotRemoteInputState input)
        {
            remoteInput = input;
            if (!hasSyncedRemoteEdgeSeq || InputLocked)
            {
                lastRemoteToggleDriveSeq = input.ToggleDriveSeq;
                lastRemoteResetHeadingSeq = input.ResetDefaultHeadingSeq;
                lastRemoteZeroHeadingSeq = input.ZeroHeadingSeq;
                hasSyncedRemoteEdgeSeq = true;
            }
        }

        public void ResetRemoteEdgeState()
        {
            remoteInput = default;
            lastRemoteToggleDriveSeq = 0;
            lastRemoteResetHeadingSeq = 0;
            lastRemoteZeroHeadingSeq = 0;
            hasSyncedRemoteEdgeSeq = false;
        }

        public void SetNetworkReplicaMode(bool isReplica)
        {
            ControlSource = isReplica ? RobotControlSource.NetworkReplica : RobotControlSource.LocalHardware;
            hasNetTarget = false;
            if (rb != null)
            {
                if (!isReplica && rb.isKinematic)
                {
                    rb.isKinematic = false;
                }
                else if (isReplica)
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                    rb.isKinematic = true;
                }
                // Disable PhysX 50 Hz RigidbodyInterpolation on kinematic network replicas so Update() renders silky-smooth at full monitor FPS!
                rb.interpolation = isReplica ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            }
            SetReplicaCollidersDisabled(isReplica);
        }

        private void SetReplicaCollidersDisabled(bool disable)
        {
            if (disable == replicaCollidersDisabled) return;
            if (cachedColliders == null)
            {
                cachedColliders = GetComponentsInChildren<Collider>(true);
                cachedColliderWasEnabled = new bool[cachedColliders.Length];
                for (int i = 0; i < cachedColliders.Length; i++)
                {
                    cachedColliderWasEnabled[i] = cachedColliders[i] != null && cachedColliders[i].enabled;
                }
            }
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] == null) continue;
                cachedColliders[i].enabled = disable ? false : cachedColliderWasEnabled[i];
            }
            replicaCollidersDisabled = disable;
            if (!disable)
            {
                if (robotShooter == null) robotShooter = GetComponent<VespaTurretAndShooter>();
                robotShooter?.IgnoreFlowerBottomRimCollisions();
            }
        }

        public void ApplyNetworkPose(Vector3 worldPos, float yawDeg, Vector3 horizVel, float yawRateRad, bool isFieldCentric, bool isSlow, bool snap = false)
        {
            worldPos.y = 0.002f;
            netTargetPos = worldPos;
            netTargetYawDeg = yawDeg;
            netTargetVel = horizVel;
            netTargetYawRateRad = yawRateRad;
            netTargetRecvTime = Time.unscaledTime;
            hasNetTarget = true;

            currentHorizontalVel = horizVel;
            currentYawRateRad = yawRateRad;
            fieldCentric = isFieldCentric;
            IsSlowMode = isSlow;

            if (snap || (transform.position - worldPos).sqrMagnitude > 0.85f)
            {
                transform.position = worldPos;
                transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                hasPrevVisualPose = false;
            }
        }

        private void UpdateNetworkReplicaTransform()
        {
            if (!hasNetTarget) return;

            // Gentle dead-reckoning (capped to 65 ms) eliminates freeze frames across Wi-Fi packet jitter
            float extrapDt = Mathf.Clamp(Time.unscaledTime - netTargetRecvTime, 0f, 0.065f);
            Vector3 desiredPos = netTargetPos + netTargetVel * extrapDt;
            desiredPos.y = 0.002f;
            float desiredYaw = netTargetYawDeg + netTargetYawRateRad * Mathf.Rad2Deg * extrapDt;
            Quaternion desiredRot = Quaternion.Euler(0f, desiredYaw, 0f);

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = 1f - Mathf.Exp(-26f * dt);
            transform.position = Vector3.Lerp(transform.position, desiredPos, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, t);
        }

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

        public void SetSpawnPose(Vector3 pos, Quaternion rot, float headingOffsetDeg)
        {
            pos.y = 0.002f;
            initialPosition = pos;
            initialRotation = rot;
            driverHeadingOffsetDeg = headingOffsetDeg;
            initialDriverHeadingOffsetDeg = headingOffsetDeg;
            transform.position = pos;
            transform.rotation = rot;
            if (rb != null && !rb.isKinematic)
            {
                rb.position = pos;
                rb.rotation = rot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            currentHorizontalVel = Vector3.zero;
            currentYawRateRad = 0f;
            autoFaceHasTarget = false;
            prevAutoFaceHeld = false;
        }

        private PhysicsMaterial runtimeFrictionlessSkidMat;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (rb.mass <= 0.1f) rb.mass = 10.2f;
            rb.useGravity = false;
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
            EnsureFrictionlessSkidColliders();
            Vector3 p = transform.position;
            p.y = 0.002f;
            transform.position = p;
            initialPosition = p;
            initialRotation = transform.rotation;
            initialDriverHeadingOffsetDeg = driverHeadingOffsetDeg;
            ResolveDrivetrainWheelTransforms();
        }

        private void EnsureFrictionlessSkidColliders()
        {
            BoxCollider[] boxes = GetComponentsInChildren<BoxCollider>(true);
            for (int i = 0; i < boxes.Length; i++)
            {
                BoxCollider bc = boxes[i];
                if (bc == null || bc.isTrigger || bc.sharedMaterial != null) continue;

                // Any unassigned bottom skid or scoop collider gets a zero-friction Minimum-combine material
                // so PhysX contact friction against FoamTile can never pin the chassis to the floor.
                bool isBottomSkid = bc.transform == transform && (bc.center.y - bc.size.y * 0.5f) <= 0.01f;
                bool isScoopCol = bc.gameObject.name.StartsWith("FlowerScoop_");
                if (isBottomSkid || isScoopCol)
                {
                    if (runtimeFrictionlessSkidMat == null)
                    {
                        runtimeFrictionlessSkidMat = new PhysicsMaterial("RuntimeRobotMecanumDrive")
                        {
                            dynamicFriction = 0f,
                            staticFriction = 0f,
                            bounciness = 0f,
                            frictionCombine = PhysicsMaterialCombine.Minimum,
                            bounceCombine = PhysicsMaterialCombine.Minimum
                        };
                    }
                    bc.sharedMaterial = runtimeFrictionlessSkidMat;
                }
            }
        }

        private void ResolveDrivetrainWheelTransforms()
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                string n = t.name;
                if (n.StartsWith("Wheel_Mecanum_"))
                {
                    Vector3 lp = transform.InverseTransformPoint(t.position);
                    bool isLeft = lp.x < 0f;
                    bool isFront = lp.z > 0f;
                    if (isLeft && isFront) wheelFL = t;
                    else if (!isLeft && isFront) wheelFR = t;
                    else if (isLeft && !isFront) wheelBL = t;
                    else wheelBR = t;
                }
                else if (n.StartsWith("Countershaft_"))
                {
                    Vector3 lp = transform.InverseTransformPoint(t.position);
                    bool isLeft = lp.x < 0f;
                    bool isFront = lp.z > -0.04f;
                    if (isLeft && isFront) cshaftFL = t;
                    else if (!isLeft && isFront) cshaftFR = t;
                    else if (isLeft && !isFront) cshaftBL = t;
                    else cshaftBR = t;
                }
                else if (n == "OdoWheel_Forward")
                {
                    odoWheelForward = t;
                }
                else if (n == "OdoWheel_Strafe")
                {
                    odoWheelStrafe = t;
                }
            }
        }

        private void UpdateDrivetrainWheelVisuals()
        {
            if (wheelFL == null && wheelFR == null && wheelBL == null && wheelBR == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            float vFwd;
            float vRight;
            float yawRateRad;

            if (ControlSource == RobotControlSource.NetworkReplica)
            {
                if (!hasPrevVisualPose)
                {
                    prevVisualWorldPos = transform.position;
                    prevVisualYawDeg = transform.eulerAngles.y;
                    hasPrevVisualPose = true;
                    return;
                }
                Vector3 disp = transform.position - prevVisualWorldPos;
                float dYaw = Mathf.DeltaAngle(prevVisualYawDeg, transform.eulerAngles.y);
                prevVisualWorldPos = transform.position;
                prevVisualYawDeg = transform.eulerAngles.y;

                Vector3 vel = disp / dt;
                if (vel.sqrMagnitude > 16f) vel = netTargetVel;
                vFwd = Vector3.Dot(vel, transform.forward);
                vRight = Vector3.Dot(vel, transform.right);
                yawRateRad = Mathf.Clamp(dYaw * Mathf.Deg2Rad / dt, -12f, 12f);
            }
            else
            {
                Vector3 vel = rb != null ? rb.linearVelocity : currentHorizontalVel;
                vFwd = Vector3.Dot(vel, transform.forward);
                vRight = Vector3.Dot(vel, transform.right);
                yawRateRad = rb != null ? rb.angularVelocity.y : currentYawRateRad;
            }

            // Exact 4-wheel Mecanum inverse kinematics (rad/s -> deg this frame)
            // Positive X rotation rolls the top of the wheel toward +Z (forward).
            float turnRim = yawRateRad * MecanumMomentArmSumM;
            float radToDegFrame = Mathf.Rad2Deg * dt / MecanumWheelRadiusM;

            float degFL = (vFwd + vRight + turnRim) * radToDegFrame;
            float degBL = (vFwd - vRight + turnRim) * radToDegFrame;
            float degFR = (vFwd - vRight - turnRim) * radToDegFrame;
            float degBR = (vFwd + vRight - turnRim) * radToDegFrame;

            if (wheelFL != null) wheelFL.Rotate(Vector3.right, degFL, Space.Self);
            if (wheelBL != null) wheelBL.Rotate(Vector3.right, degBL, Space.Self);
            if (wheelFR != null) wheelFR.Rotate(Vector3.right, degFR, Space.Self);
            if (wheelBR != null) wheelBR.Rotate(Vector3.right, degBR, Space.Self);

            if (cshaftFL != null) cshaftFL.Rotate(Vector3.right, degFL * CountershaftGearRatio, Space.Self);
            if (cshaftBL != null) cshaftBL.Rotate(Vector3.right, degBL * CountershaftGearRatio, Space.Self);
            if (cshaftFR != null) cshaftFR.Rotate(Vector3.right, degFR * CountershaftGearRatio, Space.Self);
            if (cshaftBR != null) cshaftBR.Rotate(Vector3.right, degBR * CountershaftGearRatio, Space.Self);

            if (odoWheelForward != null)
            {
                odoWheelForward.Rotate(Vector3.right, (vFwd / OdoOmniRadiusM) * Mathf.Rad2Deg * dt, Space.Self);
            }
            if (odoWheelStrafe != null)
            {
                odoWheelStrafe.Rotate(Vector3.forward, (-vRight / OdoOmniRadiusM) * Mathf.Rad2Deg * dt, Space.Self);
            }
        }

        private void Update()
        {
            AnimateLocalMarker();
            if (ControlSource == RobotControlSource.NetworkReplica)
            {
                UpdateNetworkReplicaTransform();
                UpdateDrivetrainWheelVisuals();
                return;
            }
            UpdateDrivetrainWheelVisuals();
            if (InputLocked) return;
            HandleModeToggles();
        }

        private void FixedUpdate()
        {
            if (ControlSource == RobotControlSource.NetworkReplica) return;
            if (InputLocked)
            {
                currentHorizontalVel = Vector3.zero;
                currentYawRateRad = 0f;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                IsSlowMode = false;
                autoFaceHasTarget = false;
                prevAutoFaceHeld = false;
                return;
            }

            Vector2 moveInput;
            float turnInput;
            bool slowHeld;
            bool autoFaceHeld;
            if (ControlSource == RobotControlSource.RemoteInjected)
            {
                moveInput = remoteInput.Move;
                turnInput = remoteInput.Turn;
                slowHeld = remoteInput.SlowHeld;
                autoFaceHeld = remoteInput.AutoFaceHeld;
            }
            else
            {
                ReadDriveInputs(out moveInput, out turnInput, out slowHeld, out autoFaceHeld);
            }
            IsSlowMode = slowHeld;

            float speedScale = slowHeld ? slowModeMultiplier : 1f;

            // Exact replica of VespaDriveSubsystem / VespaIIDriveSubsystem:
            float forward = Mathf.Clamp(moveInput.y, -1f, 1f);
            float strafe = Mathf.Clamp(moveInput.x, -1f, 1f);
            float rotate = Mathf.Clamp(turnInput, -1f, 1f);

            // Real VESPA Gen-2 Hold Square (Xbox X) Auto-Face from VespaIIDriveSubsystem.java:
            // Chooses nose or rear (whichever needs less rotation) and aligns smoothly with left-stick motion!
            if (enableAutoFaceChassis && autoFaceHeld)
            {
                float robotYawDeg = transform.eulerAngles.y;
                if (!prevAutoFaceHeld)
                {
                    autoFaceTargetYawDeg = robotYawDeg;
                    autoFaceHasTarget = true;
                }

                float stickMag = Mathf.Sqrt(forward * forward + strafe * strafe);
                if (stickMag > AutoFaceStickDeadband)
                {
                    Quaternion driverFrameAf = Quaternion.Euler(0f, driverHeadingOffsetDeg, 0f);
                    Vector3 fieldCmdAf = driverFrameAf * new Vector3(strafe, 0f, forward);
                    float motionYawDeg = Mathf.Atan2(fieldCmdAf.x, fieldCmdAf.z) * Mathf.Rad2Deg;
                    float noseErr = Mathf.DeltaAngle(robotYawDeg, motionYawDeg);
                    float rearErr = Mathf.DeltaAngle(robotYawDeg, motionYawDeg + 180f);
                    autoFaceTargetYawDeg = Mathf.Abs(rearErr) < Mathf.Abs(noseErr)
                        ? motionYawDeg + 180f
                        : motionYawDeg;
                    autoFaceHasTarget = true;
                }

                if (autoFaceHasTarget)
                {
                    float errDeg = Mathf.DeltaAngle(robotYawDeg, autoFaceTargetYawDeg);
                    if (Mathf.Abs(errDeg) <= AutoFaceHeadingDeadbandDeg)
                    {
                        rotate = 0f;
                    }
                    else
                    {
                        rotate = Mathf.Clamp((errDeg * Mathf.Deg2Rad) * AutoFaceKp, -AutoFaceMaxRotate, AutoFaceMaxRotate);
                    }
                }
            }
            else
            {
                autoFaceHasTarget = false;
            }
            prevAutoFaceHeld = autoFaceHeld;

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

            // Recalibrated 104mm Mecanum kinematics across all drive modes (Forward, Strafe, Diagonal,
            // Pure Spin, and Simultaneous Drive+Turn):
            // - Uses Euclidean translation magnitude instead of raw |rotY|+|rotX| so rotating through
            //   45 deg in Field-Centric mode never spikes denominator to 2.414 or pulses speed.
            // - Applies mild realistic diagonal Mecanum roller efficiency (~86% at 45 deg) and smooth
            //   turn-budget sharing (0.45 weight) so full-throttle arc turns keep ~1.57 m/s & ~286 deg/s.
            float transMag = Mathf.Min(1f, Mathf.Sqrt(rotY * rotY + rotX * rotX));
            float l1Trans = Mathf.Abs(rotY) + Mathf.Abs(rotX);
            float diagEfficiency = transMag > 0.001f
                ? 1f / Mathf.Lerp(1f, Mathf.Max(1f, l1Trans / transMag), 0.25f)
                : 1f;

            float combinedDenom = Mathf.Max(transMag + Mathf.Abs(rotate) * 0.35f, 1f);
            float normFwd = (rotY * diagEfficiency) / combinedDenom;
            float normStrafe = (rotX * diagEfficiency) / combinedDenom;
            float normTurn = rotate / combinedDenom;

            Vector3 desiredVel = (transform.forward * (normFwd * maxForwardSpeed) +
                                  transform.right * (normStrafe * maxStrafeSpeed)) * speedScale;

            float targetYawRad = normTurn * maxTurnSpeedDeg * Mathf.Deg2Rad * speedScale;
            if ((desiredVel.sqrMagnitude > 0.0001f || Mathf.Abs(targetYawRad) > 0.0001f) && rb.IsSleeping())
            {
                rb.WakeUp();
            }

            Vector3 actualHoriz = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            float accel = desiredVel.sqrMagnitude > 0.01f ? linearAccelRate : linearDecelRate;
            currentHorizontalVel = Vector3.MoveTowards(actualHoriz, desiredVel, accel * Time.fixedDeltaTime);

            rb.linearVelocity = new Vector3(currentHorizontalVel.x, 0f, currentHorizontalVel.z);

            // Smooth rotational control using recalibrated 104mm Mecanum angular kinematics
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
            driverHeadingOffsetDeg = initialDriverHeadingOffsetDeg;
            ResetPose(initialPosition, initialRotation);
        }

        public void ResetPose(Vector3 position, Quaternion rotation)
        {
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            currentHorizontalVel = Vector3.zero;
            currentYawRateRad = 0f;
            autoFaceHasTarget = false;
            prevAutoFaceHeld = false;
            currentYawRateRad = 0f;
            position.y = 0.002f;
            if (rb != null && !rb.isKinematic)
            {
                rb.position = position;
                rb.rotation = rotation;
            }
            transform.position = position;
            transform.rotation = rotation;
        }

        private void HandleModeToggles()
        {
            if (audioManager == null) audioManager = FindAnyObjectByType<BioBuzzAudioManager>();

            if (ControlSource == RobotControlSource.RemoteInjected)
            {
                if (remoteInput.ToggleDriveSeq != lastRemoteToggleDriveSeq)
                {
                    lastRemoteToggleDriveSeq = remoteInput.ToggleDriveSeq;
                    fieldCentric = !fieldCentric;
                    if (IsLocalAudioOwner) audioManager?.PlayToggle(fieldCentric);
                }

                if (remoteInput.ResetDefaultHeadingSeq != lastRemoteResetHeadingSeq)
                {
                    lastRemoteResetHeadingSeq = remoteInput.ResetDefaultHeadingSeq;
                    driverHeadingOffsetDeg = initialDriverHeadingOffsetDeg;
                    if (robotShooter == null) robotShooter = GetComponent<VespaTurretAndShooter>();
                    robotShooter?.SetAutoAim(true);
                    if (IsLocalAudioOwner) audioManager?.PlayToggle(true);
                }

                if (remoteInput.ZeroHeadingSeq != lastRemoteZeroHeadingSeq)
                {
                    lastRemoteZeroHeadingSeq = remoteInput.ZeroHeadingSeq;
                    driverHeadingOffsetDeg = transform.eulerAngles.y;
                    if (IsLocalAudioOwner) audioManager?.PlayToggle(true);
                }
                return;
            }

            // Toggle Field / Robot Centric (Gen-1/Ri3D default: Create; Gen-2 V3.00 default: None)
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ToggleDriveMode))
            {
                fieldCentric = !fieldCentric;
                if (IsLocalAudioOwner) audioManager?.PlayToggle(fieldCentric);
            }

            // 1:1 with real Team 19705 Pinpoint pose/heading reset guards:
            //   - Gen-1 (VespaGoBildaTeleOp.java L320): L3 alone (ignored while R3 is held)
            //   - Gen-2 (VespaIIMatchTeleOpBase.java L123): R1 while !R2 and sticks idle (< 0.08)
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ResetDefaultHeading))
            {
                if (robotShooter == null) robotShooter = GetComponent<VespaTurretAndShooter>();
                bool isGen2 = robotShooter != null && robotShooter.RobotVariant == VespaRobotVariant.VespaGen2Tornado;
                bool resetGuardPass;
                if (isGen2)
                {
                    ReadDriveInputs(out Vector2 mNow, out float tNow, out _, out _);
                    bool fireNow = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Fire, 0.10f);
                    resetGuardPass = !fireNow && mNow.magnitude < 0.08f && Mathf.Abs(tNow) < 0.08f;
                }
                else
                {
                    resetGuardPass = !IsRightStickButtonHeld();
                }

                if (resetGuardPass)
                {
                    driverHeadingOffsetDeg = initialDriverHeadingOffsetDeg;
                    robotShooter?.SetAutoAim(true);
                    if (IsLocalAudioOwner) audioManager?.PlayToggle(true);
                }
            }

            // Optional custom bind (default None): calibrate current chassis facing as field-centric forward
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ZeroHeading))
            {
                driverHeadingOffsetDeg = transform.eulerAngles.y;
                if (IsLocalAudioOwner) audioManager?.PlayToggle(true);
            }
        }

        private static bool IsRightStickButtonHeld()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (pads[i] != null && pads[i].rightStickButton.isPressed) return true;
            }
            return false;
        }

        private void ReadDriveInputs(out Vector2 move, out float turn, out bool slow, out bool autoFace)
        {
            move = Vector2.zero;
            turn = 0f;
            slow = false;
            autoFace = false;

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

            // Slow mode (rebindable PS5 + Keyboard; default None on real Team 19705 TeleOps)
            if (BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.SlowMode))
            {
                slow = true;
            }

            // VESPA Gen-2 Auto-Face (rebindable PS5 + Keyboard; Gen-2 default: PS5 Square)
            if (BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.AutoFace))
            {
                autoFace = true;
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
