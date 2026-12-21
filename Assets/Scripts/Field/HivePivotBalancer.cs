using UnityEngine;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Simulates the BIOBUZZ Hive linear dampers and ballast calibration
    /// on a hinged two-cell Hive assembly and exposes live tilt telemetry.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(HingeJoint))]
    public class HivePivotBalancer : MonoBehaviour
    {
        [Header("Alliance")]
        [SerializeField] private bool isRedAlliance = true;

        [Header("Damper & Balance Tuning")]
        [SerializeField] private float linearDamperStrength = 1.4f;
        [SerializeField] private float centeringSpringTorque = 0.35f;
        [SerializeField] private float tippedThresholdDegrees = 10f;

        private Rigidbody rb;
        private HingeJoint hinge;

        public bool IsRedAlliance => isRedAlliance;
        public float CurrentTiltDegrees => hinge != null ? hinge.angle : 0f;
        public bool IsTippedNegativeZ => CurrentTiltDegrees <= -tippedThresholdDegrees;
        public bool IsTippedPositiveZ => CurrentTiltDegrees >= tippedThresholdDegrees;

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

            float angleRad = hinge.angle * Mathf.Deg2Rad;
            float angularVelX = Vector3.Dot(rb.angularVelocity, transform.TransformDirection(hinge.axis));

            float restoringTorque = (-angleRad * centeringSpringTorque) - (angularVelX * linearDamperStrength);
            rb.AddTorque(transform.TransformDirection(hinge.axis) * restoringTorque, ForceMode.Force);
        }
    }
}
