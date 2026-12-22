using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Field;

namespace BioBuzzSim.Robot
{
    /// <summary>
    /// Simulates Team 19705 VESPA's signature scoring mechanisms:
    /// - Front silicone-roller intake (0.2s/element cadence, 4-element hopper capacity)
    /// - 360-degree string-free rotating top deflector turret with live auto-aim tracking
    ///   of the Alliance's upward-facing Hive Cell + shoot-on-the-move velocity compensation
    /// - Fixed dual-flywheel ballistic launcher (0.2s/shot cadence)
    /// - Articulated front Flower Scoop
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

        [Header("Intake & Hopper Settings")]
        [SerializeField] private int maxCapacity = 4;
        [SerializeField] private float intakeRadius = 0.20f;
        [SerializeField] private float intakeCooldown = 0.18f;
        [SerializeField] private float outtakeSpeed = 2.6f;

        [Header("Turret & Ballistic Shooter Settings")]
        [SerializeField] private bool autoAimEnabled = true;
        [SerializeField] private float turretMaxYawSpeedDeg = 540f;
        [SerializeField] private float fireCooldown = 0.20f; // 0.2s/group VESPA spec
        [SerializeField] private float manualLaunchSpeed = 5.4f;
        [SerializeField] private float manualLaunchElevationDeg = 52f;
        [SerializeField] private float minApexHeightAboveTarget = 0.36f;
        [SerializeField] private bool showTrajectoryPreview = true;

        private readonly List<Rigidbody> heldBalls = new List<Rigidbody>();
        private Rigidbody chassisRb;
        private LineRenderer trajectoryLine;

        private float nextIntakeTime;
        private float nextFireTime;
        private float currentTurretYawDeg;
        private float manualTurretYawDeg;
        private bool intakeToggleOn;
        private bool scoopDeployed;
        private float scoopAngleDeg;

        private Vector3 lastSolvedLaunchVel = Vector3.up * 4f;
        private bool hasValidBallisticSolution;

        public int HeldCount => heldBalls.Count;
        public bool IsAutoAimEnabled => autoAimEnabled;
        public bool IsIntakeActive { get; private set; }

        private void Awake()
        {
            chassisRb = GetComponent<Rigidbody>();
            SetupTrajectoryLine();
        }

        private void Start()
        {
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
            if (IsIntakeActive && heldBalls.Count < maxCapacity && Time.time >= nextIntakeTime)
            {
                TryIntakeNearestBall();
            }
        }

        private void HandleMechanismInputs()
        {
            Gamepad gp = Gamepad.current;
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

            // Outtake / Eject front (PS5 L1 / Keyboard O)
            bool ejectPressed = (gp != null && gp.leftShoulder.wasPressedThisFrame) || (kb != null && kb.oKey.wasPressedThisFrame);
            if (ejectPressed && heldBalls.Count > 0)
            {
                EjectBallFront();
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

            // Fire / Shoot out of 360 Turret (PS5 R2 / Keyboard Enter or K)
            bool fireHeld = (gp != null && gp.rightTrigger.ReadValue() > 0.35f) ||
                            (kb != null && (kb.enterKey.isPressed || kb.kKey.isPressed));
            if (fireHeld && heldBalls.Count > 0 && Time.time >= nextFireTime)
            {
                FireOneBall();
                nextFireTime = Time.time + fireCooldown;
            }
        }

        private void UpdateTurretTracking()
        {
            if (turret360Transform == null)
            {
                return;
            }

            Vector3 muzzlePos = launchMuzzle != null ? launchMuzzle.position : turret360Transform.position + Vector3.up * 0.12f;
            float desiredLocalYaw = manualTurretYawDeg;
            hasValidBallisticSolution = false;

            if (autoAimEnabled)
            {
                Transform activeCell = GetActiveUpwardHiveCell();
                if (activeCell != null)
                {
                    // Aim cleanly into the open mouth / upper center pocket of the raised Hive Cell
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

            // 360-degree shortest-arc continuous rotation (no cable wrap stop!)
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

            if (targetHive.IsAudienceCellUp && audienceCellTarget != null)
            {
                return audienceCellTarget;
            }
            if (targetHive.IsScoringCellUp && scoringCellTarget != null)
            {
                return scoringCellTarget;
            }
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

            // Clamp maximum flywheel exit speed to realistic FTC dual-flywheel energy
            float maxHorizSpeed = 7.2f;
            if (requiredFlatVel.magnitude > maxHorizSpeed)
            {
                requiredFlatVel = requiredFlatVel.normalized * maxHorizSpeed;
            }

            // World launch velocity (compensates for chassis motion automatically!)
            launchVelocity = new Vector3(requiredFlatVel.x, vy, requiredFlatVel.z);
            return true;
        }

        private void TryIntakeNearestBall()
        {
            Vector3 center = intakeZoneOrigin != null
                ? intakeZoneOrigin.position
                : transform.position + transform.forward * 0.24f + Vector3.up * 0.06f;

            Collider[] hits = Physics.OverlapSphere(center, intakeRadius);
            Rigidbody bestBall = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Rigidbody rb = hits[i].attachedRigidbody;
                if (rb == null || rb == chassisRb || heldBalls.Contains(rb))
                {
                    continue;
                }

                string n = rb.gameObject.name;
                if (!n.StartsWith("Pollen_") && !n.StartsWith("Nectar_"))
                {
                    continue;
                }

                // Only intake balls near ground / lower flower opening (not balls sitting high in Hives)
                if (rb.position.y > 0.32f)
                {
                    continue;
                }

                float dSq = (rb.position - center).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestBall = rb;
                }
            }

            if (bestBall != null)
            {
                CaptureBall(bestBall);
                nextIntakeTime = Time.time + intakeCooldown;
            }
        }

        public void CaptureBall(Rigidbody ballRb)
        {
            if (ballRb == null || heldBalls.Count >= maxCapacity || heldBalls.Contains(ballRb))
            {
                return;
            }

            ballRb.linearVelocity = Vector3.zero;
            ballRb.angularVelocity = Vector3.zero;
            ballRb.isKinematic = true;

            Collider col = ballRb.GetComponent<Collider>();
            if (col != null) col.enabled = false;

            heldBalls.Add(ballRb);
        }

        private void FireOneBall()
        {
            if (heldBalls.Count == 0) return;

            Rigidbody ball = heldBalls[0];
            heldBalls.RemoveAt(0);
            if (ball == null) return;

            Vector3 muzzlePos = launchMuzzle != null
                ? launchMuzzle.position
                : (turret360Transform != null ? turret360Transform.position + Vector3.up * 0.13f : transform.position + Vector3.up * 0.44f);

            ball.isKinematic = false;
            ball.position = muzzlePos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            ball.linearVelocity = lastSolvedLaunchVel;
            // Realistic flywheel backspin
            Vector3 spinAxis = Vector3.Cross(Vector3.up, lastSolvedLaunchVel.normalized);
            ball.angularVelocity = spinAxis * 22f;
        }

        private void EjectBallFront()
        {
            if (heldBalls.Count == 0) return;

            int last = heldBalls.Count - 1;
            Rigidbody ball = heldBalls[last];
            heldBalls.RemoveAt(last);
            if (ball == null) return;

            Vector3 ejectPos = intakeZoneOrigin != null
                ? intakeZoneOrigin.position + transform.forward * 0.08f
                : transform.position + transform.forward * 0.30f + Vector3.up * 0.07f;

            ball.isKinematic = false;
            ball.position = ejectPos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            ball.linearVelocity = chassisVel + transform.forward * outtakeSpeed + Vector3.up * 0.4f;
            nextIntakeTime = Time.time + 0.35f;
        }

        private void UpdateHeldBallPositions()
        {
            // Arrange captured balls cleanly along VESPA's internal inclined ball path from front intake to rear flywheel
            for (int i = 0; i < heldBalls.Count; i++)
            {
                Rigidbody ball = heldBalls[i];
                if (ball == null) continue;

                float t = i / (float)Mathf.Max(1, maxCapacity - 1);
                Vector3 localSlot = new Vector3(0f, Mathf.Lerp(0.24f, 0.09f, t), Mathf.Lerp(-0.08f, 0.10f, t));
                Vector3 targetWorld = transform.TransformPoint(localSlot);
                ball.position = Vector3.Lerp(ball.position, targetWorld, Time.deltaTime * 22f);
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
            for (int i = 0; i < heldBalls.Count; i++)
            {
                Rigidbody ball = heldBalls[i];
                if (ball == null) continue;
                ball.isKinematic = false;
                Collider col = ball.GetComponent<Collider>();
                if (col != null) col.enabled = true;
            }
            heldBalls.Clear();
            intakeToggleOn = false;
            scoopDeployed = false;
            nextIntakeTime = 0f;
            nextFireTime = 0f;
        }

        public void ReloadPreloadBalls()
        {
            PreloadInitialHopperBalls();
        }

        private void PreloadInitialHopperBalls()
        {
            // Preload 4 yellow Pollen marked as RedPreload_0..3 into VESPA's hopper on match start
            string prefix = isRedAlliance ? "Pollen_RedPreload_" : "Pollen_BluePreload_";
            for (int i = 0; i < 4 && heldBalls.Count < maxCapacity; i++)
            {
                GameObject obj = GameObject.Find(prefix + i);
                if (obj != null && obj.TryGetComponent(out Rigidbody rb))
                {
                    CaptureBall(rb);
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

            bool show = showTrajectoryPreview && heldBalls.Count > 0;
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
