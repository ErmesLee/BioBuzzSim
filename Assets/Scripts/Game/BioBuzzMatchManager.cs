using System;
using System.Collections.Generic;
using UnityEngine;
using BioBuzzSim.Audio;
using BioBuzzSim.Field;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Game
{
    /// <summary>
    /// Manages FTC BIOBUZZ simulator lifecycle, game modes (Free Practice & Official 2:00 TeleOp Timed Challenge),
    /// MoSim-inspired screen phases, live official scoring, settings persistence, and local score history.
    /// </summary>
    public class BioBuzzMatchManager : MonoBehaviour
    {
        public enum GameMode
        {
            FreePractice = 0,
            TimedChallenge = 1,
            LanPkTimed = 2,
            LanPkFree = 3,
            AutoSandbox = 4,
            FullMatch230 = 5
        }

        public enum MatchOutcome
        {
            None = 0,
            RedWinByScore = 1,
            BlueWinByScore = 2,
            Draw = 3,
            RedWinByBlueDQ = 4,
            BlueWinByRedDQ = 5
        }

        public enum LanSessionRole
        {
            Solo = 0,
            HostRed = 1,
            ClientBlue = 2
        }

        public const byte NetEvtCountdownBeep = 1;
        public const byte NetEvtMatchStart = 2;
        public const byte NetEvtEndgame = 3;
        public const byte NetEvtMatchEnd = 4;
        public const byte NetEvtHiveTip = 5;
        public const byte NetEvtOverloadWarn = 6;
        public const byte NetEvtMajorFoul = 7;
        public const byte NetEvtYellowCard = 8;
        public const byte NetEvtRedCardDQ = 9;

        public enum MatchPhase
        {
            MainMenu = 0,
            MatchSetup = 1,
            Countdown = 2,
            Playing = 3,
            Paused = 4,
            Finished = 5
        }

        public enum TeleOpStage
        {
            Practice = 0,
            TeleOp = 1,
            NectarUnlocked = 2,
            Endgame = 3,
            TimeUp = 4,
            Autonomous = 5,
            AutoTransition = 6
        }

        public enum RefereeAlertLevel
        {
            Warning = 0,
            MajorFoul = 1,
            YellowCard = 2,
            RedCard = 3
        }

        public enum DisplayWindowMode
        {
            ExclusiveFullScreen = 0,
            BorderlessFullscreen = 1,
            Windowed = 2
        }

        public struct DisplayResolutionOption
        {
            public int Width;
            public int Height;
            public string Label;
        }

        public struct ScoreRecord
        {
            public int FinalScore;
            public int HiveTips;
            public int EndOfMatchBonus;
            public string Timestamp;
        }

        private const string BestScorePrefsKey = "BioBuzzSim_BestTeleOpScore";
        private const string BestTipsPrefsKey = "BioBuzzSim_BestHiveTips";
        private const string MatchesCountPrefsKey = "BioBuzzSim_MatchesCompleted";
        private const string HistoryPrefsKey = "BioBuzzSim_ScoreHistoryV1";
        private const string ShowFpsPrefsKey = "BioBuzzSim_ShowFps";
        private const string CameraFovPrefsKey = "BioBuzzSim_DriverFov";
        private const string PreferredCamPrefsKey = "BioBuzzSim_PreferredCamV2";
        private const string DisplayModePrefsKey = "BioBuzzSim_DisplayMode_v1";
        private const string ResWidthPrefsKey = "BioBuzzSim_ResWidth_v1";
        private const string ResHeightPrefsKey = "BioBuzzSim_ResHeight_v1";
        private const string RobotVariantPrefsKey = "BioBuzzSim_RobotVariant_v1";

        private readonly List<DisplayResolutionOption> availableResolutions = new List<DisplayResolutionOption>(16);
        public DisplayWindowMode DisplayMode { get; private set; } = DisplayWindowMode.ExclusiveFullScreen;
        public int ResolutionWidth { get; private set; } = 1920;
        public int ResolutionHeight { get; private set; } = 1080;
        public IReadOnlyList<DisplayResolutionOption> AvailableResolutions => availableResolutions;
        public string CurrentResolutionLabel => FormatResolutionLabel(ResolutionWidth, ResolutionHeight);

        private const float HalfField = 1.8288f; // 6 ft
        private const float TileSize = 0.6096f;  // 24 in

        [Header("Match Timing (Official FTC BIOBUZZ TeleOp)")]
        [SerializeField] private float teleOpDurationSeconds = 120f; // Official 2:00 TeleOp
        [SerializeField] private float countdownSeconds = 3f;

        [Header("Playable Robot Prefabs (Gen-1 VESPA, Gen-2 TORNADO & Ri3D Wood Bot)")]
        [SerializeField] private GameObject vespaGen1Prefab;
        [SerializeField] private GameObject vespaGen2Prefab;
        [SerializeField] private GameObject vespaRi3DPrefab;

        [Header("Scene References (Auto-Resolved if Unassigned)")]
        [SerializeField] private FieldResetController fieldResetController;
        [SerializeField] private VespaDrivetrainController robotDrive;
        [SerializeField] private VespaTurretAndShooter robotShooter;
        [SerializeField] private VespaDrivetrainController blueRobotDrive;
        [SerializeField] private VespaTurretAndShooter blueRobotShooter;
        [SerializeField] private HivePivotBalancer redHive;
        [SerializeField] private HivePivotBalancer blueHive;
        [SerializeField] private ArenaCameraRig cameraRig;

        [Header("Official FTC Arena Sound Hooks")]
        [SerializeField] private AudioClip uiClickSfx;
        [SerializeField] private AudioClip countdownBeepSfx;
        [SerializeField] private AudioClip countdown3Sfx;
        [SerializeField] private AudioClip countdown2Sfx;
        [SerializeField] private AudioClip countdown1Sfx;
        [SerializeField] private AudioClip matchStartSfx;
        [SerializeField] private AudioClip hiveTipSfx;
        [SerializeField] private AudioClip endgameWarningSfx;
        [SerializeField] private AudioClip matchEndSfx;

        private readonly List<Rigidbody> scoringBalls = new List<Rigidbody>();
        private readonly List<ScoreRecord> scoreHistory = new List<ScoreRecord>();

        private float countdownRemaining;
        private int lastCountdownWhole;
        private float elapsedMatchTime;
        private float remainingMatchTime;
        private int lastKnownRedTipCount;
        private int lastKnownBlueTipCount;
        private bool endgameAlertFired;
        private float nextScoreEvalTime;

        // Official FTC 2026-2027 BIOBUZZ Rule G407 (No more than 4 Scoring Elements) dual-alliance tracker
        private struct OverloadTrackerState
        {
            public float Timer;
            public bool WarningSent;
            public bool FoulIssuedThisEpisode;
            public float NextContinuousFoulAt;
            public float NextBeepTime;
            public int MajorFoulCount;
            public int YellowCardCount;
            public bool IsOverloaded;
            public float NextFoulRemaining;

            public void Reset()
            {
                Timer = 0f;
                WarningSent = false;
                FoulIssuedThisEpisode = false;
                NextContinuousFoulAt = 0f;
                NextBeepTime = 0f;
                MajorFoulCount = 0;
                YellowCardCount = 0;
                IsOverloaded = false;
                NextFoulRemaining = 0f;
            }
        }

        public const int MaxRobotSlots = 4; // 0=Red1, 1=Red2, 2=Blue1, 3=Blue2
        private static readonly Vector3[] SlotSpawnPositions =
        {
            new Vector3(-1.580f, 0.002f, -0.920f), // Red 1 (Tile A2)
            new Vector3(-1.580f, 0.002f,  0.340f), // Red 2 (Tile A4 - clear of Flower A3 & Park A5)
            new Vector3( 1.580f, 0.002f,  0.920f), // Blue 1 (Tile F5)
            new Vector3( 1.580f, 0.002f, -0.340f)  // Blue 2 (Tile F3 - clear of Flower F4 & Park F2)
        };
        private static readonly float[] SlotSpawnYaws = { 90f, 90f, 270f, 270f };

        public const int RobotVariantCount = 3;
        private readonly VespaDrivetrainController[] slotDrives = new VespaDrivetrainController[MaxRobotSlots];
        private readonly VespaTurretAndShooter[] slotShooters = new VespaTurretAndShooter[MaxRobotSlots];
        private readonly VespaDrivetrainController[,] slotDrivesByVariant = new VespaDrivetrainController[MaxRobotSlots, RobotVariantCount];
        private readonly VespaTurretAndShooter[,] slotShootersByVariant = new VespaTurretAndShooter[MaxRobotSlots, RobotVariantCount];
        private readonly VespaRobotVariant[] slotVariants = new VespaRobotVariant[MaxRobotSlots];
        private readonly OverloadTrackerState[] slotOverload = new OverloadTrackerState[MaxRobotSlots];

        public VespaRobotVariant SelectedRobotVariant { get; private set; } = VespaRobotVariant.VespaGen1;
        public event Action<VespaRobotVariant> OnSelectedRobotVariantChanged;

        private const int MajorFoulPointValue = 20;
        // Official FTC 2026-2027 BIOBUZZ Competition Manual Glossary: MOMENTARY < ~3 seconds.
        // Non-strategic momentary violations (< 3 s) receive a Verbal Warning only; exceeding 3 s escalates to Major Foul (+20) / Cards.
        private const float OverloadGraceSeconds5 = 3.00f;
        private const float OverloadGraceSeconds6 = 3.00f;
        private const float ContinuousFoulIntervalSeconds = 3.00f;
        private OverloadTrackerState redG407;
        private OverloadTrackerState blueG407;
        private BioBuzzAudioManager audioManager;

        // Autonomous PedroPathing Dual-Robot Planner & 3D Execution state
        private BioBuzzAutoPathFollower autoFollowerRed1;
        private BioBuzzAutoPathFollower autoFollowerRed2;
        private float autoTransitionRemaining;
        private bool autoCompletedThisMatch;

        public BioBuzzAutoPlanData ActiveAutoPlan { get; private set; }
        public bool IsAutoMode => CurrentMode == GameMode.AutoSandbox || CurrentMode == GameMode.FullMatch230;
        public bool IsInAutoPeriod { get; private set; }
        public bool IsInAutoTransition { get; private set; }
        public float AutoTransitionRemaining => autoTransitionRemaining;
        public float AutoPlaybackSpeed { get; private set; } = 1f;
        public int AutoLeaveRobotCount { get; private set; }
        public int AutoLeavePoints => AutoLeaveRobotCount * 3;
        public int AutoParkRobotCount { get; private set; }
        public int AutoParkPoints => AutoParkRobotCount * 5;
        public int AutoCollisionCount { get; private set; }
        public float AutoFirstCollisionTime { get; private set; } = -1f;
        public string AutoRed1Status => autoFollowerRed1 != null ? autoFollowerRed1.StatusSummary : "";
        public string AutoRed2Status => autoFollowerRed2 != null ? autoFollowerRed2.StatusSummary : "";

        public GameMode CurrentMode { get; private set; } = GameMode.FreePractice;
        public MatchPhase CurrentPhase { get; private set; } = MatchPhase.MainMenu;
        private MatchPhase phaseBeforePause = MatchPhase.Playing;
        public VespaRobotVariant CurrentActiveLocalRobotVariant =>
            LocalRobotShooter != null ? LocalRobotShooter.RobotVariant : SelectedRobotVariant;
        public LanSessionRole NetworkRole { get; private set; } = LanSessionRole.Solo;
        public MatchOutcome Outcome { get; private set; } = MatchOutcome.None;
        public int LocalSlotIndex { get; private set; } = 0;
        public byte ActiveSlotMask { get; private set; } = 0x01;
        public bool IsLanMode => NetworkRole != LanSessionRole.Solo;
        public bool IsTimedMode => CurrentMode == GameMode.TimedChallenge || CurrentMode == GameMode.LanPkTimed || CurrentMode == GameMode.AutoSandbox || CurrentMode == GameMode.FullMatch230;
        public bool LocalPlayerIsBlue => IsLanMode && LocalSlotIndex >= 2;
        public bool IsLanPauseMenuOpen { get; private set; }
        public ArenaCameraRig.CameraPreset PreferredCameraPreset { get; private set; } = ArenaCameraRig.CameraPreset.RedDriverStation;
        public bool ShowFps { get; private set; } = true;

        public float ElapsedSeconds => elapsedMatchTime;
        public float RemainingSeconds => remainingMatchTime;
        public float CountdownRemaining => countdownRemaining;
        public float TeleOpDuration => teleOpDurationSeconds;

        // Live official BIOBUZZ dual-alliance scoring:
        // Red Live = Red Hive Tips (+20) + Penalty Points from Blue G407 Fouls (+20)
        // Blue Live = Blue Hive Tips (+20) + Penalty Points from Red G407 Fouls (+20)
        // End-of-match pieces (Cell +2, Garden +1, Park +5) are added into TotalScore at 0:00.
        public int HiveTipCount { get; private set; }
        public int HiveTipPoints => HiveTipCount * 20;
        public int RedPenaltyBonusPoints { get; private set; }
        public int BlueHiveTipCount { get; private set; }
        public int BlueHiveTipPoints => BlueHiveTipCount * 20;
        public int OpponentPenaltyPoints { get; private set; }

        public int MajorFoulCount => redG407.MajorFoulCount;
        public int YellowCardCount => redG407.YellowCardCount;
        public bool HasRedCard => redG407.YellowCardCount >= 2;
        public bool IsOverloaded => redG407.IsOverloaded;
        public float NextFoulRemainingSeconds => redG407.NextFoulRemaining;

        public int BlueMajorFoulCount => blueG407.MajorFoulCount;
        public int BlueYellowCardCount => blueG407.YellowCardCount;
        public bool BlueHasRedCard => blueG407.YellowCardCount >= 2;
        public bool IsBlueOverloaded => blueG407.IsOverloaded;
        public float BlueNextFoulRemainingSeconds => blueG407.NextFoulRemaining;

        public bool LocalIsOverloaded => LocalPlayerIsBlue ? IsBlueOverloaded : IsOverloaded;
        public int LocalMajorFoulCount => LocalPlayerIsBlue ? BlueMajorFoulCount : MajorFoulCount;
        public int LocalYellowCardCount => LocalPlayerIsBlue ? BlueYellowCardCount : YellowCardCount;
        public bool LocalHasRedCard => LocalPlayerIsBlue ? BlueHasRedCard : HasRedCard;
        public float LocalNextFoulRemainingSeconds => LocalPlayerIsBlue ? BlueNextFoulRemainingSeconds : NextFoulRemainingSeconds;
        public int LocalHiveTipCount => LocalPlayerIsBlue ? BlueHiveTipCount : HiveTipCount;

        public int RaisedCellBallCount { get; private set; }
        public int RaisedCellPoints => RaisedCellBallCount * 2;
        public int RedGardenBallCount { get; private set; }
        public int RedGardenPoints => RedGardenBallCount;
        public int RedParkedRobotCount { get; private set; }
        public bool IsRobotParked => RedParkedRobotCount > 0;
        public int ParkPoints => RedParkedRobotCount * 5;

        public int BlueRaisedCellBallCount { get; private set; }
        public int BlueRaisedCellPoints => BlueRaisedCellBallCount * 2;
        public int BlueGardenBallCount { get; private set; }
        public int BlueGardenPoints => BlueGardenBallCount;
        public int BlueParkedRobotCount { get; private set; }
        public bool IsBlueRobotParked => BlueParkedRobotCount > 0;
        public int BlueParkPoints => BlueParkedRobotCount * 5;

        public int LiveScore => HiveTipPoints + RedPenaltyBonusPoints + AutoLeavePoints + AutoParkPoints;
        // Official FTC 2026-2027 BIOBUZZ Table 10-2: Autonomous only scores Leave (+3), Park (+5), and Hive Tips (+20).
        // Raised Cell (+2) and Garden (+1) are strictly End-of-Match (TeleOp 0:00) bonuses.
        public int EndOfMatchBonus => CurrentMode == GameMode.AutoSandbox
            ? 0
            : (RaisedCellPoints + RedGardenPoints + ParkPoints);
        public int TotalScore => LiveScore + EndOfMatchBonus;

        public int BlueLiveScore => BlueHiveTipPoints + OpponentPenaltyPoints;
        public int BlueEndOfMatchBonus => BlueRaisedCellPoints + BlueGardenPoints + BlueParkPoints;
        public int BlueTotalScore => BlueLiveScore + BlueEndOfMatchBonus;

        public int BestTimedScore { get; private set; }
        public int BestHiveTips { get; private set; }
        public int MatchesCompleted { get; private set; }
        public bool IsNewBestScore { get; private set; }
        public IReadOnlyList<ScoreRecord> ScoreHistory => scoreHistory;

        public VespaDrivetrainController RobotDrive => slotDrives[0] != null ? slotDrives[0] : robotDrive;
        public VespaTurretAndShooter RobotShooter => slotShooters[0] != null ? slotShooters[0] : robotShooter;
        public VespaDrivetrainController BlueRobotDrive => slotDrives[2] != null ? slotDrives[2] : blueRobotDrive;
        public VespaTurretAndShooter BlueRobotShooter => slotShooters[2] != null ? slotShooters[2] : blueRobotShooter;
        public VespaDrivetrainController GetSlotDrive(int slot) => (slot >= 0 && slot < MaxRobotSlots) ? slotDrives[slot] : null;
        public VespaTurretAndShooter GetSlotShooter(int slot) => (slot >= 0 && slot < MaxRobotSlots) ? slotShooters[slot] : null;
        public VespaDrivetrainController LocalRobotDrive => (LocalSlotIndex >= 0 && LocalSlotIndex < MaxRobotSlots && slotDrives[LocalSlotIndex] != null) ? slotDrives[LocalSlotIndex] : robotDrive;
        public VespaTurretAndShooter LocalRobotShooter => (LocalSlotIndex >= 0 && LocalSlotIndex < MaxRobotSlots && slotShooters[LocalSlotIndex] != null) ? slotShooters[LocalSlotIndex] : robotShooter;
        public ArenaCameraRig CameraRig => cameraRig;
        public HivePivotBalancer RedHive => redHive;
        public HivePivotBalancer BlueHive => blueHive;
        public FieldResetController FieldReset => fieldResetController;
        public BioBuzzAudioManager AudioManager => audioManager;
        public float MasterVolume => audioManager != null ? audioManager.MasterVolume : 0.80f;

        public TeleOpStage CurrentTeleOpStage
        {
            get
            {
                if (!IsTimedMode) return TeleOpStage.Practice;
                if (CurrentPhase == MatchPhase.Finished) return TeleOpStage.TimeUp;
                if (IsInAutoTransition) return TeleOpStage.AutoTransition;
                if (IsInAutoPeriod) return TeleOpStage.Autonomous;
                if (remainingMatchTime <= 0.01f) return TeleOpStage.TimeUp;
                if (remainingMatchTime <= 30f) return TeleOpStage.Endgame;
                if (remainingMatchTime <= 60f) return TeleOpStage.NectarUnlocked;
                return TeleOpStage.TeleOp;
            }
        }

        public event Action<MatchPhase> OnPhaseChanged;
        public event Action<int> OnHiveTipScored;
        public event Action<bool, int> OnAllianceHiveTipScored;
        public event Action<RefereeAlertLevel, string> OnRefereeAlert;
        public event Action<byte, byte, byte> OnArenaNetworkEvent;
        public event Action OnMatchFinished;

        private void Awake()
        {
            LoadPreferences();
            ActiveAutoPlan = BioBuzzAutoPlanner.LoadSavedOrDefault();
            ResolveSceneReferences();
            EnsureAudioManagerReady();
        }

        private void Start()
        {
            CacheScoringBalls();
            ApplySavedCameraSettings();
            EnsureSlotRobotVariant(0, SelectedRobotVariant, resetBallsAfterSwap: true);
            ShowMainMenu(snapCamera: true);
        }

        private void Update()
        {
            // LAN Client receives authoritative clock, scoring, and phase from Host snapshots
            if (NetworkRole == LanSessionRole.ClientBlue)
            {
                return;
            }

            if (CurrentPhase == MatchPhase.Countdown)
            {
                countdownRemaining -= Time.deltaTime;
                int whole = Mathf.CeilToInt(Mathf.Max(0f, countdownRemaining));
                if (whole != lastCountdownWhole && whole > 0)
                {
                    lastCountdownWhole = whole;
                    audioManager?.PlayCountdownBeep(GetCountdownClip(whole));
                    OnArenaNetworkEvent?.Invoke(NetEvtCountdownBeep, (byte)whole, 0);
                }

                if (countdownRemaining <= 0f)
                {
                    BeginActivePlay();
                }
                return;
            }

            if (CurrentPhase != MatchPhase.Playing)
            {
                return;
            }

            // Brief 2.5s FTC Auto -> TeleOp handoff pause in 2:30 Full Match mode
            if (IsInAutoTransition)
            {
                autoTransitionRemaining = Mathf.Max(0f, autoTransitionRemaining - Time.deltaTime);
                if (autoTransitionRemaining <= 0f)
                {
                    BeginFullMatchTeleOpAfterAuto();
                }
                return;
            }

            elapsedMatchTime += Time.deltaTime;

            if (IsInAutoPeriod)
            {
                remainingMatchTime = Mathf.Max(0f, BioBuzzAutoPlanner.AutoDurationSeconds - elapsedMatchTime);
                UpdateAutoTelemetry();

                if (remainingMatchTime <= 0f)
                {
                    CompleteAutoPeriod();
                    return;
                }
            }
            else if (IsTimedMode)
            {
                remainingMatchTime = Mathf.Max(0f, teleOpDurationSeconds - elapsedMatchTime);

                if (!endgameAlertFired && remainingMatchTime <= 30f && remainingMatchTime > 0f)
                {
                    endgameAlertFired = true;
                    audioManager?.PlayEndgameWarning(endgameWarningSfx);
                    OnArenaNetworkEvent?.Invoke(NetEvtEndgame, 0, 0);
                }

                if (remainingMatchTime <= 0f)
                {
                    FinishTimedMatch();
                    return;
                }
            }

            if (NetworkRole == LanSessionRole.Solo)
            {
                if (IsAutoMode && IsInAutoPeriod && (ActiveSlotMask & 0x02) != 0)
                {
                    for (int s = 0; s <= 1; s++)
                    {
                        var sh = slotShooters[s];
                        if (sh != null && sh.gameObject.activeInHierarchy)
                        {
                            EvaluateRuleG407Overload(Time.deltaTime, slotIndex: s, sh);
                            if (CurrentPhase != MatchPhase.Playing) break;
                        }
                    }
                }
                else
                {
                    EvaluateRuleG407Overload(Time.deltaTime, slotIndex: 0, slotShooters[0] != null ? slotShooters[0] : robotShooter);
                }
            }
            else if (NetworkRole == LanSessionRole.HostRed && CurrentPhase == MatchPhase.Playing)
            {
                for (int s = 0; s < MaxRobotSlots; s++)
                {
                    if ((ActiveSlotMask & (1 << s)) == 0) continue;
                    var sh = slotShooters[s];
                    if (sh != null && sh.gameObject.activeInHierarchy)
                    {
                        EvaluateRuleG407Overload(Time.deltaTime, slotIndex: s, sh);
                        if (CurrentPhase != MatchPhase.Playing) break;
                    }
                }
            }

            if (CurrentPhase == MatchPhase.Playing && Time.time >= nextScoreEvalTime)
            {
                EvaluateLiveScore();
                nextScoreEvalTime = Time.time + 0.10f;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        public void ConfigureLanSession(LanSessionRole role, bool timedPk, int localSlot = 0, byte activeSlotMask = 0x05)
        {
            ResolveSceneReferences();
            EnsureFourSlotRobots();

            NetworkRole = role;
            IsLanPauseMenuOpen = false;
            Outcome = MatchOutcome.None;

            bool isClient = role == LanSessionRole.ClientBlue;
            bool isHost = role == LanSessionRole.HostRed;
            LocalSlotIndex = role == LanSessionRole.Solo ? 0 : Mathf.Clamp(localSlot, 0, MaxRobotSlots - 1);
            ActiveSlotMask = role == LanSessionRole.Solo ? (byte)0x01 : activeSlotMask;

            if (redHive != null) redHive.SetNetworkReplicaMode(isClient);
            if (blueHive != null) blueHive.SetNetworkReplicaMode(isClient);
            if (fieldResetController != null) fieldResetController.SetClientBallKinematicMode(isClient);

            for (int s = 0; s < MaxRobotSlots; s++)
            {
                var drv = slotDrives[s];
                var sht = slotShooters[s];
                if (drv == null) continue;

                bool active = (ActiveSlotMask & (1 << s)) != 0;
                if (!active && !isClient)
                {
                    sht?.ReleaseAllBallsForReset();
                }
                drv.gameObject.SetActive(active);
                if (!isClient)
                {
                    drv.SetSpawnPose(SlotSpawnPositions[s], Quaternion.Euler(0f, SlotSpawnYaws[s], 0f), SlotSpawnYaws[s]);
                }

                if (isClient)
                {
                    drv.SetNetworkReplicaMode(true);
                    drv.ControlSource = RobotControlSource.NetworkReplica;
                    drv.IsLocalAudioOwner = false;
                    if (sht != null)
                    {
                        sht.SetNetworkReplicaMode(true);
                        sht.ControlSource = RobotControlSource.NetworkReplica;
                        sht.LocalAudioEnabled = false;
                    }
                }
                else if (isHost)
                {
                    bool isLocalHostRobot = (s == LocalSlotIndex);
                    drv.SetNetworkReplicaMode(false);
                    drv.ControlSource = isLocalHostRobot ? RobotControlSource.LocalHardware : RobotControlSource.RemoteInjected;
                    drv.IsLocalAudioOwner = isLocalHostRobot;
                    drv.ResetRemoteEdgeState();
                    if (sht != null)
                    {
                        sht.SetNetworkReplicaMode(false);
                        sht.ControlSource = isLocalHostRobot ? RobotControlSource.LocalHardware : RobotControlSource.RemoteInjected;
                        sht.LocalAudioEnabled = isLocalHostRobot;
                        sht.ResetRemoteEdgeState();
                    }
                }
                else
                {
                    // Solo mode (slot 0 only)
                    drv.SetNetworkReplicaMode(false);
                    drv.ControlSource = RobotControlSource.LocalHardware;
                    drv.IsLocalAudioOwner = (s == 0);
                    drv.ResetRemoteEdgeState();
                    if (sht != null)
                    {
                        sht.SetNetworkReplicaMode(false);
                        sht.ControlSource = RobotControlSource.LocalHardware;
                        sht.LocalAudioEnabled = (s == 0);
                        sht.ResetRemoteEdgeState();
                    }
                }

                // Show floating beacon above ONLY the local player's robot during LAN play (prevents 2v2 teammate mix-up!)
                drv.SetLocalPlayerMarkerVisible(role != LanSessionRole.Solo && active && s == LocalSlotIndex, isBlueAlliance: s >= 2);
            }

            if (role != LanSessionRole.Solo)
            {
                CurrentMode = timedPk ? GameMode.LanPkTimed : GameMode.LanPkFree;
            }

            if (cameraRig != null)
            {
                Transform follow = LocalRobotDrive != null ? LocalRobotDrive.transform : null;
                cameraRig.SetFollowTarget(follow, isBlueAlliance: LocalPlayerIsBlue);
            }

            audioManager?.SetAudioFollowRobot(LocalRobotDrive, LocalRobotShooter);
        }

        public void StartLanMatchAsHost(bool timedPk, int localSlot = 0, byte activeSlotMask = 0x05)
        {
            Time.timeScale = 1f;
            PlayUiConfirm();
            ConfigureLanSession(LanSessionRole.HostRed, timedPk, localSlot, activeSlotMask);
            ResetMatchStateAndField(applyDriverCamera: false);
            if (cameraRig != null)
            {
                cameraRig.SetPreset(LocalPlayerIsBlue ? ArenaCameraRig.CameraPreset.BlueDriverStation : ArenaCameraRig.CameraPreset.RedDriverStation);
            }

            if (timedPk)
            {
                CurrentPhase = MatchPhase.Countdown;
                countdownRemaining = countdownSeconds;
                lastCountdownWhole = Mathf.CeilToInt(countdownSeconds) + 1;
                SetGameplayInputLocked(true);
                OnPhaseChanged?.Invoke(CurrentPhase);
            }
            else
            {
                BeginActivePlay();
            }
        }

        public void ApplyClientNetworkMatchState(
            GameMode mode,
            MatchPhase phase,
            float clockSec,
            float countdownSec,
            MatchOutcome outcome,
            int redTips,
            int redPenaltyBonus,
            int redRaisedCells,
            int redGarden,
            int redParkedCount,
            int redFouls,
            int redCards,
            bool redOverloaded,
            float redNextFoulSec,
            int blueTips,
            int bluePenaltyFromRed,
            int blueRaisedCells,
            int blueGarden,
            int blueParkedCount,
            int blueFouls,
            int blueCards,
            bool blueOverloaded,
            float blueNextFoulSec)
        {
            MatchPhase prevPhase = CurrentPhase;
            CurrentMode = mode;
            Outcome = outcome;

            if (IsTimedMode)
            {
                remainingMatchTime = clockSec;
                elapsedMatchTime = Mathf.Max(0f, teleOpDurationSeconds - clockSec);
            }
            else
            {
                elapsedMatchTime = clockSec;
                remainingMatchTime = teleOpDurationSeconds;
            }
            countdownRemaining = countdownSec;

            HiveTipCount = redTips;
            RedPenaltyBonusPoints = redPenaltyBonus;
            RaisedCellBallCount = redRaisedCells;
            RedGardenBallCount = redGarden;
            RedParkedRobotCount = redParkedCount;
            redG407.MajorFoulCount = redFouls;
            redG407.YellowCardCount = redCards;
            redG407.IsOverloaded = redOverloaded;
            redG407.NextFoulRemaining = redNextFoulSec;

            BlueHiveTipCount = blueTips;
            OpponentPenaltyPoints = bluePenaltyFromRed;
            BlueRaisedCellBallCount = blueRaisedCells;
            BlueGardenBallCount = blueGarden;
            BlueParkedRobotCount = blueParkedCount;
            blueG407.MajorFoulCount = blueFouls;
            blueG407.YellowCardCount = blueCards;
            blueG407.IsOverloaded = blueOverloaded;
            blueG407.NextFoulRemaining = blueNextFoulSec;

            if (phase != prevPhase)
            {
                CurrentPhase = phase;
                if (phase == MatchPhase.Countdown || (phase == MatchPhase.Playing && prevPhase == MatchPhase.MainMenu))
                {
                    IsLanPauseMenuOpen = false;
                    if (cameraRig != null)
                    {
                        cameraRig.SetPreset(LocalPlayerIsBlue ? ArenaCameraRig.CameraPreset.BlueDriverStation : ArenaCameraRig.CameraPreset.RedDriverStation);
                    }
                }
                else if (phase == MatchPhase.Finished)
                {
                    IsLanPauseMenuOpen = false;
                }
                else if (phase == MatchPhase.MainMenu)
                {
                    IsLanPauseMenuOpen = false;
                    if (cameraRig != null)
                    {
                        cameraRig.SetPreset(ArenaCameraRig.CameraPreset.MainMenuShowcase);
                    }
                }

                SetGameplayInputLocked(phase != MatchPhase.Playing || IsLanPauseMenuOpen);
                OnPhaseChanged?.Invoke(CurrentPhase);
                if (phase == MatchPhase.Finished)
                {
                    OnMatchFinished?.Invoke();
                }
            }
        }

        public void ApplyMidMatchActiveSlotMask(byte newActiveMask)
        {
            byte prevMask = ActiveSlotMask;
            ActiveSlotMask = newActiveMask;
            bool isClient = NetworkRole == LanSessionRole.ClientBlue;
            for (int s = 0; s < MaxRobotSlots; s++)
            {
                bool wasActive = (prevMask & (1 << s)) != 0;
                bool nowActive = (newActiveMask & (1 << s)) != 0;
                if (wasActive == nowActive) continue;
                var drv = slotDrives[s];
                var sht = slotShooters[s];
                if (!nowActive && !isClient)
                {
                    sht?.ReleaseAllBallsForReset();
                    drv?.ResetRemoteEdgeState();
                    sht?.ResetRemoteEdgeState();
                }
                if (drv != null) drv.gameObject.SetActive(nowActive);
            }
        }

        public void HandleClientArenaEvent(byte evtType, byte arg1, byte arg2)
        {
            switch (evtType)
            {
                case NetEvtCountdownBeep:
                    audioManager?.PlayCountdownBeep(GetCountdownClip(arg1));
                    break;
                case NetEvtMatchStart:
                    audioManager?.PlayMatchStart(matchStartSfx);
                    break;
                case NetEvtEndgame:
                    audioManager?.PlayEndgameWarning(endgameWarningSfx);
                    break;
                case NetEvtMatchEnd:
                    audioManager?.PlayMatchEnd(matchEndSfx);
                    break;
                case NetEvtHiveTip:
                    bool tipIsRed = arg1 != 0;
                    audioManager?.PlayHiveTip(hiveTipSfx);
                    OnAllianceHiveTipScored?.Invoke(tipIsRed, arg2);
                    if (!tipIsRed || !LocalPlayerIsBlue) OnHiveTipScored?.Invoke(arg2);
                    break;
                case NetEvtOverloadWarn:
                {
                    int slotIdx = arg1;
                    int controlled = arg2 & 0x0F;
                    var src = (ControlViolationSource)((arg2 >> 4) & 0x0F);
                    if (slotIdx == LocalSlotIndex)
                    {
                        audioManager?.PlayRefereeAlarm();
                        OnRefereeAlert?.Invoke(RefereeAlertLevel.Warning, BioBuzzLocalization.F(GetOverloadWarnLocKey(src), controlled, 4));
                    }
                    break;
                }
                case NetEvtMajorFoul:
                {
                    bool isRed = arg1 != 0;
                    string offender = BioBuzzLocalization.T(isRed ? "ref_side_red" : "ref_side_blue");
                    string beneficiary = BioBuzzLocalization.T(isRed ? "ref_ally_blue" : "ref_ally_red");
                    audioManager?.PlayRefereeWhistle();
                    OnRefereeAlert?.Invoke(RefereeAlertLevel.MajorFoul, BioBuzzLocalization.F("ref_major", offender, arg2, 4, beneficiary, MajorFoulPointValue));
                    break;
                }
                case NetEvtYellowCard:
                {
                    bool isRed = arg1 != 0;
                    string offender = BioBuzzLocalization.T(isRed ? "ref_side_red" : "ref_side_blue");
                    string beneficiary = BioBuzzLocalization.T(isRed ? "ref_ally_blue" : "ref_ally_red");
                    audioManager?.PlayRefereeWhistle();
                    OnRefereeAlert?.Invoke(RefereeAlertLevel.YellowCard, BioBuzzLocalization.F("ref_yellow", offender, arg2, 4, beneficiary, MajorFoulPointValue));
                    break;
                }
                case NetEvtRedCardDQ:
                {
                    bool isRed = arg1 != 0;
                    string offender = BioBuzzLocalization.T(isRed ? "ref_side_red" : "ref_side_blue");
                    string beneficiary = BioBuzzLocalization.T(isRed ? "ref_ally_blue" : "ref_ally_red");
                    string winner = BioBuzzLocalization.T(isRed ? "ref_side_blue" : "ref_side_red");
                    audioManager?.PlayRefereeWhistle();
                    OnRefereeAlert?.Invoke(
                        RefereeAlertLevel.RedCard,
                        CurrentMode == GameMode.LanPkTimed
                            ? BioBuzzLocalization.F("ref_red_pk", offender, winner)
                            : BioBuzzLocalization.F("ref_red_solo", arg2, 4, beneficiary, MajorFoulPointValue));
                    break;
                }
            }
        }

        public void ShowMainMenu(bool snapCamera = false)
        {
            StopAutoFollowers(releaseRed1ToLocal: true);
            RestoreSoloSingleSlotIfNeeded();
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;
            if (!snapCamera) PlayUiClick();
            if (NetworkRole != LanSessionRole.Solo)
            {
                ConfigureLanSession(LanSessionRole.Solo, false);
            }
            IsLanPauseMenuOpen = false;
            CurrentPhase = MatchPhase.MainMenu;
            SetGameplayInputLocked(true);

            if (cameraRig != null)
            {
                if (snapCamera) cameraRig.SnapToPreset(ArenaCameraRig.CameraPreset.MainMenuShowcase);
                else cameraRig.SetPreset(ArenaCameraRig.CameraPreset.MainMenuShowcase);
            }

            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void ShowMatchSetup(GameMode? mode = null)
        {
            StopAutoFollowers(releaseRed1ToLocal: true);
            RestoreSoloSingleSlotIfNeeded();
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;
            PlayUiClick();
            if (mode.HasValue)
            {
                CurrentMode = mode.Value;
            }

            ResetMatchStateAndField(applyDriverCamera: false);
            CurrentPhase = MatchPhase.MatchSetup;
            SetGameplayInputLocked(true);

            if (cameraRig != null)
            {
                cameraRig.SetPreset(ArenaCameraRig.CameraPreset.RobotShowcase);
            }

            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void SetSelectedMode(GameMode mode)
        {
            PlayUiClick();
            CurrentMode = mode;
        }

        public void StartSelectedMatch()
        {
            if (CurrentMode == GameMode.TimedChallenge)
            {
                StartTimedChallenge();
            }
            else
            {
                StartFreePractice();
            }
        }

        public void StartFreePractice()
        {
            StopAutoFollowers(releaseRed1ToLocal: true);
            RestoreSoloSingleSlotIfNeeded();
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;
            PlayUiConfirm();
            if (NetworkRole != LanSessionRole.Solo) ConfigureLanSession(LanSessionRole.Solo, false);
            CurrentMode = GameMode.FreePractice;
            ResetMatchStateAndField(applyDriverCamera: true);
            BeginActivePlay();
        }

        public void StartTimedChallenge()
        {
            StopAutoFollowers(releaseRed1ToLocal: true);
            RestoreSoloSingleSlotIfNeeded();
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;
            PlayUiConfirm();
            if (NetworkRole != LanSessionRole.Solo) ConfigureLanSession(LanSessionRole.Solo, false);
            CurrentMode = GameMode.TimedChallenge;
            ResetMatchStateAndField(applyDriverCamera: true);

            CurrentPhase = MatchPhase.Countdown;
            countdownRemaining = countdownSeconds;
            lastCountdownWhole = Mathf.CeilToInt(countdownSeconds) + 1;
            SetGameplayInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void SetActiveAutoPlan(BioBuzzAutoPlanData plan, bool save = true)
        {
            if (plan == null) return;
            ActiveAutoPlan = plan;
            if (save) BioBuzzAutoPlanner.SavePlan(plan);
        }

        public void CycleAutoPlaybackSpeed()
        {
            if (CurrentMode != GameMode.AutoSandbox || CurrentPhase != MatchPhase.Playing) return;
            PlayUiClick();
            if (AutoPlaybackSpeed < 0.75f) AutoPlaybackSpeed = 1f;
            else if (AutoPlaybackSpeed < 1.5f) AutoPlaybackSpeed = 2f;
            else AutoPlaybackSpeed = 0.5f;
            Time.timeScale = AutoPlaybackSpeed;
        }

        public void StartAutoSandbox()
        {
            StartAutoMode(fullMatch230: false);
        }

        public void StartFullMatch230()
        {
            StartAutoMode(fullMatch230: true);
        }

        private void StartAutoMode(bool fullMatch230)
        {
            StopAutoFollowers(releaseRed1ToLocal: false);
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;
            PlayUiConfirm();
            if (NetworkRole != LanSessionRole.Solo) ConfigureLanSession(LanSessionRole.Solo, false);
            if (ActiveAutoPlan == null) ActiveAutoPlan = BioBuzzAutoPlanner.LoadSavedOrDefault();
            BioBuzzAutoPlanner.SavePlan(ActiveAutoPlan);

            CurrentMode = fullMatch230 ? GameMode.FullMatch230 : GameMode.AutoSandbox;
            bool red2On = ActiveAutoPlan.red2 != null && ActiveAutoPlan.red2.enabled &&
                          ActiveAutoPlan.red2.waypoints != null && ActiveAutoPlan.red2.waypoints.Count > 0;
            ActiveSlotMask = red2On ? (byte)0x03 : (byte)0x01;
            LocalSlotIndex = 0;

            EnsureSlotRobotVariant(0, ActiveAutoPlan.red1.robotVariant, resetBallsAfterSwap: false);
            if (red2On)
            {
                EnsureSlotRobotVariant(1, ActiveAutoPlan.red2.robotVariant, resetBallsAfterSwap: false);
            }
            for (int s = 0; s < MaxRobotSlots; s++)
            {
                bool active = (ActiveSlotMask & (1 << s)) != 0;
                if (slotDrives[s] != null) slotDrives[s].gameObject.SetActive(active);
                for (int v = 0; v < RobotVariantCount; v++)
                {
                    if (slotDrivesByVariant[s, v] != null && slotDrivesByVariant[s, v] != slotDrives[s])
                    {
                        slotDrivesByVariant[s, v].gameObject.SetActive(false);
                    }
                }
            }

            BioBuzzKeybinds.ActiveRobotVariant = ActiveAutoPlan.red1.robotVariant;
            if (cameraRig != null && slotDrives[0] != null)
            {
                cameraRig.SetFollowTarget(slotDrives[0].transform, isBlueAlliance: false);
            }
            audioManager?.SetAudioFollowRobot(slotDrives[0], slotShooters[0]);

            ResetMatchStateAndField(applyDriverCamera: true);
            PositionAutoRobotsAtPlanStarts();

            CurrentPhase = MatchPhase.Countdown;
            countdownRemaining = countdownSeconds;
            lastCountdownWhole = Mathf.CeilToInt(countdownSeconds) + 1;
            SetGameplayInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        private void PositionAutoRobotsAtPlanStarts()
        {
            if (ActiveAutoPlan == null) return;
            if (slotDrives[0] != null && ActiveAutoPlan.red1 != null && ActiveAutoPlan.red1.waypoints.Count > 0)
            {
                AutoWaypoint w0 = ActiveAutoPlan.red1.waypoints[0];
                slotDrives[0].SetFieldCentric(true);
                slotDrives[0].ResetPose(new Vector3(w0.x, 0.002f, w0.z), Quaternion.Euler(0f, w0.headingDeg, 0f));
                slotShooters[0]?.ReloadPreloadBalls();
            }
            if ((ActiveSlotMask & 0x02) != 0 && slotDrives[1] != null && ActiveAutoPlan.red2 != null && ActiveAutoPlan.red2.waypoints.Count > 0)
            {
                AutoWaypoint w0 = ActiveAutoPlan.red2.waypoints[0];
                slotDrives[1].SetFieldCentric(true);
                slotDrives[1].ResetPose(new Vector3(w0.x, 0.002f, w0.z), Quaternion.Euler(0f, w0.headingDeg, 0f));
                slotShooters[1]?.ReloadPreloadBalls();
            }
        }

        private void StopAutoFollowers(bool releaseRed1ToLocal)
        {
            if (autoFollowerRed1 != null)
            {
                autoFollowerRed1.OnRobotCollision -= HandleAutoRobotCollision;
                autoFollowerRed1.StopRoutine(releaseToLocalHardware: releaseRed1ToLocal);
            }
            if (autoFollowerRed2 != null)
            {
                autoFollowerRed2.OnRobotCollision -= HandleAutoRobotCollision;
                autoFollowerRed2.StopRoutine(releaseToLocalHardware: false);
            }
            IsInAutoPeriod = false;
            IsInAutoTransition = false;
            autoTransitionRemaining = 0f;
        }

        private void RestoreSoloSingleSlotIfNeeded()
        {
            if (NetworkRole != LanSessionRole.Solo) return;
            bool wasMulti = ActiveSlotMask != 0x01;
            ActiveSlotMask = 0x01;
            if (wasMulti)
            {
                for (int s = 1; s < MaxRobotSlots; s++)
                {
                    slotShooters[s]?.ReleaseAllBallsForReset();
                    if (slotDrives[s] != null) slotDrives[s].gameObject.SetActive(false);
                }
            }
            EnsureSlotRobotVariant(0, SelectedRobotVariant, resetBallsAfterSwap: false);
            if (slotDrives[0] != null)
            {
                slotDrives[0].SetSpawnPose(SlotSpawnPositions[0], Quaternion.Euler(0f, SlotSpawnYaws[0], 0f), SlotSpawnYaws[0]);
                slotDrives[0].ControlSource = RobotControlSource.LocalHardware;
            }
            if (slotShooters[0] != null)
            {
                slotShooters[0].ControlSource = RobotControlSource.LocalHardware;
            }
            BioBuzzKeybinds.ActiveRobotVariant = SelectedRobotVariant;
        }

        private void HandleAutoRobotCollision(float timeSec, Vector3 worldPos)
        {
            AutoCollisionCount++;
            if (AutoFirstCollisionTime < 0f) AutoFirstCollisionTime = timeSec;
            audioManager?.PlayRefereeAlarm();
        }

        private void UpdateAutoTelemetry()
        {
            int left = 0;
            if (autoFollowerRed1 != null && autoFollowerRed1.HasLeftWall) left++;
            if ((ActiveSlotMask & 0x02) != 0 && autoFollowerRed2 != null && autoFollowerRed2.HasLeftWall) left++;
            AutoLeaveRobotCount = left;
        }

        private void CompleteAutoPeriod()
        {
            IsInAutoPeriod = false;
            autoCompletedThisMatch = true;
            UpdateAutoTelemetry();
            EvaluateLiveScore();
            AutoParkRobotCount = RedParkedRobotCount;

            StopAutoFollowers(releaseRed1ToLocal: false);
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;

            if (CurrentMode == GameMode.AutoSandbox)
            {
                FinishTimedMatch();
                return;
            }

            // FullMatch230: brief 2.5s transition -> TeleOp 3-bell -> Player takes Red 1 control for 2:00 TeleOp!
            IsInAutoTransition = true;
            autoTransitionRemaining = 2.5f;
            SetGameplayInputLocked(true);
            audioManager?.PlayToggle(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        private void BeginFullMatchTeleOpAfterAuto()
        {
            IsInAutoTransition = false;
            autoTransitionRemaining = 0f;
            elapsedMatchTime = 0f;
            remainingMatchTime = teleOpDurationSeconds;
            endgameAlertFired = false;

            // Release Red 1 to player PS5/Keyboard; keep Red 2 safely locked/parked at its Auto end pose!
            if (slotDrives[0] != null)
            {
                slotDrives[0].ControlSource = RobotControlSource.LocalHardware;
                slotDrives[0].SetFieldCentric(true);
                slotDrives[0].InputLocked = false;
            }
            if (slotShooters[0] != null)
            {
                slotShooters[0].ControlSource = RobotControlSource.LocalHardware;
                if (slotShooters[0].RobotVariant == VespaRobotVariant.VespaGen2Tornado)
                {
                    slotShooters[0].SetAutoAim(true);
                }
                slotShooters[0].FlywheelsArmed = true;
                slotShooters[0].InputLocked = false;
            }
            if (slotDrives[1] != null)
            {
                slotDrives[1].ControlSource = RobotControlSource.RemoteInjected;
                slotDrives[1].InputLocked = true;
            }
            if (slotShooters[1] != null)
            {
                slotShooters[1].ControlSource = RobotControlSource.RemoteInjected;
                slotShooters[1].FlywheelsArmed = false;
                slotShooters[1].InputLocked = true;
            }
            if (cameraRig != null) cameraRig.InputLocked = false;

            audioManager?.PlayMatchStart(matchStartSfx);
            EvaluateLiveScore();
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void PauseMatch()
        {
            if (CurrentPhase != MatchPhase.Playing && CurrentPhase != MatchPhase.Countdown)
            {
                return;
            }
            PlayUiClick();
            if (IsLanMode)
            {
                // Never freeze Time.timeScale in LAN multiplayer! Open local pause menu & lock only local input.
                IsLanPauseMenuOpen = true;
                SetLocalInputLockedOnly(true);
                OnPhaseChanged?.Invoke(CurrentPhase);
                return;
            }
            phaseBeforePause = CurrentPhase;
            CurrentPhase = MatchPhase.Paused;
            Time.timeScale = 0f;
            SetGameplayInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void ResumeMatch()
        {
            if (IsLanMode)
            {
                if (!IsLanPauseMenuOpen) return;
                PlayUiClick();
                IsLanPauseMenuOpen = false;
                SetLocalInputLockedOnly(CurrentPhase != MatchPhase.Playing);
                OnPhaseChanged?.Invoke(CurrentPhase);
                return;
            }
            if (CurrentPhase != MatchPhase.Paused)
            {
                return;
            }
            PlayUiClick();
            if (phaseBeforePause == MatchPhase.Countdown)
            {
                Time.timeScale = 1f;
                CurrentPhase = MatchPhase.Countdown;
                SetGameplayInputLocked(true);
                OnPhaseChanged?.Invoke(CurrentPhase);
                return;
            }
            Time.timeScale = CurrentMode == GameMode.AutoSandbox ? AutoPlaybackSpeed : 1f;
            if (CurrentMode == GameMode.TimedChallenge && remainingMatchTime <= 0f)
            {
                StartTimedChallenge();
                return;
            }
            CurrentPhase = MatchPhase.Playing;
            if (CurrentMode == GameMode.FullMatch230 && !IsInAutoPeriod && !IsInAutoTransition)
            {
                if (slotDrives[0] != null) slotDrives[0].InputLocked = false;
                if (slotShooters[0] != null) { slotShooters[0].FlywheelsArmed = true; slotShooters[0].InputLocked = false; }
                if (slotDrives[1] != null) slotDrives[1].InputLocked = true;
                if (slotShooters[1] != null) { slotShooters[1].FlywheelsArmed = false; slotShooters[1].InputLocked = true; }
                if (cameraRig != null) cameraRig.InputLocked = false;
            }
            else if (!IsInAutoTransition)
            {
                SetGameplayInputLocked(false);
            }
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void RestartCurrentMode()
        {
            if (NetworkRole == LanSessionRole.HostRed)
            {
                StartLanMatchAsHost(CurrentMode == GameMode.LanPkTimed, LocalSlotIndex, ActiveSlotMask);
            }
            else if (CurrentMode == GameMode.AutoSandbox)
            {
                StartAutoSandbox();
            }
            else if (CurrentMode == GameMode.FullMatch230)
            {
                StartFullMatch230();
            }
            else if (CurrentMode == GameMode.TimedChallenge)
            {
                StartTimedChallenge();
            }
            else
            {
                StartFreePractice();
            }
        }

        public void ResetFieldInPlace()
        {
            if (NetworkRole == LanSessionRole.ClientBlue) return;
            PlayUiClick();
            if ((CurrentMode == GameMode.TimedChallenge || IsAutoMode) && CurrentPhase == MatchPhase.Playing)
            {
                RestartCurrentMode();
                return;
            }
            ResetMatchStateAndField(applyDriverCamera: false);
            EvaluateLiveScore();
        }

        public void SetPreferredCameraPreset(ArenaCameraRig.CameraPreset preset)
        {
            PlayUiClick();
            PreferredCameraPreset = preset;
            PlayerPrefs.SetInt(PreferredCamPrefsKey, (int)preset);
            PlayerPrefs.Save();

            if (CurrentPhase == MatchPhase.Playing && cameraRig != null)
            {
                cameraRig.SetPreset(preset);
            }
        }

        public void SetDriverStationFov(float fov)
        {
            float clamped = Mathf.Clamp(fov, 45f, 75f);
            if (cameraRig != null)
            {
                cameraRig.DriverStationFov = clamped;
            }
            PlayerPrefs.SetFloat(CameraFovPrefsKey, clamped);
            PlayerPrefs.Save();
        }

        public void SetShowFps(bool enabled)
        {
            ShowFps = enabled;
            PlayerPrefs.SetInt(ShowFpsPrefsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetMasterVolume(float volume01)
        {
            audioManager?.SetMasterVolume(volume01);
        }

        public void SetDisplayMode(DisplayWindowMode mode)
        {
            ApplyDisplaySettings(mode, ResolutionWidth, ResolutionHeight, save: true);
        }

        public void SetDisplayResolution(int width, int height)
        {
            ApplyDisplaySettings(DisplayMode, width, height, save: true);
        }

        public void ApplyDisplaySettings(DisplayWindowMode mode, int width, int height, bool save = true)
        {
            DisplayMode = mode;
            ResolutionWidth = Mathf.Clamp(width, 1024, 7680);
            ResolutionHeight = Mathf.Clamp(height, 600, 4320);

            if (save)
            {
                PlayerPrefs.SetInt(DisplayModePrefsKey, (int)DisplayMode);
                PlayerPrefs.SetInt(ResWidthPrefsKey, ResolutionWidth);
                PlayerPrefs.SetInt(ResHeightPrefsKey, ResolutionHeight);
                PlayerPrefs.Save();
            }

#if !UNITY_EDITOR
            FullScreenMode unityMode;
            switch (DisplayMode)
            {
                case DisplayWindowMode.ExclusiveFullScreen:
                    unityMode = FullScreenMode.ExclusiveFullScreen;
                    break;
                case DisplayWindowMode.BorderlessFullscreen:
                    unityMode = FullScreenMode.FullScreenWindow;
                    break;
                default:
                    unityMode = FullScreenMode.Windowed;
                    break;
            }
            Screen.SetResolution(ResolutionWidth, ResolutionHeight, unityMode);
#endif
        }

        private void BuildAvailableResolutions(out int nativeW, out int nativeH)
        {
            int maxW = Display.main != null && Display.main.systemWidth >= 1024 ? Display.main.systemWidth : Screen.currentResolution.width;
            int maxH = Display.main != null && Display.main.systemHeight >= 600 ? Display.main.systemHeight : Screen.currentResolution.height;
            if (maxW < 1024 || maxH < 600) { maxW = 1920; maxH = 1080; }
            nativeW = maxW;
            nativeH = maxH;

            var seen = new HashSet<long>();
            availableResolutions.Clear();

            void TryAdd(int w, int h)
            {
                if (w < 1024 || h < 600) return;
                if (w > maxW || h > maxH) return;
                long key = ((long)w << 16) | (uint)h;
                if (seen.Add(key))
                {
                    availableResolutions.Add(new DisplayResolutionOption
                    {
                        Width = w,
                        Height = h,
                        Label = FormatResolutionLabel(w, h)
                    });
                }
            }

            TryAdd(maxW, maxH);

            Resolution[] sysRes = Screen.resolutions;
            if (sysRes != null)
            {
                for (int i = 0; i < sysRes.Length; i++)
                {
                    TryAdd(sysRes[i].width, sysRes[i].height);
                }
            }

            int[,] presets =
            {
                { 3840, 2160 }, { 3440, 1440 }, { 2560, 1600 }, { 2560, 1440 },
                { 2560, 1080 }, { 1920, 1200 }, { 1920, 1080 }, { 1680, 1050 },
                { 1600, 900  }, { 1440, 900  }, { 1366, 768  }, { 1280, 800  },
                { 1280, 720  }, { 1024, 768  }
            };
            for (int i = 0; i < presets.GetLength(0); i++)
            {
                TryAdd(presets[i, 0], presets[i, 1]);
            }

            availableResolutions.Sort((a, b) =>
            {
                int cmpW = b.Width.CompareTo(a.Width);
                return cmpW != 0 ? cmpW : b.Height.CompareTo(a.Height);
            });
        }

        public static string FormatResolutionLabel(int w, int h)
        {
            if (w <= 0 || h <= 0) return "1920 × 1080";
            float aspect = (float)w / h;
            string ratioTag;
            if (Mathf.Abs(aspect - 16f / 9f) < 0.03f) ratioTag = "16:9";
            else if (Mathf.Abs(aspect - 16f / 10f) < 0.03f) ratioTag = "16:10";
            else if (Mathf.Abs(aspect - 21f / 9f) < 0.08f) ratioTag = "21:9";
            else if (Mathf.Abs(aspect - 4f / 3f) < 0.03f) ratioTag = "4:3";
            else if (Mathf.Abs(aspect - 3f / 2f) < 0.03f) ratioTag = "3:2";
            else ratioTag = $"{aspect:0.0}:1";
            return $"{w} × {h}  ({ratioTag})";
        }

        public void ResetSettingsToDefaults()
        {
            PlayUiClick();
            PreferredCameraPreset = ArenaCameraRig.CameraPreset.RedDriverStation;
            ShowFps = true;
            audioManager?.SetMasterVolume(0.80f);
            if (cameraRig != null) cameraRig.DriverStationFov = 58f;
            var activeDrive = LocalRobotDrive ?? robotDrive;
            if (activeDrive != null)
            {
                activeDrive.SetFieldCentric(true);
                activeDrive.SlowModeMultiplier = 0.38f;
                activeDrive.StickDeadzone = 0.08f;
            }
            var activeShooter = LocalRobotShooter ?? robotShooter;
            if (activeShooter != null)
            {
                activeShooter.SetAutoAim(true);
            }

            BuildAvailableResolutions(out int natW, out int natH);
            ApplyDisplaySettings(DisplayWindowMode.ExclusiveFullScreen, natW, natH, save: true);

            PlayerPrefs.SetInt(PreferredCamPrefsKey, (int)PreferredCameraPreset);
            PlayerPrefs.SetFloat(CameraFovPrefsKey, 58f);
            PlayerPrefs.SetInt(ShowFpsPrefsKey, 1);
            BioBuzzKeybinds.ClearAll();
            PlayerPrefs.Save();
        }

        public void ClearScoreHistory()
        {
            PlayUiClick();
            BestTimedScore = 0;
            BestHiveTips = 0;
            MatchesCompleted = 0;
            scoreHistory.Clear();
            PlayerPrefs.DeleteKey(BestScorePrefsKey);
            PlayerPrefs.DeleteKey(BestTipsPrefsKey);
            PlayerPrefs.DeleteKey(MatchesCountPrefsKey);
            PlayerPrefs.DeleteKey(HistoryPrefsKey);
            PlayerPrefs.Save();
        }

        public void QuitApplication()
        {
            PlayUiClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void PlayUiClick()
        {
            audioManager?.PlayUiClick(uiClickSfx);
        }

        public void PlayUiConfirm()
        {
            audioManager?.PlayUiConfirm();
        }

        public void PlayUiBack()
        {
            audioManager?.PlayUiBack();
        }

        public void SetCameraPreset(ArenaCameraRig.CameraPreset preset)
        {
            PlayUiClick();
            if (cameraRig != null)
            {
                cameraRig.SetPreset(preset);
            }
        }

        private void BeginActivePlay()
        {
            CurrentPhase = MatchPhase.Playing;
            IsLanPauseMenuOpen = false;
            if (IsAutoMode && !autoCompletedThisMatch)
            {
                IsInAutoPeriod = true;
                IsInAutoTransition = false;
                elapsedMatchTime = 0f;
                remainingMatchTime = BioBuzzAutoPlanner.AutoDurationSeconds;
                SetGameplayInputLocked(false);

                if (slotDrives[0] != null)
                {
                    autoFollowerRed1 = slotDrives[0].GetComponent<BioBuzzAutoPathFollower>() ?? slotDrives[0].gameObject.AddComponent<BioBuzzAutoPathFollower>();
                    autoFollowerRed1.OnRobotCollision -= HandleAutoRobotCollision;
                    autoFollowerRed1.OnRobotCollision += HandleAutoRobotCollision;
                    autoFollowerRed1.BeginRoutine(slotDrives[0], slotShooters[0], ActiveAutoPlan?.red1);
                }
                if ((ActiveSlotMask & 0x02) != 0 && slotDrives[1] != null)
                {
                    autoFollowerRed2 = slotDrives[1].GetComponent<BioBuzzAutoPathFollower>() ?? slotDrives[1].gameObject.AddComponent<BioBuzzAutoPathFollower>();
                    autoFollowerRed2.OnRobotCollision -= HandleAutoRobotCollision;
                    autoFollowerRed2.BeginRoutine(slotDrives[1], slotShooters[1], ActiveAutoPlan?.red2);
                }
                Time.timeScale = CurrentMode == GameMode.AutoSandbox ? AutoPlaybackSpeed : 1f;
            }
            else
            {
                SetGameplayInputLocked(false);
            }
            audioManager?.PlayMatchStart(matchStartSfx);
            OnArenaNetworkEvent?.Invoke(NetEvtMatchStart, 0, 0);
            EvaluateLiveScore();
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void FinishTimedMatch()
        {
            EvaluateLiveScore();
            MatchOutcome decided = MatchOutcome.None;
            if (IsLanMode)
            {
                if (HasRedCard && !BlueHasRedCard) decided = MatchOutcome.BlueWinByRedDQ;
                else if (BlueHasRedCard && !HasRedCard) decided = MatchOutcome.RedWinByBlueDQ;
                else if (TotalScore > BlueTotalScore) decided = MatchOutcome.RedWinByScore;
                else if (BlueTotalScore > TotalScore) decided = MatchOutcome.BlueWinByScore;
                else decided = MatchOutcome.Draw;
            }
            FinishMatchWithOutcome(decided);
        }

        public void FinishMatchWithOutcome(MatchOutcome outcome)
        {
            StopAutoFollowers(releaseRed1ToLocal: false);
            Time.timeScale = 1f;
            AutoPlaybackSpeed = 1f;
            EvaluateLiveScore();
            Outcome = outcome;
            CurrentPhase = MatchPhase.Finished;
            IsLanPauseMenuOpen = false;
            if (outcome == MatchOutcome.None || outcome == MatchOutcome.RedWinByScore || outcome == MatchOutcome.BlueWinByScore || outcome == MatchOutcome.Draw)
            {
                remainingMatchTime = 0f;
            }
            SetGameplayInputLocked(true);

            // Solo 2:00 TeleOp or 2:30 Full Match records to local personal leaderboard; AutoSandbox & LAN PK skip solo leaderboard
            if (!IsLanMode && CurrentMode != GameMode.AutoSandbox)
            {
                int finalScore = TotalScore;
                IsNewBestScore = !HasRedCard && finalScore > BestTimedScore;
                if (IsNewBestScore)
                {
                    BestTimedScore = finalScore;
                    PlayerPrefs.SetInt(BestScorePrefsKey, BestTimedScore);
                }

                if (!HasRedCard && HiveTipCount > BestHiveTips)
                {
                    BestHiveTips = HiveTipCount;
                    PlayerPrefs.SetInt(BestTipsPrefsKey, BestHiveTips);
                }

                MatchesCompleted++;
                PlayerPrefs.SetInt(MatchesCountPrefsKey, MatchesCompleted);

                if (!HasRedCard)
                {
                    RecordScoreEntry(new ScoreRecord
                    {
                        FinalScore = finalScore,
                        HiveTips = HiveTipCount,
                        EndOfMatchBonus = EndOfMatchBonus,
                        Timestamp = DateTime.Now.ToString("MM-dd HH:mm")
                    });
                }

                PlayerPrefs.Save();
            }
            else
            {
                IsNewBestScore = false;
            }

            audioManager?.PlayMatchEnd(matchEndSfx);
            OnArenaNetworkEvent?.Invoke(NetEvtMatchEnd, (byte)outcome, 0);
            OnPhaseChanged?.Invoke(CurrentPhase);
            OnMatchFinished?.Invoke();
        }

        private void ResetMatchStateAndField(bool applyDriverCamera)
        {
            elapsedMatchTime = 0f;
            remainingMatchTime = IsAutoMode ? BioBuzzAutoPlanner.AutoDurationSeconds : teleOpDurationSeconds;
            IsInAutoPeriod = false;
            IsInAutoTransition = false;
            autoTransitionRemaining = 0f;
            autoCompletedThisMatch = false;
            AutoLeaveRobotCount = 0;
            AutoParkRobotCount = 0;
            AutoCollisionCount = 0;
            AutoFirstCollisionTime = -1f;
            Outcome = MatchOutcome.None;
            IsLanPauseMenuOpen = false;
            HiveTipCount = 0;
            RedPenaltyBonusPoints = 0;
            BlueHiveTipCount = 0;
            OpponentPenaltyPoints = 0;
            redG407.Reset();
            blueG407.Reset();
            for (int s = 0; s < MaxRobotSlots; s++) slotOverload[s].Reset();
            lastKnownRedTipCount = 0;
            lastKnownBlueTipCount = 0;
            RaisedCellBallCount = 0;
            RedGardenBallCount = 0;
            RedParkedRobotCount = 0;
            BlueRaisedCellBallCount = 0;
            BlueGardenBallCount = 0;
            BlueParkedRobotCount = 0;
            IsNewBestScore = false;
            endgameAlertFired = false;

            if (fieldResetController != null)
            {
                audioManager?.SuppressBallImpactsBriefly(0.65f);
                fieldResetController.ResetField();
            }

            if (applyDriverCamera && cameraRig != null)
            {
                cameraRig.SetPreset(PreferredCameraPreset);
            }
        }

        private void EvaluateLiveScore()
        {
            // 1. Red & Blue Hive Tips (+20 pts each) + Raised Cell balls (+2 pts each end-of-match)
            if (redHive != null)
            {
                if (redHive.TipCount > lastKnownRedTipCount)
                {
                    lastKnownRedTipCount = redHive.TipCount;
                    HiveTipCount = redHive.TipCount;
                    audioManager?.PlayHiveTip(hiveTipSfx);
                    OnArenaNetworkEvent?.Invoke(NetEvtHiveTip, 1, (byte)HiveTipCount);
                    OnAllianceHiveTipScored?.Invoke(true, HiveTipCount);
                    OnHiveTipScored?.Invoke(HiveTipCount);
                }
                else
                {
                    HiveTipCount = Mathf.Max(HiveTipCount, redHive.TipCount);
                }

                RaisedCellBallCount = redHive.RaisedBallCount;
            }

            if (blueHive != null)
            {
                if (blueHive.TipCount > lastKnownBlueTipCount)
                {
                    lastKnownBlueTipCount = blueHive.TipCount;
                    BlueHiveTipCount = blueHive.TipCount;
                    audioManager?.PlayHiveTip(hiveTipSfx);
                    OnArenaNetworkEvent?.Invoke(NetEvtHiveTip, 0, (byte)BlueHiveTipCount);
                    OnAllianceHiveTipScored?.Invoke(false, BlueHiveTipCount);
                }
                else
                {
                    BlueHiveTipCount = Mathf.Max(BlueHiveTipCount, blueHive.TipCount);
                }

                BlueRaisedCellBallCount = blueHive.RaisedBallCount;
            }

            // 2. Red Garden (Tile A1: x in [-1.8288, -1.2192], z in [-1.8288, -1.2192])
            //    Blue Garden (Tile F6: x in [+1.2192, +1.8288], z in [+1.2192, +1.8288])
            float redGardenMinX = -HalfField;
            float redGardenMaxX = -HalfField + TileSize;
            float redGardenMinZ = -HalfField;
            float redGardenMaxZ = -HalfField + TileSize;

            float blueGardenMinX = HalfField - TileSize;
            float blueGardenMaxX = HalfField;
            float blueGardenMinZ = HalfField - TileSize;
            float blueGardenMaxZ = HalfField;

            int redGardenCount = 0;
            int blueGardenCount = 0;
            for (int i = 0; i < scoringBalls.Count; i++)
            {
                Rigidbody rb = scoringBalls[i];
                if (rb == null || rb.isKinematic) continue;
                Vector3 p = rb.position;
                if (p.y > 0.22f) continue;

                if (p.x >= redGardenMinX && p.x <= redGardenMaxX &&
                    p.z >= redGardenMinZ && p.z <= redGardenMaxZ)
                {
                    redGardenCount++;
                }
                else if (p.x >= blueGardenMinX && p.x <= blueGardenMaxX &&
                         p.z >= blueGardenMinZ && p.z <= blueGardenMaxZ)
                {
                    blueGardenCount++;
                }
            }
            RedGardenBallCount = redGardenCount;
            BlueGardenBallCount = blueGardenCount;

            // 3. Red Loading Zone Park (Tile A5) & Blue Loading Zone Park (Tile F2) = +5 pts per parked robot (up to +10 in 2v2!)
            float pad = 0.18f;
            float redLoadMinX = -HalfField - pad;
            float redLoadMaxX = -HalfField + TileSize + pad;
            float redLoadMinZ = -HalfField + TileSize * 4f - pad;
            float redLoadMaxZ = -HalfField + TileSize * 5f + pad;

            int redParked = 0;
            for (int s = 0; s <= 1; s++)
            {
                var drv = slotDrives[s] != null ? slotDrives[s] : (s == 0 ? robotDrive : null);
                if (drv == null || !drv.gameObject.activeInHierarchy) continue;
                Vector3 rp = drv.transform.position;
                if (rp.x >= redLoadMinX && rp.x <= redLoadMaxX && rp.z >= redLoadMinZ && rp.z <= redLoadMaxZ)
                {
                    redParked++;
                }
            }
            RedParkedRobotCount = redParked;

            float blueLoadMinX = HalfField - TileSize - pad;
            float blueLoadMaxX = HalfField + pad;
            float blueLoadMinZ = -HalfField + TileSize - pad;
            float blueLoadMaxZ = -HalfField + TileSize * 2f + pad;

            int blueParked = 0;
            for (int s = 2; s <= 3; s++)
            {
                var drv = slotDrives[s] != null ? slotDrives[s] : (s == 2 ? blueRobotDrive : null);
                if (drv == null || !drv.gameObject.activeInHierarchy) continue;
                Vector3 bp = drv.transform.position;
                if (bp.x >= blueLoadMinX && bp.x <= blueLoadMaxX && bp.z >= blueLoadMinZ && bp.z <= blueLoadMaxZ)
                {
                    blueParked++;
                }
            }
            BlueParkedRobotCount = blueParked;
        }

        private void SetGameplayInputLocked(bool locked)
        {
            bool keepFlywheelsArmed = CurrentPhase == MatchPhase.Countdown ||
                                      CurrentPhase == MatchPhase.Playing ||
                                      CurrentPhase == MatchPhase.Paused;
            for (int s = 0; s < MaxRobotSlots; s++)
            {
                if (slotDrives[s] != null) slotDrives[s].InputLocked = locked;
                if (slotShooters[s] != null)
                {
                    slotShooters[s].FlywheelsArmed = keepFlywheelsArmed;
                    slotShooters[s].InputLocked = locked;
                }
                for (int v = 0; v < RobotVariantCount; v++)
                {
                    if (slotDrivesByVariant[s, v] != null && slotDrivesByVariant[s, v] != slotDrives[s])
                    {
                        slotDrivesByVariant[s, v].InputLocked = true;
                    }
                    if (slotShootersByVariant[s, v] != null && slotShootersByVariant[s, v] != slotShooters[s])
                    {
                        slotShootersByVariant[s, v].FlywheelsArmed = false;
                        slotShootersByVariant[s, v].InputLocked = true;
                    }
                }
            }
            if (robotDrive != null && robotDrive == slotDrives[0]) robotDrive.InputLocked = locked;
            if (robotShooter != null && robotShooter == slotShooters[0])
            {
                robotShooter.FlywheelsArmed = keepFlywheelsArmed;
                robotShooter.InputLocked = locked;
            }
            if (cameraRig != null) cameraRig.InputLocked = locked;
        }

        private void SetLocalInputLockedOnly(bool locked)
        {
            if (NetworkRole == LanSessionRole.ClientBlue)
            {
                if (cameraRig != null) cameraRig.InputLocked = locked;
            }
            else
            {
                var drv = LocalRobotDrive;
                var sht = LocalRobotShooter;
                if (drv != null) drv.InputLocked = locked;
                if (sht != null) sht.InputLocked = locked;
                if (cameraRig != null) cameraRig.InputLocked = locked;
            }
        }

        public void SetSelectedRobotVariant(VespaRobotVariant variant, bool playSound = true)
        {
            if (playSound) PlayUiClick();
            SelectedRobotVariant = variant;
            BioBuzzKeybinds.ActiveRobotVariant = variant;
            PlayerPrefs.SetInt(RobotVariantPrefsKey, (int)variant);
            PlayerPrefs.Save();

            if (NetworkRole == LanSessionRole.Solo)
            {
                bool inMenuOrSetup = CurrentPhase == MatchPhase.MainMenu || CurrentPhase == MatchPhase.MatchSetup;
                EnsureSlotRobotVariant(0, variant, resetBallsAfterSwap: inMenuOrSetup);
                if (inMenuOrSetup && fieldResetController != null)
                {
                    audioManager?.SuppressBallImpactsBriefly(0.35f);
                    fieldResetController.ResetField();
                }
            }
            else if (NetworkRole == LanSessionRole.HostRed && CurrentPhase != MatchPhase.Playing && CurrentPhase != MatchPhase.Countdown)
            {
                EnsureSlotRobotVariant(LocalSlotIndex, variant, resetBallsAfterSwap: true);
            }

            OnSelectedRobotVariantChanged?.Invoke(variant);
        }

        public VespaRobotVariant GetSlotRobotVariant(int slot)
        {
            if (slot < 0 || slot >= MaxRobotSlots) return VespaRobotVariant.VespaGen1;
            return slotVariants[slot];
        }

        public bool EnsureSlotRobotVariant(int slot, VespaRobotVariant variant, bool resetBallsAfterSwap = false)
        {
            if (slot < 0 || slot >= MaxRobotSlots) return false;
            ResolveSceneReferences();

            int vIdx = Mathf.Clamp((int)variant, 0, RobotVariantCount - 1);
            if ((vIdx == 1 && vespaGen2Prefab == null) || (vIdx == 2 && vespaRi3DPrefab == null))
            {
                vIdx = 0;
                variant = VespaRobotVariant.VespaGen1;
            }

            EnsureVariantInstanceForSlot(slot, (VespaRobotVariant)vIdx);
            var nextDrive = slotDrivesByVariant[slot, vIdx];
            var nextShooter = slotShootersByVariant[slot, vIdx];
            if (nextDrive == null) return false;

            var prevDrive = slotDrives[slot];
            var prevShooter = slotShooters[slot];
            if (prevDrive == nextDrive)
            {
                slotVariants[slot] = variant;
                return false;
            }

            bool isClient = NetworkRole == LanSessionRole.ClientBlue;
            bool isHost = NetworkRole == LanSessionRole.HostRed;
            bool slotShouldBeActive = (ActiveSlotMask & (1 << slot)) != 0;

            bool prevLocked = prevDrive != null ? prevDrive.InputLocked : (CurrentPhase != MatchPhase.Playing);
            bool prevFc = prevDrive != null ? prevDrive.IsFieldCentric : true;
            float prevSlow = prevDrive != null ? prevDrive.SlowModeMultiplier : 0.38f;
            float prevDz = prevDrive != null ? prevDrive.StickDeadzone : 0.08f;
            bool prevAim = prevShooter != null ? prevShooter.IsAutoAimEnabled : true;

            if (prevShooter != null && !isClient)
            {
                prevShooter.ReleaseAllBallsForReset();
            }
            if (prevDrive != null)
            {
                prevDrive.SetLocalPlayerMarkerVisible(false, slot >= 2);
                prevDrive.gameObject.SetActive(false);
            }

            slotDrives[slot] = nextDrive;
            slotShooters[slot] = nextShooter;
            slotVariants[slot] = variant;
            if (slot == 0)
            {
                robotDrive = nextDrive;
                robotShooter = nextShooter;
            }
            else if (slot == 2)
            {
                blueRobotDrive = nextDrive;
                blueRobotShooter = nextShooter;
            }

            // Gen-2 V3.00 match program locks Field-Centric & Auto-Aim ON (no gamepad toggles bound by default),
            // so switching into Gen-2 restores both ON cleanly instead of inheriting disabled Gen-1 states.
            bool nextFc = variant == VespaRobotVariant.VespaGen2Tornado ? true : prevFc;
            bool nextAim = variant == VespaRobotVariant.VespaGen2Tornado ? true : prevAim;
            nextDrive.SetFieldCentric(nextFc);
            nextDrive.SlowModeMultiplier = prevSlow;
            nextDrive.StickDeadzone = prevDz;
            nextDrive.InputLocked = prevLocked;
            if (nextShooter != null)
            {
                nextShooter.SetAutoAim(nextAim);
                nextShooter.InputLocked = prevLocked;
                nextShooter.PreloadStartIndex = (slot % 2) * 4;
                nextShooter.RobotSlotIndex = slot;
            }

            if (isClient)
            {
                nextDrive.SetNetworkReplicaMode(true);
                nextDrive.ControlSource = RobotControlSource.NetworkReplica;
                nextDrive.IsLocalAudioOwner = false;
                if (nextShooter != null)
                {
                    nextShooter.SetNetworkReplicaMode(true);
                    nextShooter.ControlSource = RobotControlSource.NetworkReplica;
                    nextShooter.LocalAudioEnabled = false;
                }
            }
            else if (isHost)
            {
                bool isLocalHostRobot = (slot == LocalSlotIndex);
                nextDrive.SetNetworkReplicaMode(false);
                nextDrive.ControlSource = isLocalHostRobot ? RobotControlSource.LocalHardware : RobotControlSource.RemoteInjected;
                nextDrive.IsLocalAudioOwner = isLocalHostRobot;
                nextDrive.ResetRemoteEdgeState();
                if (nextShooter != null)
                {
                    nextShooter.SetNetworkReplicaMode(false);
                    nextShooter.ControlSource = isLocalHostRobot ? RobotControlSource.LocalHardware : RobotControlSource.RemoteInjected;
                    nextShooter.LocalAudioEnabled = isLocalHostRobot;
                    nextShooter.ResetRemoteEdgeState();
                }
            }
            else
            {
                nextDrive.SetNetworkReplicaMode(false);
                nextDrive.ControlSource = RobotControlSource.LocalHardware;
                nextDrive.IsLocalAudioOwner = (slot == 0);
                nextDrive.ResetRemoteEdgeState();
                if (nextShooter != null)
                {
                    nextShooter.SetNetworkReplicaMode(false);
                    nextShooter.ControlSource = RobotControlSource.LocalHardware;
                    nextShooter.LocalAudioEnabled = (slot == 0);
                    nextShooter.ResetRemoteEdgeState();
                }
            }

            nextDrive.gameObject.SetActive(slotShouldBeActive);
            nextDrive.SetLocalPlayerMarkerVisible(NetworkRole != LanSessionRole.Solo && slotShouldBeActive && slot == LocalSlotIndex, isBlueAlliance: slot >= 2);

            if (!isClient && slotShouldBeActive)
            {
                nextDrive.ResetToStart();
                if (resetBallsAfterSwap && nextShooter != null)
                {
                    nextShooter.ReloadPreloadBalls();
                }
            }

            if (slot == LocalSlotIndex)
            {
                if (cameraRig != null)
                {
                    cameraRig.SetFollowTarget(nextDrive.transform, isBlueAlliance: LocalPlayerIsBlue);
                }
                audioManager?.SetAudioFollowRobot(nextDrive, nextShooter);
            }

            return true;
        }

        private void EnsureVariantInstanceForSlot(int slot, VespaRobotVariant variant)
        {
            int vIdx = Mathf.Clamp((int)variant, 0, RobotVariantCount - 1);
            if (slotDrivesByVariant[slot, vIdx] != null) return;

            bool isRed = slot < 2;
            GameObject template = null;
            if (vIdx == 2)
            {
                template = vespaRi3DPrefab;
            }
            else if (vIdx == 1)
            {
                template = vespaGen2Prefab;
            }
            else
            {
                if (vespaGen1Prefab != null) template = vespaGen1Prefab;
                else if (isRed && slotDrivesByVariant[0, 0] != null) template = slotDrivesByVariant[0, 0].gameObject;
                else if (!isRed && slotDrivesByVariant[2, 0] != null) template = slotDrivesByVariant[2, 0].gameObject;
                else if (slotDrivesByVariant[0, 0] != null) template = slotDrivesByVariant[0, 0].gameObject;
            }
            if (template == null) return;

            Vector3 spawnPos = SlotSpawnPositions[slot];
            float spawnYaw = SlotSpawnYaws[slot];
            Quaternion spawnRot = Quaternion.Euler(0f, spawnYaw, 0f);
            GameObject go = Instantiate(template, spawnPos, spawnRot);
            string sideName = isRed ? $"Red{(slot % 2) + 1}" : $"Blue{(slot % 2) + 1}";
            go.name = vIdx == 2 ? $"VESPA_RI3D_{sideName}" : (vIdx == 1 ? $"VESPA2_TORNADO_{sideName}" : $"VESPA_19705_{sideName}");

            var drv = go.GetComponent<VespaDrivetrainController>();
            var sht = go.GetComponent<VespaTurretAndShooter>();
            if (drv != null)
            {
                drv.SetSpawnPose(spawnPos, spawnRot, spawnYaw);
            }
            if (sht != null)
            {
                ResolveAllianceTargets(isRed, out HivePivotBalancer hive, out Transform audCell, out Transform scoCell);
                sht.ConfigureAllianceAndTargets(isRed, hive, audCell, scoCell);
                sht.PreloadStartIndex = (slot % 2) * 4;
                sht.RobotSlotIndex = slot;
            }

            go.SetActive(false);
            slotDrivesByVariant[slot, vIdx] = drv;
            slotShootersByVariant[slot, vIdx] = sht;
        }

        private void ResolveAllianceTargets(bool isRed, out HivePivotBalancer hive, out Transform audCell, out Transform scoCell)
        {
            var refShooter = isRed ? slotShootersByVariant[0, 0] : slotShootersByVariant[2, 0];
            if (refShooter != null && refShooter.TargetHive != null)
            {
                hive = refShooter.TargetHive;
                audCell = refShooter.AudienceCellTarget;
                scoCell = refShooter.ScoringCellTarget;
                return;
            }

            hive = isRed ? redHive : blueHive;
            audCell = null;
            scoCell = null;
            if (hive != null)
            {
                Transform[] kids = hive.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < kids.Length; i++)
                {
                    if (kids[i].name.Contains("Cell_Audience") && audCell == null) audCell = kids[i];
                    else if (kids[i].name.Contains("Cell_Scoring") && scoCell == null) scoCell = kids[i];
                }
            }
        }

        private void EnsureFourSlotRobots()
        {
            for (int s = 0; s < MaxRobotSlots; s++)
            {
                if (slotDrives[s] == null)
                {
                    VespaRobotVariant v = s == 0 ? SelectedRobotVariant : slotVariants[s];
                    int vIdx = Mathf.Clamp((int)v, 0, RobotVariantCount - 1);
                    if ((vIdx == 1 && vespaGen2Prefab == null) || (vIdx == 2 && vespaRi3DPrefab == null)) vIdx = 0;
                    EnsureVariantInstanceForSlot(s, (VespaRobotVariant)vIdx);
                    slotDrives[s] = slotDrivesByVariant[s, vIdx];
                    slotShooters[s] = slotShootersByVariant[s, vIdx];
                    slotVariants[s] = (VespaRobotVariant)vIdx;
                }
            }
        }

        private void ResolveSceneReferences()
        {
            if (!fieldResetController) fieldResetController = FindAnyObjectByType<FieldResetController>();
            if (!cameraRig) cameraRig = FindAnyObjectByType<ArenaCameraRig>();

            VespaTurretAndShooter[] shooters = FindObjectsByType<VespaTurretAndShooter>(FindObjectsInactive.Include);
            for (int i = 0; i < shooters.Length; i++)
            {
                if (shooters[i].RobotVariant != VespaRobotVariant.VespaGen1) continue;
                if (shooters[i].IsRedAlliance)
                {
                    if (!robotShooter) robotShooter = shooters[i];
                    if (!robotDrive) robotDrive = shooters[i].GetComponent<VespaDrivetrainController>();
                }
                else
                {
                    if (!blueRobotShooter) blueRobotShooter = shooters[i];
                    if (!blueRobotDrive) blueRobotDrive = shooters[i].GetComponent<VespaDrivetrainController>();
                }
            }

            if (!robotDrive) robotDrive = FindAnyObjectByType<VespaDrivetrainController>();
            if (!robotShooter) robotShooter = FindAnyObjectByType<VespaTurretAndShooter>();

            if (slotDrivesByVariant[0, 0] == null && robotDrive != null && (robotShooter == null || robotShooter.RobotVariant == VespaRobotVariant.VespaGen1))
            {
                slotDrivesByVariant[0, 0] = robotDrive;
                slotShootersByVariant[0, 0] = robotShooter;
                if (slotDrives[0] == null)
                {
                    slotDrives[0] = robotDrive;
                    slotShooters[0] = robotShooter;
                    slotVariants[0] = VespaRobotVariant.VespaGen1;
                }
                if (robotShooter != null) { robotShooter.PreloadStartIndex = 0; robotShooter.RobotSlotIndex = 0; }
            }
            if (slotDrivesByVariant[2, 0] == null && blueRobotDrive != null && (blueRobotShooter == null || blueRobotShooter.RobotVariant == VespaRobotVariant.VespaGen1))
            {
                slotDrivesByVariant[2, 0] = blueRobotDrive;
                slotShootersByVariant[2, 0] = blueRobotShooter;
                if (slotDrives[2] == null)
                {
                    slotDrives[2] = blueRobotDrive;
                    slotShooters[2] = blueRobotShooter;
                    slotVariants[2] = VespaRobotVariant.VespaGen1;
                }
                if (blueRobotShooter != null) { blueRobotShooter.PreloadStartIndex = 0; blueRobotShooter.RobotSlotIndex = 2; }
            }

            HivePivotBalancer[] hives = FindObjectsByType<HivePivotBalancer>();
            for (int i = 0; i < hives.Length; i++)
            {
                if (hives[i].IsRedAlliance && !redHive) redHive = hives[i];
                else if (!hives[i].IsRedAlliance && !blueHive) blueHive = hives[i];
            }
        }

        private void CacheScoringBalls()
        {
            scoringBalls.Clear();
            Rigidbody[] all = FindObjectsByType<Rigidbody>();
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].gameObject.name;
                if (n.StartsWith("Pollen_") || n.StartsWith("Nectar_"))
                {
                    scoringBalls.Add(all[i]);
                }
            }
        }

        private void LoadPreferences()
        {
            BestTimedScore = PlayerPrefs.GetInt(BestScorePrefsKey, 0);
            BestHiveTips = PlayerPrefs.GetInt(BestTipsPrefsKey, 0);
            MatchesCompleted = PlayerPrefs.GetInt(MatchesCountPrefsKey, 0);
            ShowFps = PlayerPrefs.GetInt(ShowFpsPrefsKey, 1) != 0;

            int savedCam = PlayerPrefs.GetInt(PreferredCamPrefsKey, (int)ArenaCameraRig.CameraPreset.RedDriverStation);
            if (savedCam >= 0 && savedCam <= (int)ArenaCameraRig.CameraPreset.RobotFollow)
            {
                PreferredCameraPreset = (ArenaCameraRig.CameraPreset)savedCam;
            }

            int savedVariant = PlayerPrefs.GetInt(RobotVariantPrefsKey, 0);
            SelectedRobotVariant = (savedVariant >= 0 && savedVariant < RobotVariantCount)
                ? (VespaRobotVariant)savedVariant
                : VespaRobotVariant.VespaGen1;
            BioBuzzKeybinds.ActiveRobotVariant = SelectedRobotVariant;

            BuildAvailableResolutions(out int nativeW, out int nativeH);
            int savedDispMode = PlayerPrefs.GetInt(DisplayModePrefsKey, (int)DisplayWindowMode.ExclusiveFullScreen);
            if (savedDispMode < 0 || savedDispMode > (int)DisplayWindowMode.Windowed)
            {
                savedDispMode = (int)DisplayWindowMode.ExclusiveFullScreen;
            }
            int savedW = PlayerPrefs.GetInt(ResWidthPrefsKey, nativeW);
            int savedH = PlayerPrefs.GetInt(ResHeightPrefsKey, nativeH);
            if (savedW < 1024 || savedH < 600 || savedW > nativeW || savedH > nativeH)
            {
                savedW = nativeW;
                savedH = nativeH;
            }
            ApplyDisplaySettings((DisplayWindowMode)savedDispMode, savedW, savedH, save: false);

            scoreHistory.Clear();
            string raw = PlayerPrefs.GetString(HistoryPrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(raw))
            {
                string[] entries = raw.Split(';');
                for (int i = 0; i < entries.Length; i++)
                {
                    string[] parts = entries[i].Split('|');
                    if (parts.Length == 4 &&
                        int.TryParse(parts[0], out int score) &&
                        int.TryParse(parts[1], out int tips) &&
                        int.TryParse(parts[2], out int eom))
                    {
                        scoreHistory.Add(new ScoreRecord
                        {
                            FinalScore = score,
                            HiveTips = tips,
                            EndOfMatchBonus = eom,
                            Timestamp = parts[3]
                        });
                    }
                }
            }
        }

        private void ApplySavedCameraSettings()
        {
            if (cameraRig != null)
            {
                float savedFov = PlayerPrefs.GetFloat(CameraFovPrefsKey, 58f);
                cameraRig.DriverStationFov = savedFov;
            }
        }

        private void RecordScoreEntry(ScoreRecord record)
        {
            scoreHistory.Add(record);
            scoreHistory.Sort((a, b) => b.FinalScore.CompareTo(a.FinalScore));
            if (scoreHistory.Count > 5)
            {
                scoreHistory.RemoveRange(5, scoreHistory.Count - 5);
            }

            string[] serialized = new string[scoreHistory.Count];
            for (int i = 0; i < scoreHistory.Count; i++)
            {
                ScoreRecord r = scoreHistory[i];
                serialized[i] = $"{r.FinalScore}|{r.HiveTips}|{r.EndOfMatchBonus}|{r.Timestamp}";
            }
            PlayerPrefs.SetString(HistoryPrefsKey, string.Join(";", serialized));
        }

        private static string GetOverloadWarnLocKey(ControlViolationSource src)
        {
            switch (src)
            {
                case ControlViolationSource.ChassisCarry: return "ref_warn_carry";
                case ControlViolationSource.CornerTrap: return "ref_warn_corner";
                default: return "ref_warn";
            }
        }

        private void EvaluateRuleG407Overload(float dt, int slotIndex, VespaTurretAndShooter shooter)
        {
            bool isRed = slotIndex < 2;
            ref OverloadTrackerState state = ref slotOverload[slotIndex];
            ref OverloadTrackerState allianceState = ref (isRed ? ref redG407 : ref blueG407);

            if (shooter == null)
            {
                state.IsOverloaded = false;
                state.NextFoulRemaining = 0f;
                RefreshAllianceOverloadAggregate(isRed, ref allianceState);
                return;
            }

            int held = shooter.TotalControlledCount;
            int limit = shooter.LegalPollenLimit;
            ControlViolationSource violationSrc = shooter.ActiveViolationSource;

            if (held <= limit)
            {
                state.IsOverloaded = false;
                state.Timer = 0f;
                state.WarningSent = false;
                state.FoulIssuedThisEpisode = false;
                state.NextContinuousFoulAt = 0f;
                state.NextBeepTime = 0f;
                state.NextFoulRemaining = 0f;
                RefreshAllianceOverloadAggregate(isRed, ref allianceState);
                return;
            }

            state.IsOverloaded = true;
            state.Timer += dt;
            bool isBlatantHoarding = held >= limit + 2; // 6+/4 physical max or heavy trapping
            float grace = isBlatantHoarding ? OverloadGraceSeconds6 : OverloadGraceSeconds5;
            byte packedWarnArg = (byte)((Mathf.Clamp(held, 0, 15)) | (((byte)violationSrc & 0x0F) << 4));

            bool isLocalHostRobot = (slotIndex == LocalSlotIndex);
            if (!state.WarningSent)
            {
                state.WarningSent = true;
                state.NextBeepTime = Time.time + 0.70f;
                if (isLocalHostRobot)
                {
                    audioManager?.PlayRefereeAlarm();
                    OnRefereeAlert?.Invoke(
                        RefereeAlertLevel.Warning,
                        BioBuzzLocalization.F(GetOverloadWarnLocKey(violationSrc), held, limit));
                }
                else
                {
                    OnArenaNetworkEvent?.Invoke(NetEvtOverloadWarn, (byte)slotIndex, packedWarnArg);
                }
            }
            else if (!state.FoulIssuedThisEpisode && Time.time >= state.NextBeepTime)
            {
                if (isLocalHostRobot) audioManager?.PlayRefereeAlarm();
                else OnArenaNetworkEvent?.Invoke(NetEvtOverloadWarn, (byte)slotIndex, packedWarnArg);
                state.NextBeepTime = Time.time + 0.70f;
            }

            if (!state.FoulIssuedThisEpisode)
            {
                state.NextFoulRemaining = Mathf.Max(0f, grace - state.Timer);
                if (state.Timer >= grace)
                {
                    state.FoulIssuedThisEpisode = true;
                    state.NextContinuousFoulAt = state.Timer + ContinuousFoulIntervalSeconds;
                    AssessG407MajorFoul(isRed, ref allianceState, held, limit, isStrategic: isBlatantHoarding);
                }
            }
            else
            {
                state.NextFoulRemaining = Mathf.Max(0f, state.NextContinuousFoulAt - state.Timer);
                if (state.Timer >= state.NextContinuousFoulAt)
                {
                    state.NextContinuousFoulAt += ContinuousFoulIntervalSeconds;
                    AssessG407MajorFoul(isRed, ref allianceState, held, limit, isStrategic: isBlatantHoarding);
                }
            }

            RefreshAllianceOverloadAggregate(isRed, ref allianceState);
        }

        private void RefreshAllianceOverloadAggregate(bool isRed, ref OverloadTrackerState allianceState)
        {
            int start = isRed ? 0 : 2;
            bool anyOver = slotOverload[start].IsOverloaded || slotOverload[start + 1].IsOverloaded;
            allianceState.IsOverloaded = anyOver;
            if (!anyOver)
            {
                allianceState.NextFoulRemaining = 0f;
            }
            else
            {
                float r0 = slotOverload[start].IsOverloaded ? slotOverload[start].NextFoulRemaining : 99f;
                float r1 = slotOverload[start + 1].IsOverloaded ? slotOverload[start + 1].NextFoulRemaining : 99f;
                allianceState.NextFoulRemaining = Mathf.Min(r0, r1);
            }
        }

        private void AssessG407MajorFoul(bool offenderIsRed, ref OverloadTrackerState state, int held, int limit, bool isStrategic)
        {
            state.MajorFoulCount++;
            if (offenderIsRed) OpponentPenaltyPoints += MajorFoulPointValue;
            else RedPenaltyBonusPoints += MajorFoulPointValue;

            audioManager?.PlayRefereeWhistle();

            string offender = BioBuzzLocalization.T(offenderIsRed ? "ref_side_red" : "ref_side_blue");
            string beneficiary = BioBuzzLocalization.T(offenderIsRed ? "ref_ally_blue" : "ref_ally_red");
            byte redFlag = (byte)(offenderIsRed ? 1 : 0);

            bool shouldEscalateCard = (isStrategic || state.MajorFoulCount == 2) && state.YellowCardCount == 0;
            bool shouldEscalateRed = ((isStrategic && state.YellowCardCount == 1) || state.MajorFoulCount >= 4) && state.YellowCardCount == 1;

            if (shouldEscalateRed)
            {
                state.YellowCardCount = 2;
                string winner = BioBuzzLocalization.T(offenderIsRed ? "ref_side_blue" : "ref_side_red");
                OnArenaNetworkEvent?.Invoke(NetEvtRedCardDQ, redFlag, (byte)held);
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.RedCard,
                    CurrentMode == GameMode.LanPkTimed
                        ? BioBuzzLocalization.F("ref_red_pk", offender, winner)
                        : BioBuzzLocalization.F("ref_red_solo", held, limit, beneficiary, MajorFoulPointValue));

                // In LAN 2:00 PK mode, a Red Card immediately disqualifies the offending alliance and ends the match!
                if (CurrentMode == GameMode.LanPkTimed && CurrentPhase == MatchPhase.Playing)
                {
                    FinishMatchWithOutcome(offenderIsRed ? MatchOutcome.BlueWinByRedDQ : MatchOutcome.RedWinByBlueDQ);
                }
            }
            else if (shouldEscalateCard)
            {
                state.YellowCardCount = 1;
                OnArenaNetworkEvent?.Invoke(NetEvtYellowCard, redFlag, (byte)held);
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.YellowCard,
                    BioBuzzLocalization.F("ref_yellow", offender, held, limit, beneficiary, MajorFoulPointValue));
            }
            else
            {
                OnArenaNetworkEvent?.Invoke(NetEvtMajorFoul, redFlag, (byte)held);
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.MajorFoul,
                    BioBuzzLocalization.F("ref_major", offender, held, limit, beneficiary, MajorFoulPointValue));
            }
        }

        private AudioClip GetCountdownClip(int secondsWhole)
        {
            switch (secondsWhole)
            {
                case 3: return countdown3Sfx != null ? countdown3Sfx : countdownBeepSfx;
                case 2: return countdown2Sfx != null ? countdown2Sfx : countdownBeepSfx;
                case 1: return countdown1Sfx != null ? countdown1Sfx : countdownBeepSfx;
                default: return countdownBeepSfx;
            }
        }

        private void EnsureAudioManagerReady()
        {
            audioManager = GetComponent<BioBuzzAudioManager>();
            if (audioManager == null)
            {
                audioManager = FindAnyObjectByType<BioBuzzAudioManager>();
            }
            if (audioManager == null)
            {
                audioManager = gameObject.AddComponent<BioBuzzAudioManager>();
            }
        }
    }
}
