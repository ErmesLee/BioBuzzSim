using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Field;

namespace BioBuzzSim.Robot
{
    /// <summary>
    /// Simulates Team 19705 VESPA's scoring and ball-handling mechanisms accurately to its CAD:
    /// - Two-stage physical front silicone-roller intake (no magic long-range suction):
    ///   balls must enter the open front intake mouth, receive real roller pull-in force & spin,
    ///   and physically roll into the throat before capture.
    /// - Pollen (71 mm, yellow): feeds up the internal rear track into the Pollen hopper and
    ///   launches out the 360-degree rotating top deflector turret (R2 / Enter / K).
    /// - Nectar (91 mm, red/blue): physically too large for VESPA's Pollen shooter; held in the
    ///   front intake channel only and ejected forward via Outtake (L1 / O). Never launched by turret.
    /// - Respects official FTC BIOBUZZ rule G407 (max 4 scoring elements total).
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
        [SerializeField] private Transform intakeZoneOrigin;
        [SerializeField] private Transform launchMuzzle;

        [Header("Intake & Capacity Settings (Rule G407)")]
        [SerializeField] private int maxTotalCapacity = 4;
        [SerializeField] private int maxFrontNectarCapacity = 3;
        [SerializeField] private float intakeCooldown = 0.16f;
        [SerializeField] private float outtakeCooldown = 0.22f;
        [SerializeField] private float rollerPullSpeed = 2.45f;
        [SerializeField] private float outtakeSpeed = 2.65f;
        [SerializeField] private float transferBeltSpeed = 1.85f;

        [Header("Physical Front Intake Mouth (Local Chassis Bounds)")]
        [SerializeField] private float mouthHalfWidthX = 0.142f;
        [SerializeField] private float mouthMinZ = 0.105f;
        [SerializeField] private float mouthMaxZ = 0.242f;
        [SerializeField] private float mouthMaxY = 0.155f;
        [SerializeField] private float pollenCaptureZ = 0.175f;
        [SerializeField] private float nectarCaptureZ = 0.188f;

        [Header("Turret & Ballistic Shooter Settings")]
        [SerializeField] private bool autoAimEnabled = true;
        [SerializeField] private float turretMaxYawSpeedDeg = 540f;
        [SerializeField] private float fireCooldown = 0.20f; // 0.2s/group VESPA spec
        [SerializeField] private float manualLaunchSpeed = 5.4f;
        [SerializeField] private float manualLaunchElevationDeg = 52f;
        [SerializeField] private float minApexHeightAboveTarget = 0.36f;
        [SerializeField] private bool showTrajectoryPreview = false; // Hidden by default for realistic sim look

        private readonly List<Rigidbody> pollenHopper = new List<Rigidbody>();
        private readonly List<Rigidbody> frontNectars = new List<Rigidbody>();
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

        private Vector3 lastSolvedLaunchVel = Vector3.up * 4f;
        private bool hasValidBallisticSolution;

        public int HeldPollenCount => pollenHopper.Count;
        public int HeldNectarCount => frontNectars.Count;
        public int HeldCount => pollenHopper.Count + frontNectars.Count;
        public bool IsAutoAimEnabled => autoAimEnabled;
        public bool IsIntakeActive { get; private set; }
        public bool IsOuttakeActive { get; private set; }

        private void Awake()
        {
            chassisRb = GetComponent<Rigidbody>();
            SetupTrajectoryLine();
        }

        private void Start()
        {
            CacheFieldBalls();
            PreloadInitialHopperBalls();
        }

        private void Update()
        {
            HandleMechanismInputs();
            UpdateTurretTracking();
            UpdateScoopAnimation();
            UpdateHeldBallPositions();
            UpdateTrajectoryPreview();
        }

        private void FixedUpdate()
        {
            if (IsIntakeActive && !IsOuttakeActive && HeldCount < maxTotalCapacity)
            {
                RunPhysicalRollerIntake();
            }
            else if (IsOuttakeActive)
            {
                RunPhysicalRollerReversePush();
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

            // Toggle Flower Scoop (PS5 Circle / Keyboard U)
            if ((gp != null && gp.buttonEast.wasPressedThisFrame) || (kb != null && kb.uKey.wasPressedThisFrame))
            {
                scoopDeployed = !scoopDeployed;
            }

            // Intake: hold PS5 L2 / Keyboard Space, or tap I to toggle continuous intake
            if (kb != null && kb.iKey.wasPressedThisFrame)
            {
                intakeToggleOn = !intakeToggleOn;
            }
            bool holdIntake = (gp != null && gp.leftTrigger.ReadValue() > 0.25f) || (kb != null && kb.spaceKey.isPressed);
            IsIntakeActive = holdIntake || intakeToggleOn;

            // Outtake / Front Channel Eject (PS5 L1 / Keyboard O) - spits Nectar first, then Pollen
            bool outtakeHeld = (gp != null && gp.leftShoulder.isPressed) || (kb != null && kb.oKey.isPressed);
            bool outtakeTapped = (gp != null && gp.leftShoulder.wasPressedThisFrame) || (kb != null && kb.oKey.wasPressedThisFrame);
            IsOuttakeActive = outtakeHeld;

            if ((outtakeTapped || outtakeHeld) && HeldCount > 0 && Time.time >= nextOuttakeTime)
            {
                EjectBallFront();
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

            // Fire / Shoot Pollen ONLY out of 360 Turret (PS5 R2 / Keyboard Enter or K)
            // Nectar is held in front channel and can NEVER be shot through the turret!
            bool fireHeld = (gp != null && gp.rightTrigger.ReadValue() > 0.35f) ||
                            (kb != null && (kb.enterKey.isPressed || kb.kKey.isPressed));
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

        private void RunPhysicalRollerIntake()
        {
            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            Vector3 throatWorld = transform.TransformPoint(new Vector3(0f, 0.055f, 0.135f));

            for (int i = 0; i < fieldBalls.Count; i++)
            {
                Rigidbody ball = fieldBalls[i];
                if (ball == null || ball.isKinematic) continue;
                if (pollenHopper.Contains(ball) || frontNectars.Contains(ball)) continue;

                if (reintakeLockoutUntil.TryGetValue(ball, out float unlockTime) && Time.time < unlockTime)
                {
                    continue;
                }

                // Quick broad distance reject before local-space mouth check
                Vector3 toBall = ball.position - throatWorld;
                if (toBall.sqrMagnitude > 0.09f) continue;

                Vector3 localPos = transform.InverseTransformPoint(ball.position);

                // Must physically be lined up with and touching the open front silicone-roller bay!
                if (Mathf.Abs(localPos.x) > mouthHalfWidthX ||
                    localPos.z < mouthMinZ || localPos.z > mouthMaxZ ||
                    localPos.y < -0.02f || localPos.y > mouthMaxY)
                {
                    continue;
                }

                bool isNectar = ball.gameObject.name.StartsWith("Nectar_");
                if (isNectar && frontNectars.Count >= maxFrontNectarCapacity)
                {
                    continue;
                }

                // Reject balls blocked behind a perimeter wall or Flower post (no wall-clip suction)
                if (IsBlockedByStaticObstacle(throatWorld, ball))
                {
                    continue;
                }

                // Stage 1: Real physical roller pull-in force & top-spin (no instant magic teleport)
                float targetX = isNectar ? localPos.x * 0.80f : localPos.x * 0.55f;
                float targetY = isNectar ? 0.052f : 0.042f;
                float targetZ = isNectar ? 0.155f : 0.135f;
                Vector3 localTarget = new Vector3(
                    Mathf.Clamp(targetX, -0.095f, 0.095f),
                    targetY,
                    targetZ);

                Vector3 worldTarget = transform.TransformPoint(localTarget);
                Vector3 pullDir = worldTarget - ball.position;
                float dist = pullDir.magnitude;

                if (dist > 0.002f)
                {
                    Vector3 desiredWorldVel = chassisVel + (pullDir / dist) * rollerPullSpeed;
                    ball.linearVelocity = Vector3.MoveTowards(ball.linearVelocity, desiredWorldVel, 22f * Time.fixedDeltaTime);
                    // Visible inward silicone-roller spin
                    ball.angularVelocity = Vector3.Lerp(ball.angularVelocity, -transform.right * 26f, 12f * Time.fixedDeltaTime);
                }

                // Stage 2: Capture only once the ball has physically rolled inside the open intake bay
                float captureZ = isNectar ? nectarCaptureZ : pollenCaptureZ;
                if (localPos.z <= captureZ && Mathf.Abs(localPos.x) <= mouthHalfWidthX - 0.008f && Time.time >= nextIntakeTime)
                {
                    if (isNectar)
                    {
                        CaptureNectarInFrontChannel(ball);
                    }
                    else
                    {
                        CapturePollenInHopper(ball);
                    }
                    nextIntakeTime = Time.time + intakeCooldown;
                    if (HeldCount >= maxTotalCapacity) break;
                }
            }
        }

        private void RunPhysicalRollerReversePush()
        {
            // Also physically push away any loose ball currently touching the front rollers when reversing
            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            for (int i = 0; i < fieldBalls.Count; i++)
            {
                Rigidbody ball = fieldBalls[i];
                if (ball == null || ball.isKinematic) continue;
                Vector3 localPos = transform.InverseTransformPoint(ball.position);
                if (Mathf.Abs(localPos.x) <= mouthHalfWidthX &&
                    localPos.z >= mouthMinZ && localPos.z <= mouthMaxZ &&
                    localPos.y >= -0.02f && localPos.y <= mouthMaxY)
                {
                    Vector3 pushVel = chassisVel + transform.forward * (outtakeSpeed * 0.85f) + Vector3.up * 0.15f;
                    ball.linearVelocity = Vector3.MoveTowards(ball.linearVelocity, pushVel, 18f * Time.fixedDeltaTime);
                    ball.angularVelocity = transform.right * 22f;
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
                // Static perimeter wall or rigid barrier between mouth and ball blocks intake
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

        public void CapturePollenInHopper(Rigidbody ballRb)
        {
            if (ballRb == null || HeldCount >= maxTotalCapacity || pollenHopper.Contains(ballRb)) return;
            if (ballRb.gameObject.name.StartsWith("Nectar_")) return; // Nectar never enters Pollen shooter!

            SetBallCapturedState(ballRb);
            pollenHopper.Add(ballRb);
        }

        public void CaptureNectarInFrontChannel(Rigidbody ballRb)
        {
            if (ballRb == null || HeldCount >= maxTotalCapacity || frontNectars.Count >= maxFrontNectarCapacity || frontNectars.Contains(ballRb)) return;

            SetBallCapturedState(ballRb);
            frontNectars.Add(ballRb);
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

            Rigidbody ball = pollenHopper[0];
            pollenHopper.RemoveAt(0);
            if (ball == null) return;

            Vector3 muzzlePos = launchMuzzle != null
                ? launchMuzzle.position
                : (turret360Transform != null ? turret360Transform.position + Vector3.up * 0.13f : transform.position + Vector3.up * 0.44f);

            ball.isKinematic = false;
            ball.position = muzzlePos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            ball.linearVelocity = lastSolvedLaunchVel;
            Vector3 spinAxis = Vector3.Cross(Vector3.up, lastSolvedLaunchVel.normalized);
            ball.angularVelocity = spinAxis * 22f;
            reintakeLockoutUntil[ball] = Time.time + 0.45f;
        }

        private void EjectBallFront()
        {
            Rigidbody ball = null;
            bool isNectar = false;

            // Nectar sits right in the front intake channel, so Outtake spits Nectar forward first!
            if (frontNectars.Count > 0)
            {
                int last = frontNectars.Count - 1;
                ball = frontNectars[last];
                frontNectars.RemoveAt(last);
                isNectar = true;
            }
            else if (pollenHopper.Count > 0)
            {
                int last = pollenHopper.Count - 1;
                ball = pollenHopper[last];
                pollenHopper.RemoveAt(last);
            }

            if (ball == null) return;

            // Release cleanly at the open front mouth so it exits straight down the front channel
            Vector3 localExit = isNectar
                ? new Vector3(0f, 0.068f, 0.232f)
                : new Vector3(0f, 0.058f, 0.228f);

            ball.isKinematic = false;
            ball.position = transform.TransformPoint(localExit);

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            ball.linearVelocity = chassisVel + transform.forward * outtakeSpeed + Vector3.up * 0.26f;
            ball.angularVelocity = transform.right * 24f;
            reintakeLockoutUntil[ball] = Time.time + 0.50f;
            nextIntakeTime = Time.time + 0.25f;
        }

        private void UpdateHeldBallPositions()
        {
            // 1. Pollen rides smoothly along VESPA's internal inclined belt toward the rear shooter
            for (int i = 0; i < pollenHopper.Count; i++)
            {
                Rigidbody ball = pollenHopper[i];
                if (ball == null) continue;

                float t = i / (float)Mathf.Max(1, maxTotalCapacity - 1);
                Vector3 localSlot = new Vector3(0f, Mathf.Lerp(0.24f, 0.088f, t), Mathf.Lerp(-0.085f, 0.095f, t));
                Vector3 targetWorld = transform.TransformPoint(localSlot);
                ball.position = Vector3.MoveTowards(ball.position, targetWorld, transferBeltSpeed * Time.deltaTime);
            }

            // 2. Nectar stays physically cradled inside the front intake channel (never enters shooter!)
            int nCount = frontNectars.Count;
            for (int i = 0; i < nCount; i++)
            {
                Rigidbody ball = frontNectars[i];
                if (ball == null) continue;

                float offsetX = 0f;
                if (nCount == 2) offsetX = (i == 0 ? -0.050f : 0.050f);
                else if (nCount >= 3) offsetX = (i - 1) * 0.094f;

                Vector3 localSlot = new Vector3(offsetX, 0.066f, 0.162f);
                Vector3 targetWorld = transform.TransformPoint(localSlot);
                ball.position = Vector3.MoveTowards(ball.position, targetWorld, transferBeltSpeed * Time.deltaTime);
            }
        }

        private void UpdateScoopAnimation()
        {
            if (flowerScoopTransform == null) return;
            float targetDeg = scoopDeployed ? 28f : 0f;
            scoopAngleDeg = Mathf.MoveTowards(scoopAngleDeg, targetDeg, 180f * Time.deltaTime);
            flowerScoopTransform.localRotation = Quaternion.Euler(scoopAngleDeg, 0f, 0f);
        }

        public void ReleaseAllBallsForReset()
        {
            ReleaseList(pollenHopper);
            ReleaseList(frontNectars);
            reintakeLockoutUntil.Clear();
            intakeToggleOn = false;
            scoopDeployed = false;
            nextIntakeTime = 0f;
            nextOuttakeTime = 0f;
            nextFireTime = 0f;
        }

        private static void ReleaseList(List<Rigidbody> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Rigidbody ball = list[i];
                if (ball == null) continue;
                ball.isKinematic = false;
                Collider col = ball.GetComponent<Collider>();
                if (col != null) col.enabled = true;
            }
            list.Clear();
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
                    CapturePollenInHopper(rb);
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
                : (turret360Transform != null ? turret360Transform.position + Vector3.up * 0.13f : transform.position + Vector3.up * 0.44f);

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
