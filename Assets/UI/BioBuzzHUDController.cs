using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using BioBuzzSim.Field;
using BioBuzzSim.Game;

namespace BioBuzzSim.UI
{
    /// <summary>
    /// Drives the Unity 6.7 UI Toolkit PanelRenderer HUD for FTC BIOBUZZ:
    /// Mode Select modal (Free Practice & 2:00 TeleOp Timed Challenge), FIRST broadcast scoreboard,
    /// VESPA 19705 live telemetry, camera preset switcher, 3-2-1 countdown, and match summary.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public class BioBuzzHUDController : MonoBehaviour
    {
        [SerializeField] private BioBuzzMatchManager matchManager;

        private PanelRenderer panelRenderer;
        private int uiVersion = -1;

        // Exposed root for tests and runtime inspection
        public VisualElement Root { get; private set; }

        // Scoreboard elements
        private VisualElement topBarContainer;
        private VisualElement bottomRow;
        private Label scoreValueLabel;
        private Label statHiveLabel;
        private Label statCellLabel;
        private Label statGardenLabel;
        private Label statParkLabel;
        private Label stagePillLabel;
        private Label clockTextLabel;
        private VisualElement clockProgressFill;
        private VisualElement bestBadge;
        private Label bestScoreText;
        private Button btnReset;
        private Button btnMenu;

        // Telemetry elements
        private Label hopperCountText;
        private readonly VisualElement[] hopperSlots = new VisualElement[4];
        private Label chipDriveMode;
        private Label chipAimMode;
        private Label chipScoop;
        private Label chipSlow;

        // Camera switcher buttons
        private Button camRedDriver;
        private Button camBroadcast;
        private Button camTopDown;
        private Button camFollow;
        private Button camFree;

        // Overlays & modals
        private VisualElement hiveTipToast;
        private Label hiveTipToastText;
        private VisualElement countdownBadge;
        private Label countdownNumLabel;

        private VisualElement modeSelectModal;
        private Button btnFreePractice;
        private Button btnTimedChallenge;
        private Button btnResume;
        private Label modeBestPill;

        private VisualElement summaryModal;
        private Label summaryTotalScore;
        private Label summaryBestScore;
        private Label summaryNewBest;
        private Label summaryHiveRow;
        private Label summaryCellRow;
        private Label summaryGardenRow;
        private Label summaryParkRow;
        private Button btnPlayAgain;
        private Button btnSwitchMode;

        private bool hasStartedAnySession;
        private float toastHideTime;
        private float scorePulseEndTime;
        private int lastDisplayedScore = -1;

        private void Awake()
        {
            panelRenderer = GetComponent<PanelRenderer>();
            if (!matchManager)
            {
                matchManager = FindAnyObjectByType<BioBuzzMatchManager>();
            }
        }

        private void OnEnable()
        {
            if (panelRenderer != null)
            {
                panelRenderer.RegisterUIReloadCallback(OnUIReload);
            }

            if (matchManager != null)
            {
                matchManager.OnPhaseChanged += HandlePhaseChanged;
                matchManager.OnHiveTipScored += HandleHiveTipScored;
                matchManager.OnMatchFinished += HandleMatchFinished;
            }
        }

        private void OnDisable()
        {
            if (panelRenderer != null)
            {
                panelRenderer.UnregisterUIReloadCallback(OnUIReload);
            }

            if (matchManager != null)
            {
                matchManager.OnPhaseChanged -= HandlePhaseChanged;
                matchManager.OnHiveTipScored -= HandleHiveTipScored;
                matchManager.OnMatchFinished -= HandleMatchFinished;
            }
        }

        private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
        {
            if (version == uiVersion && Root == root)
            {
                return;
            }

            uiVersion = version;
            Root = root;
            if (Root == null) return;

            QueryElements(Root);
            BindButtons();
            RefreshAllUI();
        }

        private void Update()
        {
            if (Root == null || matchManager == null) return;

            HandleMenuShortcuts();
            RefreshLiveHud();
        }

        private void QueryElements(VisualElement root)
        {
            topBarContainer = root.Q<VisualElement>("TopBarContainer");
            bottomRow = root.Q<VisualElement>("BottomRow");
            scoreValueLabel = root.Q<Label>("ScoreValue");
            statHiveLabel = root.Q<Label>("StatHive");
            statCellLabel = root.Q<Label>("StatCell");
            statGardenLabel = root.Q<Label>("StatGarden");
            statParkLabel = root.Q<Label>("StatPark");
            stagePillLabel = root.Q<Label>("StagePill");
            clockTextLabel = root.Q<Label>("ClockText");
            clockProgressFill = root.Q<VisualElement>("ClockProgressFill");
            bestBadge = root.Q<VisualElement>("BestBadge");
            bestScoreText = root.Q<Label>("BestScoreText");
            btnReset = root.Q<Button>("BtnReset");
            btnMenu = root.Q<Button>("BtnMenu");

            hopperCountText = root.Q<Label>("HopperCountText");
            for (int i = 0; i < 4; i++)
            {
                hopperSlots[i] = root.Q<VisualElement>($"HopperSlot{i}");
            }
            chipDriveMode = root.Q<Label>("ChipDriveMode");
            chipAimMode = root.Q<Label>("ChipAimMode");
            chipScoop = root.Q<Label>("ChipScoop");
            chipSlow = root.Q<Label>("ChipSlow");

            camRedDriver = root.Q<Button>("CamRedDriver");
            camBroadcast = root.Q<Button>("CamBroadcast");
            camTopDown = root.Q<Button>("CamTopDown");
            camFollow = root.Q<Button>("CamFollow");
            camFree = root.Q<Button>("CamFree");

            hiveTipToast = root.Q<VisualElement>("HiveTipToast");
            hiveTipToastText = root.Q<Label>("HiveTipToastText");
            countdownBadge = root.Q<VisualElement>("CountdownBadge");
            countdownNumLabel = root.Q<Label>("CountdownNum");

            modeSelectModal = root.Q<VisualElement>("ModeSelectModal");
            btnFreePractice = root.Q<Button>("BtnFreePractice");
            btnTimedChallenge = root.Q<Button>("BtnTimedChallenge");
            btnResume = root.Q<Button>("BtnResume");
            modeBestPill = root.Q<Label>("ModeBestPill");

            summaryModal = root.Q<VisualElement>("SummaryModal");
            summaryTotalScore = root.Q<Label>("SummaryTotalScore");
            summaryBestScore = root.Q<Label>("SummaryBestScore");
            summaryNewBest = root.Q<Label>("SummaryNewBest");
            summaryHiveRow = root.Q<Label>("SummaryHiveRow");
            summaryCellRow = root.Q<Label>("SummaryCellRow");
            summaryGardenRow = root.Q<Label>("SummaryGardenRow");
            summaryParkRow = root.Q<Label>("SummaryParkRow");
            btnPlayAgain = root.Q<Button>("BtnPlayAgain");
            btnSwitchMode = root.Q<Button>("BtnSwitchMode");
        }

        private void BindButtons()
        {
            if (btnFreePractice != null)
            {
                btnFreePractice.clicked += () =>
                {
                    hasStartedAnySession = true;
                    matchManager?.StartFreePractice();
                };
            }

            if (btnTimedChallenge != null)
            {
                btnTimedChallenge.clicked += () =>
                {
                    hasStartedAnySession = true;
                    matchManager?.StartTimedChallenge();
                };
            }

            if (btnResume != null)
            {
                btnResume.clicked += () => matchManager?.ResumeFromMenu();
            }

            if (btnReset != null)
            {
                btnReset.clicked += () => matchManager?.ResetFieldInPlace();
            }

            if (btnMenu != null)
            {
                btnMenu.clicked += () => matchManager?.ShowModeSelect();
            }

            if (btnPlayAgain != null)
            {
                btnPlayAgain.clicked += () => matchManager?.StartTimedChallenge();
            }

            if (btnSwitchMode != null)
            {
                btnSwitchMode.clicked += () => matchManager?.ShowModeSelect();
            }

            if (camRedDriver != null) camRedDriver.clicked += () => matchManager?.SetCameraPreset(ArenaCameraRig.CameraPreset.RedDriverStation);
            if (camBroadcast != null) camBroadcast.clicked += () => matchManager?.SetCameraPreset(ArenaCameraRig.CameraPreset.Broadcast);
            if (camTopDown != null) camTopDown.clicked += () => matchManager?.SetCameraPreset(ArenaCameraRig.CameraPreset.TopDown);
            if (camFollow != null) camFollow.clicked += () => matchManager?.SetCameraPreset(ArenaCameraRig.CameraPreset.RobotFollow);
            if (camFree != null) camFree.clicked += () => matchManager?.SetCameraPreset(ArenaCameraRig.CameraPreset.FreeOrbit);
        }

        private void HandleMenuShortcuts()
        {
            Keyboard kb = Keyboard.current;
            Gamepad gp = Gamepad.current;

            bool toggleMenu = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) ||
                              (gp != null && gp.selectButton.wasPressedThisFrame);

            if (toggleMenu)
            {
                if (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.ModeSelect && hasStartedAnySession)
                {
                    matchManager.ResumeFromMenu();
                }
                else if (matchManager.CurrentPhase != BioBuzzMatchManager.MatchPhase.ModeSelect)
                {
                    matchManager.ShowModeSelect();
                }
            }
        }

        private void HandlePhaseChanged(BioBuzzMatchManager.MatchPhase phase)
        {
            if (Root == null) return;
            RefreshAllUI();
        }

        private void HandleHiveTipScored(int tipCount)
        {
            if (hiveTipToast == null) return;
            if (hiveTipToastText != null)
            {
                hiveTipToastText.text = $"+20  HIVE TIP #{tipCount}!";
            }
            hiveTipToast.RemoveFromClassList("hidden");
            toastHideTime = Time.time + 2.0f;
            scorePulseEndTime = Time.time + 0.35f;
            scoreValueLabel?.AddToClassList("score-value--pulse");
        }

        private void HandleMatchFinished()
        {
            RefreshSummaryModal();
        }

        public void RefreshAllUI()
        {
            if (Root == null || matchManager == null) return;

            var phase = matchManager.CurrentPhase;
            bool modalOpen = phase == BioBuzzMatchManager.MatchPhase.ModeSelect ||
                             phase == BioBuzzMatchManager.MatchPhase.Finished;

            topBarContainer?.EnableInClassList("hud-dimmed", modalOpen);
            bottomRow?.EnableInClassList("hud-dimmed", modalOpen);

            SetVisible(modeSelectModal, phase == BioBuzzMatchManager.MatchPhase.ModeSelect);
            SetVisible(countdownBadge, phase == BioBuzzMatchManager.MatchPhase.Countdown);
            SetVisible(summaryModal, phase == BioBuzzMatchManager.MatchPhase.Finished);

            if (btnResume != null)
            {
                SetVisible(btnResume, hasStartedAnySession);
            }

            if (modeBestPill != null)
            {
                modeBestPill.text = $"2:00 TELEOP · 最高 {matchManager.BestTimedScore} 分";
            }

            if (phase == BioBuzzMatchManager.MatchPhase.Finished)
            {
                RefreshSummaryModal();
            }

            RefreshLiveHud();
        }

        private void RefreshLiveHud()
        {
            // 1. Scoreboard numbers
            int total = matchManager.TotalScore;
            if (scoreValueLabel != null)
            {
                if (total != lastDisplayedScore)
                {
                    scoreValueLabel.text = total.ToString();
                    if (lastDisplayedScore >= 0 && total > lastDisplayedScore)
                    {
                        scorePulseEndTime = Time.time + 0.25f;
                        scoreValueLabel.AddToClassList("score-value--pulse");
                    }
                    lastDisplayedScore = total;
                }
                if (Time.time > scorePulseEndTime)
                {
                    scoreValueLabel.RemoveFromClassList("score-value--pulse");
                }
            }

            if (statHiveLabel != null) statHiveLabel.text = $"×{matchManager.HiveTipCount}";
            if (statCellLabel != null) statCellLabel.text = matchManager.RaisedCellBallCount.ToString();
            if (statGardenLabel != null) statGardenLabel.text = matchManager.RedGardenBallCount.ToString();
            if (statParkLabel != null)
            {
                statParkLabel.text = matchManager.IsRobotParked ? "+5" : "--";
                statParkLabel.EnableInClassList("mini-stat-val--green", matchManager.IsRobotParked);
            }

            if (bestScoreText != null)
            {
                bestScoreText.text = $"BEST {matchManager.BestTimedScore}";
            }

            // 2. Clock & Stage Pill
            bool isTimed = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.TimedChallenge;
            if (clockTextLabel != null)
            {
                float sec = isTimed ? matchManager.RemainingSeconds : matchManager.ElapsedSeconds;
                clockTextLabel.text = isTimed ? FormatClock(sec) : $"∞ {FormatClock(sec)}";
                bool urgent = isTimed && matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Playing && sec <= 30f;
                clockTextLabel.EnableInClassList("clock-text--urgent", urgent);
            }

            if (stagePillLabel != null)
            {
                var stage = matchManager.CurrentTeleOpStage;
                stagePillLabel.RemoveFromClassList("stage-pill--practice");
                stagePillLabel.RemoveFromClassList("stage-pill--endgame");
                stagePillLabel.RemoveFromClassList("stage-pill--timeup");

                switch (stage)
                {
                    case BioBuzzMatchManager.TeleOpStage.Practice:
                        stagePillLabel.text = "自由练习 · FREE PRACTICE";
                        stagePillLabel.AddToClassList("stage-pill--practice");
                        break;
                    case BioBuzzMatchManager.TeleOpStage.NectarUnlocked:
                        stagePillLabel.text = "TELEOP · NECTAR 解锁";
                        break;
                    case BioBuzzMatchManager.TeleOpStage.Endgame:
                        stagePillLabel.text = "ENDGAME · 终盘冲刺";
                        stagePillLabel.AddToClassList("stage-pill--endgame");
                        break;
                    case BioBuzzMatchManager.TeleOpStage.TimeUp:
                        stagePillLabel.text = "MATCH COMPLETE";
                        stagePillLabel.AddToClassList("stage-pill--timeup");
                        break;
                    default:
                        stagePillLabel.text = "TELEOP · 手动阶段";
                        break;
                }
            }

            if (clockProgressFill != null)
            {
                float pct = isTimed
                    ? Mathf.Clamp01(matchManager.RemainingSeconds / Mathf.Max(1f, matchManager.TeleOpDuration)) * 100f
                    : 100f;
                clockProgressFill.style.width = Length.Percent(pct);
                clockProgressFill.EnableInClassList("clock-progress-fill--practice", !isTimed);
                clockProgressFill.EnableInClassList("clock-progress-fill--endgame", isTimed && matchManager.RemainingSeconds <= 30f);
            }

            // 3. Countdown overlay
            if (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Countdown && countdownNumLabel != null)
            {
                int secLeft = Mathf.CeilToInt(Mathf.Max(0.01f, matchManager.CountdownRemaining));
                countdownNumLabel.text = secLeft.ToString();
            }

            // 4. Hive tip toast fade-out
            if (hiveTipToast != null && !hiveTipToast.ClassListContains("hidden") && Time.time >= toastHideTime)
            {
                hiveTipToast.AddToClassList("hidden");
            }

            // 5. VESPA 19705 Telemetry
            var shooter = matchManager.RobotShooter;
            var drive = matchManager.RobotDrive;

            if (shooter != null)
            {
                int held = shooter.HeldPollenCount;
                if (hopperCountText != null) hopperCountText.text = $"{held} / 4";
                for (int i = 0; i < 4; i++)
                {
                    if (hopperSlots[i] != null)
                    {
                        hopperSlots[i].EnableInClassList("hopper-slot--filled", i < held);
                    }
                }

                if (chipAimMode != null)
                {
                    chipAimMode.text = shooter.IsAutoAimEnabled ? "自瞄 AUTO" : "手动 MAN";
                    chipAimMode.EnableInClassList("status-chip--active", shooter.IsAutoAimEnabled);
                    chipAimMode.EnableInClassList("status-chip--gold", !shooter.IsAutoAimEnabled);
                }

                if (chipScoop != null)
                {
                    chipScoop.text = shooter.IsScoopDeployed ? "花铲 放下" : "花铲 收起";
                    chipScoop.EnableInClassList("status-chip--gold", shooter.IsScoopDeployed);
                }
            }

            if (drive != null)
            {
                if (chipDriveMode != null)
                {
                    chipDriveMode.text = drive.IsFieldCentric ? "无头 FIELD" : "车头 ROBOT";
                    chipDriveMode.EnableInClassList("status-chip--active", drive.IsFieldCentric);
                    chipDriveMode.EnableInClassList("status-chip--red", !drive.IsFieldCentric);
                }

                if (chipSlow != null)
                {
                    SetVisible(chipSlow, drive.IsSlowMode);
                    chipSlow.EnableInClassList("status-chip--gold", drive.IsSlowMode);
                }
            }

            // 6. Camera preset active highlight
            if (matchManager.CameraRig != null)
            {
                var p = matchManager.CameraRig.ActivePreset;
                camRedDriver?.EnableInClassList("cam-btn--active", p == ArenaCameraRig.CameraPreset.RedDriverStation);
                camBroadcast?.EnableInClassList("cam-btn--active", p == ArenaCameraRig.CameraPreset.Broadcast);
                camTopDown?.EnableInClassList("cam-btn--active", p == ArenaCameraRig.CameraPreset.TopDown);
                camFollow?.EnableInClassList("cam-btn--active", p == ArenaCameraRig.CameraPreset.RobotFollow);
                camFree?.EnableInClassList("cam-btn--active", p == ArenaCameraRig.CameraPreset.FreeOrbit);
            }
        }

        private void RefreshSummaryModal()
        {
            if (matchManager == null) return;
            if (summaryTotalScore != null) summaryTotalScore.text = matchManager.TotalScore.ToString();
            if (summaryBestScore != null) summaryBestScore.text = $"历史最高 BEST: {matchManager.BestTimedScore}";
            if (summaryNewBest != null) SetVisible(summaryNewBest, matchManager.IsNewBestScore);

            if (summaryHiveRow != null) summaryHiveRow.text = $"{matchManager.HiveTipCount} 次 · +{matchManager.HiveTipPoints} 分";
            if (summaryCellRow != null) summaryCellRow.text = $"{matchManager.RaisedCellBallCount} 颗 · +{matchManager.RaisedCellPoints} 分";
            if (summaryGardenRow != null) summaryGardenRow.text = $"{matchManager.RedGardenBallCount} 颗 · +{matchManager.RedGardenPoints} 分";
            if (summaryParkRow != null) summaryParkRow.text = matchManager.IsRobotParked ? "已停靠 · +5 分" : "未停靠 · 0 分";
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            el.EnableInClassList("hidden", !visible);
        }

        private static string FormatClock(float totalSeconds)
        {
            int secs = Mathf.Max(0, Mathf.CeilToInt(totalSeconds));
            int m = secs / 60;
            int s = secs % 60;
            return $"{m}:{s:00}";
        }
    }
}
