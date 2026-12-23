using System;
using System.Collections.Generic;
using UnityEngine;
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
            TimedChallenge = 1
        }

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
            TimeUp = 4
        }

        public enum RefereeAlertLevel
        {
            Warning = 0,
            MajorFoul = 1,
            YellowCard = 2,
            RedCard = 3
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
        [SerializeField] private HivePivotBalancer blueHive;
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
        private readonly List<ScoreRecord> scoreHistory = new List<ScoreRecord>();

        private float countdownRemaining;
        private int lastCountdownWhole;
        private float elapsedMatchTime;
        private float remainingMatchTime;
        private int lastKnownRedTipCount;
        private bool endgameAlertFired;
        private float nextScoreEvalTime;

        // Official FTC 2026-2027 BIOBUZZ Rule G407 (No more than 4 Scoring Elements) referee tracker
        private const int MajorFoulPointValue = 20;
        private const float OverloadGraceSeconds5 = 1.50f;
        private const float OverloadGraceSeconds6 = 0.80f;
        private const float ContinuousFoulIntervalSeconds = 3.00f;
        private float overloadTimer;
        private bool overloadWarningSent;
        private bool foulIssuedThisEpisode;
        private float nextContinuousFoulAt;
        private float nextOverloadBeepTime;
        private AudioClip proceduralAlarmClip;
        private AudioClip proceduralWhistleClip;

        public GameMode CurrentMode { get; private set; } = GameMode.FreePractice;
        public MatchPhase CurrentPhase { get; private set; } = MatchPhase.MainMenu;
        public ArenaCameraRig.CameraPreset PreferredCameraPreset { get; private set; } = ArenaCameraRig.CameraPreset.RedDriverStation;
        public bool ShowFps { get; private set; } = true;

        public float ElapsedSeconds => elapsedMatchTime;
        public float RemainingSeconds => remainingMatchTime;
        public float CountdownRemaining => countdownRemaining;
        public float TeleOpDuration => teleOpDurationSeconds;

        // Live official BIOBUZZ scoring:
        // During active play, LiveScore reflects instant Hive Tip points (+20 each, starting cleanly at 0).
        // End-of-match pieces (Cell +2, Garden +1, Park +5) are tracked live as EndOfMatchBonus and
        // added into TotalScore at 0:00 (matching official FTC BIOBUZZ scoring rules).
        public int HiveTipCount { get; private set; }
        public int HiveTipPoints => HiveTipCount * 20;
        public int BlueHiveTipCount { get; private set; }
        public int OpponentPenaltyPoints { get; private set; }
        public int MajorFoulCount { get; private set; }
        public int YellowCardCount { get; private set; }
        public bool HasRedCard => YellowCardCount >= 2;
        public bool IsOverloaded { get; private set; }
        public float NextFoulRemainingSeconds { get; private set; }
        public int BlueLiveScore => BlueHiveTipCount * 20 + OpponentPenaltyPoints;
        public int RaisedCellBallCount { get; private set; }
        public int RaisedCellPoints => RaisedCellBallCount * 2;
        public int RedGardenBallCount { get; private set; }
        public int RedGardenPoints => RedGardenBallCount;
        public bool IsRobotParked { get; private set; }
        public int ParkPoints => IsRobotParked ? 5 : 0;

        public int LiveScore => HiveTipPoints;
        public int EndOfMatchBonus => RaisedCellPoints + RedGardenPoints + ParkPoints;
        public int TotalScore => LiveScore + EndOfMatchBonus;

        public int BestTimedScore { get; private set; }
        public int BestHiveTips { get; private set; }
        public int MatchesCompleted { get; private set; }
        public bool IsNewBestScore { get; private set; }
        public IReadOnlyList<ScoreRecord> ScoreHistory => scoreHistory;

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
        public event Action<RefereeAlertLevel, string> OnRefereeAlert;
        public event Action OnMatchFinished;

        private void Awake()
        {
            LoadPreferences();
            ResolveSceneReferences();
            EnsureRefereeAudioReady();
        }

        private void Start()
        {
            CacheScoringBalls();
            ApplySavedCameraSettings();
            ShowMainMenu(snapCamera: true);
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

            EvaluateRuleG407Overload(Time.deltaTime);

            if (Time.time >= nextScoreEvalTime)
            {
                EvaluateLiveScore();
                nextScoreEvalTime = Time.time + 0.10f;
            }
        }

        public void ShowMainMenu(bool snapCamera = false)
        {
            if (!snapCamera) PlayUiClick();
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
            PlayUiClick();
            CurrentMode = GameMode.FreePractice;
            ResetMatchStateAndField(applyDriverCamera: true);
            BeginActivePlay();
        }

        public void StartTimedChallenge()
        {
            PlayUiClick();
            CurrentMode = GameMode.TimedChallenge;
            ResetMatchStateAndField(applyDriverCamera: true);

            CurrentPhase = MatchPhase.Countdown;
            countdownRemaining = countdownSeconds;
            lastCountdownWhole = Mathf.CeilToInt(countdownSeconds) + 1;
            SetGameplayInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void PauseMatch()
        {
            if (CurrentPhase != MatchPhase.Playing && CurrentPhase != MatchPhase.Countdown)
            {
                return;
            }
            PlayUiClick();
            CurrentPhase = MatchPhase.Paused;
            SetGameplayInputLocked(true);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void ResumeMatch()
        {
            if (CurrentPhase != MatchPhase.Paused)
            {
                return;
            }
            PlayUiClick();
            if (CurrentMode == GameMode.TimedChallenge && remainingMatchTime <= 0f)
            {
                StartTimedChallenge();
                return;
            }
            CurrentPhase = MatchPhase.Playing;
            SetGameplayInputLocked(false);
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

        public void ResetSettingsToDefaults()
        {
            PlayUiClick();
            PreferredCameraPreset = ArenaCameraRig.CameraPreset.RedDriverStation;
            ShowFps = true;
            if (cameraRig != null) cameraRig.DriverStationFov = 58f;
            if (robotDrive != null)
            {
                robotDrive.SetFieldCentric(true);
                robotDrive.SlowModeMultiplier = 0.38f;
                robotDrive.StickDeadzone = 0.08f;
            }
            if (robotShooter != null)
            {
                robotShooter.SetAutoAim(true);
            }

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

        private void BeginActivePlay()
        {
            CurrentPhase = MatchPhase.Playing;
            SetGameplayInputLocked(false);
            PlaySfx(matchStartSfx);
            EvaluateLiveScore();
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void FinishTimedMatch()
        {
            EvaluateLiveScore();
            CurrentPhase = MatchPhase.Finished;
            remainingMatchTime = 0f;
            SetGameplayInputLocked(true);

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

            RecordScoreEntry(new ScoreRecord
            {
                FinalScore = finalScore,
                HiveTips = HiveTipCount,
                EndOfMatchBonus = EndOfMatchBonus,
                Timestamp = DateTime.Now.ToString("MM-dd HH:mm")
            });

            PlayerPrefs.Save();

            PlaySfx(matchEndSfx);
            OnPhaseChanged?.Invoke(CurrentPhase);
            OnMatchFinished?.Invoke();
        }

        private void ResetMatchStateAndField(bool applyDriverCamera)
        {
            elapsedMatchTime = 0f;
            remainingMatchTime = teleOpDurationSeconds;
            HiveTipCount = 0;
            BlueHiveTipCount = 0;
            OpponentPenaltyPoints = 0;
            MajorFoulCount = 0;
            YellowCardCount = 0;
            IsOverloaded = false;
            overloadTimer = 0f;
            overloadWarningSent = false;
            foulIssuedThisEpisode = false;
            nextContinuousFoulAt = 0f;
            nextOverloadBeepTime = 0f;
            NextFoulRemainingSeconds = 0f;
            lastKnownRedTipCount = 0;
            RaisedCellBallCount = 0;
            RedGardenBallCount = 0;
            IsRobotParked = false;
            IsNewBestScore = false;
            endgameAlertFired = false;

            if (fieldResetController != null)
            {
                fieldResetController.ResetField();
            }

            if (applyDriverCamera && cameraRig != null)
            {
                cameraRig.SetPreset(PreferredCameraPreset);
            }
        }

        private void EvaluateLiveScore()
        {
            // 1. Red Hive Tips (+20 pts each) + Raised Cell balls (+2 pts each end-of-match)
            if (redHive != null)
            {
                if (redHive.TipCount > lastKnownRedTipCount)
                {
                    lastKnownRedTipCount = redHive.TipCount;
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

            if (blueHive != null)
            {
                BlueHiveTipCount = blueHive.TipCount;
            }

            // 2. Red Garden (Tile A1: x in [-1.8288, -1.2192], z in [-1.8288, -1.2192]) = +1 pt/ball end-of-match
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

            // 3. Red Loading Zone Park (Tile A5: x in [-1.8288, -1.2192], z in [+0.6096, +1.2192]) = +5 pts end-of-match
            if (robotDrive != null)
            {
                Vector3 rp = robotDrive.transform.position;
                float pad = 0.18f;
                float loadMinX = -HalfField - pad;
                float loadMaxX = -HalfField + TileSize + pad;
                float loadMinZ = -HalfField + TileSize * 4f - pad;
                float loadMaxZ = -HalfField + TileSize * 5f + pad;
                IsRobotParked = rp.x >= loadMinX && rp.x <= loadMaxX && rp.z >= loadMinZ && rp.z <= loadMaxZ;
            }
        }

        private void SetGameplayInputLocked(bool locked)
        {
            if (robotDrive != null) robotDrive.InputLocked = locked;
            if (robotShooter != null) robotShooter.InputLocked = locked;
            if (cameraRig != null) cameraRig.InputLocked = locked;
        }

        private void ResolveSceneReferences()
        {
            if (!fieldResetController) fieldResetController = FindAnyObjectByType<FieldResetController>();
            if (!robotDrive) robotDrive = FindAnyObjectByType<VespaDrivetrainController>();
            if (!robotShooter) robotShooter = FindAnyObjectByType<VespaTurretAndShooter>();
            if (!cameraRig) cameraRig = FindAnyObjectByType<ArenaCameraRig>();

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

        private void EvaluateRuleG407Overload(float dt)
        {
            if (robotShooter == null)
            {
                IsOverloaded = false;
                NextFoulRemainingSeconds = 0f;
                return;
            }

            int held = robotShooter.HeldPollenCount;
            int limit = robotShooter.LegalPollenLimit;

            if (held <= limit)
            {
                IsOverloaded = false;
                overloadTimer = 0f;
                overloadWarningSent = false;
                foulIssuedThisEpisode = false;
                nextContinuousFoulAt = 0f;
                nextOverloadBeepTime = 0f;
                NextFoulRemainingSeconds = 0f;
                return;
            }

            IsOverloaded = true;
            overloadTimer += dt;
            bool isBlatantHoarding = held >= limit + 2; // 6/4 physical max stuffed into throat
            float grace = isBlatantHoarding ? OverloadGraceSeconds6 : OverloadGraceSeconds5;

            if (!overloadWarningSent)
            {
                overloadWarningSent = true;
                PlaySfx(proceduralAlarmClip);
                nextOverloadBeepTime = Time.time + 0.70f;
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.Warning,
                    $"[警告] G407 卡球超载 ({held}/{limit})！松开 L2 自动反转吐出，或按 L1 / 发射！");
            }
            else if (!foulIssuedThisEpisode && Time.time >= nextOverloadBeepTime)
            {
                PlaySfx(proceduralAlarmClip);
                nextOverloadBeepTime = Time.time + 0.70f;
            }

            if (!foulIssuedThisEpisode)
            {
                NextFoulRemainingSeconds = Mathf.Max(0f, grace - overloadTimer);
                if (overloadTimer >= grace)
                {
                    foulIssuedThisEpisode = true;
                    nextContinuousFoulAt = overloadTimer + ContinuousFoulIntervalSeconds;
                    AssessG407MajorFoul(held, limit, isStrategic: isBlatantHoarding);
                }
            }
            else
            {
                NextFoulRemainingSeconds = Mathf.Max(0f, nextContinuousFoulAt - overloadTimer);
                if (overloadTimer >= nextContinuousFoulAt)
                {
                    nextContinuousFoulAt += ContinuousFoulIntervalSeconds;
                    AssessG407MajorFoul(held, limit, isStrategic: isBlatantHoarding);
                }
            }
        }

        private void AssessG407MajorFoul(int held, int limit, bool isStrategic)
        {
            MajorFoulCount++;
            OpponentPenaltyPoints += MajorFoulPointValue;
            PlaySfx(proceduralWhistleClip);

            bool shouldEscalateCard = (isStrategic || MajorFoulCount == 2) && YellowCardCount == 0;
            bool shouldEscalateRed = ((isStrategic && YellowCardCount == 1) || MajorFoulCount >= 4) && YellowCardCount == 1;

            if (shouldEscalateRed)
            {
                YellowCardCount = 2;
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.RedCard,
                    $"[红牌 DQ] RED CARD · 累计两张黄牌 (G407 {held}/{limit})！蓝盟 +{MajorFoulPointValue}");
            }
            else if (shouldEscalateCard)
            {
                YellowCardCount = 1;
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.YellowCard,
                    $"[黄牌] YELLOW CARD · 策略性超持 (G407 {held}/{limit})！蓝盟 +{MajorFoulPointValue}");
            }
            else
            {
                OnRefereeAlert?.Invoke(
                    RefereeAlertLevel.MajorFoul,
                    $"[大犯规] MAJOR FOUL (G407) · 超载判罚 ({held}/{limit}) 蓝盟 +{MajorFoulPointValue} 分！");
            }
        }

        private void EnsureRefereeAudioReady()
        {
            if (sfxSource == null)
            {
                sfxSource = GetComponent<AudioSource>();
                if (sfxSource == null)
                {
                    sfxSource = gameObject.AddComponent<AudioSource>();
                    sfxSource.playOnAwake = false;
                    sfxSource.spatialBlend = 0f;
                    sfxSource.volume = 0.42f;
                }
            }

            if (proceduralAlarmClip == null)
            {
                proceduralAlarmClip = BuildToneClip("G407_OverloadAlarm", 0.24f, 880f, 660f, dualPulse: true);
            }
            if (proceduralWhistleClip == null)
            {
                proceduralWhistleClip = BuildToneClip("G407_RefereeWhistle", 0.42f, 520f, 340f, dualPulse: false);
            }
        }

        private static AudioClip BuildToneClip(string name, float durationSec, float freqA, float freqB, bool dualPulse)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * durationSec));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float u = i / (float)samples;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u));
                if (dualPulse)
                {
                    float f = u < 0.5f ? freqA : freqB;
                    float subU = (u * 2f) % 1f;
                    env = Mathf.Sin(Mathf.PI * subU);
                    data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.45f;
                }
                else
                {
                    // Distinct referee buzzer/whistle dual-harmonic tone
                    float f = Mathf.Lerp(freqA, freqB, u);
                    float wave = 0.65f * Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.02f * t);
                    data[i] = wave * env * 0.55f;
                }
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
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
