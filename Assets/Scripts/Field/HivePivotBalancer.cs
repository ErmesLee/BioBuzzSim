using UnityEngine;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Simulates the bi-stable BIOBUZZ Hive pivot with linear dampers and ballast calibration.
    /// At rest, the Hive settles stably at either its negative-Z or positive-Z tilt stop until
    /// enough scoring elements in the upward-facing Cell overcome the over-center torque and tip it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(HingeJoint))]
    public class HivePivotBalancer : MonoBehaviour
    {
        [Header("Alliance")]
        [SerializeField] private bool isRedAlliance = true;

        [Header("Bi-Stable & Linear Damper Tuning")]
        [SerializeField] private float linearDamperStrength = 2.4f;
        [SerializeField] private float bistableDetentTorque = 1.15f;
        [SerializeField] private float tippedThresholdDegrees = 12f;

        private Rigidbody rb;
        private HingeJoint hinge;

        public bool IsRedAlliance => isRedAlliance;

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

            float leanFactor = Mathf.Clamp(angleDeg / 18f, -1f, 1f);
            float torqueScalar = (leanFactor * bistableDetentTorque) - (angularVel * linearDamperStrength);

            if (float.IsFinite(torqueScalar))
            {
                rb.AddTorque(worldAxis * torqueScalar, ForceMode.Force);
            }
        }
    }
}
