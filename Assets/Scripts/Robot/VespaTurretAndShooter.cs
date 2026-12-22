using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Field;

namespace BioBuzzSim.Robot
{
    /// <summary>
    /// Simulates Team 19705 VESPA's real physical scoring and ball-handling mechanics:
    /// - Contact-only spinning silicone star roller intake (NO air-gap magic suction):
    ///   balls must physically contact the 50 mm spinning front silicone rollers before
    ///   tangential friction & helical paddles pull Pollen underneath into the rear chute.
    /// - Nectar (91 mm) cannot fit beneath the 71 mm front roller gap; pure physical roller
    ///   contact immediately kicks & spins Nectar straight back out the front channel.
    /// - Full-deploy physical Flower Scoop (88 deg around true CAD hinge) lowers to floor
    ///   height with a real wedge collider to scoop stacked Pollen out of the 4 Flowers.
    /// - 360-degree rotating top deflector turret auto-aims & launches Pollen (R2 / Enter / K).
    /// </summary>
    public class VespaTurretAndShooter : MonoBehaviour
    {
        [Header("Alliance & Target References")]
        [SerializeField] private bool isRedAlliance = true;
        [SerializeField] private HivePivotBalancer targetHive;
        [SerializeField] private Transform audienceCellTarget;
        [SerializeField] private Transform scoringCellTarget;

        [Header("Articulated CAD Transforms")]
        [SerializeField] private Transform turret360Transform;
        [SerializeField] private Transform flowerScoopTransform;
        [SerializeField] private Transform intakeRollerTransform;
        [SerializeField] private Transform intakeZoneOrigin;
        [SerializeField] private Transform launchMuzzle;

        [Header("Physical Silicone Roller Intake (Contact-Only)")]
        [SerializeField] private int maxTotalCapacity = 4;
        [SerializeField] private float intakeCooldown = 0.14f;
        [SerializeField] private float outtakeCooldown = 0.22f;
        [SerializeField] private float rollerRadius = 0.0255f;          // 50 mm silicone star roller
        [SerializeField] private float rollerHalfWidthX = 0.140f;       // 280 mm roller span
        [SerializeField] private float rollerContactTolerance = 0.008f; // 8 mm silicone finger flex (NO air-gap suction!)
        [SerializeField] private float rollerSpinSpeedDeg = 780f;       // Visual + physical spin rate
        [SerializeField] private float rollerPullForceAccel = 34f;      // Tangential grip acceleration on contact
        [SerializeField] private float rollerPullMaxSpeed = 2.4f;       // Max tangential belt speed
        [SerializeField] private float throatCaptureMaxZ = 0.125f;      // Deep behind front roller (Z=0.168) before belt pickup
        [SerializeField] private float throatCaptureMinZ = 0.020f;
        [SerializeField] private float nectarChannelDuration = 0.26f;   // Transit time up VESPA's upper Nectar chute
        [SerializeField] private float nectarUpperExitSpeed = 2.85f;    // Forward exit velocity out of upper channel
        [SerializeField] private float nectarUpperExitLift = 0.95f;     // Slight upward arc out of upper channel
        [SerializeField] private float outtakeSpeed = 2.65f;
        [SerializeField] private float transferBeltSpeed = 1.85f;

        [Header("Flower Scoop Settings (19705 Compliant Wall-Retracting Scoop)")]
        [SerializeField] private float scoopDeployedAngleDeg = 88f;
        [SerializeField] private float scoopWallRetractAngleDeg = 55f;
        [SerializeField] private float scoopMoveSpeedDeg = 420f;

        [Header("Turret & Ballistic Shooter Settings")]
        [SerializeField] private bool autoAimEnabled = true;
        [SerializeField] private float turretMaxYawSpeedDeg = 540f;
        [SerializeField] private float fireCooldown = 0.20f; // 0.2s/group VESPA spec
        [SerializeField] private float manualLaunchSpeed = 5.4f;
        [SerializeField] private float manualLaunchElevationDeg = 52f;
        [SerializeField] private float minApexHeightAboveTarget = 0.36f;
        [SerializeField] private bool showTrajectoryPreview = false;

        private struct HeldPollenState
        {
            public Rigidbody Ball;
            public Vector3 LocalPos;
        }

        private struct UpperChannelNectarState
        {
            public Rigidbody Ball;
            public float StartTime;
            public Vector3 EntryLocalPos;
        }

        private readonly List<HeldPollenState> pollenHopper = new List<HeldPollenState>();
        private readonly List<UpperChannelNectarState> upperChannelNectars = new List<UpperChannelNectarState>();
        private readonly List<Rigidbody> fieldBalls = new List<Rigidbody>();
        private readonly Dictionary<Rigidbody, float> reintakeLockoutUntil = new Dictionary<Rigidbody, float>();

        private Rigidbody chassisRb;
        private LineRenderer trajectoryLine;

        private float nextIntakeTime;
        private float nextOuttakeTime;
        private float nextFireTime;
        private float currentTurretYawDeg;
        private float manualTurretYawDeg;
        private bool intakeToggleOn;
        private bool scoopDeployed;
        private float scoopAngleDeg;
        private float currentRollerSpinDegPerSec;

        private Vector3 lastSolvedLaunchVel = Vector3.up * 4f;
        private bool hasValidBallisticSolution;

        // Exact CAD fallback axle position if intakeRollerTransform is unset (Unity local meters)
        private static readonly Vector3 DefaultRollerLocalPos = new Vector3(0f, 0.0965f, 0.1678f);

        public int HeldPollenCount => pollenHopper.Count;
        public int PassingNectarCount => upperChannelNectars.Count;
        public int HeldCount => pollenHopper.Count;
        public bool IsAutoAimEnabled => autoAimEnabled;
        public void SetAutoAim(bool enabled) => autoAimEnabled = enabled;
        public bool IsIntakeActive { get; private set; }
        public bool IsOuttakeActive { get; private set; }
        public bool IsScoopDeployed => scoopDeployed;
        public float CurrentScoopAngleDeg => scoopAngleDeg;
        public bool InputLocked { get; set; }

        private void Awake()
        {
            chassisRb = GetComponent<Rigidbody>();
            SetupTrajectoryLine();
        }

        private void Start()
        {
            CacheFieldBalls();
            IgnoreFlowerBottomRimCollisions();
            PreloadInitialHopperBalls();
        }

        private void Update()
        {
            if (!InputLocked)
            {
                HandleMechanismInputs();
            }
            else
            {
                IsIntakeActive = false;
                IsOuttakeActive = false;
            }
            UpdateTurretTracking();
            UpdateScoopAnimation();
            UpdateRollerVisualSpin();
            UpdateTrajectoryPreview();
        }

        private void LateUpdate()
        {
            UpdateHeldBallPositions();
        }

        private void FixedUpdate()
        {
            if (IsIntakeActive && !IsOuttakeActive)
            {
                RunContactOnlyRollerIntake();
            }
            else if (IsOuttakeActive)
            {
                RunContactOnlyRollerReverse();
            }
        }

        private void IgnoreFlowerBottomRimCollisions()
        {
            if (flowerScoopTransform == null) return;
            Collider[] scoopCols = flowerScoopTransform.GetComponentsInChildren<Collider>(true);
            if (scoopCols.Length == 0) return;

            Collider[] allCols = FindObjectsByType<Collider>();
            for (int i = 0; i < allCols.Length; i++)
            {
                Collider c = allCols[i];
                if (c != null && c.gameObject.name.StartsWith("BottomRimCol_"))
                {
                    for (int j = 0; j < scoopCols.Length; j++)
                    {
                        if (scoopCols[j] != null)
                        {
                            Physics.IgnoreCollision(scoopCols[j], c, true);
                        }
                    }
                }
            }
        }

        private void CacheFieldBalls()
        {
            fieldBalls.Clear();
            Rigidbody[] allBodies = FindObjectsByType<Rigidbody>();
            for (int i = 0; i < allBodies.Length; i++)
            {
                Rigidbody rb = allBodies[i];
                if (rb == null || rb == chassisRb) continue;
                string n = rb.gameObject.name;
                if (n.StartsWith("Pollen_") || n.StartsWith("Nectar_"))
                {
                    fieldBalls.Add(rb);
                }
            }
        }

        private void HandleMechanismInputs()
        {
            Gamepad gp = GetActiveGamepad();
            Keyboard kb = Keyboard.current;

            // Toggle Auto-Aim (PS5 Square / Keyboard T)
            if ((gp != null && gp.buttonWest.wasPressedThisFrame) || (kb != null && kb.tKey.wasPressedThisFrame))
            {
                autoAimEnabled = !autoAimEnabled;
            }

            // Toggle Flower Scoop full down/up (PS5 Circle / Keyboard U)
            if ((gp != null && gp.buttonEast.wasPressedThisFrame) || (kb != null && kb.uKey.wasPressedThisFrame))
            {
                scoopDeployed = !scoopDeployed;
            }

            // Fire / Shoot Pollen ONLY out of 360 Turret (PS5 R2 / Keyboard Enter or K)
            bool fireHeld = (gp != null && gp.rightTrigger.ReadValue() > 0.35f) ||
                            (kb != null && (kb.enterKey.isPressed || kb.kKey.isPressed));

            // Intake: hold PS5 L2 / Keyboard Space, tap I to toggle, OR hold Fire (R2 / Enter / K)
            // so shooting also drives the intake/transfer rollers forward to feed remaining balls up!
            if (kb != null && kb.iKey.wasPressedThisFrame)
            {
                intakeToggleOn = !intakeToggleOn;
            }
            bool holdIntake = (gp != null && gp.leftTrigger.ReadValue() > 0.25f) || (kb != null && kb.spaceKey.isPressed);
            IsIntakeActive = holdIntake || intakeToggleOn || fireHeld;

            // Outtake / Reverse rollers (PS5 L1 / Keyboard O)
            bool outtakeHeld = (gp != null && gp.leftShoulder.isPressed) || (kb != null && kb.oKey.isPressed);
            bool outtakeTapped = (gp != null && gp.leftShoulder.wasPressedThisFrame) || (kb != null && kb.oKey.wasPressedThisFrame);
            IsOuttakeActive = outtakeHeld;

            if ((outtakeTapped || outtakeHeld) && pollenHopper.Count > 0 && Time.time >= nextOuttakeTime)
            {
                EjectPollenFront();
                nextOuttakeTime = Time.time + outtakeCooldown;
            }

            // Manual turret rotation when Auto-Aim is off (D-Pad Left/Right or J/L)
            if (!autoAimEnabled)
            {
                float manualInput = 0f;
                if (gp != null)
                {
                    if (gp.dpad.right.isPressed) manualInput += 1f;
                    if (gp.dpad.left.isPressed) manualInput -= 1f;
                }
                if (kb != null)
                {
                    if (kb.lKey.isPressed) manualInput += 1f;
                    if (kb.jKey.isPressed) manualInput -= 1f;
                }
                manualTurretYawDeg = Mathf.Repeat(manualTurretYawDeg + manualInput * 180f * Time.deltaTime, 360f);
            }

            if (fireHeld && pollenHopper.Count > 0 && Time.time >= nextFireTime)
            {
                FireOnePollen();
                nextFireTime = Time.time + fireCooldown;
            }
        }

        private static Gamepad GetActiveGamepad()
        {
            if (Gamepad.current != null) return Gamepad.current;
            var pads = Gamepad.all;
            return pads.Count > 0 ? pads[0] : null;
        }

        private Vector3 GetRollerAxleLocalPos()
        {
            return intakeRollerTransform != null ? intakeRollerTransform.localPosition : DefaultRollerLocalPos;
        }

        private void RunContactOnlyRollerIntake()
        {
            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            Vector3 rollerLocal = GetRollerAxleLocalPos();
            Vector3 rollerWorldCenter = transform.TransformPoint(rollerLocal);

            for (int i = 0; i < fieldBalls.Count; i++)
            {
                Rigidbody ball = fieldBalls[i];
                if (ball == null || ball.isKinematic) continue;
                if (IsHeldPollen(ball) || IsInUpperNectarChannel(ball)) continue;

                if (reintakeLockoutUntil.TryGetValue(ball, out float unlockTime) && Time.time < unlockTime)
                {
                    continue;
                }

                // Broad fast reject (> 24 cm from front roller shaft)
                if ((ball.position - rollerWorldCenter).sqrMagnitude > 0.058f) continue;

                Vector3 localPos = transform.InverseTransformPoint(ball.position);
                bool isNectar = ball.gameObject.name.StartsWith("Nectar_");
                float ballRadius = isNectar ? 0.0457f : 0.0355f;

                // -----------------------------------------------------------------
                // STAGE 2 CHECK: Only pick up Pollen AFTER it has physically rolled
                // ALL THE WAY underneath the front roller into the deep rear chute!
                // -----------------------------------------------------------------
                if (!isNectar && HeldCount < maxTotalCapacity && Time.time >= nextIntakeTime &&
                    localPos.z <= throatCaptureMaxZ && localPos.z >= throatCaptureMinZ &&
                    Mathf.Abs(localPos.x) <= 0.118f &&
                    localPos.y >= 0.01f && localPos.y <= 0.115f)
                {
                    CapturePollenInHopper(ball, snapToSlot: false);
                    nextIntakeTime = Time.time + intakeCooldown;
                    continue;
                }

                // -----------------------------------------------------------------
                // STAGE 1: TRUE PHYSICAL CONTACT WITH THE SPINNING SILICONE ROLLER
                // Zero force unless the ball surface physically touches the fingers!
                // -----------------------------------------------------------------
                float clampedX = Mathf.Clamp(localPos.x, -rollerHalfWidthX, rollerHalfWidthX);
                Vector3 deltaFromAxle = new Vector3(
                    localPos.x - clampedX,
                    localPos.y - rollerLocal.y,
                    localPos.z - rollerLocal.z);

                float distToAxle = deltaFromAxle.magnitude;
                float surfaceGap = distToAxle - (rollerRadius + ballRadius);

                // Strictly contact-only: if there is an air gap > 6 mm, apply ZERO force!
                if (surfaceGap > rollerContactTolerance)
                {
                    continue;
                }

                // Reject contact across a static perimeter wall
                if (IsBlockedByStaticObstacle(rollerWorldCenter, ball))
                {
                    continue;
                }

                if (isNectar)
                {
                    // Contact-only entry into VESPA's real upper Nectar chute (大球通道, X=[-0.054,+0.054], Y=[0.155,0.331]):
                    // pulled inward under the front roller, lifted by the 120mm center sorting wheel,
                    // and automatically spit forward out of the UPPER exit channel ABOVE the intake!
                    StartUpperChannelNectar(ball, localPos);
                    continue;
                }

                // Pollen physically touched by the spinning silicone star fingers:
                // Apply pure tangential roller friction backward under the roller + helical inward centering.
                if (HeldCount >= maxTotalCapacity) continue;

                // Contact tangent for +X rotation (bottom sweeps backward along -Z into the robot)
                Vector3 localRadial = distToAxle > 0.001f ? (deltaFromAxle / distToAxle) : Vector3.down;
                Vector3 localTangent = Vector3.Cross(Vector3.right, localRadial);
                // Keep force mostly horizontal backward into the chute so balls rolling off the floor
                // or off the FlowerScoop ramp get crisply pulled underneath the roller into the throat
                if (localPos.y <= rollerLocal.y + 0.018f && localTangent.z > -0.82f)
                {
                    localTangent.z = -0.85f;
                }
                localTangent.y = Mathf.Clamp(localTangent.y, -0.32f, 0.06f);
                // Helical left/right paddles gently funnel off-center Pollen toward X = 0
                localTangent.x = Mathf.Clamp(-localPos.x * 3.8f, -0.55f, 0.55f);
                if (localTangent.sqrMagnitude < 0.01f) localTangent = Vector3.back;
                localTangent.Normalize();

                Vector3 worldPushDir = transform.TransformDirection(localTangent);
                Vector3 relVel = ball.linearVelocity - chassisVel;
                float speedAlongDir = Vector3.Dot(relVel, worldPushDir);
                if (speedAlongDir < rollerPullMaxSpeed)
                {
                    ball.AddForce(worldPushDir * rollerPullForceAccel, ForceMode.Acceleration);
                }

                // Realistic backward rolling top-spin imparted by the silicone star fingers
                ball.angularVelocity = Vector3.Lerp(ball.angularVelocity, -transform.right * 28f, 14f * Time.fixedDeltaTime);
            }
        }

        private void RunContactOnlyRollerReverse()
        {
            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            Vector3 rollerLocal = GetRollerAxleLocalPos();
            Vector3 rollerWorldCenter = transform.TransformPoint(rollerLocal);

            for (int i = 0; i < fieldBalls.Count; i++)
            {
                Rigidbody ball = fieldBalls[i];
                if (ball == null || ball.isKinematic) continue;
                if ((ball.position - rollerWorldCenter).sqrMagnitude > 0.058f) continue;

                Vector3 localPos = transform.InverseTransformPoint(ball.position);
                bool isNectar = ball.gameObject.name.StartsWith("Nectar_");
                float ballRadius = isNectar ? 0.0457f : 0.0355f;

                float clampedX = Mathf.Clamp(localPos.x, -rollerHalfWidthX, rollerHalfWidthX);
                Vector3 deltaFromAxle = new Vector3(
                    localPos.x - clampedX,
                    localPos.y - rollerLocal.y,
                    localPos.z - rollerLocal.z);

                if (deltaFromAxle.magnitude <= rollerRadius + ballRadius + rollerContactTolerance)
                {
                    Vector3 pushDir = transform.forward;
                    ball.AddForce(pushDir * (rollerPullForceAccel * 1.1f), ForceMode.Acceleration);
                    ball.angularVelocity = Vector3.Lerp(ball.angularVelocity, transform.right * 24f, 14f * Time.fixedDeltaTime);
                }
            }
        }

        private bool IsBlockedByStaticObstacle(Vector3 origin, Rigidbody targetBall)
        {
            Vector3 dir = targetBall.position - origin;
            float dist = dir.magnitude;
            if (dist < 0.02f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.attachedRigidbody == targetBall || col.attachedRigidbody == chassisRb) continue;
                if (col.attachedRigidbody == null)
                {
                    string n = col.gameObject.name;
                    if (n.Contains("Wall") || n.Contains("Perimeter") || n.Contains("Rail"))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void UpdateRollerVisualSpin()
        {
            if (intakeRollerTransform == null) return;

            float targetSpin = 0f;
            if (IsOuttakeActive) targetSpin = -rollerSpinSpeedDeg;
            else if (IsIntakeActive) targetSpin = +rollerSpinSpeedDeg; // +X rotation: bottom sweeps backward into robot

            currentRollerSpinDegPerSec = Mathf.MoveTowards(currentRollerSpinDegPerSec, targetSpin, 3200f * Time.deltaTime);
            if (Mathf.Abs(currentRollerSpinDegPerSec) > 0.5f)
            {
                intakeRollerTransform.Rotate(Vector3.right, currentRollerSpinDegPerSec * Time.deltaTime, Space.Self);
            }
        }

        private void UpdateTurretTracking()
        {
            if (turret360Transform == null) return;

            Vector3 muzzlePos = launchMuzzle != null ? launchMuzzle.position : turret360Transform.position + Vector3.up * 0.12f;
            float desiredLocalYaw = manualTurretYawDeg;
            hasValidBallisticSolution = false;

            if (autoAimEnabled)
            {
                Transform activeCell = GetActiveUpwardHiveCell();
                if (activeCell != null)
                {
                    Vector3 aimPoint = activeCell.position + Vector3.up * 0.08f;
                    Vector3 robotVel = chassisRb != null ? new Vector3(chassisRb.linearVelocity.x, 0f, chassisRb.linearVelocity.z) : Vector3.zero;

                    if (SolveBallisticLaunch(muzzlePos, aimPoint, robotVel, out Vector3 worldLaunchVel))
                    {
                        lastSolvedLaunchVel = worldLaunchVel;
                        hasValidBallisticSolution = true;

                        Vector3 flatDir = new Vector3(worldLaunchVel.x, 0f, worldLaunchVel.z);
                        if (flatDir.sqrMagnitude > 0.001f)
                        {
                            Vector3 localDir = transform.InverseTransformDirection(flatDir.normalized);
                            desiredLocalYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                        }
                    }
                }
            }

            if (!hasValidBallisticSolution)
            {
                float worldYaw = transform.eulerAngles.y + desiredLocalYaw;
                Quaternion launchRot = Quaternion.Euler(-manualLaunchElevationDeg, worldYaw, 0f);
                Vector3 robotVel = chassisRb != null ? new Vector3(chassisRb.linearVelocity.x, 0f, chassisRb.linearVelocity.z) : Vector3.zero;
                lastSolvedLaunchVel = launchRot * Vector3.forward * manualLaunchSpeed + robotVel * 0.35f;
            }

            float delta = Mathf.DeltaAngle(currentTurretYawDeg, desiredLocalYaw);
            float maxStep = turretMaxYawSpeedDeg * Time.deltaTime;
            currentTurretYawDeg += Mathf.Clamp(delta, -maxStep, maxStep);
            turret360Transform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg, 0f);
        }

        private Transform GetActiveUpwardHiveCell()
        {
            if (targetHive == null)
            {
                return audienceCellTarget != null ? audienceCellTarget : scoringCellTarget;
            }

            if (targetHive.IsAudienceCellUp && audienceCellTarget != null) return audienceCellTarget;
            if (targetHive.IsScoringCellUp && scoringCellTarget != null) return scoringCellTarget;
            return audienceCellTarget != null ? audienceCellTarget : scoringCellTarget;
        }

        private bool SolveBallisticLaunch(Vector3 start, Vector3 target, Vector3 robotVel, out Vector3 launchVelocity)
        {
            float g = Mathf.Abs(Physics.gravity.y);
            float apexY = Mathf.Max(start.y, target.y) + minApexHeightAboveTarget;

            float dyUp = Mathf.Max(0.05f, apexY - start.y);
            float dyDown = Mathf.Max(0.05f, apexY - target.y);

            float vy = Mathf.Sqrt(2f * g * dyUp);
            float tUp = vy / g;
            float tDown = Mathf.Sqrt(2f * dyDown / g);
            float totalTime = tUp + tDown;

            if (totalTime < 0.08f)
            {
                launchVelocity = Vector3.up * 4f;
                return false;
            }

            Vector3 flatDelta = new Vector3(target.x - start.x, 0f, target.z - start.z);
            Vector3 requiredFlatVel = flatDelta / totalTime;

            float maxHorizSpeed = 7.2f;
            if (requiredFlatVel.magnitude > maxHorizSpeed)
            {
                requiredFlatVel = requiredFlatVel.normalized * maxHorizSpeed;
            }

            launchVelocity = new Vector3(requiredFlatVel.x, vy, requiredFlatVel.z);
            return true;
        }

        private bool IsHeldPollen(Rigidbody ball)
        {
            for (int i = 0; i < pollenHopper.Count; i++)
            {
                if (pollenHopper[i].Ball == ball) return true;
            }
            return false;
        }

        public void CapturePollenInHopper(Rigidbody ballRb, bool snapToSlot = false)
        {
            if (ballRb == null || HeldCount >= maxTotalCapacity || IsHeldPollen(ballRb)) return;
            if (ballRb.gameObject.name.StartsWith("Nectar_")) return;

            SetBallCapturedState(ballRb);

            int slotIdx = pollenHopper.Count;
            Vector3 startLocal;
            if (snapToSlot)
            {
                startLocal = GetPollenHopperSlotLocal(slotIdx);
            }
            else
            {
                Vector3 rawLocal = transform.InverseTransformPoint(ballRb.position);
                startLocal = new Vector3(
                    Mathf.Clamp(rawLocal.x, -0.09f, 0.09f),
                    Mathf.Clamp(rawLocal.y, 0.042f, 0.12f),
                    Mathf.Clamp(rawLocal.z, 0.02f, 0.12f));
            }

            ballRb.transform.position = transform.TransformPoint(startLocal);
            pollenHopper.Add(new HeldPollenState
            {
                Ball = ballRb,
                LocalPos = startLocal
            });
        }

        private Vector3 GetPollenHopperSlotLocal(int index)
        {
            float t = index / (float)Mathf.Max(1, maxTotalCapacity - 1);
            return new Vector3(0f, Mathf.Lerp(0.22f, 0.075f, t), Mathf.Lerp(-0.085f, 0.070f, t));
        }

        private bool IsInUpperNectarChannel(Rigidbody ball)
        {
            for (int i = 0; i < upperChannelNectars.Count; i++)
            {
                if (upperChannelNectars[i].Ball == ball) return true;
            }
            return false;
        }

        private void StartUpperChannelNectar(Rigidbody ballRb, Vector3 entryLocalPos)
        {
            if (ballRb == null || IsInUpperNectarChannel(ballRb)) return;

            SetBallCapturedState(ballRb);
            Vector3 clampedEntry = new Vector3(
                Mathf.Clamp(entryLocalPos.x, -0.09f, 0.09f),
                Mathf.Clamp(entryLocalPos.y, 0.045f, 0.11f),
                Mathf.Clamp(entryLocalPos.z, 0.13f, 0.22f));

            upperChannelNectars.Add(new UpperChannelNectarState
            {
                Ball = ballRb,
                StartTime = Time.time,
                EntryLocalPos = clampedEntry
            });
        }

        private static Vector3 EvalUpperNectarChannelLocal(Vector3 entryLocal, float t)
        {
            // Exact CAD path through VESPA's center sorter & upper Nectar chute (大球通道):
            // P0: front intake roller contact -> P1: sorter lower throat (0, 0.13, +0.03)
            // -> P2: upper chute crest under top guide (0, 0.255, +0.05) -> P3: upper front exit ABOVE intake (0, 0.268, +0.205)
            Vector3 p0 = entryLocal;
            Vector3 p1 = new Vector3(0f, 0.135f, 0.035f);
            Vector3 p2 = new Vector3(0f, 0.258f, 0.055f);
            Vector3 p3 = new Vector3(0f, 0.268f, 0.205f);

            float u = Mathf.Clamp01(t);
            float inv = 1f - u;
            return (inv * inv * inv) * p0
                 + (3f * inv * inv * u) * p1
                 + (3f * inv * u * u) * p2
                 + (u * u * u) * p3;
        }

        private static void SetBallCapturedState(Rigidbody ballRb)
        {
            if (!ballRb.isKinematic)
            {
                ballRb.linearVelocity = Vector3.zero;
                ballRb.angularVelocity = Vector3.zero;
            }
            ballRb.isKinematic = true;
            Collider col = ballRb.GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }

        private void FireOnePollen()
        {
            if (pollenHopper.Count == 0) return;

            Rigidbody ball = pollenHopper[0].Ball;
            pollenHopper.RemoveAt(0);
            if (ball == null) return;

            Vector3 muzzlePos = launchMuzzle != null
                ? launchMuzzle.position
                : (turret360Transform != null ? turret360Transform.position + Vector3.up * 0.13f : transform.position + Vector3.up * 0.42f);

            ball.isKinematic = false;
            ball.transform.position = muzzlePos;
            ball.position = muzzlePos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            ball.linearVelocity = lastSolvedLaunchVel;
            Vector3 spinAxis = Vector3.Cross(Vector3.up, lastSolvedLaunchVel.normalized);
            ball.angularVelocity = spinAxis * 22f;
            reintakeLockoutUntil[ball] = Time.time + 0.45f;
        }

        private void EjectPollenFront()
        {
            if (pollenHopper.Count == 0) return;

            int last = pollenHopper.Count - 1;
            Rigidbody ball = pollenHopper[last].Ball;
            pollenHopper.RemoveAt(last);
            if (ball == null) return;

            Vector3 exitPos = transform.TransformPoint(new Vector3(0f, 0.050f, 0.228f));
            ball.isKinematic = false;
            ball.transform.position = exitPos;
            ball.position = exitPos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            ball.linearVelocity = chassisVel + transform.forward * outtakeSpeed + Vector3.up * 0.24f;
            ball.angularVelocity = transform.right * 24f;
            reintakeLockoutUntil[ball] = Time.time + 0.50f;
            nextIntakeTime = Time.time + 0.25f;
        }

        private void UpdateHeldBallPositions()
        {
            // 1. Move held Pollen strictly in ROBOT LOCAL SPACE during LateUpdate (zero lag at any chassis speed!)
            for (int i = 0; i < pollenHopper.Count; i++)
            {
                HeldPollenState state = pollenHopper[i];
                if (state.Ball == null) continue;

                Vector3 targetLocal = GetPollenHopperSlotLocal(i);
                state.LocalPos = Vector3.MoveTowards(state.LocalPos, targetLocal, transferBeltSpeed * Time.deltaTime);
                pollenHopper[i] = state;

                state.Ball.transform.position = transform.TransformPoint(state.LocalPos);
                state.Ball.transform.rotation = transform.rotation;
            }

            // 2. Sweep Nectar up through VESPA's upper Nectar channel (大球通道) in LOCAL SPACE
            //    and automatically eject forward ABOVE the front intake!
            for (int i = upperChannelNectars.Count - 1; i >= 0; i--)
            {
                UpperChannelNectarState state = upperChannelNectars[i];
                if (state.Ball == null)
                {
                    upperChannelNectars.RemoveAt(i);
                    continue;
                }

                float progress = (Time.time - state.StartTime) / Mathf.Max(0.08f, nectarChannelDuration);
                if (progress < 1f)
                {
                    Vector3 localPos = EvalUpperNectarChannelLocal(state.EntryLocalPos, progress);
                    state.Ball.transform.position = transform.TransformPoint(localPos);
                    state.Ball.transform.Rotate(transform.right, 720f * Time.deltaTime, Space.World);
                }
                else
                {
                    Rigidbody ball = state.Ball;
                    upperChannelNectars.RemoveAt(i);

                    // Clean exit right out of the upper front channel ABOVE the intake (Y = 26.8 cm, Z = +21 cm)
                    Vector3 exitWorld = transform.TransformPoint(new Vector3(0f, 0.268f, 0.212f));
                    ball.isKinematic = false;
                    ball.transform.position = exitWorld;
                    ball.position = exitWorld;

                    Collider col = ball.GetComponent<Collider>();
                    if (col != null) col.enabled = true;

                    Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
                    ball.linearVelocity = chassisVel + transform.forward * nectarUpperExitSpeed + Vector3.up * nectarUpperExitLift;
                    ball.angularVelocity = transform.right * 26f;
                    reintakeLockoutUntil[ball] = Time.time + 0.55f;
                }
            }
        }

        private void UpdateScoopAnimation()
        {
            if (flowerScoopTransform == null) return;

            float targetDeg = 0f;
            if (scoopDeployed)
            {
                targetDeg = scoopDeployedAngleDeg;

                // Simulate Team 19705's real string-and-spring compliant Flower Scoop:
                // when the lowered scoop meets the Flower's back uprights or perimeter wall,
                // it smoothly yields/retracts upward, tilting the ramp downhill into the spinning
                // silicone intake rollers so even the last single Pollen rolls straight in!
                // Full-width BoxCast matching the 17 cm scoop blade so it reliably detects both
                // Flower back uprights (PeanutUpright_L/R at +-4.5 cm) and field walls!
                Vector3 castOrigin = transform.TransformPoint(new Vector3(0f, 0.055f, 0.140f));
                Vector3 halfExtents = new Vector3(0.085f, 0.025f, 0.005f);
                RaycastHit[] hits = Physics.BoxCastAll(castOrigin, halfExtents, transform.forward, transform.rotation, 0.20f);
                float nearestWallDist = float.MaxValue;
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null) continue;
                    if (col.attachedRigidbody == chassisRb) continue;
                    if (col.attachedRigidbody != null) continue; // Ignore dynamic balls
                    string n = col.gameObject.name;
                    if (n.StartsWith("BottomRimCol_")) continue;

                    if (hits[i].distance < nearestWallDist)
                    {
                        nearestWallDist = hits[i].distance;
                    }
                }

                if (nearestWallDist < 0.164f)
                {
                    // Stay flat at 88 deg while sliding under the ball; once the tip reaches the
                    // Flower back uprights (dist ~0.14 m), yield past horizontal (77.6 deg) down to ~63 deg
                    // (-14 deg downhill) so even the lonely 4th ball rolls straight into the spinning rollers!
                    float t = Mathf.InverseLerp(0.164f, 0.132f, nearestWallDist);
                    targetDeg = Mathf.Lerp(scoopDeployedAngleDeg, scoopWallRetractAngleDeg, t);
                }
            }

            scoopAngleDeg = Mathf.MoveTowards(scoopAngleDeg, targetDeg, scoopMoveSpeedDeg * Time.deltaTime);
            flowerScoopTransform.localRotation = Quaternion.Euler(scoopAngleDeg, 0f, 0f);
        }

        public void ReleaseAllBallsForReset()
        {
            for (int i = 0; i < pollenHopper.Count; i++)
            {
                Rigidbody ball = pollenHopper[i].Ball;
                if (ball == null) continue;
                ball.isKinematic = false;
                Collider col = ball.GetComponent<Collider>();
                if (col != null) col.enabled = true;
            }
            pollenHopper.Clear();

            for (int i = 0; i < upperChannelNectars.Count; i++)
            {
                Rigidbody ball = upperChannelNectars[i].Ball;
                if (ball == null) continue;
                ball.isKinematic = false;
                Collider col = ball.GetComponent<Collider>();
                if (col != null) col.enabled = true;
            }
            upperChannelNectars.Clear();
            reintakeLockoutUntil.Clear();
            intakeToggleOn = false;
            scoopDeployed = false;
            scoopAngleDeg = 0f;
            if (flowerScoopTransform != null)
            {
                flowerScoopTransform.localRotation = Quaternion.identity;
            }
            nextIntakeTime = 0f;
            nextOuttakeTime = 0f;
            nextFireTime = 0f;
        }

        public void ReloadPreloadBalls()
        {
            PreloadInitialHopperBalls();
        }

        private void PreloadInitialHopperBalls()
        {
            string prefix = isRedAlliance ? "Pollen_RedPreload_" : "Pollen_BluePreload_";
            for (int i = 0; i < 4 && HeldCount < maxTotalCapacity; i++)
            {
                GameObject obj = GameObject.Find(prefix + i);
                if (obj != null && obj.TryGetComponent(out Rigidbody rb))
                {
                    CapturePollenInHopper(rb, snapToSlot: true);
                }
            }
        }

        private void SetupTrajectoryLine()
        {
            GameObject lrGo = new GameObject("AimTrajectoryPreview");
            lrGo.transform.SetParent(transform, false);
            trajectoryLine = lrGo.AddComponent<LineRenderer>();
            trajectoryLine.positionCount = 24;
            trajectoryLine.startWidth = 0.014f;
            trajectoryLine.endWidth = 0.008f;
            trajectoryLine.useWorldSpace = true;
            trajectoryLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trajectoryLine.receiveShadows = false;
            trajectoryLine.enabled = false;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                Material mat = new Material(unlit);
                mat.SetColor("_BaseColor", isRedAlliance ? new Color(1f, 0.35f, 0.25f, 0.75f) : new Color(0.25f, 0.65f, 1f, 0.75f));
                trajectoryLine.material = mat;
            }
        }

        private void UpdateTrajectoryPreview()
        {
            if (trajectoryLine == null) return;

            bool show = showTrajectoryPreview && pollenHopper.Count > 0;
            trajectoryLine.enabled = show;
            if (!show) return;

            Vector3 start = launchMuzzle != null
                ? launchMuzzle.position
                : (turret360Transform != null ? turret360Transform.position + Vector3.up * 0.13f : transform.position + Vector3.up * 0.42f);

            int steps = trajectoryLine.positionCount;
            float dt = 0.032f;
            for (int i = 0; i < steps; i++)
            {
                float t = i * dt;
                Vector3 p = start + lastSolvedLaunchVel * t + 0.5f * Physics.gravity * (t * t);
                trajectoryLine.SetPosition(i, p);
            }
        }
    }
}
