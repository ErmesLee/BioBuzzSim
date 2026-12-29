using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Audio;
using BioBuzzSim.Field;
using BioBuzzSim.Game;

namespace BioBuzzSim.Robot
{
    public enum VespaRobotVariant
    {
        VespaGen1 = 0,
        VespaGen2Tornado = 1,
        VespaRi3D = 2
    }

    public enum ControlViolationSource : byte
    {
        None = 0,
        IntakeOverload = 1,
        ChassisCarry = 2,
        CornerTrap = 3
    }

    /// <summary>
    /// Simulates Team 19705 WXYZ VESPA Gen-1 and VESPA Gen-2 ("TORNADO") real physical mechanisms:
    /// - Contact-only spinning silicone star roller intake (NO air-gap magic suction).
    /// - Gen-1: Nectar (91 mm) routes up the overhead bypass channel; fixed 73-deg hood; 300-deg
    ///   goBILDA turret with front +-30 deg (60 deg) dead zone; dual 77 mm flywheels.
    /// - Gen-2 ("TORNADO"): Narrow 88 mm path & 68 mm front roller gap causes Nectar (91 mm) to
    ///   physically jam in the intake until cleared with Outtake (L1); variable 48-78 deg Axon-driven
    ///   adjustable deflector hood; full 360-deg turret; 3x 104.6 mm triangular Tornado flywheels.
    /// </summary>
    public class VespaTurretAndShooter : MonoBehaviour
    {
        [Header("Robot Variant & Alliance")]
        [SerializeField] private VespaRobotVariant robotVariant = VespaRobotVariant.VespaGen1;
        [SerializeField] private bool isRedAlliance = true;
        [SerializeField] private HivePivotBalancer targetHive;
        [SerializeField] private Transform audienceCellTarget;
        [SerializeField] private Transform scoringCellTarget;
        [SerializeField] private MeshRenderer alliancePlateLeftRenderer;
        [SerializeField] private MeshRenderer alliancePlateRightRenderer;
        [SerializeField] private Material redAlliancePlateMaterial;
        [SerializeField] private Material blueAlliancePlateMaterial;

        [Header("Articulated CAD Transforms")]
        [SerializeField] private Transform turret360Transform;
        [SerializeField] private Transform flowerScoopTransform;
        [SerializeField] private Transform scoopServoHornTransform;
        [SerializeField] private Transform scoopLinkageRodTransform;
        [SerializeField] private Transform intakeRollerTransform;
        [SerializeField] private Transform intakeZoneOrigin;
        [SerializeField] private Transform launchMuzzle;

        [Header("Physical Silicone Roller Intake (Contact-Only · CAD 4-Ball Path + 2-Ball Sorter/Throat)")]
        [SerializeField] private int legalPollenLimit = 4;               // Official FTC BIOBUZZ Rule G407 limit (4-ball main path)
        [SerializeField] private int maxTotalCapacity = 6;               // Exact CAD physical limit (4 main path + 2 front sorter/throat jam)
        [SerializeField] private float intakeCooldown = 0.14f;
        [SerializeField] private float overloadIntakeCooldown = 0.34f;   // Crowding delay if a 5th/6th ball jams before protection confirms
        [SerializeField] private float outtakeCooldown = 0.22f;

        [Header("Real-Code Full-Hopper Protection (VespaBallSubsystem / VespaIIBallFullTracker)")]
        [SerializeField] private bool enableFullHopperProtection = true;
        [SerializeField] private bool fullAutoReverseOnRelease = true;     // Gen-1 separate intake motor reverses (-0.30) on L2 release; Gen-2 shared PTO motor stops cleanly
        [SerializeField] private float ballSensorDebounceSeconds = 0.040f; // VespaConstants.BALL_DEBOUNCE_MS = 40.0
        [SerializeField] private float fullConfirmDurationSeconds = 0.50f; // VespaGoBildaTeleOp / VespaIIBallLoadConstants.FULL_STOP_DELAY_S = 0.50
        [SerializeField] private float fullIntakeReversePower = -0.30f;    // VespaGoBildaTeleOp.FULL_INTAKE_REVERSE_POWER = -0.30
        [SerializeField] private float fullAutoRejectCooldown = 0.28f;     // Auto-eject cadence for jammed overload ball on L2 release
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
        [SerializeField] private bool nectarJamsInIntake = false;       // Gen-2 TORNADO: no upper bypass; 91 mm Nectar jams in intake!
        [SerializeField] private float outtakeSpeed = 2.65f;
        [SerializeField] private float transferBeltSpeed = 1.85f;

        [Header("Flower Scoop Settings (19705 Compliant Wall-Retracting Scoop)")]
        [SerializeField] private float scoopDeployedAngleDeg = 88f;
        [SerializeField] private float scoopWallRetractAngleDeg = 55f;
        [SerializeField] private float scoopMoveSpeedDeg = 420f;

        [Header("Real VESPA Gen-1 / Gen-2 / Ri3D Hood, Flywheels & Turret")]
        [SerializeField] private bool autoAimEnabled = true;
        [SerializeField] private bool isFixedForwardShooter = false;        // Ri3D 72h zip-tied fixed forward 60 deg dual-flywheel shooter
        [SerializeField] private bool hasAdjustableHood = false;            // Gen-1/Ri3D: fixed hood; Gen-2 TORNADO: Axon-driven 48..78 deg hood
        [SerializeField] private bool useDistanceRpmLut = false;            // Gen-2 TORNADO: real VespaIIAutoAimModel 8-anchor distance->RPM curve + manual trim
        [SerializeField] private float fireFeedDelaySeconds = 0f;           // Gen-2 TORNADO: real 0.15 s Block+PTO opening delay before feeding (VespaIIFireSequence)
        [SerializeField] private bool useSignedMultiTurnTurret = false;     // Gen-2 TORNADO: real +-260 deg continuous turret (VespaIIMatchConstants.TURRET_LIMIT_DEG)
        [SerializeField] private float signedTurretLimitDeg = 260f;
        [SerializeField] private float fixedHoodElevationDeg = 73.0f;       // Gen-1 exact CAD Part 3 deflector angle
        [SerializeField] private float hoodMinElevationDeg = 48.0f;         // Gen-2 lowest (flattest / farthest) hood pitch
        [SerializeField] private float hoodMaxElevationDeg = 78.0f;         // Gen-2 upright CAD resting angle (Part 4 = 78.0 deg)
        [SerializeField] private float hoodSlewDegPerSec = 260f;            // Gen-2 Axon Max hood servo angular speed
        [SerializeField] private float shooterDefaultRpm = 4200f;           // VespaConstants.SHOOTER_DEFAULT_RPM
        [SerializeField] private float shooterMinRpm = 1000f;               // VespaConstants.SHOOTER_MIN_RPM
        [SerializeField] private float shooterMaxRpm = 6000f;               // VespaConstants.SHOOTER_MAX_RPM
        [SerializeField] private float shooterRpmStep = 50f;                // VespaGoBildaTeleOp D-Pad Left/Right +-50 RPM
        [SerializeField] private float shooterRpmTolerance = 200f;          // VespaConstants.SHOOTER_RPM_TOLERANCE
        [SerializeField] private float exitSpeedAt4200Rpm = 5.95f;          // Gen-1: 5.95 m/s (77mm dual); Gen-2: 7.25 m/s (104.6mm triple)
        [SerializeField] private float flywheelSpinupRateRpmPerSec = 4200f; // Dual/triple-motor PIDF recovery rate
        [SerializeField] private float shotRpmDrop = 140f;                  // Realistic kinetic energy dip per fired Pollen
        [SerializeField] private bool hasFrontTurretDeadZone = true;        // Gen-1 goBILDA 300 deg: true; Gen-2 360 deg Axon train: false
        [SerializeField] private float turretMinAngleDeg = 30f;             // goBILDA 300-deg servo: 0.0 -> +30 deg front-right
        [SerializeField] private float turretMaxAngleDeg = 330f;            // goBILDA 300-deg servo: 1.0 -> 330 deg front-left (front +-30 deg = 60 deg dead zone!)
        [SerializeField] private float turretHomeAngleDeg = 180f;           // goBILDA 0.50 -> straight back (safe armed center)
        [SerializeField] private float turretMaxYawSpeedDeg = 340f;         // Real turret slew speed under 84T gear load
        [SerializeField] private float turretDriveGearRatio = -1.0f;        // Gen-1: -84/84 = -1.0; Gen-2: -84/110 = -0.764
        [SerializeField] private bool inheritChassisVelocity = true;        // True Newtonian moving-shot momentum (translation + pivot whip)
        [SerializeField] private float fireCooldown = 0.20f;                // 0.2s/ball VESPA spec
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

        // Gen-2 TORNADO / Ri3D physical Nectar jam state (wedged right at front intake roller!)
        private Rigidbody jammedIntakeNectar;
        private Vector3 jammedNectarLocalPos;
        private float jammedNectarSlipProgress;
        private Vector3 prevMouthWorldVel;
        private bool hasPrevMouthWorldVel;
        private float nextJamAlertTime;

        private Rigidbody chassisRb;
        private LineRenderer trajectoryLine;
        private BioBuzzAudioManager audioManager;

        private float nextIntakeTime;
        private float nextOuttakeTime;
        private float nextFireTime;
        private float nextFullAutoRejectTime;
        private float currentTurretYawDeg = 180f;
        private float currentHoodElevationDeg = 73.0f;
        private float targetHoodElevationDeg = 73.0f;
        private float targetShooterRpm = 4200f;
        private float currentShooterRpm = 4200f;
        private float manualRpmTrimOffset;
        private bool isTargetInTurretDeadZone;
        private bool fireFeedStarted;
        private float fireGateOpenStartTime = -1f;
        private float nextDeadZoneAlertTime;
        private int rpmHoldDir;
        private float nextRpmRepeatTime;
        private float currentTargetHorizDist;
        private bool intakeToggleOn;
        private bool scoopDeployed;
        private float scoopAngleDeg;
        private float currentRollerSpinDegPerSec;
        private float currentIntakePower;

        // Real-code disF / disB distance sensor debounce & 0.50s confirmed-full state
        private bool frontSensorRaw;
        private bool backSensorRaw;
        private bool frontSensorStable;
        private bool backSensorStable;
        private float frontDebounceTimer;
        private float backDebounceTimer;
        private float bothBallsConfirmTimer;
        private bool confirmedBallsFull;
        private bool suppressNextFullLockChime;

        private Vector3 lastSolvedLaunchVel = Vector3.up * 4f;

        // Exact CAD fallback axle positions if intakeRollerTransform is unset (Unity local meters)
        private static readonly Vector3 Gen1DefaultRollerLocalPos = new Vector3(0f, 0.0965f, 0.1678f);
        private static readonly Vector3 Gen2DefaultRollerLocalPos = new Vector3(0f, 0.0940f, 0.2010f);
        private static readonly Vector3 Ri3DDefaultRollerLocalPos = new Vector3(0f, 0.0940f, 0.2075f);

        // Exact 4-bar linkage geometry measured directly from Team 19705 CAD (Unity local YZ plane):
        // Gen-1 (VESPA_19705.glb)
        private static readonly Vector2 Gen1LinkageOServoYZ = new Vector2(0.11848f, 0.05376f);
        private static readonly Vector2 Gen1LinkagePA0YZ = new Vector2(0.14740f, 0.03750f);
        private static readonly Vector2 Gen1LinkagePB0YZ = new Vector2(0.11800f, 0.12950f);
        private static readonly Vector2 Gen1LinkageOScoopYZ = new Vector2(0.08780f, 0.13775f);
        // Gen-2 (VESPA2_TORNADO.glb: Axon[757], ServoArm[680], CouplerRod[672], HingePin[862])
        private static readonly Vector2 Gen2LinkageOServoYZ = new Vector2(0.12295f, 0.11552f);
        private static readonly Vector2 Gen2LinkagePA0YZ = new Vector2(0.15582f, 0.10702f);
        private static readonly Vector2 Gen2LinkagePB0YZ = new Vector2(0.06869f, 0.17018f);
        private static readonly Vector2 Gen2LinkageOScoopYZ = new Vector2(0.03800f, 0.16996f);

        private Vector2 linkageOServoYZ = Gen1LinkageOServoYZ;
        private Vector2 linkagePA0YZ = Gen1LinkagePA0YZ;
        private Vector2 linkagePB0YZ = Gen1LinkagePB0YZ;
        private Vector2 linkageOScoopYZ = Gen1LinkageOScoopYZ;
        private float linkageLHorn;
        private float linkageLRod;
        private float linkageHornPhi0Deg;
        private float linkageRodPhi0Deg;
        private float linkageRodLocalX = -0.16898f;
        private readonly Collider[] scoopOverlapBuffer = new Collider[24];

        // LAN remote input / network replica support
        private RobotRemoteInputState remoteInput;
        private byte lastRemoteToggleAimSeq;
        private byte lastRemoteScoopToggleSeq;
        private byte lastRemoteOuttakeTapSeq;
        private byte lastRemoteRpmDownSeq;
        private byte lastRemoteRpmUpSeq;
        private bool hasSyncedRemoteEdgeSeq;
        private int replicaHeldCount;
        private int replicaTotalControlledCount;
        private bool replicaConfirmedFull;
        private float replicaTargetRpm = 4200f;
        private bool replicaInDeadZone;
        private bool replicaNectarJammed;
        private float replicaHoodElevationDeg = 73f;
        private bool replicaChassisAimed;
        private bool isChassisAimedAtTarget;

        // FTC Rule G407 unconventional control/possession tracking (roof/chassis carry + corner-triangle trapping)
        private const float ArenaInnerHalfExtent = 1.8288f;
        private const float CornerSealMaxGapMeters = 0.068f; // < 1 Pollen diameter (7.11 cm): sealed if no ball or robot can escape
        private static readonly Vector2[] OfficialFlowerCentersXZ =
        {
            new Vector2(-1.7138f, -0.3048f), // West A3
            new Vector2(-0.9144f,  1.7138f), // North B6
            new Vector2( 0.9144f, -1.7138f), // South E1
            new Vector2( 1.7138f,  0.3048f)  // East F4
        };
        private Collider[] cachedFlowerBottomRims;
        private Collider[] cachedSelfChassisColliders;
        private readonly List<(Collider BallCol, float RestoreAt)> tempIgnoredLaunchCols = new List<(Collider, float)>();
        private Vector3 calibratedBladeLocalPos;
        private float calibratedBladeLocalPitchDeg = 12.4f;
        private bool hasCalibratedBlade;
        private int extraCarriedBallCount;
        private int cornerTrappedBallCount;
        private float nextControlEvalTime;
        private readonly Vector2[] cornerHullUv = new Vector2[6];
        private readonly Vector3[] cornerHullWorld = new Vector3[6];
        private readonly Vector2[] sealedCornerA = new Vector2[4];
        private readonly Vector2[] sealedCornerB = new Vector2[4];
        private readonly int[] sealedCornerSignX = new int[4];
        private readonly int[] sealedCornerSignZ = new int[4];
        private int activeSealedCornerCount;

        [SerializeField] private int preloadStartIndex = 0;

        public VespaRobotVariant RobotVariant => robotVariant;
        public bool IsRedAlliance => isRedAlliance;
        public HivePivotBalancer TargetHive => targetHive;
        public Transform AudienceCellTarget => audienceCellTarget;
        public Transform ScoringCellTarget => scoringCellTarget;
        public bool IsFixedForwardShooter => isFixedForwardShooter;
        public bool IsChassisAimedAtTarget => ControlSource == RobotControlSource.NetworkReplica ? replicaChassisAimed : isChassisAimedAtTarget;
        public bool HasAdjustableHood => hasAdjustableHood;
        public bool UsesDistanceRpmLut => useDistanceRpmLut;
        public bool FullAutoReverseOnRelease => fullAutoReverseOnRelease;
        public bool NectarJamsInIntake => nectarJamsInIntake;
        public bool HasFrontTurretDeadZone => hasFrontTurretDeadZone;
        public int PreloadStartIndex { get => preloadStartIndex; set => preloadStartIndex = Mathf.Max(0, value); }
        public int RobotSlotIndex { get; set; }
        public RobotControlSource ControlSource { get; set; } = RobotControlSource.LocalHardware;
        public bool LocalAudioEnabled { get; set; } = true;
        public float CurrentTurretYawDeg => currentTurretYawDeg;
        public float CurrentHoodElevationDeg => ControlSource == RobotControlSource.NetworkReplica ? replicaHoodElevationDeg : currentHoodElevationDeg;
        public bool IsNectarJammedInIntake => ControlSource == RobotControlSource.NetworkReplica ? replicaNectarJammed : (jammedIntakeNectar != null);
        public event System.Action<int, byte, byte> OnMechanismEvent;

        public void ConfigureAllianceAndTargets(bool redAlliance, HivePivotBalancer hive, Transform audienceCell, Transform scoringCell)
        {
            isRedAlliance = redAlliance;
            targetHive = hive;
            audienceCellTarget = audienceCell;
            scoringCellTarget = scoringCell;
            ApplyAlliancePlateVisuals();
        }

        public void ApplyAlliancePlateVisuals()
        {
            // Blue-only overlay mesh mode (e.g. VESPA Gen-1's VESPA_BlueSignOverlay covering CAD red sign plates):
            // disable overlay on Red so the authentic CAD red plates render cleanly; enable on Blue.
            if (redAlliancePlateMaterial == null && blueAlliancePlateMaterial != null)
            {
                bool showBlueOverlay = !isRedAlliance;
                if (alliancePlateLeftRenderer != null)
                {
                    alliancePlateLeftRenderer.sharedMaterial = blueAlliancePlateMaterial;
                    alliancePlateLeftRenderer.enabled = showBlueOverlay;
                }
                if (alliancePlateRightRenderer != null)
                {
                    alliancePlateRightRenderer.sharedMaterial = blueAlliancePlateMaterial;
                    alliancePlateRightRenderer.enabled = showBlueOverlay;
                }
                return;
            }

            Material mat = isRedAlliance ? redAlliancePlateMaterial : blueAlliancePlateMaterial;
            if (mat == null) return;
            if (alliancePlateLeftRenderer != null)
            {
                alliancePlateLeftRenderer.enabled = true;
                alliancePlateLeftRenderer.sharedMaterial = mat;
            }
            if (alliancePlateRightRenderer != null)
            {
                alliancePlateRightRenderer.enabled = true;
                alliancePlateRightRenderer.sharedMaterial = mat;
            }
        }

        public const byte MechEventLaunch = 1;
        public const byte MechEventPickup = 2;
        public const byte MechEventNectar = 3;
        public const byte MechEventScoop = 4;
        public const byte MechEventFullLock = 5;
        public const byte MechEventSpit = 6;
        public const byte MechEventToggle = 7;

        public int HeldPollenCount => ControlSource == RobotControlSource.NetworkReplica ? replicaHeldCount : pollenHopper.Count;
        public int ExtraCarriedBallCount => ControlSource == RobotControlSource.NetworkReplica ? 0 : extraCarriedBallCount;
        public int CornerTrappedBallCount => ControlSource == RobotControlSource.NetworkReplica ? 0 : cornerTrappedBallCount;
        public int TotalControlledCount => ControlSource == RobotControlSource.NetworkReplica
            ? replicaTotalControlledCount
            : (pollenHopper.Count + extraCarriedBallCount + cornerTrappedBallCount);
        public int PassingNectarCount => upperChannelNectars.Count;
        public int HeldCount => HeldPollenCount;
        public int LegalPollenLimit => legalPollenLimit;
        public int MaxPhysicalCapacity => maxTotalCapacity;
        public bool IsOverloaded => TotalControlledCount > legalPollenLimit;
        public ControlViolationSource ActiveViolationSource
        {
            get
            {
                if (TotalControlledCount <= legalPollenLimit) return ControlViolationSource.None;
                if (ControlSource == RobotControlSource.NetworkReplica) return ControlViolationSource.IntakeOverload;
                if (pollenHopper.Count > legalPollenLimit) return ControlViolationSource.IntakeOverload;
                if (cornerTrappedBallCount > 0 && cornerTrappedBallCount >= extraCarriedBallCount) return ControlViolationSource.CornerTrap;
                if (extraCarriedBallCount > 0) return ControlViolationSource.ChassisCarry;
                return ControlViolationSource.IntakeOverload;
            }
        }
        public bool IsFullHopperProtectionEnabled => enableFullHopperProtection;
        public bool IsFrontSensorDetected => frontSensorStable;
        public bool IsBackSensorDetected => backSensorStable;
        public bool IsConfirmedBallsFull => ControlSource == RobotControlSource.NetworkReplica ? replicaConfirmedFull : confirmedBallsFull;
        public bool IsFullAutoReverseActive { get; private set; }
        public float CurrentIntakePower => currentIntakePower;
        public bool IsAutoAimEnabled => autoAimEnabled;
        public void SetAutoAim(bool enabled) => autoAimEnabled = enabled;
        public bool IsIntakeActive { get; private set; }
        public bool IsOuttakeActive { get; private set; }
        public bool IsScoopDeployed => scoopDeployed;
        public float CurrentScoopAngleDeg => scoopAngleDeg;
        public float TargetShooterRpm => ControlSource == RobotControlSource.NetworkReplica ? replicaTargetRpm : targetShooterRpm;
        public float CurrentShooterRpm => ControlSource == RobotControlSource.NetworkReplica ? replicaTargetRpm : currentShooterRpm;
        public bool FlywheelsArmed { get; set; } = true;
        public bool IsShooterRpmReady => ControlSource == RobotControlSource.NetworkReplica ||
                                         Mathf.Abs(targetShooterRpm - currentShooterRpm) <= GetActiveRpmReadyTolerance();
        public bool IsTargetInTurretDeadZone => ControlSource == RobotControlSource.NetworkReplica ? replicaInDeadZone : isTargetInTurretDeadZone;
        public float FixedHoodElevationDeg => fixedHoodElevationDeg;
        public float CurrentTargetHorizontalDistMeters => currentTargetHorizDist;

        private float GetActiveRpmReadyTolerance()
        {
            if (useDistanceRpmLut)
            {
                // Exact VespaIIMatchConstants.readyTolerance(): 100 RPM @ 4200 -> 150 RPM @ 4500
                float blend = Mathf.Clamp01((targetShooterRpm - 4200f) / 300f);
                return Mathf.Lerp(100f, 150f, blend);
            }
            return shooterRpmTolerance;
        }

        public void SetTargetRpm(float rpm)
        {
            targetShooterRpm = Mathf.Clamp(Mathf.Round(rpm / 50f) * 50f, shooterMinRpm, shooterMaxRpm);
        }

        public void AdjustTargetRpm(float deltaRpm)
        {
            if (useDistanceRpmLut && autoAimEnabled)
            {
                float prevTrim = manualRpmTrimOffset;
                manualRpmTrimOffset = Mathf.Clamp(manualRpmTrimOffset + deltaRpm, -800f, 800f);
                if (!Mathf.Approximately(prevTrim, manualRpmTrimOffset) && LocalAudioEnabled)
                {
                    EnsureAudioManager()?.PlayToggle(deltaRpm > 0f);
                }
                return;
            }
            float prev = targetShooterRpm;
            SetTargetRpm(targetShooterRpm + deltaRpm);
            if (!Mathf.Approximately(prev, targetShooterRpm) && LocalAudioEnabled)
            {
                EnsureAudioManager()?.PlayToggle(deltaRpm > 0f);
            }
        }

        public void SetRemoteInput(in RobotRemoteInputState input)
        {
            remoteInput = input;
            if (!hasSyncedRemoteEdgeSeq || InputLocked)
            {
                lastRemoteToggleAimSeq = input.ToggleAutoAimSeq;
                lastRemoteScoopToggleSeq = input.ScoopToggleSeq;
                lastRemoteOuttakeTapSeq = input.OuttakeTapSeq;
                lastRemoteRpmDownSeq = input.RpmDownSeq;
                lastRemoteRpmUpSeq = input.RpmUpSeq;
                hasSyncedRemoteEdgeSeq = true;
            }
        }

        public void ResetRemoteEdgeState()
        {
            remoteInput = default;
            lastRemoteToggleAimSeq = 0;
            lastRemoteScoopToggleSeq = 0;
            lastRemoteOuttakeTapSeq = 0;
            lastRemoteRpmDownSeq = 0;
            lastRemoteRpmUpSeq = 0;
            hasSyncedRemoteEdgeSeq = false;
        }

        private float netTargetTurretYawDeg;
        private float netTargetScoopDeg;
        private bool hasNetVisualTarget;

        public void SetNetworkReplicaMode(bool isReplica)
        {
            hasNetVisualTarget = false;
            if (isReplica)
            {
                // Release any locally captured balls cleanly without enabling physics on Client
                pollenHopper.Clear();
                upperChannelNectars.Clear();
                jammedIntakeNectar = null;
                ControlSource = RobotControlSource.NetworkReplica;
            }
            else
            {
                ControlSource = RobotControlSource.LocalHardware;
            }
        }

        public void ApplyNetworkVisualState(
            float targetTurretYawDeg,
            float targetScoopDeg,
            float intakePower,
            int heldCount,
            bool isConfirmedFull,
            bool isAutoAim,
            bool isScoopDep,
            bool inDeadZone = false,
            float targetRpm = 4200f,
            bool nectarJammed = false,
            float hoodElevDeg = 73f,
            bool chassisAimed = false,
            bool snap = false,
            int totalControlledCount = -1)
        {
            netTargetTurretYawDeg = hasFrontTurretDeadZone
                ? Mathf.Clamp(targetTurretYawDeg, turretMinAngleDeg, turretMaxAngleDeg)
                : (useSignedMultiTurnTurret
                    ? Mathf.Clamp(targetTurretYawDeg, -signedTurretLimitDeg, signedTurretLimitDeg)
                    : Mathf.Repeat(targetTurretYawDeg, 360f));
            netTargetScoopDeg = targetScoopDeg;
            hasNetVisualTarget = true;
            currentIntakePower = intakePower;
            replicaHeldCount = heldCount;
            replicaTotalControlledCount = totalControlledCount >= 0 ? Mathf.Max(heldCount, totalControlledCount) : heldCount;
            replicaConfirmedFull = isConfirmedFull;
            autoAimEnabled = isAutoAim;
            scoopDeployed = isScoopDep;
            replicaInDeadZone = inDeadZone;
            replicaTargetRpm = Mathf.Clamp(targetRpm, shooterMinRpm, shooterMaxRpm);
            replicaNectarJammed = nectarJammed;
            replicaHoodElevationDeg = Mathf.Clamp(hoodElevDeg, hoodMinElevationDeg, hoodMaxElevationDeg);
            replicaChassisAimed = chassisAimed;

            if (snap)
            {
                currentTurretYawDeg = netTargetTurretYawDeg;
                currentHoodElevationDeg = replicaHoodElevationDeg;
                scoopAngleDeg = targetScoopDeg;
                ApplyReplicaMechanismVisualsNow();
            }
        }

        private void UpdateNetworkReplicaVisuals()
        {
            if (!hasNetVisualTarget) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = 1f - Mathf.Exp(-24f * dt);
            currentTurretYawDeg = (hasFrontTurretDeadZone || useSignedMultiTurnTurret)
                ? Mathf.Lerp(currentTurretYawDeg, netTargetTurretYawDeg, t)
                : Mathf.LerpAngle(currentTurretYawDeg, netTargetTurretYawDeg, t);
            currentHoodElevationDeg = Mathf.Lerp(currentHoodElevationDeg, replicaHoodElevationDeg, t);
            scoopAngleDeg = Mathf.Lerp(scoopAngleDeg, netTargetScoopDeg, t);
            ApplyReplicaMechanismVisualsNow();
        }

        private void ApplyReplicaMechanismVisualsNow()
        {
            if (turret360Transform != null)
            {
                turret360Transform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg, 0f);
            }
            if (turretDriveGearTransform != null)
            {
                turretDriveGearTransform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg * turretDriveGearRatio, 0f);
            }
            if (turretServoGearTransform != null)
            {
                turretServoGearTransform.localRotation = Quaternion.Euler(0f, -currentTurretYawDeg * turretDriveGearRatio * 0.5f, 0f);
            }
            UpdateHoodVisuals();
            if (flowerScoopTransform != null)
            {
                flowerScoopTransform.localRotation = Quaternion.Euler(scoopAngleDeg, 0f, 0f);
            }
            UpdateScoopFourBarLinkage(scoopAngleDeg);
            UpdateRi3DScoopWinches(scoopAngleDeg);
            UpdateRollerVisualSpin();
            UpdateFlywheelsAndBlockGate(isFiring: currentIntakePower >= 0.82f);
        }
        private bool inputLocked;
        private float inputUnlockGraceUntil;

        public bool InputLocked
        {
            get => inputLocked;
            set
            {
                if (inputLocked && !value && ControlSource == RobotControlSource.LocalHardware)
                {
                    inputUnlockGraceUntil = Time.unscaledTime + 0.18f;
                }
                else if (!value && ControlSource != RobotControlSource.LocalHardware)
                {
                    inputUnlockGraceUntil = 0f;
                }
                inputLocked = value;
            }
        }

        private void Awake()
        {
            chassisRb = GetComponent<Rigidbody>();
            InitLinkageGeometryForVariant();
            ResolveArticulatedLinkageTransforms();
            CalibrateScoopPhysicalBlade();
            ApplyAlliancePlateVisuals();
            SetupTrajectoryLine();
        }

        /// <summary>
        /// Ensures the invisible physical scoop blade & compliant Flower yield angle maintain
        /// > 7.11 cm vertical clearance underneath the Flower's 12.50 cm middle cage ring while
        /// sloping downhill (+9..+14 deg) into the spinning silicone roller across all 3 robots.
        /// </summary>
        private void CalibrateScoopPhysicalBlade()
        {
            if (robotVariant == VespaRobotVariant.VespaGen2Tornado)
            {
                scoopDeployedAngleDeg = 88f;
                scoopWallRetractAngleDeg = 74f;
            }
            else if (robotVariant == VespaRobotVariant.VespaRi3D)
            {
                scoopDeployedAngleDeg = 100f;
                scoopWallRetractAngleDeg = 87f;
            }
            else
            {
                scoopDeployedAngleDeg = 88f;
                scoopWallRetractAngleDeg = 75f;
            }

            if (flowerScoopTransform == null) return;
            Transform bladeTr = flowerScoopTransform.Find("FlowerScoop_PhysicalBlade");
            Transform guideL = flowerScoopTransform.Find("FlowerScoop_GuideL");
            Transform guideR = flowerScoopTransform.Find("FlowerScoop_GuideR");
            if (bladeTr == null) return;

            float guideX;
            if (robotVariant == VespaRobotVariant.VespaGen2Tornado)
            {
                calibratedBladeLocalPos = new Vector3(0f, 0.108f, 0.028f);
                calibratedBladeLocalPitchDeg = 2f;
                bladeTr.localPosition = calibratedBladeLocalPos;
                bladeTr.localRotation = Quaternion.Euler(calibratedBladeLocalPitchDeg, 0f, 0f);
                if (bladeTr.TryGetComponent(out BoxCollider bc)) bc.size = new Vector3(0.102f, 0.074f, 0.008f);
                guideX = 0.092f;
            }
            else if (robotVariant == VespaRobotVariant.VespaRi3D)
            {
                calibratedBladeLocalPos = new Vector3(0f, 0.096f, 0.028f);
                calibratedBladeLocalPitchDeg = -6f;
                bladeTr.localPosition = calibratedBladeLocalPos;
                bladeTr.localRotation = Quaternion.Euler(calibratedBladeLocalPitchDeg, 0f, 0f);
                if (bladeTr.TryGetComponent(out BoxCollider bc)) bc.size = new Vector3(0.102f, 0.072f, 0.008f);
                guideX = 0.096f;
            }
            else
            {
                calibratedBladeLocalPos = new Vector3(0f, 0.106f, 0.074f);
                calibratedBladeLocalPitchDeg = 4f;
                bladeTr.localPosition = calibratedBladeLocalPos;
                bladeTr.localRotation = Quaternion.Euler(calibratedBladeLocalPitchDeg, 0f, 0f);
                if (bladeTr.TryGetComponent(out BoxCollider bc)) bc.size = new Vector3(0.102f, 0.072f, 0.008f);
                guideX = 0.088f;
            }
            hasCalibratedBlade = true;

            if (guideL != null)
            {
                guideL.localPosition = new Vector3(-guideX, calibratedBladeLocalPos.y, calibratedBladeLocalPos.z - 0.018f);
                guideL.localRotation = Quaternion.Euler(calibratedBladeLocalPitchDeg, 0f, 0f);
            }
            if (guideR != null)
            {
                guideR.localPosition = new Vector3(guideX, calibratedBladeLocalPos.y, calibratedBladeLocalPos.z - 0.018f);
                guideR.localRotation = Quaternion.Euler(calibratedBladeLocalPitchDeg, 0f, 0f);
            }
        }

        private void OnEnable()
        {
            IgnoreFlowerBottomRimCollisions();
        }

        private void InitLinkageGeometryForVariant()
        {
            if (robotVariant == VespaRobotVariant.VespaGen2Tornado)
            {
                linkageOServoYZ = Gen2LinkageOServoYZ;
                linkagePA0YZ = Gen2LinkagePA0YZ;
                linkagePB0YZ = Gen2LinkagePB0YZ;
                linkageOScoopYZ = Gen2LinkageOScoopYZ;
            }
            else
            {
                linkageOServoYZ = Gen1LinkageOServoYZ;
                linkagePA0YZ = Gen1LinkagePA0YZ;
                linkagePB0YZ = Gen1LinkagePB0YZ;
                linkageOScoopYZ = Gen1LinkageOScoopYZ;
            }
            linkageLHorn = Vector2.Distance(linkageOServoYZ, linkagePA0YZ);
            linkageLRod = Vector2.Distance(linkagePA0YZ, linkagePB0YZ);
            linkageHornPhi0Deg = Mathf.Atan2(linkagePA0YZ.y - linkageOServoYZ.y, linkagePA0YZ.x - linkageOServoYZ.x) * Mathf.Rad2Deg;
            linkageRodPhi0Deg = Mathf.Atan2(linkagePB0YZ.y - linkagePA0YZ.y, linkagePB0YZ.x - linkagePA0YZ.x) * Mathf.Rad2Deg;
        }

        // Additional articulated CAD parts auto-bound at runtime (Gen-1 dual flywheels + Gen-2 triple Tornado flywheels,
        // adjustable hood, turret gears, block gate, and all ball-path rollers)
        private Transform flywheelLeftTransform;
        private Transform flywheelRightTransform;
        private Transform flywheelTornadoBack;
        private Transform flywheelTornadoFrontRight;
        private Transform flywheelTornadoFrontLeft;
        private Transform flywheelRi3DLower;
        private Transform flywheelRi3DUpper;
        private Transform scoopWinchL;
        private Transform scoopWinchR;
        private Transform hoodDeflectorTransform;
        private Transform hoodServoCamTransform;
        private Transform turretDriveGearTransform;
        private Transform turretServoGearTransform;
        private Transform blockGateRackTransform;
        private Transform blockGateGearTransform;
        private Vector3 blockGateRackClosedPos;
        private Quaternion blockGateGearClosedRot;
        private Transform rollerSorterTop;
        private Transform rollerLowerEntry;
        private Transform pathRollerMidLower;
        private Transform pathRollerMidUpper;
        private Transform pathRollerRearLower;
        private Transform pathRollerFeedFront;
        private Transform pathRollerFeedRear;
        private Transform pathRollerGen2Entry;
        private Transform pathRollerGen2LowMid;
        private Transform pathRollerGen2HighMid;
        private Transform pathRollerGen2RearLow;
        private Transform pathRollerGen2RearHigh;
        private Transform pathRollerRi3DMidFront;
        private Transform pathRollerRi3DMidRear;
        private Transform pathRollerRi3DFeedTop;
        private float currentFlywheelDegPerSec;
        private float currentGateOpen01;
        private float fireGateHoldUntil;

        private static readonly Vector3 TornadoAxisBack = Vector3.left;
        private static readonly Vector3 TornadoAxisFrontRight = Quaternion.Euler(0f, -120f, 0f) * Vector3.left;
        private static readonly Vector3 TornadoAxisFrontLeft = Quaternion.Euler(0f, 120f, 0f) * Vector3.left;

        private void ResolveArticulatedLinkageTransforms()
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform c = children[i];
                switch (c.name)
                {
                    case "Turret_360":
                        if (turret360Transform == null) turret360Transform = c;
                        break;
                    case "FlowerScoop":
                        if (flowerScoopTransform == null) flowerScoopTransform = c;
                        break;
                    case "IntakeRoller_Front":
                        if (intakeRollerTransform == null) intakeRollerTransform = c;
                        break;
                    case "ScoopServoHorn":
                        if (scoopServoHornTransform == null) scoopServoHornTransform = c;
                        break;
                    case "ScoopLinkageRod":
                        if (scoopLinkageRodTransform == null) scoopLinkageRodTransform = c;
                        break;
                    case "Hood_Deflector":
                        hoodDeflectorTransform = c;
                        break;
                    case "Hood_ServoCam":
                        hoodServoCamTransform = c;
                        break;
                    case "Turret_DriveGear":
                        turretDriveGearTransform = c;
                        break;
                    case "Turret_ServoGear":
                        turretServoGearTransform = c;
                        break;
                    case "Flywheel_PosX":
                    case "Flywheel_NegX":
                    {
                        Vector3 lp = transform.InverseTransformPoint(c.position);
                        if (lp.x < 0f) flywheelLeftTransform = c;
                        else flywheelRightTransform = c;
                        break;
                    }
                    case "Flywheel_Back": flywheelTornadoBack = c; break;
                    case "Flywheel_FrontRight": flywheelTornadoFrontRight = c; break;
                    case "Flywheel_FrontLeft": flywheelTornadoFrontLeft = c; break;
                    case "Flywheel_Lower": flywheelRi3DLower = c; break;
                    case "Flywheel_Upper": flywheelRi3DUpper = c; break;
                    case "ScoopWinch_L": scoopWinchL = c; break;
                    case "ScoopWinch_R": scoopWinchR = c; break;
                    case "PathRoller_MidFront": pathRollerRi3DMidFront = c; break;
                    case "PathRoller_MidRear": pathRollerRi3DMidRear = c; break;
                    case "PathRoller_FeedTop": pathRollerRi3DFeedTop = c; break;
                    case "BlockGate_Rack":
                        blockGateRackTransform = c;
                        blockGateRackClosedPos = c.localPosition;
                        break;
                    case "BlockGate_Gear":
                        blockGateGearTransform = c;
                        blockGateGearClosedRot = c.localRotation;
                        break;
                    case "IntakeRoller_SorterTop": rollerSorterTop = c; break;
                    case "IntakeRoller_LowerEntry": rollerLowerEntry = c; break;
                    case "PathRoller_MidLower": pathRollerMidLower = c; break;
                    case "PathRoller_MidUpper": pathRollerMidUpper = c; break;
                    case "PathRoller_RearLower": pathRollerRearLower = c; break;
                    case "PathRoller_FeedFront": pathRollerFeedFront = c; break;
                    case "PathRoller_FeedRear": pathRollerFeedRear = c; break;
                    case "PathRoller_Entry": pathRollerGen2Entry = c; break;
                    case "PathRoller_LowMid": pathRollerGen2LowMid = c; break;
                    case "PathRoller_HighMid": pathRollerGen2HighMid = c; break;
                    case "PathRoller_RearLow": pathRollerGen2RearLow = c; break;
                    case "PathRoller_RearHigh": pathRollerGen2RearHigh = c; break;
                }
            }
            if (scoopLinkageRodTransform != null)
            {
                linkageRodLocalX = scoopLinkageRodTransform.localPosition.x;
            }
        }

        private void Start()
        {
            audioManager = FindAnyObjectByType<BioBuzzAudioManager>();
            currentTurretYawDeg = isFixedForwardShooter ? 0f : (hasFrontTurretDeadZone ? turretHomeAngleDeg : 0f);
            currentHoodElevationDeg = hasAdjustableHood ? hoodMaxElevationDeg : fixedHoodElevationDeg;
            targetHoodElevationDeg = currentHoodElevationDeg;
            targetShooterRpm = shooterDefaultRpm;
            currentShooterRpm = shooterDefaultRpm;
            if (turret360Transform != null)
            {
                turret360Transform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg, 0f);
            }
            UpdateHoodVisuals();
            CacheFieldBalls();
            IgnoreFlowerBottomRimCollisions();
            if (ControlSource != RobotControlSource.NetworkReplica)
            {
                PreloadInitialHopperBalls();
            }
        }

        private void Update()
        {
            if (ControlSource == RobotControlSource.NetworkReplica)
            {
                UpdateNetworkReplicaVisuals();
                return;
            }

            UpdateTempLaunchCollisionRestores();

            if (!InputLocked)
            {
                UpdateBallSensorsAndFullConfirmation(Time.deltaTime);
            }

            UpdateTurretTracking();
            UpdateFlywheelsAndBlockGate(isFiring: Time.time < fireGateHoldUntil);

            if (!InputLocked && (ControlSource != RobotControlSource.LocalHardware || Time.unscaledTime >= inputUnlockGraceUntil))
            {
                HandleMechanismInputs();
            }
            else
            {
                currentIntakePower = 0f;
                IsIntakeActive = false;
                IsOuttakeActive = false;
                IsFullAutoReverseActive = false;
            }
            UpdateScoopAnimation();
            UpdateRollerVisualSpin();
            UpdateTrajectoryPreview();
            if (Time.time >= nextControlEvalTime)
            {
                EvaluateUnconventionalControl();
                nextControlEvalTime = Time.time + 0.05f;
            }
        }

        public void RefreshUnconventionalControlNow()
        {
            if (ControlSource == RobotControlSource.NetworkReplica) return;
            if (fieldBalls.Count == 0) CacheFieldBalls();
            EvaluateUnconventionalControl();
        }

        /// <summary>
        /// Evaluates FTC Rule G407 unconventional control/possession outside the normal intake hopper:
        /// 1. Roof / upper-chassis carry, deep inside-chassis wedging, or a Nectar jammed in the intake roller.
        /// 2. Corner-triangle trapping/herding: loose balls sealed inside the pocket between this robot
        ///    and any of the 4 arena corners where no other robot can pass through either wall gap.
        /// </summary>
        private void EvaluateUnconventionalControl()
        {
            int carried = jammedIntakeNectar != null ? 1 : 0;
            int cornerTrapped = 0;

            Vector3 rollerLocal = GetRollerAxleLocalPos();
            float rollerZ = rollerLocal.z;
            float maxCarryY = robotVariant == VespaRobotVariant.VespaRi3D ? 0.45f : 0.50f;
            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            Vector3 robotWorldPos = transform.position;

            // Precompute any arena corners genuinely sealed off tight against BOTH walls by this robot's real hull
            activeSealedCornerCount = 0;
            GetChassisHullExtents(out float hullHalfX, out float hullFrontZ, out float hullRearZ);
            float scoopReach = scoopAngleDeg > 35f ? 0.095f * Mathf.Clamp01((scoopAngleDeg - 35f) / 45f) : 0f;

            cornerHullWorld[0] = transform.TransformPoint(new Vector3(-hullHalfX, 0f, hullFrontZ));
            cornerHullWorld[1] = transform.TransformPoint(new Vector3( hullHalfX, 0f, hullFrontZ));
            cornerHullWorld[2] = transform.TransformPoint(new Vector3( hullHalfX, 0f, hullRearZ));
            cornerHullWorld[3] = transform.TransformPoint(new Vector3(-hullHalfX, 0f, hullRearZ));
            int hullCount = 4;
            if (scoopReach > 0.01f)
            {
                cornerHullWorld[4] = transform.TransformPoint(new Vector3(-0.052f, 0f, hullFrontZ + scoopReach));
                cornerHullWorld[5] = transform.TransformPoint(new Vector3( 0.052f, 0f, hullFrontZ + scoopReach));
                hullCount = 6;
            }

            for (int cIdx = 0; cIdx < 4; cIdx++)
            {
                int sx = (cIdx & 1) == 0 ? -1 : 1;
                int sz = (cIdx & 2) == 0 ? -1 : 1;

                float minU = float.MaxValue;
                float minV = float.MaxValue;
                for (int k = 0; k < hullCount; k++)
                {
                    float u = ArenaInnerHalfExtent - sx * cornerHullWorld[k].x;
                    float v = ArenaInnerHalfExtent - sz * cornerHullWorld[k].z;
                    cornerHullUv[k] = new Vector2(u, v);
                    if (u < minU) minU = u;
                    if (v < minV) minV = v;
                }

                if (minU > CornerSealMaxGapMeters || minV > CornerSealMaxGapMeters) continue;

                Vector2 sealA = cornerHullUv[0];
                float bestV = -1e9f;
                Vector2 sealB = cornerHullUv[0];
                float bestU = -1e9f;
                for (int k = 0; k < hullCount; k++)
                {
                    if (cornerHullUv[k].x <= minU + 0.025f && cornerHullUv[k].y > bestV)
                    {
                        bestV = cornerHullUv[k].y;
                        sealA = cornerHullUv[k];
                    }
                    if (cornerHullUv[k].y <= minV + 0.025f && cornerHullUv[k].x > bestU)
                    {
                        bestU = cornerHullUv[k].x;
                        sealB = cornerHullUv[k];
                    }
                }

                int sIdx = activeSealedCornerCount++;
                sealedCornerSignX[sIdx] = sx;
                sealedCornerSignZ[sIdx] = sz;
                sealedCornerA[sIdx] = sealA;
                sealedCornerB[sIdx] = sealB;
            }

            float now = Time.time;
            for (int i = 0; i < fieldBalls.Count; i++)
            {
                Rigidbody ball = fieldBalls[i];
                if (ball == null || ball.isKinematic) continue;
                if (IsHeldPollen(ball) || IsInUpperNectarChannel(ball)) continue;
                if (reintakeLockoutUntil.TryGetValue(ball, out float unlockAt) && now < unlockAt) continue;

                Vector3 bp = ball.position;

                // 1. Roof / upper-chassis carry OR deep inside-chassis cavity (strictly behind front intake roller)
                if ((bp - robotWorldPos).sqrMagnitude <= 0.36f)
                {
                    Vector3 relVel = ball.linearVelocity - chassisVel;
                    if (relVel.sqrMagnitude <= 1.35f * 1.35f && Mathf.Abs(ball.linearVelocity.y) <= 1.25f)
                    {
                        bool insideOfficialFlower = IsPointNearAnyOfficialFlower(bp.x, bp.z, 0.095f);
                        float upperBodyFrontZ = robotVariant == VespaRobotVariant.VespaGen2Tornado ? 0.110f
                            : (robotVariant == VespaRobotVariant.VespaRi3D ? 0.125f : 0.085f);
                        Vector3 lp = transform.InverseTransformPoint(bp);
                        bool onRoofOrUpperChassis = !insideOfficialFlower &&
                            lp.y >= 0.135f && lp.y <= maxCarryY &&
                            Mathf.Abs(lp.x) <= 0.190f &&
                            lp.z >= -0.210f && lp.z <= upperBodyFrontZ;
                        bool wedgedInsideChassis = !insideOfficialFlower &&
                            lp.y >= 0.015f && lp.y < 0.135f &&
                            Mathf.Abs(lp.x) <= 0.165f &&
                            lp.z >= -0.205f && lp.z <= throatCaptureMaxZ;

                        if (onRoofOrUpperChassis || wedgedInsideChassis)
                        {
                            carried++;
                            continue;
                        }
                    }
                }

                // 2. Corner-triangle trapping: loose floor ball sealed behind robot against two perimeter walls
                if (activeSealedCornerCount > 0 && bp.y >= -0.02f && bp.y <= 0.25f)
                {
                    for (int s = 0; s < activeSealedCornerCount; s++)
                    {
                        float u = ArenaInnerHalfExtent - sealedCornerSignX[s] * bp.x;
                        float v = ArenaInnerHalfExtent - sealedCornerSignZ[s] * bp.z;
                        if (IsPointInsideSealedCorner(u, v, sealedCornerA[s], sealedCornerB[s]))
                        {
                            cornerTrapped++;
                            break;
                        }
                    }
                }
            }

            extraCarriedBallCount = carried;
            cornerTrappedBallCount = cornerTrapped;
        }

        private void GetChassisHullExtents(out float halfX, out float frontZ, out float rearZ)
        {
            switch (robotVariant)
            {
                case VespaRobotVariant.VespaGen2Tornado:
                    halfX = 0.186f;
                    frontZ = 0.224f;
                    rearZ = -0.177f;
                    break;
                case VespaRobotVariant.VespaRi3D:
                    halfX = 0.166f;
                    frontZ = 0.235f;
                    rearZ = -0.175f;
                    break;
                default:
                    halfX = 0.178f;
                    frontZ = 0.217f;
                    rearZ = -0.218f;
                    break;
            }
        }

        public static bool IsPointInsideSealedCorner(float u, float v, Vector2 a, Vector2 b)
        {
            if (u < 0f || v < 0f) return false;
            float maxU = Mathf.Max(a.x, b.x);
            float maxV = Mathf.Max(a.y, b.y);
            if (u > maxU || v > maxV) return false;

            float dx = b.x - a.x;
            float dy = b.y - a.y;
            if (dx * dx + dy * dy < 1e-6f)
            {
                return u <= a.x && v <= a.y;
            }

            float crossOrigin = dx * (-a.y) - dy * (-a.x);
            float crossPoint = dx * (v - a.y) - dy * (u - a.x);
            if (Mathf.Abs(crossOrigin) < 1e-5f)
            {
                return u <= a.x && v <= a.y;
            }
            return crossPoint * crossOrigin > 0f;
        }

        private void LateUpdate()
        {
            if (ControlSource == RobotControlSource.NetworkReplica) return;
            UpdateHeldBallPositions();
        }

        private void FixedUpdate()
        {
            if (ControlSource == RobotControlSource.NetworkReplica) return;
            UpdateJammedNectarShakeOffPhysics();
            if (IsIntakeActive && !IsOuttakeActive)
            {
                RunContactOnlyRollerIntake();
            }
            else if (IsOuttakeActive)
            {
                RunContactOnlyRollerReverse(1.0f);
            }
            else if (IsFullAutoReverseActive)
            {
                RunContactOnlyRollerReverse(Mathf.Clamp01(Mathf.Abs(fullIntakeReversePower) / 0.80f));
            }
        }

        /// <summary>
        /// Mirrors Team 19705 VespaBallSubsystem (40 ms debounce on disF + disB + 0.50 s confirm) and
        /// VespaIIBallFullTracker across all 3 robot CAD ball paths (Gen-1, Gen-2 TORNADO, Ri3D).
        /// </summary>
        private void UpdateBallSensorsAndFullConfirmation(float dt)
        {
            const float sensorRangeSq = 0.055f * 0.055f;
            bool backRaw = pollenHopper.Count >= 1 &&
                           (pollenHopper[0].LocalPos - GetPollenHopperSlotLocal(0)).sqrMagnitude <= sensorRangeSq;
            bool frontRaw = pollenHopper.Count >= legalPollenLimit &&
                            (pollenHopper[legalPollenLimit - 1].LocalPos - GetPollenHopperSlotLocal(legalPollenLimit - 1)).sqrMagnitude <= sensorRangeSq;

            frontSensorStable = UpdateSensorDebounce(frontRaw, ref frontSensorRaw, frontSensorStable, ref frontDebounceTimer, dt);
            backSensorStable = UpdateSensorDebounce(backRaw, ref backSensorRaw, backSensorStable, ref backDebounceTimer, dt);

            if (!enableFullHopperProtection || !(frontSensorStable && backSensorStable))
            {
                bothBallsConfirmTimer = 0f;
                confirmedBallsFull = false;
                if (pollenHopper.Count < legalPollenLimit)
                {
                    suppressNextFullLockChime = false;
                }
                return;
            }

            bool wasConfirmedFull = confirmedBallsFull;
            bothBallsConfirmTimer += dt;
            confirmedBallsFull = bothBallsConfirmTimer >= fullConfirmDurationSeconds;
            if (!wasConfirmedFull && confirmedBallsFull)
            {
                if (suppressNextFullLockChime)
                {
                    suppressNextFullLockChime = false;
                }
                else
                {
                    if (LocalAudioEnabled) EnsureAudioManager()?.PlayHopperFullLock();
                    OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventFullLock, (byte)pollenHopper.Count);
                }
            }
        }

        private bool UpdateSensorDebounce(bool raw, ref bool lastRaw, bool stable, ref float timer, float dt)
        {
            if (raw != lastRaw)
            {
                lastRaw = raw;
                timer = 0f;
                return stable;
            }

            timer += dt;
            if (timer >= ballSensorDebounceSeconds)
            {
                return raw;
            }
            return stable;
        }

        public void IgnoreFlowerBottomRimCollisions()
        {
            if (flowerScoopTransform == null) return;
            Collider[] scoopCols = flowerScoopTransform.GetComponentsInChildren<Collider>(true);
            if (scoopCols.Length == 0) return;

            if (cachedFlowerBottomRims == null || cachedFlowerBottomRims.Length == 0)
            {
                Collider[] allCols = FindObjectsByType<Collider>();
                var rims = new List<Collider>(16);
                for (int i = 0; i < allCols.Length; i++)
                {
                    Collider c = allCols[i];
                    if (c != null && c.gameObject.name.StartsWith("BottomRimCol_"))
                    {
                        rims.Add(c);
                    }
                }
                cachedFlowerBottomRims = rims.ToArray();
            }

            for (int i = 0; i < cachedFlowerBottomRims.Length; i++)
            {
                Collider c = cachedFlowerBottomRims[i];
                if (c == null || !c.enabled) continue;
                for (int j = 0; j < scoopCols.Length; j++)
                {
                    if (scoopCols[j] != null && scoopCols[j].enabled)
                    {
                        Physics.IgnoreCollision(scoopCols[j], c, true);
                    }
                }
            }
        }

        private static bool IsPointNearAnyOfficialFlower(float x, float z, float radiusM)
        {
            float r2 = radiusM * radiusM;
            for (int i = 0; i < OfficialFlowerCentersXZ.Length; i++)
            {
                float dx = x - OfficialFlowerCentersXZ[i].x;
                float dz = z - OfficialFlowerCentersXZ[i].y;
                if (dx * dx + dz * dz <= r2) return true;
            }
            return false;
        }

        private void IgnoreLaunchedBallChassisBriefly(Collider ballCol, float durationSec = 0.14f)
        {
            if (ballCol == null) return;
            if (cachedSelfChassisColliders == null || cachedSelfChassisColliders.Length == 0)
            {
                cachedSelfChassisColliders = GetComponentsInChildren<Collider>(true);
            }
            for (int i = 0; i < cachedSelfChassisColliders.Length; i++)
            {
                Collider sc = cachedSelfChassisColliders[i];
                if (sc != null && sc.enabled) Physics.IgnoreCollision(ballCol, sc, true);
            }
            for (int i = 0; i < tempIgnoredLaunchCols.Count; i++)
            {
                if (tempIgnoredLaunchCols[i].BallCol == ballCol)
                {
                    tempIgnoredLaunchCols[i] = (ballCol, Time.time + durationSec);
                    return;
                }
            }
            tempIgnoredLaunchCols.Add((ballCol, Time.time + durationSec));
        }

        private void UpdateTempLaunchCollisionRestores()
        {
            if (tempIgnoredLaunchCols.Count == 0) return;
            float now = Time.time;
            for (int i = tempIgnoredLaunchCols.Count - 1; i >= 0; i--)
            {
                var entry = tempIgnoredLaunchCols[i];
                if (entry.BallCol == null)
                {
                    tempIgnoredLaunchCols.RemoveAt(i);
                    continue;
                }
                if (now >= entry.RestoreAt)
                {
                    if (cachedSelfChassisColliders != null)
                    {
                        for (int j = 0; j < cachedSelfChassisColliders.Length; j++)
                        {
                            Collider sc = cachedSelfChassisColliders[j];
                            if (sc != null && sc.enabled && entry.BallCol.enabled)
                            {
                                Physics.IgnoreCollision(entry.BallCol, sc, false);
                            }
                        }
                    }
                    tempIgnoredLaunchCols.RemoveAt(i);
                }
            }
        }

        private Vector3 ComputeSafeFrontExitWorldPos(Vector3 rollerLocal, float lateralX, float exitY, float forwardOffsetZ, float ballRadius)
        {
            Vector3 origin = transform.TransformPoint(new Vector3(lateralX, exitY, rollerLocal.z - 0.025f));
            Vector3 dir = transform.forward;
            float totalDist = forwardOffsetZ + 0.025f;
            float safeDist = totalDist;

            RaycastHit[] hits = Physics.SphereCastAll(origin, ballRadius * 0.92f, dir, totalDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.attachedRigidbody == chassisRb || c.attachedRigidbody != null) continue;
                string n = c.gameObject.name;
                if (n == "WallCollider" || n.StartsWith("Wall_") || n.Contains("Perimeter") ||
                    (c.transform.parent != null && c.transform.parent.name.Contains("Wall")))
                {
                    safeDist = Mathf.Min(safeDist, Mathf.Max(0.01f, hits[i].distance - 0.015f));
                }
            }

            Vector3 exitPos = origin + dir * safeDist;
            float innerBound = ArenaInnerHalfExtent - ballRadius - 0.012f;
            exitPos.x = Mathf.Clamp(exitPos.x, -innerBound, innerBound);
            exitPos.z = Mathf.Clamp(exitPos.z, -innerBound, innerBound);
            exitPos.y = Mathf.Max(exitPos.y, ballRadius + 0.008f);
            return exitPos;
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
            bool toggleAimPressed;
            bool hasSeparateUp;
            bool scoopDownHeld;
            bool scoopUpHeld;
            bool scoopTogglePressed;
            bool outtakeHeld;
            bool outtakeTapped;
            bool fireHeld;
            bool holdIntake;
            bool rpmDownTapped;
            bool rpmUpTapped;
            int rpmDirHeld = 0;

            int rpmDeltaSteps = 0;
            if (ControlSource == RobotControlSource.RemoteInjected)
            {
                toggleAimPressed = remoteInput.ToggleAutoAimSeq != lastRemoteToggleAimSeq;
                if (toggleAimPressed) lastRemoteToggleAimSeq = remoteInput.ToggleAutoAimSeq;

                hasSeparateUp = remoteInput.HasSeparateScoopUp;
                scoopDownHeld = remoteInput.ScoopDownHeld;
                scoopUpHeld = remoteInput.ScoopUpHeld;
                scoopTogglePressed = remoteInput.ScoopToggleSeq != lastRemoteScoopToggleSeq;
                if (scoopTogglePressed) lastRemoteScoopToggleSeq = remoteInput.ScoopToggleSeq;

                outtakeHeld = remoteInput.OuttakeHeld;
                outtakeTapped = remoteInput.OuttakeTapSeq != lastRemoteOuttakeTapSeq;
                if (outtakeTapped) lastRemoteOuttakeTapSeq = remoteInput.OuttakeTapSeq;

                int downDelta = unchecked((byte)(remoteInput.RpmDownSeq - lastRemoteRpmDownSeq));
                if (downDelta > 0)
                {
                    lastRemoteRpmDownSeq = remoteInput.RpmDownSeq;
                    rpmDeltaSteps -= Mathf.Min(downDelta, 4);
                }
                int upDelta = unchecked((byte)(remoteInput.RpmUpSeq - lastRemoteRpmUpSeq));
                if (upDelta > 0)
                {
                    lastRemoteRpmUpSeq = remoteInput.RpmUpSeq;
                    rpmDeltaSteps += Mathf.Min(upDelta, 4);
                }
                rpmDownTapped = rpmDeltaSteps < 0;
                rpmUpTapped = rpmDeltaSteps > 0;

                fireHeld = remoteInput.FireHeld;
                holdIntake = remoteInput.IntakeHeld || intakeToggleOn;
                if (remoteInput.ManualTurretDir > 0.35f) rpmDirHeld = 1;
                else if (remoteInput.ManualTurretDir < -0.35f) rpmDirHeld = -1;
            }
            else
            {
                toggleAimPressed = BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ToggleAutoAim);
                hasSeparateUp = BioBuzzKeybinds.GetGamepadBind(BioBuzzKeybinds.ActionId.ScoopUp) != BioBuzzKeybinds.GamepadBind.None ||
                                BioBuzzKeybinds.GetKey(BioBuzzKeybinds.ActionId.ScoopUp) != Key.None;
                scoopDownHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.ScoopDown);
                scoopUpHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.ScoopUp);
                scoopTogglePressed = BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ScoopDown);
                outtakeHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Outtake);
                outtakeTapped = BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.Outtake);
                fireHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Fire, 0.10f);
                holdIntake = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Intake, 0.10f) || intakeToggleOn;
                rpmDownTapped = BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.RpmDown);
                rpmUpTapped = BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.RpmUp);
                bool downHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.RpmDown);
                bool upHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.RpmUp);
                if (upHeld && !downHeld) rpmDirHeld = 1;
                else if (downHeld && !upHeld) rpmDirHeld = -1;
            }

            // Real VespaGoBildaTeleOp D-Pad Left (-50 RPM) / Right (+50 RPM) with smooth hold-repeat
            if (rpmDownTapped != rpmUpTapped)
            {
                int steps = rpmDeltaSteps != 0 ? rpmDeltaSteps : (rpmUpTapped ? 1 : -1);
                AdjustTargetRpm(steps * shooterRpmStep);
                rpmHoldDir = steps > 0 ? 1 : -1;
                nextRpmRepeatTime = Time.unscaledTime + 0.36f;
            }
            else if (rpmDirHeld != 0)
            {
                if (rpmDirHeld != rpmHoldDir)
                {
                    rpmHoldDir = rpmDirHeld;
                    nextRpmRepeatTime = Time.unscaledTime + 0.36f;
                }
                else if (Time.unscaledTime >= nextRpmRepeatTime)
                {
                    AdjustTargetRpm(rpmDirHeld * shooterRpmStep);
                    nextRpmRepeatTime = Time.unscaledTime + 0.10f;
                }
            }
            else
            {
                rpmHoldDir = 0;
            }

            // Toggle Auto-Aim (rebindable PS5 + Keyboard; PS5 default: Cross)
            if (toggleAimPressed)
            {
                autoAimEnabled = !autoAimEnabled;
                if (LocalAudioEnabled) EnsureAudioManager()?.PlayToggle(autoAimEnabled);
                OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventToggle, (byte)(autoAimEnabled ? 1 : 0));
            }

            // Flower Scoop Down / Up (rebindable PS5 + Keyboard; PS5 defaults: D-Pad Down / Up).
            // If ScoopUp is unbound on both PS5 & Keyboard, ScoopDown acts as a convenient single-button toggle!
            bool prevScoopDeployed = scoopDeployed;
            if (hasSeparateUp)
            {
                if (scoopDownHeld) scoopDeployed = true;
                if (scoopUpHeld) scoopDeployed = false;
            }
            else if (scoopTogglePressed)
            {
                scoopDeployed = !scoopDeployed;
            }
            if (scoopDeployed != prevScoopDeployed)
            {
                if (LocalAudioEnabled) EnsureAudioManager()?.PlayScoopServo(scoopDeployed);
                OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventScoop, (byte)(scoopDeployed ? 1 : 0));
            }

            // Outtake / Spit reverse rollers (PS5 default: L1):
            //   - Gen-1 / Ri3D (VespaGoBildaTeleOp.java): L1 has highest priority, overrides Fire
            //   - Gen-2 (VespaIIMatchTeleOpBase.java L118): eject = L1 && !R2 (does not interrupt active Fire)
            bool allowOuttake = (outtakeHeld || outtakeTapped) &&
                !(robotVariant == VespaRobotVariant.VespaGen2Tornado && fireHeld);
            if (allowOuttake)
            {
                fireFeedStarted = false;
                currentIntakePower = -0.80f;
                IsOuttakeActive = true;
                IsIntakeActive = false;
                IsFullAutoReverseActive = false;
                if (jammedIntakeNectar != null)
                {
                    EjectJammedNectar(outtakeSpeed);
                    nextOuttakeTime = Time.time + outtakeCooldown;
                }
                else if (pollenHopper.Count > 0 && Time.time >= nextOuttakeTime)
                {
                    EjectPollenFront(outtakeSpeed, gentleAutoReject: false);
                    nextOuttakeTime = Time.time + outtakeCooldown;
                }
                return;
            }

            // Exact Team 19705 firing & intake priority:
            //   1. Fire (R2) -> blocked if Auto-Aim target is in Gen-1 front +-30 deg (60 deg) dead zone;
            //      Gen-2 TORNADO opens Block+PTO immediately for fireFeedDelaySeconds (0.15 s) per VespaIIFireSequence,
            //      verifies flywheel RPM ready, then latches fireFeedStarted and feeds burst smoothly.
            //   2. Confirmed Full (disF & disB continuous >= 0.50 s):
            //      - L2 held     -> intake STOP (0.0), blocking further ball pickup
            //      - L2 released -> Gen-1/Ri3D slow REVERSE (-0.30) auto-ejects jammed 5th; Gen-2 shared PTO motor stops cleanly (L1 ejects)
            //   3. Not Full -> L2 held runs normal intake (+0.80); released stays idle
            IsOuttakeActive = false;
            bool deadZoneBlocked = autoAimEnabled && isTargetInTurretDeadZone;
            bool gateDelayComplete = true;
            if (fireHeld && !deadZoneBlocked && fireFeedDelaySeconds > 0.001f && !fireFeedStarted)
            {
                if (fireGateOpenStartTime < 0f) fireGateOpenStartTime = Time.time;
                fireGateHoldUntil = Time.time + 0.14f;
                gateDelayComplete = (Time.time - fireGateOpenStartTime) >= fireFeedDelaySeconds;
            }
            else if (!fireHeld || deadZoneBlocked)
            {
                fireGateOpenStartTime = -1f;
            }

            bool canFeedFire = fireHeld && !deadZoneBlocked && (fireFeedStarted || (gateDelayComplete && IsShooterRpmReady));

            if (canFeedFire)
            {
                fireFeedStarted = true;
                fireGateHoldUntil = Time.time + 0.14f;
                currentIntakePower = 0.85f;
                IsIntakeActive = true;
                IsFullAutoReverseActive = false;

                if (pollenHopper.Count > 0 && Time.time >= nextFireTime)
                {
                    FireOnePollen();
                    nextFireTime = Time.time + fireCooldown;
                }
            }
            else
            {
                if (!fireHeld)
                {
                    fireFeedStarted = false;
                    fireGateOpenStartTime = -1f;
                }
                else if (deadZoneBlocked && Time.time >= nextDeadZoneAlertTime)
                {
                    nextDeadZoneAlertTime = Time.time + 0.45f;
                    if (LocalAudioEnabled) EnsureAudioManager()?.PlayUiBack();
                }

                if (fireHeld && !deadZoneBlocked)
                {
                    currentIntakePower = 0f;
                    IsIntakeActive = false;
                    IsFullAutoReverseActive = false;
                }
                else if (confirmedBallsFull)
                {
                    if (holdIntake || !fullAutoReverseOnRelease)
                    {
                        currentIntakePower = 0f;
                        IsIntakeActive = false;
                        IsFullAutoReverseActive = false;
                    }
                    else
                    {
                        currentIntakePower = fullIntakeReversePower;
                        IsIntakeActive = false;
                        IsFullAutoReverseActive = true;
                        if (jammedIntakeNectar != null)
                        {
                            EjectJammedNectar(1.65f);
                        }
                        else if (pollenHopper.Count > legalPollenLimit && Time.time >= nextFullAutoRejectTime)
                        {
                            EjectPollenFront(1.55f, gentleAutoReject: true);
                            nextFullAutoRejectTime = Time.time + fullAutoRejectCooldown;
                        }
                    }
                }
                else if (holdIntake)
                {
                    currentIntakePower = 0.80f;
                    IsIntakeActive = true;
                    IsFullAutoReverseActive = false;
                    if (jammedIntakeNectar != null && Time.time >= nextJamAlertTime)
                    {
                        nextJamAlertTime = Time.time + 0.55f;
                        if (LocalAudioEnabled) EnsureAudioManager()?.PlayUiBack();
                    }
                }
                else
                {
                    currentIntakePower = 0f;
                    IsIntakeActive = false;
                    IsFullAutoReverseActive = false;
                }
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
            if (intakeRollerTransform != null) return intakeRollerTransform.localPosition;
            if (robotVariant == VespaRobotVariant.VespaGen2Tornado) return Gen2DefaultRollerLocalPos;
            if (robotVariant == VespaRobotVariant.VespaRi3D) return Ri3DDefaultRollerLocalPos;
            return Gen1DefaultRollerLocalPos;
        }

        private void RunContactOnlyRollerIntake()
        {
            // Gen-2 TORNADO: if a 91 mm Nectar is wedged right in the front intake mouth,
            // it physically blocks any Pollen from passing beneath the roller until cleared with Outtake (L1)!
            if (jammedIntakeNectar != null) return;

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
                    nextIntakeTime = Time.time + (HeldCount >= legalPollenLimit ? overloadIntakeCooldown : intakeCooldown);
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
                    if (nectarJamsInIntake)
                    {
                        // VESPA Gen-2 TORNADO: narrow 88 mm ball path & 68 mm front roller clearance cannot accept
                        // 91.4 mm Nectar — it physically wedges in the front intake roller until reversed out (L1)!
                        JamNectarInIntake(ball, localPos);
                        return;
                    }

                    // VESPA Gen-1: contact-only entry into upper Nectar chute (大球通道), automatically ejected above intake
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

        private void RunContactOnlyRollerReverse(float powerScale)
        {
            Vector3 rollerLocal = GetRollerAxleLocalPos();
            Vector3 rollerWorldCenter = transform.TransformPoint(rollerLocal);
            float scaledAccel = rollerPullForceAccel * 1.1f * Mathf.Clamp(powerScale, 0.2f, 1.0f);
            float scaledSpin = 24f * Mathf.Clamp(powerScale, 0.25f, 1.0f);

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
                    if (IsBlockedByStaticObstacle(rollerWorldCenter, ball)) continue;
                    Vector3 pushDir = transform.forward;
                    ball.AddForce(pushDir * scaledAccel, ForceMode.Acceleration);
                    ball.angularVelocity = Vector3.Lerp(ball.angularVelocity, transform.right * scaledSpin, 14f * Time.fixedDeltaTime);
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
            // +X rotation: bottom sweeps backward into robot; stalls visibly when a Nectar is wedged in Gen-2 intake!
            float jamFactor = (jammedIntakeNectar != null && currentIntakePower > 0.05f) ? 0.22f : 1.0f;
            float targetSpin = (currentIntakePower / 0.80f) * rollerSpinSpeedDeg * jamFactor;

            currentRollerSpinDegPerSec = Mathf.MoveTowards(currentRollerSpinDegPerSec, targetSpin, 3200f * Time.deltaTime);
            if (Mathf.Abs(currentRollerSpinDegPerSec) > 0.5f)
            {
                float d = currentRollerSpinDegPerSec * Time.deltaTime;
                if (intakeRollerTransform != null) intakeRollerTransform.Rotate(Vector3.right, d, Space.Self);
                // Gen-1 sorter rollers
                if (rollerSorterTop != null) rollerSorterTop.Rotate(Vector3.right, -d * 0.5f, Space.Self);
                if (rollerLowerEntry != null) rollerLowerEntry.Rotate(Vector3.right, d, Space.Self);

                // Ball path rollers follow intake during feed/outtake; when confirmed-full auto-reversing front intake,
                // keep main path gently holding forward (mirrors VespaGoBildaTeleOp path idle!)
                float pathScale = IsFullAutoReverseActive ? -0.55f : 1.0f;
                float pd = d * pathScale;
                if (pathRollerMidLower != null) pathRollerMidLower.Rotate(Vector3.right, pd, Space.Self);
                if (pathRollerMidUpper != null) pathRollerMidUpper.Rotate(Vector3.right, -pd * 1.6f, Space.Self);
                if (pathRollerRearLower != null) pathRollerRearLower.Rotate(Vector3.right, pd, Space.Self);
                if (pathRollerFeedFront != null) pathRollerFeedFront.Rotate(Vector3.right, pd * 1.5f, Space.Self);
                if (pathRollerFeedRear != null) pathRollerFeedRear.Rotate(Vector3.right, -pd * 1.5f, Space.Self);

                // Gen-2 TORNADO 5-axle narrow ball path rollers
                if (pathRollerGen2Entry != null) pathRollerGen2Entry.Rotate(Vector3.right, pd, Space.Self);
                if (pathRollerGen2LowMid != null) pathRollerGen2LowMid.Rotate(Vector3.right, pd, Space.Self);
                if (pathRollerGen2HighMid != null) pathRollerGen2HighMid.Rotate(Vector3.right, -pd * 1.15f, Space.Self);
                if (pathRollerGen2RearLow != null) pathRollerGen2RearLow.Rotate(Vector3.right, pd * 1.25f, Space.Self);
                if (pathRollerGen2RearHigh != null) pathRollerGen2RearHigh.Rotate(Vector3.right, -pd * 1.25f, Space.Self);

                // Ri3D 4-axle custom-cast silicone / soft brush ball path rollers
                if (pathRollerRi3DMidFront != null) pathRollerRi3DMidFront.Rotate(Vector3.right, pd, Space.Self);
                if (pathRollerRi3DMidRear != null) pathRollerRi3DMidRear.Rotate(Vector3.right, pd * 1.10f, Space.Self);
                if (pathRollerRi3DFeedTop != null) pathRollerRi3DFeedTop.Rotate(Vector3.right, pd * 1.20f, Space.Self);
            }
        }

        private void UpdateHoodVisuals()
        {
            if (!hasAdjustableHood) return;
            float pitchDelta = Mathf.Max(0f, hoodMaxElevationDeg - currentHoodElevationDeg);
            if (hoodDeflectorTransform != null)
            {
                hoodDeflectorTransform.localRotation = Quaternion.Euler(pitchDelta, 0f, 0f);
            }
            if (hoodServoCamTransform != null)
            {
                hoodServoCamTransform.localRotation = Quaternion.Euler(pitchDelta * 1.75f, 0f, 0f);
            }
        }

        private void UpdateFlywheelsAndBlockGate(bool isFiring)
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            // Real VESPA dual/triple-flywheel PIDF spool-up & recovery (default 4200 RPM, +-50 manual).
            bool matchActive = FlywheelsArmed || !InputLocked || ControlSource == RobotControlSource.NetworkReplica;
            if (ControlSource != RobotControlSource.NetworkReplica)
            {
                float goalRpm = matchActive ? targetShooterRpm : 0f;
                float rate = goalRpm >= currentShooterRpm ? flywheelSpinupRateRpmPerSec : flywheelSpinupRateRpmPerSec * 0.65f;
                currentShooterRpm = Mathf.MoveTowards(currentShooterRpm, goalRpm, rate * dt);
            }

            float activeRpm = ControlSource == RobotControlSource.NetworkReplica
                ? (matchActive ? replicaTargetRpm : 0f)
                : currentShooterRpm;

            float rpmScale = activeRpm / Mathf.Max(1f, shooterDefaultRpm);
            float targetFlyDegPerSec = !matchActive ? 0f : Mathf.Max(420f, 2400f * rpmScale * (isFiring ? 1.15f : 1.0f));
            float rampRate = targetFlyDegPerSec > currentFlywheelDegPerSec ? 4800f : 2200f;
            currentFlywheelDegPerSec = Mathf.MoveTowards(currentFlywheelDegPerSec, targetFlyDegPerSec, rampRate * dt);

            if (currentFlywheelDegPerSec > 1f)
            {
                float dFly = currentFlywheelDegPerSec * dt;
                // Gen-1 dual counter-rotating flywheels
                if (flywheelLeftTransform != null) flywheelLeftTransform.Rotate(Vector3.forward, dFly, Space.Self);
                if (flywheelRightTransform != null) flywheelRightTransform.Rotate(Vector3.forward, -dFly, Space.Self);
                // Gen-2 TORNADO 3x 120-deg symmetric triangular flywheels (all inner rims push Pollen UP!)
                if (flywheelTornadoBack != null) flywheelTornadoBack.Rotate(TornadoAxisBack, dFly, Space.Self);
                if (flywheelTornadoFrontRight != null) flywheelTornadoFrontRight.Rotate(TornadoAxisFrontRight, dFly, Space.Self);
                if (flywheelTornadoFrontLeft != null) flywheelTornadoFrontLeft.Rotate(TornadoAxisFrontLeft, dFly, Space.Self);
                // Ri3D independent dual-flywheel shooter (lower 78mm wheel + upper 42mm counter-rotating pinch wheel)
                if (flywheelRi3DLower != null) flywheelRi3DLower.Rotate(Vector3.right, -dFly, Space.Self);
                if (flywheelRi3DUpper != null) flywheelRi3DUpper.Rotate(Vector3.right, dFly * 1.45f, Space.Self);
            }

            // Turret Drive Gear (Gen-1: 84T:84T = -1.0; Gen-2: 84T:110T = -0.764 + 40T brass servo gear)
            if (turretDriveGearTransform != null)
            {
                turretDriveGearTransform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg * turretDriveGearRatio, 0f);
            }
            if (turretServoGearTransform != null)
            {
                turretServoGearTransform.localRotation = Quaternion.Euler(0f, -currentTurretYawDeg * turretDriveGearRatio * 0.5f, 0f);
            }

            // Shooter Block Gate (Gen-1 rack & pinion)
            float targetGate = (matchActive && isFiring) ? 1f : 0f;
            currentGateOpen01 = Mathf.MoveTowards(currentGateOpen01, targetGate, 9.5f * dt);
            if (blockGateRackTransform != null)
            {
                blockGateRackTransform.localPosition = blockGateRackClosedPos + new Vector3(-0.036f * currentGateOpen01, 0f, 0f);
            }
            if (blockGateGearTransform != null)
            {
                blockGateGearTransform.localRotation = blockGateGearClosedRot * Quaternion.Euler(0f, 130f * currentGateOpen01, 0f);
            }
        }

        private void UpdateTurretTracking()
        {
            Vector3 muzzlePos = launchMuzzle != null
                ? launchMuzzle.position
                : (turret360Transform != null ? turret360Transform.position + Vector3.up * 0.125f : transform.position + Vector3.up * 0.36f);

            // Ri3D 72-hour wooden robot: zip-tied fixed forward 60 deg dual-flywheel shooter (aim with Mecanum chassis!)
            if (isFixedForwardShooter)
            {
                currentTurretYawDeg = 0f;
                currentHoodElevationDeg = fixedHoodElevationDeg;
                isTargetInTurretDeadZone = false;
                isChassisAimedAtTarget = false;

                Transform fixedCell = GetActiveUpwardHiveCell();
                if (fixedCell != null)
                {
                    float mouthSign = fixedCell.localPosition.z >= 0f ? 1f : -1f;
                    Vector3 aimPt = fixedCell.TransformPoint(new Vector3(0f, -0.01f, mouthSign * 0.04f));
                    Vector3 flat = new Vector3(aimPt.x - muzzlePos.x, 0f, aimPt.z - muzzlePos.z);
                    currentTargetHorizDist = flat.magnitude;
                    if (currentTargetHorizDist > 0.05f)
                    {
                        Vector3 localDir = transform.InverseTransformDirection(flat / currentTargetHorizDist);
                        float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                        isChassisAimedAtTarget = Mathf.Abs(rawYaw) <= 14f;
                    }
                }

                lastSolvedLaunchVel = ComputeRealLaunchVelocity(muzzlePos);
                return;
            }

            if (turret360Transform == null) return;
            isChassisAimedAtTarget = false;
            float desiredAngle = hasFrontTurretDeadZone
                ? Mathf.Clamp(currentTurretYawDeg, turretMinAngleDeg, turretMaxAngleDeg)
                : (useSignedMultiTurnTurret
                    ? Mathf.Clamp(currentTurretYawDeg, -signedTurretLimitDeg, signedTurretLimitDeg)
                    : currentTurretYawDeg);
            isTargetInTurretDeadZone = false;

            Transform activeCell = GetActiveUpwardHiveCell();
            if (activeCell != null)
            {
                float mouthDirSign = activeCell.localPosition.z >= 0f ? 1f : -1f;
                Vector3 aimPoint = activeCell.TransformPoint(new Vector3(0f, -0.01f, mouthDirSign * 0.04f));
                Vector3 flatDelta = new Vector3(aimPoint.x - muzzlePos.x, 0f, aimPoint.z - muzzlePos.z);
                currentTargetHorizDist = flatDelta.magnitude;

                if (autoAimEnabled && currentTargetHorizDist > 0.05f)
                {
                    Vector3 localDir = transform.InverseTransformDirection(flatDelta / currentTargetHorizDist);
                    float rawYawSigned = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg; // [-180, +180]
                    float rawYaw360 = Mathf.Repeat(rawYawSigned, 360f);

                    if (hasFrontTurretDeadZone)
                    {
                        // Gen-1 goBILDA 300-deg position servo: [30 .. 330 deg], front +-30 deg (60 deg) unreachable!
                        if (rawYaw360 < turretMinAngleDeg || rawYaw360 > turretMaxAngleDeg)
                        {
                            isTargetInTurretDeadZone = true;
                            desiredAngle = Mathf.Clamp(currentTurretYawDeg, turretMinAngleDeg, turretMaxAngleDeg);
                        }
                        else
                        {
                            desiredAngle = rawYaw360;
                        }
                    }
                    else if (useSignedMultiTurnTurret)
                    {
                        // Real VESPA Gen-2 +-260 deg continuous turret (VespaIIAutoAimModel.nearestLegal):
                        // Zero dead zone; picks the nearest equivalent angle within [-260, +260] to avoid unwinding!
                        desiredAngle = SolveNearestLegalSignedTurret(rawYawSigned, currentTurretYawDeg, signedTurretLimitDeg);
                    }
                    else
                    {
                        desiredAngle = rawYaw360;
                    }

                    // Real VESPA Gen-2 8-anchor distance-to-RPM curve (VespaIIAutoAimModel.java) + manual D-Pad trim!
                    if (useDistanceRpmLut)
                    {
                        float distInches = currentTargetHorizDist / 0.0254f;
                        float lutRpm = LookupVespa2AutoAimRpm(distInches);
                        targetShooterRpm = Mathf.Clamp(Mathf.Round((lutRpm + manualRpmTrimOffset) / 10f) * 10f, shooterMinRpm, shooterMaxRpm);
                    }

                    // Gen-2 TORNADO adjustable deflector hood (48..78 deg) solves exact launch pitch for live RPM!
                    if (hasAdjustableHood)
                    {
                        float exitSpeed = (Mathf.Max(shooterMinRpm, targetShooterRpm) / Mathf.Max(1f, shooterDefaultRpm)) * exitSpeedAt4200Rpm;
                        float dy = aimPoint.y - muzzlePos.y;
                        targetHoodElevationDeg = SolveHoodElevationForFixedSpeed(currentTargetHorizDist, dy, exitSpeed);
                    }
                }
            }

            float maxStep = turretMaxYawSpeedDeg * Time.deltaTime;
            if (hasFrontTurretDeadZone)
            {
                currentTurretYawDeg = Mathf.Clamp(
                    Mathf.MoveTowards(currentTurretYawDeg, desiredAngle, maxStep),
                    turretMinAngleDeg,
                    turretMaxAngleDeg);
            }
            else if (useSignedMultiTurnTurret)
            {
                currentTurretYawDeg = Mathf.Clamp(
                    Mathf.MoveTowards(currentTurretYawDeg, desiredAngle, maxStep),
                    -signedTurretLimitDeg,
                    signedTurretLimitDeg);
            }
            else
            {
                float delta = Mathf.DeltaAngle(currentTurretYawDeg, desiredAngle);
                currentTurretYawDeg = Mathf.Repeat(currentTurretYawDeg + Mathf.Clamp(delta, -maxStep, maxStep), 360f);
            }
            turret360Transform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg, 0f);

            if (hasAdjustableHood)
            {
                currentHoodElevationDeg = Mathf.MoveTowards(currentHoodElevationDeg, targetHoodElevationDeg, hoodSlewDegPerSec * Time.deltaTime);
                UpdateHoodVisuals();
            }
            else
            {
                currentHoodElevationDeg = fixedHoodElevationDeg;
            }

            lastSolvedLaunchVel = ComputeRealLaunchVelocity(muzzlePos);
        }

        // Exact 8-anchor Team 19705 VespaIIAutoAimModel.java distance (inches) -> motor RPM lookup
        private static readonly Vector2[] Vespa2RpmLut =
        {
            new Vector2(45.8904f, 4210f),
            new Vector2(54.3896f, 4220f),
            new Vector2(55.4033f, 4330f),
            new Vector2(59.3271f, 4240f),
            new Vector2(63.2201f, 4260f),
            new Vector2(68.6876f, 4290f),
            new Vector2(76.4694f, 4500f),
            new Vector2(87.5575f, 4540f)
        };

        public static float LookupVespa2AutoAimRpm(float distanceInches)
        {
            float d = Mathf.Clamp(distanceInches, 25f, 105f);
            // Smooth close-range ramp inside 45.89" so near shots keep a low, controlled arc without hitting the 78-deg hood stop.
            if (d < Vespa2RpmLut[0].x)
            {
                float nearT = (d - 25f) / Mathf.Max(0.0001f, Vespa2RpmLut[0].x - 25f);
                return Mathf.Lerp(4000f, Vespa2RpmLut[0].y, nearT);
            }
            int i = 0;
            while (i < Vespa2RpmLut.Length - 2 && d > Vespa2RpmLut[i + 1].x) i++;
            Vector2 a = Vespa2RpmLut[i];
            Vector2 b = Vespa2RpmLut[i + 1];
            float t = (d - a.x) / Mathf.Max(0.0001f, b.x - a.x);
            return Mathf.Clamp(a.y + t * (b.y - a.y), 4000f, 5000f);
        }

        public static float SolveNearestLegalSignedTurret(float relativeSignedDeg, float previousDeg, float limitDeg)
        {
            float angle = Mathf.DeltaAngle(0f, relativeSignedDeg);
            float best = Mathf.Clamp(previousDeg, -limitDeg, limitDeg);
            float bestCost = float.PositiveInfinity;
            for (int k = -1; k <= 1; k++)
            {
                float cand = angle + 360f * k;
                if (Mathf.Abs(cand) <= limitDeg)
                {
                    float cost = Mathf.Abs(cand - previousDeg);
                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        best = cand;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// Solves the exact physical hood angle in [hoodMinElevationDeg, hoodMaxElevationDeg]
        /// for VESPA Gen-2 TORNADO's fixed-RPM 3-flywheel exit speed, accounting for Pollen
        /// linear air drag (k = 0.25) so the descending arc drops cleanly into the raised Hive Cell.
        /// Clamps naturally to physical hood stops if out of range (zero magic speed cheating!).
        /// </summary>
        public float SolveHoodElevationForFixedSpeed(float targetHorizDist, float targetDeltaY, float exitSpeed)
        {
            float dragK = 0.25f;
            if (pollenHopper.Count > 0 && pollenHopper[0].Ball != null)
            {
                dragK = Mathf.Max(0f, pollenHopper[0].Ball.linearDamping);
            }

            float minDeg = hoodMinElevationDeg;
            float maxDeg = hoodMaxElevationDeg;

            // 1. Sample across [minDeg, maxDeg] to find the true physical maximum-range angle
            //    for the current RPM (because shooting UP to dy = +1.03 m with air drag peaks around
            //    52..58 deg, NOT at 48 deg when RPM is moderate!).
            const int coarseSteps = 15;
            float bestPeakDeg = maxDeg;
            float maxRange = -1f;
            for (int i = 0; i <= coarseSteps; i++)
            {
                float d = Mathf.Lerp(minDeg, maxDeg, i / (float)coarseSteps);
                float r = SimulateDescendingRange(d, exitSpeed, targetDeltaY, dragK);
                if (r > maxRange)
                {
                    maxRange = r;
                    bestPeakDeg = d;
                }
            }

            // Refine peak angle locally +-2 deg so max-range clamp is smooth
            float refineLo = Mathf.Max(minDeg, bestPeakDeg - 2f);
            float refineHi = Mathf.Min(maxDeg, bestPeakDeg + 2f);
            for (int i = 0; i <= 8; i++)
            {
                float d = Mathf.Lerp(refineLo, refineHi, i / 8f);
                float r = SimulateDescendingRange(d, exitSpeed, targetDeltaY, dragK);
                if (r > maxRange)
                {
                    maxRange = r;
                    bestPeakDeg = d;
                }
            }

            if (maxRange <= 0f) return maxDeg;
            if (targetHorizDist >= maxRange) return bestPeakDeg;

            float rangeAtMaxDeg = SimulateDescendingRange(maxDeg, exitSpeed, targetDeltaY, dragK);
            if (rangeAtMaxDeg > 0f && targetHorizDist <= rangeAtMaxDeg) return maxDeg;

            // 2. On the high-arc descending branch [bestPeakDeg, maxDeg], horizontal range is
            //    STRICTLY monotonically decreasing with elevation -> exact 14-step binary search!
            float lo = bestPeakDeg;
            float hi = maxDeg;
            for (int iter = 0; iter < 14; iter++)
            {
                float mid = 0.5f * (lo + hi);
                float rMid = SimulateDescendingRange(mid, exitSpeed, targetDeltaY, dragK);
                if (rMid < 0f || rMid < targetHorizDist)
                {
                    hi = mid; // landed short -> flatten hood toward bestPeakDeg for more range
                }
                else
                {
                    lo = mid; // overshot -> steepen hood toward maxDeg to shorten range
                }
            }
            return Mathf.Clamp(0.5f * (lo + hi), minDeg, maxDeg);
        }

        private static float SimulateDescendingRange(float elevDeg, float v0, float deltaY, float dragK)
        {
            float rad = elevDeg * Mathf.Deg2Rad;
            float vx = v0 * Mathf.Cos(rad);
            float vy = v0 * Mathf.Sin(rad);
            float x = 0f;
            float y = 0f;
            // Match Unity 6 PhysX semi-implicit linear damping integration step-for-step
            float dt = Time.fixedDeltaTime > 0.001f ? Time.fixedDeltaTime : 0.02f;
            float damp = Mathf.Clamp01(1f - dragK * dt);
            const float g = 9.81f;

            for (int step = 0; step < 180; step++)
            {
                float py = y;
                float px = x;
                vx *= damp;
                vy = (vy - g * dt) * damp;
                x += vx * dt;
                y += vy * dt;
                if (vy < 0f && py >= deltaY && y < deltaY)
                {
                    float frac = (py - deltaY) / Mathf.Max(1e-5f, py - y);
                    return Mathf.Lerp(px, x, frac);
                }
                if (vy < 0f && y < deltaY - 0.1f) break;
            }
            return -1f;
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

        /// <summary>
        /// Computes the true physical launch velocity:
        /// - Direction uses the ACTUAL live turret yaw + hood elevation (fixed 73 deg on Gen-1,
        ///   live Axon-driven 48..78 deg hood on Gen-2 TORNADO).
        /// - Magnitude scales linearly with actual flywheel RPM.
        /// - Adds real horizontal chassis momentum (translation + turret offset rotational whip).
        /// </summary>
        public Vector3 ComputeRealLaunchVelocity(Vector3 muzzlePos)
        {
            float rpm = Mathf.Max(shooterMinRpm, currentShooterRpm);
            float exitSpeed = (rpm / Mathf.Max(1f, shooterDefaultRpm)) * exitSpeedAt4200Rpm;

            float worldYawDeg = transform.eulerAngles.y + currentTurretYawDeg;
            float elevDeg = hasAdjustableHood ? currentHoodElevationDeg : fixedHoodElevationDeg;
            float elevRad = elevDeg * Mathf.Deg2Rad;
            float yawRad = worldYawDeg * Mathf.Deg2Rad;

            float cosElev = Mathf.Cos(elevRad);
            float sinElev = Mathf.Sin(elevRad);
            Vector3 muzzleRelVel = new Vector3(
                Mathf.Sin(yawRad) * cosElev,
                sinElev,
                Mathf.Cos(yawRad) * cosElev) * exitSpeed;

            if (inheritChassisVelocity && chassisRb != null)
            {
                Vector3 chassisPointVel = chassisRb.GetPointVelocity(muzzlePos);
                muzzleRelVel.x += chassisPointVel.x;
                muzzleRelVel.z += chassisPointVel.z;
            }

            return muzzleRelVel;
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
                    Mathf.Clamp(rawLocal.z, throatCaptureMinZ, throatCaptureMaxZ));
            }

            ballRb.transform.position = transform.TransformPoint(startLocal);
            pollenHopper.Add(new HeldPollenState
            {
                Ball = ballRb,
                LocalPos = startLocal
            });

            if (!snapToSlot)
            {
                if (LocalAudioEnabled) EnsureAudioManager()?.PlayPollenPickup(pollenHopper.Count);
                OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventPickup, (byte)pollenHopper.Count);
            }
        }

        // Exact 6 non-overlapping 71.12 mm Pollen positions solved directly from VESPA.glb YZ CAD mesh slice:
        //   0..3 = 4 legal slots inside main 74 mm ball path (后球路侧板 Z=[-210,+30] mm, Rack block gate -> disF Z=-24 mm)
        //   4..5 = 2 physical jam/overload slots in front 100 mm sorter/intake throat (分球区 + 前喉, only reachable
        //          if a ball wedges in before the 0.54 s full-confirmation protection stops/reverses the front intake)
        private static readonly Vector3[] CadChannelSlots =
        {
            new Vector3(0f, 0.132f, -0.148f), // #1: Directly underneath closed Rack (28T) block gate (disB)
            new Vector3(0f, 0.064f, -0.124f), // #2: Lower rear elevator U-turn
            new Vector3(0f, 0.078f, -0.052f), // #3: Mid lower chute under path drive roller
            new Vector3(0f, 0.122f,  0.008f), // #4: At front distance sensor disF (Z=-24 mm, 4/4 legal full)
            new Vector3(0f, 0.094f,  0.076f), // #5: Jammed overload 5/4 between 114 mm sorter wheel & 67 mm lower roller
            new Vector3(0f, 0.046f,  0.130f), // #6: Extreme jam 6/4 behind front intake roller (zero roller overlap)
        };

        private static readonly Vector3[] Gen2CadChannelSlots =
        {
            new Vector3(0f, 0.148f, -0.075f), // #1: Rear upper feed right underneath 3-flywheel Tornado bore
            new Vector3(0f, 0.102f, -0.045f), // #2: Rear lower elevator under PathRoller_RearLow
            new Vector3(0f, 0.095f,  0.028f), // #3: Mid narrow carbon channel under PathRoller_HighMid
            new Vector3(0f, 0.082f,  0.102f), // #4: Front entry channel at PathRoller_LowMid (4/4 legal full)
            new Vector3(0f, 0.068f,  0.162f), // #5: Jammed overload 5/4 behind front roller
            new Vector3(0f, 0.048f,  0.205f), // #6: Extreme jam 6/4 at front intake mouth
        };

        private static readonly Vector3[] Ri3DCadChannelSlots =
        {
            new Vector3(0f, 0.205f,  0.040f), // #1: Top feed right below wooden shooter entry
            new Vector3(0f, 0.155f,  0.072f), // #2: Upper wooden chute under PathRoller_FeedTop
            new Vector3(0f, 0.105f,  0.105f), // #3: Mid wooden chute under PathRoller_MidRear
            new Vector3(0f, 0.068f,  0.155f), // #4: Lower entry ramp under PathRoller_MidFront (4/4 legal full)
            new Vector3(0f, 0.056f,  0.195f), // #5: Jammed overload 5/4 behind front silicone roller
            new Vector3(0f, 0.046f,  0.225f), // #6: Extreme jam 6/4 at front intake mouth
        };

        private Vector3 GetPollenHopperSlotLocal(int index)
        {
            Vector3[] slots = robotVariant == VespaRobotVariant.VespaGen2Tornado
                ? Gen2CadChannelSlots
                : (robotVariant == VespaRobotVariant.VespaRi3D ? Ri3DCadChannelSlots : CadChannelSlots);
            int clamped = Mathf.Clamp(index, 0, slots.Length - 1);
            return slots[clamped];
        }

        private bool IsInUpperNectarChannel(Rigidbody ball)
        {
            if (jammedIntakeNectar == ball) return true;
            for (int i = 0; i < upperChannelNectars.Count; i++)
            {
                if (upperChannelNectars[i].Ball == ball) return true;
            }
            return false;
        }

        private void JamNectarInIntake(Rigidbody ballRb, Vector3 entryLocalPos)
        {
            if (ballRb == null || jammedIntakeNectar != null) return;
            SetBallCapturedState(ballRb);
            Vector3 roller = GetRollerAxleLocalPos();
            jammedIntakeNectar = ballRb;
            jammedNectarLocalPos = new Vector3(
                Mathf.Clamp(entryLocalPos.x, -0.095f, 0.095f),
                0.048f,
                roller.z + 0.015f);
            jammedNectarSlipProgress = 0f;
            hasPrevMouthWorldVel = false;
            ballRb.transform.position = transform.TransformPoint(jammedNectarLocalPos);
            nextJamAlertTime = Time.time + 0.40f;
            if (LocalAudioEnabled) EnsureAudioManager()?.PlayUiBack();
        }

        /// <summary>
        /// Real physical release for a 91 mm Nectar wedged at the front intake roller:
        /// - While Intake (L2) is held, the spinning silicone star fingers keep pinching the Nectar inward.
        /// - When Intake is released, backing up, hard braking, lateral shaking, or whip-turning overcomes
        ///   static pinch friction and lets the Nectar slip / fling loose onto the floor naturally!
        /// </summary>
        private void UpdateJammedNectarShakeOffPhysics()
        {
            if (jammedIntakeNectar == null)
            {
                hasPrevMouthWorldVel = false;
                jammedNectarSlipProgress = 0f;
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (dt <= 1e-4f) return;

            Vector3 mouthWorld = transform.TransformPoint(jammedNectarLocalPos);
            Vector3 mouthVelWorld = chassisRb != null ? chassisRb.GetPointVelocity(mouthWorld) : Vector3.zero;
            Vector3 mouthVelLocal = transform.InverseTransformDirection(mouthVelWorld);
            Vector3 mouthAccelLocal = Vector3.zero;
            Vector3 prevVelWorldSnapshot = prevMouthWorldVel;
            if (hasPrevMouthWorldVel)
            {
                mouthAccelLocal = transform.InverseTransformDirection((mouthVelWorld - prevMouthWorldVel) / dt);
            }
            prevMouthWorldVel = mouthVelWorld;
            hasPrevMouthWorldVel = true;

            // Active inward roller grip keeps the Nectar pinched while L2 is held
            if (IsIntakeActive || IsOuttakeActive)
            {
                jammedNectarSlipProgress = Mathf.MoveTowards(jammedNectarSlipProgress, 0f, 3.5f * dt);
                return;
            }

            float yawRateAbs = chassisRb != null ? Mathf.Abs(chassisRb.angularVelocity.y) : 0f;
            float slipRate = 0f;

            // 1. Reversing pulls the chassis backward away from the ball sitting at the front mouth
            if (mouthVelLocal.z < -0.22f)
            {
                slipRate += Mathf.Clamp01((-mouthVelLocal.z - 0.22f) / 0.85f) * 8.5f;
            }

            // 2. Hard braking / backward jerk throws the Nectar forward out of the open front mouth
            if (mouthAccelLocal.z < -2.2f)
            {
                slipRate += Mathf.Clamp01((-mouthAccelLocal.z - 2.2f) / 5.5f) * 10.0f;
            }

            // 3. Whip-turning (spinning) or lateral strafe-shake flings the Nectar free via centrifugal/lateral inertia
            if (yawRateAbs > 1.75f)
            {
                slipRate += Mathf.Clamp01((yawRateAbs - 1.75f) / 2.8f) * 8.5f;
            }
            float lateralAccel = Mathf.Abs(mouthAccelLocal.x);
            if (lateralAccel > 3.2f)
            {
                slipRate += Mathf.Clamp01((lateralAccel - 3.2f) / 6.0f) * 7.5f;
            }
            float lateralSpeed = Mathf.Abs(mouthVelLocal.x);
            if (lateralSpeed > 0.75f)
            {
                slipRate += Mathf.Clamp01((lateralSpeed - 0.75f) / 0.90f) * 4.5f;
            }

            if (slipRate > 0f)
            {
                jammedNectarSlipProgress += slipRate * dt;
                if (jammedNectarSlipProgress >= 1f)
                {
                    ReleaseJammedNectarByInertia(prevVelWorldSnapshot, mouthVelWorld, mouthVelLocal);
                }
            }
            else
            {
                // Light static settle when parked completely still
                jammedNectarSlipProgress = Mathf.MoveTowards(jammedNectarSlipProgress, 0f, 0.8f * dt);
            }
        }

        private void ReleaseJammedNectarByInertia(Vector3 prevVelWorld, Vector3 curVelWorld, Vector3 curVelLocal)
        {
            if (jammedIntakeNectar == null) return;
            Rigidbody ball = jammedIntakeNectar;
            jammedIntakeNectar = null;
            jammedNectarSlipProgress = 0f;
            hasPrevMouthWorldVel = false;

            Vector3 roller = GetRollerAxleLocalPos();
            Vector3 exitPos = ComputeSafeFrontExitWorldPos(roller, jammedNectarLocalPos.x, 0.050f, 0.068f, 0.0457f);
            ball.isKinematic = false;
            ball.transform.position = exitPos;
            ball.position = exitPos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            // Preserve natural pre-deceleration momentum + gentle outward pop away from the front roller
            Vector3 inherited = Vector3.Lerp(curVelWorld, prevVelWorld, 0.65f);
            inherited.y = 0f;
            float popForward = curVelLocal.z < -0.22f ? 0.35f : 0.65f;
            ball.linearVelocity = inherited + transform.forward * popForward + Vector3.up * 0.14f;
            ball.angularVelocity = transform.right * 12f;

            reintakeLockoutUntil[ball] = Time.time + 0.60f;
            nextIntakeTime = Time.time + 0.18f;
            if (LocalAudioEnabled) EnsureAudioManager()?.PlayPollenSpit(gentleAutoReject: true);
            OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventSpit, 1);
        }

        private void EjectJammedNectar(float ejectSpeed)
        {
            if (jammedIntakeNectar == null) return;
            Rigidbody ball = jammedIntakeNectar;
            jammedIntakeNectar = null;
            jammedNectarSlipProgress = 0f;
            hasPrevMouthWorldVel = false;

            Vector3 roller = GetRollerAxleLocalPos();
            Vector3 exitPos = ComputeSafeFrontExitWorldPos(roller, jammedNectarLocalPos.x, 0.052f, 0.072f, 0.0457f);
            ball.isKinematic = false;
            ball.transform.position = exitPos;
            ball.position = exitPos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            ball.linearVelocity = chassisVel + transform.forward * ejectSpeed + Vector3.up * 0.28f;
            ball.angularVelocity = transform.right * 24f;
            reintakeLockoutUntil[ball] = Time.time + 0.65f;
            nextIntakeTime = Time.time + 0.20f;
            if (LocalAudioEnabled) EnsureAudioManager()?.PlayPollenSpit(gentleAutoReject: false);
            OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventSpit, 0);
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
            if (LocalAudioEnabled) EnsureAudioManager()?.PlayNectarPass();
            OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventNectar, 0);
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

            Vector3 launchVel = ComputeRealLaunchVelocity(muzzlePos);
            lastSolvedLaunchVel = launchVel;

            ball.isKinematic = false;
            ball.transform.position = muzzlePos;
            ball.position = muzzlePos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = true;
                IgnoreLaunchedBallChassisBriefly(col, 0.14f);
            }

            ball.linearVelocity = launchVel;
            Vector3 spinAxis = Vector3.Cross(Vector3.up, new Vector3(launchVel.x, 0f, launchVel.z).normalized);
            ball.angularVelocity = (spinAxis.sqrMagnitude > 0.001f ? spinAxis : transform.right) * 22f;
            currentShooterRpm = Mathf.Max(shooterMinRpm, currentShooterRpm - shotRpmDrop);
            reintakeLockoutUntil[ball] = Time.time + 0.45f;
            if (LocalAudioEnabled) EnsureAudioManager()?.PlayPollenLaunch();
            OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventLaunch, 0);
        }

        private void EjectPollenFront(float ejectSpeed, bool gentleAutoReject = false)
        {
            if (pollenHopper.Count == 0) return;

            int last = pollenHopper.Count - 1;
            Rigidbody ball = pollenHopper[last].Ball;
            pollenHopper.RemoveAt(last);
            if (ball == null) return;

            Vector3 roller = GetRollerAxleLocalPos();
            Vector3 exitPos = ComputeSafeFrontExitWorldPos(roller, 0f, 0.050f, 0.062f, 0.03556f);
            ball.isKinematic = false;
            ball.transform.position = exitPos;
            ball.position = exitPos;

            Collider col = ball.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            Vector3 chassisVel = chassisRb != null ? chassisRb.linearVelocity : Vector3.zero;
            ball.linearVelocity = chassisVel + transform.forward * ejectSpeed + Vector3.up * 0.20f;
            ball.angularVelocity = transform.right * 24f;
            reintakeLockoutUntil[ball] = Time.time + 0.55f;
            nextIntakeTime = Time.time + 0.25f;
            if (LocalAudioEnabled) EnsureAudioManager()?.PlayPollenSpit(gentleAutoReject);
            OnMechanismEvent?.Invoke(RobotSlotIndex, MechEventSpit, (byte)(gentleAutoReject ? 1 : 0));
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

            // 1b. Gen-2 TORNADO / Ri3D jammed Nectar stays visibly wedged & vibrating under the front silicone roller,
            //     and visibly loosens outward as the driver reverses or whip-shakes without holding Intake!
            if (jammedIntakeNectar != null)
            {
                Vector3 jitter = IsIntakeActive
                    ? new Vector3(Mathf.Sin(Time.time * 48f) * 0.0025f, Mathf.Abs(Mathf.Sin(Time.time * 36f)) * 0.003f, 0f)
                    : new Vector3(0f, 0f, jammedNectarSlipProgress * 0.032f);
                jammedIntakeNectar.transform.position = transform.TransformPoint(jammedNectarLocalPos + jitter);
                if (IsIntakeActive)
                {
                    jammedIntakeNectar.transform.Rotate(transform.right, -120f * Time.deltaTime, Space.World);
                }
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

                    Vector3 exitWorld = ComputeSafeFrontExitWorldPos(GetRollerAxleLocalPos(), 0f, 0.268f, 0.044f, 0.0457f);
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

            float desiredDeg = 0f;
            float nearestFlowerBackDist = float.MaxValue;
            if (scoopDeployed || scoopAngleDeg > 8f)
            {
                float rollerZ = GetRollerAxleLocalPos().z;
                Vector3 castOrigin = transform.TransformPoint(new Vector3(0f, 0.055f, rollerZ - 0.028f));
                Vector3 halfExtents = new Vector3(0.085f, 0.025f, 0.005f);
                RaycastHit[] hits = Physics.BoxCastAll(castOrigin, halfExtents, transform.forward, transform.rotation, 0.22f);
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null) continue;
                    if (col.attachedRigidbody == chassisRb || col.attachedRigidbody != null) continue;
                    string n = col.gameObject.name;
                    if (IsFlowerBackObstacle(n))
                    {
                        if (hits[i].distance < nearestFlowerBackDist)
                        {
                            nearestFlowerBackDist = hits[i].distance;
                        }
                    }
                }
            }

            if (scoopDeployed)
            {
                desiredDeg = scoopDeployedAngleDeg;
                if (nearestFlowerBackDist < 0.164f)
                {
                    float t = Mathf.InverseLerp(0.164f, 0.132f, nearestFlowerBackDist);
                    desiredDeg = Mathf.Lerp(scoopDeployedAngleDeg, scoopWallRetractAngleDeg, t);
                }
            }

            Vector3 frontProbeWorld = transform.TransformPoint(new Vector3(0f, 0.05f, GetRollerAxleLocalPos().z + 0.08f));
            bool nearOfficialFlower = IsPointNearAnyOfficialFlower(frontProbeWorld.x, frontProbeWorld.z, 0.22f);
            bool ignorePerimeterWallForFlower = (scoopDeployed || scoopAngleDeg > 8f) &&
                                                (nearestFlowerBackDist < 0.21f || nearOfficialFlower);

            if (scoopAngleDeg > 1f && IsScoopPoseBlockedBySolidStructure(scoopAngleDeg, ignorePerimeterWallForFlower) && !IsScoopBlockedByFlowerCage(scoopAngleDeg - 3f))
            {
                float clearDeg = scoopAngleDeg;
                for (float cand = scoopAngleDeg - 3f; cand >= 0f; cand -= 3f)
                {
                    if (IsScoopBlockedByFlowerCage(cand) || IsScoopRetractBlockedByOverhead(cand, ignorePerimeterWallForFlower)) break;
                    if (!IsScoopPoseBlockedBySolidStructure(cand, ignorePerimeterWallForFlower))
                    {
                        clearDeg = cand;
                        break;
                    }
                }
                scoopAngleDeg = Mathf.MoveTowards(scoopAngleDeg, clearDeg, 780f * Time.deltaTime);
            }
            else if (desiredDeg > scoopAngleDeg)
            {
                // 2. When deploying downward, sweep in small angular sub-steps and stop immediately
                //    before touching any Hive frame / wall so the scoop NEVER teleports behind a bar!
                float targetStep = Mathf.MoveTowards(scoopAngleDeg, desiredDeg, scoopMoveSpeedDeg * Time.deltaTime);
                float safeDeg = scoopAngleDeg;
                const float subStepDeg = 3f;
                float probe = scoopAngleDeg + subStepDeg;
                while (probe < targetStep)
                {
                    if (IsScoopPoseBlockedBySolidStructure(probe, ignorePerimeterWallForFlower))
                    {
                        targetStep = safeDeg;
                        break;
                    }
                    safeDeg = probe;
                    probe += subStepDeg;
                }
                if (targetStep > safeDeg && IsScoopPoseBlockedBySolidStructure(targetStep, ignorePerimeterWallForFlower))
                {
                    targetStep = safeDeg;
                }
                scoopAngleDeg = targetStep;
            }
            else
            {
                // 3. When retracting UPWARD toward 0 deg, ALSO sweep in small 3-deg sub-steps and check
                //    against overhead tubes (FlowerPipe_* / CageGuide_*) so folding the scoop while inside
                //    a Flower physically stops beneath the green pipes instead of teleporting into them!
                float targetStep = Mathf.MoveTowards(scoopAngleDeg, desiredDeg, scoopMoveSpeedDeg * Time.deltaTime);
                float safeDeg = scoopAngleDeg;
                const float subStepDeg = 3f;
                float probe = scoopAngleDeg - subStepDeg;
                while (probe > targetStep)
                {
                    if (IsScoopRetractBlockedByOverhead(probe, ignorePerimeterWallForFlower))
                    {
                        targetStep = safeDeg;
                        break;
                    }
                    safeDeg = probe;
                    probe -= subStepDeg;
                }
                if (targetStep < safeDeg && IsScoopRetractBlockedByOverhead(targetStep, ignorePerimeterWallForFlower))
                {
                    targetStep = safeDeg;
                }
                scoopAngleDeg = targetStep;
            }

            flowerScoopTransform.localRotation = Quaternion.Euler(scoopAngleDeg, 0f, 0f);
            UpdateScoopFourBarLinkage(scoopAngleDeg);
            UpdateRi3DScoopWinches(scoopAngleDeg);
        }

        private void UpdateRi3DScoopWinches(float currentScoopDeg)
        {
            if (scoopWinchL == null && scoopWinchR == null) return;
            Quaternion rot = Quaternion.Euler(currentScoopDeg * 2.2f, 0f, 0f);
            if (scoopWinchL != null) scoopWinchL.localRotation = rot;
            if (scoopWinchR != null) scoopWinchR.localRotation = rot;
        }

        private Vector3 GetScoopBladeLocalOffset()
        {
            if (hasCalibratedBlade) return calibratedBladeLocalPos;
            if (robotVariant == VespaRobotVariant.VespaGen2Tornado) return new Vector3(0f, 0.108f, 0.028f);
            if (robotVariant == VespaRobotVariant.VespaRi3D) return new Vector3(0f, 0.096f, 0.028f);
            return new Vector3(0f, 0.106f, 0.074f);
        }

        private float GetScoopBladeLocalPitchDeg()
        {
            if (hasCalibratedBlade) return calibratedBladeLocalPitchDeg;
            if (robotVariant == VespaRobotVariant.VespaGen2Tornado) return 2f;
            if (robotVariant == VespaRobotVariant.VespaRi3D) return -6f;
            return 4f;
        }

        private bool IsScoopBlockedByFlowerCage(float candidateDeg)
        {
            if (candidateDeg < 0f || flowerScoopTransform == null || flowerScoopTransform.parent == null) return false;
            Transform visualRoot = flowerScoopTransform.parent;
            Vector3 pivotWorld = visualRoot.TransformPoint(flowerScoopTransform.localPosition);
            Quaternion scoopWorldRot = visualRoot.rotation * Quaternion.Euler(candidateDeg, 0f, 0f);
            Quaternion bladeRot = scoopWorldRot * Quaternion.Euler(GetScoopBladeLocalPitchDeg(), 0f, 0f);
            Vector3 bladeCenter = pivotWorld + scoopWorldRot * GetScoopBladeLocalOffset();

            int count = Physics.OverlapBoxNonAlloc(bladeCenter, new Vector3(0.058f, 0.040f, 0.022f), scoopOverlapBuffer, bladeRot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = scoopOverlapBuffer[i];
                if (c != null && (c.gameObject.name.StartsWith("FlowerPipe_") || c.gameObject.name.StartsWith("CageGuide_")))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsScoopRetractBlockedByOverhead(float candidateDeg, bool ignorePerimeterWalls = false)
        {
            if (flowerScoopTransform == null || flowerScoopTransform.parent == null) return false;

            Transform visualRoot = flowerScoopTransform.parent;
            Vector3 pivotWorld = visualRoot.TransformPoint(flowerScoopTransform.localPosition);
            Quaternion scoopWorldRot = visualRoot.rotation * Quaternion.Euler(candidateDeg, 0f, 0f);

            Quaternion bladeRot = scoopWorldRot * Quaternion.Euler(GetScoopBladeLocalPitchDeg(), 0f, 0f);
            Vector3 bladeCenter = pivotWorld + scoopWorldRot * GetScoopBladeLocalOffset();
            if (HasSolidObstacleOverlap(bladeCenter, new Vector3(0.058f, 0.038f, 0.020f), bladeRot, ignorePerimeterWalls))
            {
                return true;
            }

            Vector3 armCenter = pivotWorld + scoopWorldRot * (GetScoopBladeLocalOffset() * 0.60f);
            if (HasSolidObstacleOverlap(armCenter, new Vector3(0.095f, 0.040f, 0.022f), scoopWorldRot, ignorePerimeterWalls))
            {
                return true;
            }

            return false;
        }

        private static bool IsFlowerBackObstacle(string objName)
        {
            return objName.StartsWith("PeanutUpright_") ||
                   objName.StartsWith("FlowerBackPlate") ||
                   objName.StartsWith("FlowerLowerSide");
        }

        private static bool IsIgnorableForScoopGuard(Collider col, Rigidbody selfRb, bool ignorePerimeterWalls = false)
        {
            if (col == null || col.isTrigger) return true;
            if (col.attachedRigidbody == selfRb) return true;
            string n = col.gameObject.name;
            if (n.StartsWith("Pollen_") || n.StartsWith("Nectar_")) return true;
            if (n.StartsWith("BottomRimCol_")) return true;
            if (n.Contains("FoamTile") || n.StartsWith("Tile_") || n.Contains("Floor")) return true;
            if (col.transform.parent != null && col.transform.parent.name.Contains("FoamTile")) return true;
            if (IsFlowerBackObstacle(n)) return true;
            if (ignorePerimeterWalls &&
                (n == "WallCollider" || n.StartsWith("Wall_") || n.Contains("Perimeter") ||
                 (col.transform.parent != null && col.transform.parent.name.Contains("Wall"))))
            {
                return true;
            }
            return false;
        }

        private bool IsScoopPoseBlockedBySolidStructure(float candidateDeg, bool ignorePerimeterWalls = false)
        {
            if (flowerScoopTransform == null || flowerScoopTransform.parent == null) return false;

            Transform visualRoot = flowerScoopTransform.parent;
            Vector3 pivotWorld = visualRoot.TransformPoint(flowerScoopTransform.localPosition);
            Quaternion scoopWorldRot = visualRoot.rotation * Quaternion.Euler(candidateDeg, 0f, 0f);

            // Volume A: Scoop blade (matches calibrated PhysicalBlade with safety padding)
            Quaternion bladeRot = scoopWorldRot * Quaternion.Euler(GetScoopBladeLocalPitchDeg(), 0f, 0f);
            Vector3 bladeCenter = pivotWorld + scoopWorldRot * GetScoopBladeLocalOffset();
            if (HasSolidObstacleOverlap(bladeCenter, new Vector3(0.058f, 0.036f, 0.020f), bladeRot, ignorePerimeterWalls))
            {
                return true;
            }

            // Volume B: Inner arm bridge between hinge and blade (prevents hugging/trapping a Hive leg!)
            Vector3 armCenter = pivotWorld + scoopWorldRot * (GetScoopBladeLocalOffset() * 0.58f);
            if (HasSolidObstacleOverlap(armCenter, new Vector3(0.110f, 0.044f, 0.026f), scoopWorldRot, ignorePerimeterWalls))
            {
                return true;
            }

            // Volume C: Outer side arms (Part 50 at X = +-0.162 m)
            Vector3 outerLeft = pivotWorld + scoopWorldRot * new Vector3(-0.162f, 0.072f, 0.036f);
            Vector3 outerRight = pivotWorld + scoopWorldRot * new Vector3(+0.162f, 0.072f, 0.036f);
            Vector3 outerHalf = new Vector3(0.012f, 0.068f, 0.024f);
            if (HasSolidObstacleOverlap(outerLeft, outerHalf, scoopWorldRot, ignorePerimeterWalls) ||
                HasSolidObstacleOverlap(outerRight, outerHalf, scoopWorldRot, ignorePerimeterWalls))
            {
                return true;
            }

            // Volume D: Front intake throat & footbar guard (relative to each variant's front roller Z, Y = [0.008, 0.100]):
            // Stays cleanly below the Flower's upper green cage pipes (Y >= 0.125 m) while catching
            // Hive FrameFootBar (0..0.032), FrameFoot (0..0.090), FrameLeg (0.021..1.01), and walls!
            if (candidateDeg > 12f)
            {
                float throatZ = GetRollerAxleLocalPos().z - 0.018f;
                Vector3 throatCenter = transform.TransformPoint(new Vector3(0f, 0.054f, throatZ));
                if (HasSolidObstacleOverlap(throatCenter, new Vector3(0.155f, 0.046f, 0.080f), transform.rotation, ignorePerimeterWalls))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasSolidObstacleOverlap(Vector3 worldCenter, Vector3 halfExtents, Quaternion worldRot, bool ignorePerimeterWalls = false)
        {
            int count = Physics.OverlapBoxNonAlloc(worldCenter, halfExtents, scoopOverlapBuffer, worldRot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsIgnorableForScoopGuard(scoopOverlapBuffer[i], chassisRb, ignorePerimeterWalls))
                {
                    return true;
                }
            }
            return false;
        }

        private void UpdateScoopFourBarLinkage(float currentScoopDeg)
        {
            if (scoopServoHornTransform == null && scoopLinkageRodTransform == null) return;

            // 1. Compute Scoop Arm Pin B in robot local YZ plane after rotating by currentScoopDeg around +X
            float rad = currentScoopDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector2 rArm0 = linkagePB0YZ - linkageOScoopYZ;
            Vector2 pB = linkageOScoopYZ + new Vector2(
                rArm0.x * cos - rArm0.y * sin,
                rArm0.x * sin + rArm0.y * cos);

            // 2. Exact 2-circle intersection in YZ plane:
            //    Circle 1: center O_servo, radius L_horn
            //    Circle 2: center pB,      radius L_rod
            Vector2 dVec = pB - linkageOServoYZ;
            float d = dVec.magnitude;
            float minReach = Mathf.Abs(linkageLRod - linkageLHorn) + 0.0005f;
            float maxReach = (linkageLRod + linkageLHorn) - 0.0005f;
            float clampedD = Mathf.Clamp(d, minReach, maxReach);

            float a = (linkageLHorn * linkageLHorn - linkageLRod * linkageLRod + clampedD * clampedD) / (2f * clampedD);
            float hSq = Mathf.Max(0f, linkageLHorn * linkageLHorn - a * a);
            float h = Mathf.Sqrt(hSq);

            Vector2 u = d > 1e-5f ? (dVec / d) : Vector2.up;
            // Perpendicular pointing toward +Y (upper branch matching stowed CAD pose PA0!)
            Vector2 perp = new Vector2(u.y, -u.x);
            if (perp.x < 0f) perp = -perp;

            Vector2 pA = linkageOServoYZ + u * a + perp * h;

            // 3. Apply exact rotation to Servo Horn (pivoted on servo gear spline)
            if (scoopServoHornTransform != null)
            {
                Vector2 hornDir = pA - linkageOServoYZ;
                float hornPhiDeg = Mathf.Atan2(hornDir.y, hornDir.x) * Mathf.Rad2Deg;
                float deltaHornDeg = Mathf.DeltaAngle(linkageHornPhi0Deg, hornPhiDeg);
                scoopServoHornTransform.localRotation = Quaternion.Euler(deltaHornDeg, 0f, 0f);
            }

            // 4. Pin Coupler Rod origin onto Horn Tip pA and aim cleanly onto Scoop Arm Pin pB
            if (scoopLinkageRodTransform != null)
            {
                scoopLinkageRodTransform.localPosition = new Vector3(linkageRodLocalX, pA.x, pA.y);
                Vector2 rodDir = pB - pA;
                float rodPhiDeg = Mathf.Atan2(rodDir.y, rodDir.x) * Mathf.Rad2Deg;
                float deltaRodDeg = Mathf.DeltaAngle(linkageRodPhi0Deg, rodPhiDeg);
                scoopLinkageRodTransform.localRotation = Quaternion.Euler(deltaRodDeg, 0f, 0f);
            }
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
            if (jammedIntakeNectar != null)
            {
                jammedIntakeNectar.isKinematic = false;
                Collider jCol = jammedIntakeNectar.GetComponent<Collider>();
                if (jCol != null) jCol.enabled = true;
                jammedIntakeNectar = null;
            }
            jammedNectarSlipProgress = 0f;
            hasPrevMouthWorldVel = false;
            upperChannelNectars.Clear();
            reintakeLockoutUntil.Clear();
            intakeToggleOn = false;
            scoopDeployed = false;
            scoopAngleDeg = 0f;
            if (flowerScoopTransform != null)
            {
                flowerScoopTransform.localRotation = Quaternion.identity;
            }
            UpdateScoopFourBarLinkage(0f);
            UpdateRi3DScoopWinches(0f);
            currentTurretYawDeg = isFixedForwardShooter ? 0f : (hasFrontTurretDeadZone ? turretHomeAngleDeg : 0f);
            currentHoodElevationDeg = hasAdjustableHood ? hoodMaxElevationDeg : fixedHoodElevationDeg;
            targetHoodElevationDeg = currentHoodElevationDeg;
            targetShooterRpm = shooterDefaultRpm;
            currentShooterRpm = shooterDefaultRpm;
            manualRpmTrimOffset = 0f;
            isTargetInTurretDeadZone = false;
            isChassisAimedAtTarget = false;
            fireFeedStarted = false;
            fireGateOpenStartTime = -1f;
            rpmHoldDir = 0;
            currentRollerSpinDegPerSec = 0f;
            if (turret360Transform != null)
            {
                turret360Transform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg, 0f);
            }
            if (turretDriveGearTransform != null)
            {
                turretDriveGearTransform.localRotation = Quaternion.Euler(0f, currentTurretYawDeg * turretDriveGearRatio, 0f);
            }
            if (turretServoGearTransform != null)
            {
                turretServoGearTransform.localRotation = Quaternion.Euler(0f, -currentTurretYawDeg * turretDriveGearRatio * 0.5f, 0f);
            }
            UpdateHoodVisuals();
            nextIntakeTime = 0f;
            nextOuttakeTime = 0f;
            nextFireTime = 0f;
            nextFullAutoRejectTime = 0f;
            currentIntakePower = 0f;
            IsIntakeActive = false;
            IsOuttakeActive = false;
            IsFullAutoReverseActive = false;
            frontSensorRaw = false;
            backSensorRaw = false;
            frontSensorStable = false;
            backSensorStable = false;
            frontDebounceTimer = 0f;
            backDebounceTimer = 0f;
            bothBallsConfirmTimer = 0f;
            confirmedBallsFull = false;
            suppressNextFullLockChime = false;
            extraCarriedBallCount = 0;
            cornerTrappedBallCount = 0;
            nextControlEvalTime = 0f;
        }

        public void ReloadPreloadBalls()
        {
            if (ControlSource == RobotControlSource.NetworkReplica) return;
            PreloadInitialHopperBalls();
        }

        private BioBuzzAudioManager EnsureAudioManager()
        {
            if (audioManager == null)
            {
                audioManager = FindAnyObjectByType<BioBuzzAudioManager>();
            }
            return audioManager;
        }

        private void PreloadInitialHopperBalls()
        {
            if (!gameObject.activeInHierarchy) return;
            string prefix = isRedAlliance ? "Pollen_RedPreload_" : "Pollen_BluePreload_";
            int preloadCap = Mathf.Min(legalPollenLimit, maxTotalCapacity);
            for (int i = 0; i < preloadCap && HeldCount < preloadCap; i++)
            {
                GameObject obj = GameObject.Find(prefix + (preloadStartIndex + i));
                if (obj != null && obj.TryGetComponent(out Rigidbody rb))
                {
                    CapturePollenInHopper(rb, snapToSlot: true);
                }
            }
            suppressNextFullLockChime = HeldCount >= legalPollenLimit;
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

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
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
            float dt = Time.fixedDeltaTime > 0.001f ? Time.fixedDeltaTime : 0.02f;
            float dragK = (pollenHopper.Count > 0 && pollenHopper[0].Ball != null)
                ? Mathf.Max(0f, pollenHopper[0].Ball.linearDamping)
                : 0.25f;
            float damp = Mathf.Clamp01(1f - dragK * dt);
            Vector3 pos = start;
            Vector3 vel = lastSolvedLaunchVel;
            trajectoryLine.SetPosition(0, pos);
            for (int i = 1; i < steps; i++)
            {
                // Advance 2 physics ticks per line vertex (~0.92 s total arc)
                for (int sub = 0; sub < 2; sub++)
                {
                    vel = (vel + Physics.gravity * dt) * damp;
                    pos += vel * dt;
                }
                trajectoryLine.SetPosition(i, pos);
            }
        }
    }
}
