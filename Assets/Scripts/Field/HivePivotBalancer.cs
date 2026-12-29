using System.Collections.Generic;
using UnityEngine;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Simulates the bi-stable BIOBUZZ Hive pivot using pure Newtonian rigid-body torque:
    /// - ZERO magic ball counting or artificial tipping switch.
    /// - The Hive's over-center bi-stable equilibrium torque follows a continuous inverted-pendulum
    ///   gravity law: tau_self(theta) = bistableHoldTorqueAtRest * (sin(theta) / sin(restAngle)).
    /// - Every Pollen (25 g) and Nectar (41 g) inside a Cell exerts its real gravitational contact
    ///   force at its real 3D position, so PhysX naturally resolves lever-arm torque (r x m*g):
    ///     * 7 Pollen (or 3 Nectar + 2 Pollen) stays UP.
    ///     * 8 Pollen bunched at the inner bottom corner with 1 resting high against the inner back
    ///       wall has a shorter horizontal lever arm and stays UP until shifted outward or loaded further.
    ///     * 8 Pollen spread further out on the Cell floor (or 3 Nectar + 3 Pollen) physically
    ///       overpowers the bi-stable torque, smoothly dips past horizontal, dumps, and latches.
    /// - TipCount passively observes completed physical flips across the latch angle (no torque injection).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(HingeJoint))]
    public class HivePivotBalancer : MonoBehaviour
    {
        [Header("Alliance")]
        [SerializeField] private bool isRedAlliance = true;

        [Header("Pure Physical Bi-Stable Calibration")]
        [SerializeField] private float restTiltDegrees = 34f;
        // Over-center holding torque at +/-34 deg rest stop (N*m).
        // Measured real PhysX lever-arm torques at +34 deg on 1:1 official 50.8 cm Cell:
        //   7 Pollen across bottom        ~ 0.415 N*m (no tip)
        //   3 Nectar + 2 Pollen           ~ 0.410 N*m (no tip)
        //   8 Pollen (7 bottom + 1 back)  ~ 0.465 N*m (no tip due to shorter lever arm!)
        //   3 Nectar + 3 Pollen           ~ 0.488 N*m (tips!)
        //   8 Pollen spread outward       ~ 0.488 - 0.502 N*m (tips!)
        [SerializeField] private float bistableHoldTorqueAtRest = 0.474f;
        [SerializeField] private float linearDamperStrength = 0.11f;
        [SerializeField] private float bearingFrictionTorque = 0.004f;
        [SerializeField] private float hiveBodyMassKg = 0.90f;

        [Header("Passive Angle State Thresholds")]
        [SerializeField] private float tippedThresholdDegrees = 12f;
        [SerializeField] private float latchCompleteAngleDegrees = 24f;

        // Interior dimensions of each 1:1 official pentagonal Hive Cell (50.8 x 35.6 x 29.55 cm)
        private static readonly Vector3 CellBoundsHalfExtents = new Vector3(0.258f, 0.190f, 0.165f);

        private Rigidbody rb;
        private HingeJoint hinge;
        private Transform audienceCell;
        private Transform scoringCell;

        private readonly List<Rigidbody> trackedBalls = new List<Rigidbody>();

        private int initialUpSide; // +1 = Audience Cell up (+34 deg), -1 = Scoring Cell up (-34 deg)
        private int lastLatchedUpSide;
        private float resetGraceUntil;
        private float lastRaisedCellMassKg;
        private float lastRaisedLeverTorqueNm;
        private int lastRaisedBallCount;
        private bool networkReplicaMode;
        private Quaternion netTargetLocalRot = Quaternion.identity;
        private bool hasNetTargetRot;

        public void SetNetworkReplicaMode(bool isReplica)
        {
            networkReplicaMode = isReplica;
            hasNetTargetRot = false;
            if (rb != null)
            {
                if (isReplica)
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                    rb.isKinematic = true;
                }
                else
                {
                    rb.isKinematic = false;
                    rb.rotation = transform.rotation;
                    lastLatchedUpSide = CurrentTiltDegrees >= 0f ? 1 : -1;
                    resetGraceUntil = Time.time + 0.15f;
                }
                rb.interpolation = isReplica ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            }
        }

        public void ApplyNetworkState(float tiltDeg, int tipCount, int raisedBallCount, bool snap = false)
        {
            netTargetLocalRot = Quaternion.Euler(tiltDeg, 0f, 0f);
            hasNetTargetRot = true;
            if (snap)
            {
                transform.localRotation = netTargetLocalRot;
            }
            if (Mathf.Abs(tiltDeg) >= latchCompleteAngleDegrees)
            {
                lastLatchedUpSide = tiltDeg >= 0f ? 1 : -1;
            }
            TipCount = tipCount;
            lastRaisedBallCount = raisedBallCount;
        }

        private void Update()
        {
            if (!networkReplicaMode || !hasNetTargetRot) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = 1f - Mathf.Exp(-22f * dt);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, netTargetLocalRot, t);
        }

        public bool IsRedAlliance => isRedAlliance;
        public float RaisedCellMassKg => lastRaisedCellMassKg;
        public float RaisedLeverTorqueNm => lastRaisedLeverTorqueNm;
        public int RaisedBallCount => lastRaisedBallCount;
        public bool IsTipping => Mathf.Abs(CurrentTiltDegrees) < latchCompleteAngleDegrees;
        public int TipCount { get; private set; }

        /// <summary>
        /// True pitch angle in degrees around local X relative to level horizontal (0 deg).
        /// Positive (+34 deg): -Z (Audience) Cell tilted UPWARD.
        /// Negative (-34 deg): +Z (Scoring) Cell tilted UPWARD.
        /// </summary>
        public float CurrentTiltDegrees =>
            Vector3.SignedAngle(Vector3.up, transform.localRotation * Vector3.up, Vector3.right);

        public bool IsAudienceCellUp => CurrentTiltDegrees >= tippedThresholdDegrees;
        public bool IsScoringCellUp => CurrentTiltDegrees <= -tippedThresholdDegrees;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            hinge = GetComponent<HingeJoint>();

            rb.mass = hiveBodyMassKg;
            rb.centerOfMass = Vector3.zero;
            rb.angularDamping = 0.16f;
            rb.sleepThreshold = 0.0001f;
            // High solver iterations ensure accurate multi-ball contact force & lever-arm transfer
            rb.solverIterations = 24;
            rb.solverVelocityIterations = 12;

            LocateCells();
            initialUpSide = CurrentTiltDegrees >= 0f ? 1 : -1;
            lastLatchedUpSide = initialUpSide;
        }

        private void Start()
        {
            RefreshTrackedBalls();
        }

        public void ResetLatch()
        {
            if (rb != null)
            {
                transform.position = rb.position;
                transform.rotation = rb.rotation;
            }
            lastLatchedUpSide = initialUpSide;
            resetGraceUntil = Time.time + 0.15f;
            TipCount = 0;
            lastRaisedCellMassKg = 0f;
            lastRaisedLeverTorqueNm = 0f;
            lastRaisedBallCount = 0;
        }

        public void RefreshTrackedBalls()
        {
            trackedBalls.Clear();
            Rigidbody[] allBodies = FindObjectsByType<Rigidbody>();
            for (int i = 0; i < allBodies.Length; i++)
            {
                Rigidbody body = allBodies[i];
                if (body == null || body == rb) continue;
                string n = body.gameObject.name;
                if (n.StartsWith("Pollen_") || n.StartsWith("Nectar_"))
                {
                    trackedBalls.Add(body);
                }
            }
        }

        private void FixedUpdate()
        {
            if (networkReplicaMode || rb == null || hinge == null)
            {
                return;
            }

            float angleDeg = CurrentTiltDegrees;
            if (!float.IsFinite(angleDeg))
            {
                return;
            }

            Vector3 worldAxis = transform.TransformDirection(hinge.axis).normalized;
            if (worldAxis.sqrMagnitude < 0.5f)
            {
                return;
            }

            float angularVel = Vector3.Dot(rb.angularVelocity, worldAxis);
            if (!float.IsFinite(angularVel))
            {
                return;
            }

            // Read-only telemetry for HUD & End-of-Match Cell count (never drives tipping!)
            Transform activeUpCell = angleDeg >= 0f ? audienceCell : scoringCell;
            MeasureCellContents(activeUpCell, worldAxis, out lastRaisedCellMassKg, out lastRaisedLeverTorqueNm, out lastRaisedBallCount);

            // Keep Rigidbody awake whenever balls sit in the raised Cell or the Hive is moving
            if (lastRaisedBallCount > 0 || Mathf.Abs(angularVel) > 0.005f)
            {
                if (rb.IsSleeping()) rb.WakeUp();
            }

            // Passive physical flip sensor: only counts a tip when the Hive genuinely rotates
            // all the way over to the opposite stop solely under PhysX gravity & contact forces.
            if (Time.time >= resetGraceUntil)
            {
                if (lastLatchedUpSide > 0 && angleDeg <= -latchCompleteAngleDegrees)
                {
                    lastLatchedUpSide = -1;
                    TipCount++;
                }
                else if (lastLatchedUpSide < 0 && angleDeg >= latchCompleteAngleDegrees)
                {
                    lastLatchedUpSide = 1;
                    TipCount++;
                }
            }

            // Pure continuous physical over-center bi-stable torque (inverted pendulum CoM effect):
            // Zero threshold checks, zero magic flip impulses!
            float sinRest = Mathf.Max(0.1f, Mathf.Sin(restTiltDegrees * Mathf.Deg2Rad));
            float sinAngle = Mathf.Sin(angleDeg * Mathf.Deg2Rad);
            float bistableTorque = bistableHoldTorqueAtRest * (sinAngle / sinRest);

            // Realistic hydraulic linear damper + subtle axle bearing friction
            float damperTorque = -angularVel * linearDamperStrength;
            float frictionTorque = 0f;
            if (Mathf.Abs(angularVel) > 0.01f)
            {
                frictionTorque = -Mathf.Sign(angularVel) * bearingFrictionTorque;
            }

            float totalSelfTorque = bistableTorque + damperTorque + frictionTorque;
            if (float.IsFinite(totalSelfTorque))
            {
                rb.AddTorque(worldAxis * totalSelfTorque, ForceMode.Force);
            }
        }

        private void LocateCells()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name.Contains("Cell_Audience"))
                {
                    audienceCell = child;
                }
                else if (child.name.Contains("Cell_Scoring"))
                {
                    scoringCell = child;
                }
            }
        }

        private void MeasureCellContents(Transform cell, Vector3 worldAxis, out float totalMassKg, out float netLeverTorqueNm, out int count)
        {
            totalMassKg = 0f;
            netLeverTorqueNm = 0f;
            count = 0;
            if (cell == null) return;

            Vector3 pivotWorld = transform.position;
            Vector3 gravity = Physics.gravity;

            for (int i = 0; i < trackedBalls.Count; i++)
            {
                Rigidbody ball = trackedBalls[i];
                if (ball == null || ball.isKinematic) continue;

                Vector3 localPos = cell.InverseTransformPoint(ball.position);
                if (Mathf.Abs(localPos.x) <= CellBoundsHalfExtents.x &&
                    Mathf.Abs(localPos.y) <= CellBoundsHalfExtents.y &&
                    Mathf.Abs(localPos.z) <= CellBoundsHalfExtents.z)
                {
                    totalMassKg += ball.mass;
                    Vector3 r = ball.position - pivotWorld;
                    Vector3 tau = Vector3.Cross(r, gravity * ball.mass);
                    netLeverTorqueNm += Mathf.Abs(Vector3.Dot(tau, worldAxis));
                    count++;
                }
            }
        }
    }
}
