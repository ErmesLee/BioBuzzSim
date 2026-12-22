using System;
using System.Collections.Generic;
using UnityEngine;
using BioBuzzSim.Field;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Game
{
    /// <summary>
    /// Manages BIOBUZZ simulator game modes (Free Practice & Official 2:00 TeleOp Timed Challenge),
    /// match lifecycle, robot input gating, live official Red Alliance scoring, and local best-score records.
    /// </summary>
    public class BioBuzzMatchManager : MonoBehaviour
    {
        public enum GameMode
        {
            FreePractice = 0,
            TimedChallenge = 1
        }

        public enum MatchPhase
        {
            ModeSelect = 0,
            Countdown = 1,
            Playing = 2,
            Finished = 3
        }

        public enum TeleOpStage
        {
            Practice = 0,
            TeleOp = 1,
            NectarUnlocked = 2,
            Endgame = 3,
            TimeUp = 4
        }

        private const string BestScorePrefsKey = "BioBuzzSim_BestTeleOpScore";
        private const float HalfField = 1.8288f; // 6 ft
        private const float TileSize = 0.6096f;  // 24 in

        [Header("Match Timing (Official FTC BIOBUZZ TeleOp)")]
        [SerializeField] private float teleOpDurationSeconds = 120f; // Official 2:00 TeleOp
        [SerializeField] private float countdownSeconds = 3f;

        [Header("Scene References (Auto-Resolved if Unassigned)")]
        [SerializeField] private FieldResetController fieldResetController;
        [SerializeField] private VespaDrivetrainController robotDrive;
        [SerializeField] private VespaTurretAndShooter robotShooter;
        [SerializeField] private HivePivotBalancer redHive;
        [SerializeField] private ArenaCameraRig cameraRig;

        [Header("Optional Sound Hooks")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip uiClickSfx;
        [SerializeField] private AudioClip countdownBeepSfx;
        [SerializeField] private AudioClip matchStartSfx;
        [SerializeField] private AudioClip hiveTipSfx;
        [SerializeField] private AudioClip endgameWarningSfx;
        [SerializeField] private AudioClip matchEndSfx;

        private readonly List<Rigidbody> scoringBalls = new List<Rigidbody>();

        private float countdownRemaining;
        private int lastCountdownWhole;
        private float elapsedMatchTime;
        private float remainingMatchTime;
        private int lastKnownTipCount;
        private bool endgameAlertFired;
        private float nextScoreEvalTime;

        public GameMode CurrentMode { get; private set; } = GameMode.FreePractice;
        public MatchPhase CurrentPhase { get; private set; } = MatchPhase.ModeSelect;

        public float ElapsedSeconds => elapsedMatchTime;
        public float RemainingSeconds => remainingMatchTime;
        public float CountdownRemaining => countdownRemaining;
        public float TeleOpDuration => teleOpDurationSeconds;

        // Live BIOBUZZ official Red Alliance score breakdown
        public int HiveTipCount { get; private set; }
        public int HiveTipPoints => HiveTipCount * 20;
        public int RaisedCellBallCount { get; private set; }
        public int RaisedCellPoints => RaisedCellBallCount * 2;
        public int RedGardenBallCount { get; private set; }
        public int RedGardenPoints => RedGardenBallCount;
        public bool IsRobotParked { get; private set; }
        public int ParkPoints => IsRobotParked ? 5 : 0;
        public int TotalScore => HiveTipPoints + RaisedCellPoints + RedGardenPoints + ParkPoints;

        public int BestTimedScore { get; private set; }
        public bool IsNewBestScore { get; private set; }

        public VespaDrivetrainController RobotDrive => robotDrive;
        public VespaTurretAndShooter RobotShooter => robotShooter;
        public ArenaCameraRig CameraRig => cameraRig;
        public HivePivotBalancer RedHive => redHive;

        public TeleOpStage CurrentTeleOpStage
        {
            get
            {
                if (CurrentMode == GameMode.FreePractice) return TeleOpStage.Practice;
                if (CurrentPhase == MatchPhase.Finished || remainingMatchTime <= 0.01f) return TeleOpStage.TimeUp;
                if (remainingMatchTime <= 30f) return TeleOpStage.Endgame;
                if (remainingMatchTime <= 60f) return TeleOpStage.NectarUnlocked;
                return TeleOpStage.TeleOp;
            }
        }

        public event Action<MatchPhase> OnPhaseChanged;
        public event Action<int> OnHiveTipScored;
        public event Action OnMatchFinished;

        private void Awake()
        {
            BestTimedScore = PlayerPrefs.GetInt(BestScorePrefsKey, 0);
            ResolveSceneReferences();
        }

        private void Start()
        {
            CacheScoringBalls();
            ShowModeSelect();
        }

        private void Update()
        {
            if (CurrentPhase == MatchPhase.Countdown)
            {
                countdownRemaining -= Time.deltaTime;
                int whole = Mathf.CeilToInt(Mathf.Max(0f, countdownRemaining));
                if (whole != lastCountdownWhole && whole > 0)
                {
                    lastCountdownWhole = whole;
                    PlaySfx(countdownBeepSfx);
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

            elapsedMatchTime += Time.deltaTime;

            if (CurrentMode == GameMode.TimedChallenge)
            {
                remainingMatchTime = Mathf.Max(0f, teleOpDurationSeconds - elapsedMatchTime);

                if (!endgameAlertFired && remainingMatchTime <= 30f && remainingMatchTime > 0f)
                {
                    endgameAlertFired = true;
                    PlaySfx(endgameWarningSfx);
                }

                if (remainingMatchTime <= 0f)
                {
                    FinishTimedMatch();
                    return;
                }
            }

            if (Time.time >= nextScoreEvalTime)
            {
                EvaluateLiveScore();
                nextScoreEvalTime = Time.time + 0.10f;
            }
        }

        public void ShowModeSelect()
        {
            PlayUiClick();
            CurrentPhase = MatchPhase.ModeSelect;
            SetRobotInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void ResumeFromMenu()
        {
            PlayUiClick();
            if (CurrentMode == GameMode.TimedChallenge && remainingMatchTime <= 0f)
            {
                StartTimedChallenge();
                return;
            }
            CurrentPhase = MatchPhase.Playing;
            SetRobotInputLocked(false);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void StartFreePractice()
        {
            PlayUiClick();
            CurrentMode = GameMode.FreePractice;
            ResetMatchStateAndField();
            BeginActivePlay();
        }

        public void StartTimedChallenge()
        {
            PlayUiClick();
            CurrentMode = GameMode.TimedChallenge;
            ResetMatchStateAndField();

            CurrentPhase = MatchPhase.Countdown;
            countdownRemaining = countdownSeconds;
            lastCountdownWhole = Mathf.CeilToInt(countdownSeconds) + 1;
            SetRobotInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void RestartCurrentMode()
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

        public void ResetFieldInPlace()
        {
            PlayUiClick();
            if (CurrentMode == GameMode.TimedChallenge && CurrentPhase == MatchPhase.Playing)
            {
                StartTimedChallenge();
                return;
            }
            ResetMatchStateAndField();
            EvaluateLiveScore();
        }

        public void PlayUiClick()
        {
            PlaySfx(uiClickSfx);
        }

        public void SetCameraPreset(ArenaCameraRig.CameraPreset preset)
        {
            PlayUiClick();
            if (cameraRig != null)
            {
                cameraRig.SetPreset(preset);
            }
        }

        /// <summary>
        /// Helper allowing clean state inspection or instant summary preview in tests.
        /// </summary>
        public void SetStateForReview(GameMode mode, MatchPhase phase, float remainingSec, int simulatedTips)
        {
            CurrentMode = mode;
            CurrentPhase = phase;
            remainingMatchTime = Mathf.Clamp(remainingSec, 0f, teleOpDurationSeconds);
            elapsedMatchTime = teleOpDurationSeconds - remainingMatchTime;
            HiveTipCount = Mathf.Max(0, simulatedTips);
            lastKnownTipCount = HiveTipCount;
            EvaluateLiveScore();
            if (simulatedTips > HiveTipCount) HiveTipCount = simulatedTips;
            SetRobotInputLocked(phase != MatchPhase.Playing);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        private void BeginActivePlay()
        {
            CurrentPhase = MatchPhase.Playing;
            SetRobotInputLocked(false);
            PlaySfx(matchStartSfx);
            EvaluateLiveScore();
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        private void FinishTimedMatch()
        {
            EvaluateLiveScore();
            CurrentPhase = MatchPhase.Finished;
            remainingMatchTime = 0f;
            SetRobotInputLocked(true);

            IsNewBestScore = TotalScore > BestTimedScore;
            if (IsNewBestScore)
            {
                BestTimedScore = TotalScore;
                PlayerPrefs.SetInt(BestScorePrefsKey, BestTimedScore);
                PlayerPrefs.Save();
            }

            PlaySfx(matchEndSfx);
            OnPhaseChanged?.Invoke(CurrentPhase);
            OnMatchFinished?.Invoke();
        }

        private void ResetMatchStateAndField()
        {
            elapsedMatchTime = 0f;
            remainingMatchTime = teleOpDurationSeconds;
            HiveTipCount = 0;
            lastKnownTipCount = 0;
            RaisedCellBallCount = 0;
            RedGardenBallCount = 0;
            IsRobotParked = false;
            IsNewBestScore = false;
            endgameAlertFired = false;

            if (fieldResetController != null)
            {
                fieldResetController.ResetField();
            }

            if (cameraRig != null)
            {
                cameraRig.SetPreset(ArenaCameraRig.CameraPreset.RedDriverStation);
            }
        }

        private void EvaluateLiveScore()
        {
            // 1. Red Hive Tips (20 pts each) + Raised Cell balls (2 pts each)
            if (redHive != null)
            {
                if (redHive.TipCount > lastKnownTipCount)
                {
                    lastKnownTipCount = redHive.TipCount;
                    HiveTipCount = redHive.TipCount;
                    PlaySfx(hiveTipSfx);
                    OnHiveTipScored?.Invoke(HiveTipCount);
                }
                else
                {
                    HiveTipCount = Mathf.Max(HiveTipCount, redHive.TipCount);
                }

                RaisedCellBallCount = redHive.RaisedBallCount;
            }

            // 2. Red Garden (Tile A1: x in [-1.8288, -1.2192], z in [-1.8288, -1.2192]) = 1 pt per ball
            float gardenMinX = -HalfField;
            float gardenMaxX = -HalfField + TileSize;
            float gardenMinZ = -HalfField;
            float gardenMaxZ = -HalfField + TileSize;

            int gardenCount = 0;
            for (int i = 0; i < scoringBalls.Count; i++)
            {
                Rigidbody rb = scoringBalls[i];
                if (rb == null || rb.isKinematic) continue;
                Vector3 p = rb.position;
                if (p.y <= 0.22f &&
                    p.x >= gardenMinX && p.x <= gardenMaxX &&
                    p.z >= gardenMinZ && p.z <= gardenMaxZ)
                {
                    gardenCount++;
                }
            }
            RedGardenBallCount = gardenCount;

            // 3. Red Loading Zone Park (Tile A5: x in [-1.8288, -1.2192], z in [+0.6096, +1.2192]) = 5 pts (partial overlap counts!)
            if (robotDrive != null)
            {
                Vector3 rp = robotDrive.transform.position;
                float pad = 0.18f; // Partial overlap with 35x43 cm chassis counts as Parked
                float loadMinX = -HalfField - pad;
                float loadMaxX = -HalfField + TileSize + pad;
                float loadMinZ = -HalfField + TileSize * 4f - pad; // Tile row 5 (0-indexed 4)
                float loadMaxZ = -HalfField + TileSize * 5f + pad;
                IsRobotParked = rp.x >= loadMinX && rp.x <= loadMaxX && rp.z >= loadMinZ && rp.z <= loadMaxZ;
            }
        }

        private void SetRobotInputLocked(bool locked)
        {
            if (robotDrive != null) robotDrive.InputLocked = locked;
            if (robotShooter != null) robotShooter.InputLocked = locked;
        }

        private void ResolveSceneReferences()
        {
            if (!fieldResetController) fieldResetController = FindAnyObjectByType<FieldResetController>();
            if (!robotDrive) robotDrive = FindAnyObjectByType<VespaDrivetrainController>();
            if (!robotShooter) robotShooter = FindAnyObjectByType<VespaTurretAndShooter>();
            if (!cameraRig) cameraRig = FindAnyObjectByType<ArenaCameraRig>();

            if (!redHive)
            {
                HivePivotBalancer[] hives = FindObjectsByType<HivePivotBalancer>();
                for (int i = 0; i < hives.Length; i++)
                {
                    if (hives[i].IsRedAlliance)
                    {
                        redHive = hives[i];
                        break;
                    }
                }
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

        private void PlaySfx(AudioClip clip)
        {
            if (sfxSource != null && clip != null)
            {
                sfxSource.PlayOneShot(clip);
            }
        }
    }
}
