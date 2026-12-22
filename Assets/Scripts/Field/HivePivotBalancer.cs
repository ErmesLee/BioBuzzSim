using System.Collections.Generic;
using UnityEngine;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Simulates the bi-stable BIOBUZZ Hive pivot calibrated to official FIRST specifications:
    /// - Pollen mass = 25 g, Nectar mass = 41 g
    /// - Calibration No-Tip: 3 Nectar + 2 Pollen (173 g) and 7 Pollen (175 g) remain UP
    /// - Calibration Tip:    3 Nectar + 3 Pollen (198 g) and 8 Pollen (200 g) smoothly tip and dump
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(HingeJoint))]
    public class HivePivotBalancer : MonoBehaviour
    {
        [Header("Alliance")]
        [SerializeField] private bool isRedAlliance = true;

        [Header("Official BIOBUZZ Calibration")]
        [SerializeField] private float tipMassThresholdKg = 0.186f; // Midpoint between 175g (7p / 3n+2p) and 198g (3n+3p / 8p)
        [SerializeField] private float bistableDetentTorque = 1.05f;
        [SerializeField] private float tipDriveTorque = 0.90f;
        [SerializeField] private float linearDamperStrength = 1.45f;
        [SerializeField] private float tippedThresholdDegrees = 12f;
        [SerializeField] private float latchCompleteAngleDegrees = 25f;

        // Interior dimensions of each pentagonal Hive Cell (local coordinates relative to Cell transform)
        private static readonly Vector3 CellBoundsHalfExtents = new Vector3(0.205f, 0.20f, 0.185f);

        private Rigidbody rb;
        private HingeJoint hinge;
        private Transform audienceCell;
        private Transform scoringCell;

        private readonly List<Rigidbody> trackedBalls = new List<Rigidbody>();

        private int initialUpSide; // +1 = Audience Cell up (+34 deg), -1 = Scoring Cell up (-34 deg)
        private int latchedUpSide;
        private bool isTipping;
        private float lastRaisedCellMassKg;
        private int lastRaisedBallCount;

        public bool IsRedAlliance => isRedAlliance;
        public float RaisedCellMassKg => lastRaisedCellMassKg;
        public int RaisedBallCount => lastRaisedBallCount;
        public bool IsTipping => isTipping;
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

            rb.centerOfMass = Vector3.zero;
            rb.angularDamping = 1.0f;

            LocateCells();
            initialUpSide = CurrentTiltDegrees >= 0f ? 1 : -1;
            latchedUpSide = initialUpSide;
        }

        private void Start()
        {
            RefreshTrackedBalls();
        }

        public void ResetLatch()
        {
            latchedUpSide = initialUpSide;
            isTipping = false;
            TipCount = 0;
            lastRaisedCellMassKg = 0f;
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
            if (rb == null || hinge == null)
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

            Transform activeUpCell = latchedUpSide > 0 ? audienceCell : scoringCell;
            MeasureCellContents(activeUpCell, out lastRaisedCellMassKg, out lastRaisedBallCount);

            float holdSign = latchedUpSide > 0 ? 1f : -1f;

            if (!isTipping)
            {
                if (lastRaisedCellMassKg >= tipMassThresholdKg)
                {
                    isTipping = true;
                }
            }
            else
            {
                // Complete the tip once the opposite Cell swings up cleanly into its resting stop
                if (angleDeg * (-holdSign) >= latchCompleteAngleDegrees)
                {
                    latchedUpSide = -latchedUpSide;
                    isTipping = false;
                    TipCount++;
                    holdSign = latchedUpSide > 0 ? 1f : -1f;
                }
            }

            float torqueScalar;
            if (isTipping)
            {
                // Smoothly drive past top-dead-center against linear dampers while balls dump out
                torqueScalar = (-holdSign * tipDriveTorque) - (angularVel * linearDamperStrength);
            }
            else
            {
                // Bi-stable detent holds the raised Cell stably up until threshold mass is reached,
                // gradually softening slightly near threshold so 6-7 Pollen visibly dips the Hive!
                float fillRatio = Mathf.Clamp01(lastRaisedCellMassKg / Mathf.Max(0.01f, tipMassThresholdKg));
                float activeDetent = Mathf.Lerp(bistableDetentTorque, bistableDetentTorque * 0.88f, fillRatio);
                torqueScalar = (holdSign * activeDetent) - (angularVel * linearDamperStrength);
            }

            if (float.IsFinite(torqueScalar))
            {
                rb.AddTorque(worldAxis * torqueScalar, ForceMode.Force);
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

        private void MeasureCellContents(Transform cell, out float totalMassKg, out int count)
        {
            totalMassKg = 0f;
            count = 0;
            if (cell == null) return;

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
                    count++;
                }
            }
        }
    }
}
