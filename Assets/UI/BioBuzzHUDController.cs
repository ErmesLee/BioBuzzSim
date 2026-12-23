using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using BioBuzzSim.Field;
using BioBuzzSim.Game;

namespace BioBuzzSim.UI
{
    /// <summary>
    /// Controls the MoSim-inspired Unity 6.7 UI Toolkit PanelRenderer interface:
    /// Main Menu (Play/Scores/Settings/Quit), Match Setup, Official FIRST Broadcast
    /// Bottom Scoreboard HUD, Docked Pause & Match Summary, Tabbed Settings, and Scores.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public class BioBuzzHUDController : MonoBehaviour
    {
        private enum OverlayMode
        {
            None = 0,
            Settings = 1,
            Scores = 2,
            Credits = 3
        }

        private enum SettingsTab
        {
            Controls = 0,
            Keybinds = 1,
            Display = 2
        }

        private static readonly ArenaCameraRig.CameraPreset[] SelectableCameras =
        {
            ArenaCameraRig.CameraPreset.RedDriverStation,
            ArenaCameraRig.CameraPreset.Broadcast,
            ArenaCameraRig.CameraPreset.RobotFollow,
            ArenaCameraRig.CameraPreset.TopDown,
            ArenaCameraRig.CameraPreset.FreeOrbit
        };

        [SerializeField] private BioBuzzMatchManager matchManager;

        private PanelRenderer panelRenderer;
        private int uiVersion = -1;

        public VisualElement Root { get; private set; }

        // Top-level screen layers
        private VisualElement mainMenuLayer;
        private VisualElement matchSetupLayer;
        private VisualElement inGameHudLayer;
        private VisualElement settingsOverlay;
        private VisualElement scoresOverlay;
        private VisualElement creditsOverlay;

        // Main menu elements
        private VisualElement mainRootMenu;
        private VisualElement mainPlaySubmenu;
        private VisualElement gamepadStatusPill;
        private Label gamepadStatusText;
        private Button btnTopScores;
        private Button btnTopSettings;
        private Button btnMainPlay;
        private Button btnMainScores;
        private Button btnMainSettings;
        private Button btnMainCredits;
        private Button btnMainQuit;
        private Button btnSubFreePractice;
        private Button btnSubTimedChallenge;
        private Button btnSubBack;

        // Match setup elements
        private Button btnSetupBack;
        private Button btnSetupKeybinds;
        private Button btnSetupModeCycle;
        private Button btnSetupCamCycle;
        private Button btnSetupDriveCycle;
        private Button btnSetupAimToggle;
        private Slider sliderSetupFov;
        private Label valSetupFov;
        private Label setupModeRuleTitle;
        private Label setupModeRuleDesc;
        private Label setupBestScoreLabel;
        private Button btnSetupStart;

        // In-game broadcast scoreboard & docked panels
        private VisualElement pausePanel;
        private VisualElement summaryPanel;
        private Button btnPauseResume;
        private Button btnPauseRestart;
        private Button btnPauseSettings;
        private Button btnPauseScores;
        private Button btnPauseSetup;
        private Button btnPauseMainMenu;

        private Label summaryTotalScore;
        private Label summaryBestScore;
        private Label summaryNewBest;
        private Label summaryHiveRow;
        private Label summaryCellRow;
        private Label summaryGardenRow;
        private Label summaryParkRow;
        private Button btnSummaryPlayAgain;
        private Button btnSummarySetup;
        private Button btnSummaryMainMenu;

        private Label scoreboardTitle;
        private VisualElement indDriveScoop;
        private Label indDriveScoopText;
        private readonly VisualElement[] hopperDots = new VisualElement[4];
        private Label hudHopperCount;
        private Label blueScoreValue;
        private VisualElement clockProgressFill;
        private Label clockText;
        private Label redScoreValue;
        private Label hudTipCount;
        private VisualElement indAutoAim;
        private Label indAutoAimText;
        private Label subtabStageText;
        private Label subtabEomText;
        private Label fpsLabel;

        private VisualElement hiveTipToast;
        private Label hiveTipToastText;
        private VisualElement countdownBadge;
        private Label countdownNumLabel;

        // Settings overlay elements
        private Button btnSettingsBack;
        private Button tabControls;
        private Button tabKeybinds;
        private Button tabDisplay;
        private VisualElement paneControls;
        private VisualElement paneKeybinds;
        private VisualElement paneDisplay;
        private Button btnSetDriveMode;
        private Button btnSetAutoAim;
        private Slider sliderSlowSpeed;
        private Label valSlowSpeed;
        private Slider sliderDeadzone;
        private Label valDeadzone;
        private Button btnSetDefaultCam;
        private Slider sliderFov;
        private Label valFov;
        private Button btnSetShowFps;
        private Button btnSettingsReset;
        private Label keybindListenHint;
        private readonly Dictionary<BioBuzzKeybinds.ActionId, Button> rebindButtons = new Dictionary<BioBuzzKeybinds.ActionId, Button>();
        private BioBuzzKeybinds.ActionId? listeningAction;

        // Scores overlay elements
        private Button btnScoresBack;
        private Label scoresBestVal;
        private Label scoresMaxTipsVal;
        private Label scoresMatchesVal;
        private VisualElement scoresTableContainer;
        private Label scoresEmptyNote;
        private Button btnScoresClear;

        // Credits overlay elements
        private Button btnCreditsBack;
        private Button btnCreditsClose;

        private bool inPlaySubmenu;
        private OverlayMode activeOverlay = OverlayMode.None;
        private SettingsTab activeSettingsTab = SettingsTab.Controls;

        private float toastHideTime;
        private float scorePulseEndTime;
        private int lastDisplayedRedScore = -1;
        private float fpsAccum;
        private int fpsFrames;
        private float nextFpsUpdateTime;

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
            BindInteractions();
            RefreshAllUI();
        }

        private void Update()
        {
            if (Root == null || matchManager == null) return;

            if (HandleKeybindCapture())
            {
                return;
            }

            HandleEscapeAndShortcuts();
            UpdateFpsCounter();

            if (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.MainMenu)
            {
                RefreshGamepadBadge();
            }
            else if (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Playing ||
                     matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Countdown ||
                     matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Paused ||
                     matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Finished)
            {
                RefreshLiveScoreboard();
            }
        }

        public void OpenPlaySubmenu(bool show)
        {
            inPlaySubmenu = show;
            RefreshAllUI();
        }

        public void OpenSettings(int tabIndex = 0)
        {
            matchManager?.PlayUiClick();
            activeOverlay = OverlayMode.Settings;
            activeSettingsTab = (SettingsTab)Mathf.Clamp(tabIndex, 0, 2);
            RefreshAllUI();
        }

        public void OpenScores()
        {
            matchManager?.PlayUiClick();
            activeOverlay = OverlayMode.Scores;
            RefreshAllUI();
        }

        public void OpenCredits()
        {
            matchManager?.PlayUiClick();
            activeOverlay = OverlayMode.Credits;
            RefreshAllUI();
        }

        public void CloseOverlays()
        {
            CancelKeybindListening();
            if (activeOverlay != OverlayMode.None)
            {
                matchManager?.PlayUiClick();
                activeOverlay = OverlayMode.None;
                RefreshAllUI();
            }
        }

        private void QueryElements(VisualElement root)
        {
            mainMenuLayer = root.Q<VisualElement>("MainMenuLayer");
            matchSetupLayer = root.Q<VisualElement>("MatchSetupLayer");
            inGameHudLayer = root.Q<VisualElement>("InGameHudLayer");
            settingsOverlay = root.Q<VisualElement>("SettingsOverlay");
            scoresOverlay = root.Q<VisualElement>("ScoresOverlay");
            creditsOverlay = root.Q<VisualElement>("CreditsOverlay");

            mainRootMenu = root.Q<VisualElement>("MainRootMenu");
            mainPlaySubmenu = root.Q<VisualElement>("MainPlaySubmenu");
            gamepadStatusPill = root.Q<VisualElement>("GamepadStatusPill");
            gamepadStatusText = root.Q<Label>("GamepadStatusText");
            btnTopScores = root.Q<Button>("BtnTopScores");
            btnTopSettings = root.Q<Button>("BtnTopSettings");
            btnMainPlay = root.Q<Button>("BtnMainPlay");
            btnMainScores = root.Q<Button>("BtnMainScores");
            btnMainSettings = root.Q<Button>("BtnMainSettings");
            btnMainCredits = root.Q<Button>("BtnMainCredits");
            btnMainQuit = root.Q<Button>("BtnMainQuit");
            btnSubFreePractice = root.Q<Button>("BtnSubFreePractice");
            btnSubTimedChallenge = root.Q<Button>("BtnSubTimedChallenge");
            btnSubBack = root.Q<Button>("BtnSubBack");

            btnSetupBack = root.Q<Button>("BtnSetupBack");
            btnSetupKeybinds = root.Q<Button>("BtnSetupKeybinds");
            btnSetupModeCycle = root.Q<Button>("BtnSetupModeCycle");
            btnSetupCamCycle = root.Q<Button>("BtnSetupCamCycle");
            btnSetupDriveCycle = root.Q<Button>("BtnSetupDriveCycle");
            btnSetupAimToggle = root.Q<Button>("BtnSetupAimToggle");
            sliderSetupFov = root.Q<Slider>("SliderSetupFov");
            valSetupFov = root.Q<Label>("ValSetupFov");
            setupModeRuleTitle = root.Q<Label>("SetupModeRuleTitle");
            setupModeRuleDesc = root.Q<Label>("SetupModeRuleDesc");
            setupBestScoreLabel = root.Q<Label>("SetupBestScoreLabel");
            btnSetupStart = root.Q<Button>("BtnSetupStart");

            pausePanel = root.Q<VisualElement>("PausePanel");
            summaryPanel = root.Q<VisualElement>("SummaryPanel");
            btnPauseResume = root.Q<Button>("BtnPauseResume");
            btnPauseRestart = root.Q<Button>("BtnPauseRestart");
            btnPauseSettings = root.Q<Button>("BtnPauseSettings");
            btnPauseScores = root.Q<Button>("BtnPauseScores");
            btnPauseSetup = root.Q<Button>("BtnPauseSetup");
            btnPauseMainMenu = root.Q<Button>("BtnPauseMainMenu");

            summaryTotalScore = root.Q<Label>("SummaryTotalScore");
            summaryBestScore = root.Q<Label>("SummaryBestScore");
            summaryNewBest = root.Q<Label>("SummaryNewBest");
            summaryHiveRow = root.Q<Label>("SummaryHiveRow");
            summaryCellRow = root.Q<Label>("SummaryCellRow");
            summaryGardenRow = root.Q<Label>("SummaryGardenRow");
            summaryParkRow = root.Q<Label>("SummaryParkRow");
            btnSummaryPlayAgain = root.Q<Button>("BtnSummaryPlayAgain");
            btnSummarySetup = root.Q<Button>("BtnSummarySetup");
            btnSummaryMainMenu = root.Q<Button>("BtnSummaryMainMenu");

            scoreboardTitle = root.Q<Label>("ScoreboardTitle");
            indDriveScoop = root.Q<VisualElement>("IndDriveScoop");
            indDriveScoopText = root.Q<Label>("IndDriveScoopText");
            for (int i = 0; i < 4; i++)
            {
                hopperDots[i] = root.Q<VisualElement>($"HopperDot{i}");
            }
            hudHopperCount = root.Q<Label>("HudHopperCount");
            blueScoreValue = root.Q<Label>("BlueScoreValue");
            clockProgressFill = root.Q<VisualElement>("ClockProgressFill");
            clockText = root.Q<Label>("ClockText");
            redScoreValue = root.Q<Label>("RedScoreValue");
            hudTipCount = root.Q<Label>("HudTipCount");
            indAutoAim = root.Q<VisualElement>("IndAutoAim");
            indAutoAimText = root.Q<Label>("IndAutoAimText");
            subtabStageText = root.Q<Label>("SubtabStageText");
            subtabEomText = root.Q<Label>("SubtabEomText");
            fpsLabel = root.Q<Label>("FpsLabel");

            hiveTipToast = root.Q<VisualElement>("HiveTipToast");
            hiveTipToastText = root.Q<Label>("HiveTipToastText");
            countdownBadge = root.Q<VisualElement>("CountdownBadge");
            countdownNumLabel = root.Q<Label>("CountdownNum");

            btnSettingsBack = root.Q<Button>("BtnSettingsBack");
            tabControls = root.Q<Button>("TabControls");
            tabKeybinds = root.Q<Button>("TabKeybinds");
            tabDisplay = root.Q<Button>("TabDisplay");
            paneControls = root.Q<VisualElement>("PaneControls");
            paneKeybinds = root.Q<VisualElement>("PaneKeybinds");
            paneDisplay = root.Q<VisualElement>("PaneDisplay");
            btnSetDriveMode = root.Q<Button>("BtnSetDriveMode");
            btnSetAutoAim = root.Q<Button>("BtnSetAutoAim");
            sliderSlowSpeed = root.Q<Slider>("SliderSlowSpeed");
            valSlowSpeed = root.Q<Label>("ValSlowSpeed");
            sliderDeadzone = root.Q<Slider>("SliderDeadzone");
            valDeadzone = root.Q<Label>("ValDeadzone");
            btnSetDefaultCam = root.Q<Button>("BtnSetDefaultCam");
            sliderFov = root.Q<Slider>("SliderFov");
            valFov = root.Q<Label>("ValFov");
            btnSetShowFps = root.Q<Button>("BtnSetShowFps");
            btnSettingsReset = root.Q<Button>("BtnSettingsReset");
            keybindListenHint = root.Q<Label>("KeybindListenHint");

            rebindButtons.Clear();
            foreach (BioBuzzKeybinds.ActionId act in Enum.GetValues(typeof(BioBuzzKeybinds.ActionId)))
            {
                var btn = root.Q<Button>($"BtnBind_{act}");
                if (btn != null) rebindButtons[act] = btn;
            }

            btnScoresBack = root.Q<Button>("BtnScoresBack");
            scoresBestVal = root.Q<Label>("ScoresBestVal");
            scoresMaxTipsVal = root.Q<Label>("ScoresMaxTipsVal");
            scoresMatchesVal = root.Q<Label>("ScoresMatchesVal");
            scoresTableContainer = root.Q<VisualElement>("ScoresTableContainer");
            scoresEmptyNote = root.Q<Label>("ScoresEmptyNote");
            btnScoresClear = root.Q<Button>("BtnScoresClear");

            btnCreditsBack = root.Q<Button>("BtnCreditsBack");
            btnCreditsClose = root.Q<Button>("BtnCreditsClose");
        }

        private void BindInteractions()
        {
            // Main Menu
            if (btnMainPlay != null) btnMainPlay.clicked += () => { matchManager?.PlayUiClick(); OpenPlaySubmenu(true); };
            if (btnMainScores != null) btnMainScores.clicked += OpenScores;
            if (btnMainSettings != null) btnMainSettings.clicked += () => OpenSettings(0);
            if (btnMainCredits != null) btnMainCredits.clicked += OpenCredits;
            if (btnMainQuit != null) btnMainQuit.clicked += () => matchManager?.QuitApplication();
            if (btnTopScores != null) btnTopScores.clicked += OpenScores;
            if (btnTopSettings != null) btnTopSettings.clicked += () => OpenSettings(0);

            if (btnSubFreePractice != null) btnSubFreePractice.clicked += () => matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.FreePractice);
            if (btnSubTimedChallenge != null) btnSubTimedChallenge.clicked += () => matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge);
            if (btnSubBack != null) btnSubBack.clicked += () => { matchManager?.PlayUiClick(); OpenPlaySubmenu(false); };

            // Hover selection highlight on main menu rails (MoSim signature white box follows cursor)
            BindRailSelection(new[] { btnMainPlay, btnMainScores, btnMainSettings, btnMainCredits, btnMainQuit });
            BindRailSelection(new[] { btnSubFreePractice, btnSubTimedChallenge, btnSubBack });

            // Match Setup
            if (btnSetupBack != null) btnSetupBack.clicked += () => { inPlaySubmenu = true; matchManager?.ShowMainMenu(); };
            if (btnSetupKeybinds != null) btnSetupKeybinds.clicked += () => OpenSettings(1);
            if (btnSetupModeCycle != null) btnSetupModeCycle.clicked += ToggleGameMode;
            if (btnSetupCamCycle != null) btnSetupCamCycle.clicked += CyclePreferredCamera;
            if (btnSetupDriveCycle != null) btnSetupDriveCycle.clicked += ToggleDriveMode;
            if (btnSetupAimToggle != null) btnSetupAimToggle.clicked += ToggleAutoAim;
            if (sliderSetupFov != null)
            {
                sliderSetupFov.RegisterValueChangedCallback(evt =>
                {
                    matchManager?.SetDriverStationFov(evt.newValue);
                    int rounded = Mathf.RoundToInt(evt.newValue);
                    if (valSetupFov != null) valSetupFov.text = rounded.ToString();
                    sliderFov?.SetValueWithoutNotify(evt.newValue);
                    if (valFov != null) valFov.text = rounded.ToString();
                });
            }
            if (btnSetupStart != null) btnSetupStart.clicked += () => matchManager?.StartSelectedMatch();

            // Pause Dock
            if (btnPauseResume != null) btnPauseResume.clicked += () => matchManager?.ResumeMatch();
            if (btnPauseRestart != null) btnPauseRestart.clicked += () => matchManager?.RestartCurrentMode();
            if (btnPauseSettings != null) btnPauseSettings.clicked += () => OpenSettings(0);
            if (btnPauseScores != null) btnPauseScores.clicked += OpenScores;
            if (btnPauseSetup != null) btnPauseSetup.clicked += () => matchManager?.ShowMatchSetup();
            if (btnPauseMainMenu != null) btnPauseMainMenu.clicked += () => { inPlaySubmenu = false; matchManager?.ShowMainMenu(); };

            // Summary Dock
            if (btnSummaryPlayAgain != null) btnSummaryPlayAgain.clicked += () => matchManager?.StartTimedChallenge();
            if (btnSummarySetup != null) btnSummarySetup.clicked += () => matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge);
            if (btnSummaryMainMenu != null) btnSummaryMainMenu.clicked += () => { inPlaySubmenu = false; matchManager?.ShowMainMenu(); };

            // Settings Overlay
            if (btnSettingsBack != null) btnSettingsBack.clicked += CloseOverlays;
            if (tabControls != null) tabControls.clicked += () => { CancelKeybindListening(); activeSettingsTab = SettingsTab.Controls; RefreshSettingsOverlay(); };
            if (tabKeybinds != null) tabKeybinds.clicked += () => { CancelKeybindListening(); activeSettingsTab = SettingsTab.Keybinds; RefreshSettingsOverlay(); };
            if (tabDisplay != null) tabDisplay.clicked += () => { CancelKeybindListening(); activeSettingsTab = SettingsTab.Display; RefreshSettingsOverlay(); };
            if (btnSetDriveMode != null) btnSetDriveMode.clicked += ToggleDriveMode;
            if (btnSetAutoAim != null) btnSetAutoAim.clicked += ToggleAutoAim;
            if (btnSetDefaultCam != null) btnSetDefaultCam.clicked += CyclePreferredCamera;
            if (btnSetShowFps != null) btnSetShowFps.clicked += ToggleShowFps;
            if (btnSettingsReset != null) btnSettingsReset.clicked += () =>
            {
                CancelKeybindListening();
                if (activeSettingsTab == SettingsTab.Keybinds)
                {
                    matchManager?.PlayUiClick();
                    BioBuzzKeybinds.ClearAll();
                }
                else
                {
                    matchManager?.ResetSettingsToDefaults();
                }
                RefreshAllUI();
            };

            foreach (var kv in rebindButtons)
            {
                BioBuzzKeybinds.ActionId act = kv.Key;
                kv.Value.clicked += () => StartKeybindListening(act);
            }

            if (sliderSlowSpeed != null)
            {
                sliderSlowSpeed.RegisterValueChangedCallback(evt =>
                {
                    if (matchManager?.RobotDrive != null)
                    {
                        matchManager.RobotDrive.SlowModeMultiplier = evt.newValue / 100f;
                    }
                    if (valSlowSpeed != null) valSlowSpeed.text = $"{Mathf.RoundToInt(evt.newValue)}%";
                });
            }

            if (sliderDeadzone != null)
            {
                sliderDeadzone.RegisterValueChangedCallback(evt =>
                {
                    float dz = evt.newValue / 100f;
                    if (matchManager?.RobotDrive != null)
                    {
                        matchManager.RobotDrive.StickDeadzone = dz;
                    }
                    if (valDeadzone != null) valDeadzone.text = dz.ToString("0.00");
                });
            }

            if (sliderFov != null)
            {
                sliderFov.RegisterValueChangedCallback(evt =>
                {
                    matchManager?.SetDriverStationFov(evt.newValue);
                    if (valFov != null) valFov.text = Mathf.RoundToInt(evt.newValue).ToString();
                });
            }

            // Scores Overlay
            if (btnScoresBack != null) btnScoresBack.clicked += CloseOverlays;
            if (btnScoresClear != null) btnScoresClear.clicked += () => { matchManager?.ClearScoreHistory(); RefreshScoresOverlay(); };

            // Credits Overlay
            if (btnCreditsBack != null) btnCreditsBack.clicked += CloseOverlays;
            if (btnCreditsClose != null) btnCreditsClose.clicked += CloseOverlays;
        }

        private static void BindRailSelection(Button[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                Button btn = items[i];
                if (btn == null) continue;
                btn.RegisterCallback<MouseEnterEvent>(_ =>
                {
                    for (int j = 0; j < items.Length; j++)
                    {
                        items[j]?.EnableInClassList("mosim-menu-item--selected", items[j] == btn);
                    }
                });
            }
        }

        private void ToggleGameMode()
        {
            if (matchManager == null) return;
            var next = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.FreePractice
                ? BioBuzzMatchManager.GameMode.TimedChallenge
                : BioBuzzMatchManager.GameMode.FreePractice;
            matchManager.SetSelectedMode(next);
            RefreshMatchSetup();
        }

        private void CyclePreferredCamera()
        {
            if (matchManager == null) return;
            int idx = 0;
            for (int i = 0; i < SelectableCameras.Length; i++)
            {
                if (SelectableCameras[i] == matchManager.PreferredCameraPreset)
                {
                    idx = (i + 1) % SelectableCameras.Length;
                    break;
                }
            }
            matchManager.SetPreferredCameraPreset(SelectableCameras[idx]);
            RefreshMatchSetup();
            RefreshSettingsOverlay();
        }

        private void ToggleDriveMode()
        {
            if (matchManager?.RobotDrive == null) return;
            matchManager.PlayUiClick();
            matchManager.RobotDrive.SetFieldCentric(!matchManager.RobotDrive.IsFieldCentric);
            RefreshMatchSetup();
            RefreshSettingsOverlay();
        }

        private void ToggleAutoAim()
        {
            if (matchManager?.RobotShooter == null) return;
            matchManager.PlayUiClick();
            matchManager.RobotShooter.SetAutoAim(!matchManager.RobotShooter.IsAutoAimEnabled);
            RefreshMatchSetup();
            RefreshSettingsOverlay();
        }

        private void ToggleShowFps()
        {
            if (matchManager == null) return;
            matchManager.PlayUiClick();
            matchManager.SetShowFps(!matchManager.ShowFps);
            RefreshSettingsOverlay();
            if (fpsLabel != null) SetVisible(fpsLabel, matchManager.ShowFps);
        }

        private void HandleEscapeAndShortcuts()
        {
            Keyboard kb = Keyboard.current;
            Gamepad gp = Gamepad.current;

            bool escPressed = (kb != null && kb.escapeKey.wasPressedThisFrame) ||
                              (gp != null && gp.selectButton.wasPressedThisFrame);
            if (!escPressed) return;

            if (activeOverlay != OverlayMode.None)
            {
                CloseOverlays();
                return;
            }

            switch (matchManager.CurrentPhase)
            {
                case BioBuzzMatchManager.MatchPhase.MainMenu:
                    if (inPlaySubmenu)
                    {
                        matchManager.PlayUiClick();
                        OpenPlaySubmenu(false);
                    }
                    break;

                case BioBuzzMatchManager.MatchPhase.MatchSetup:
                    inPlaySubmenu = true;
                    matchManager.ShowMainMenu();
                    break;

                case BioBuzzMatchManager.MatchPhase.Playing:
                case BioBuzzMatchManager.MatchPhase.Countdown:
                    matchManager.PauseMatch();
                    break;

                case BioBuzzMatchManager.MatchPhase.Paused:
                    matchManager.ResumeMatch();
                    break;
            }
        }

        private void HandlePhaseChanged(BioBuzzMatchManager.MatchPhase phase)
        {
            activeOverlay = OverlayMode.None;
            if (phase == BioBuzzMatchManager.MatchPhase.Playing || phase == BioBuzzMatchManager.MatchPhase.Countdown)
            {
                lastDisplayedRedScore = -1;
            }
            RefreshAllUI();
        }

        private void HandleHiveTipScored(int tipCount)
        {
            if (hiveTipToast == null) return;
            if (hiveTipToastText != null)
            {
                hiveTipToastText.text = $"+20   HIVE TIP #{tipCount}!";
            }
            hiveTipToast.RemoveFromClassList("hidden");
            toastHideTime = Time.time + 2.2f;
            scorePulseEndTime = Time.time + 0.40f;
            redScoreValue?.AddToClassList("sb-big-score--pulse");
        }

        private void HandleMatchFinished()
        {
            RefreshSummaryPanel();
        }

        public void RefreshAllUI()
        {
            if (Root == null || matchManager == null) return;

            var phase = matchManager.CurrentPhase;
            bool hasOverlay = activeOverlay != OverlayMode.None;

            SetVisible(mainMenuLayer, phase == BioBuzzMatchManager.MatchPhase.MainMenu && !hasOverlay);
            SetVisible(matchSetupLayer, phase == BioBuzzMatchManager.MatchPhase.MatchSetup && !hasOverlay);

            bool showInGame = phase == BioBuzzMatchManager.MatchPhase.Countdown ||
                              phase == BioBuzzMatchManager.MatchPhase.Playing ||
                              phase == BioBuzzMatchManager.MatchPhase.Paused ||
                              phase == BioBuzzMatchManager.MatchPhase.Finished;
            SetVisible(inGameHudLayer, showInGame && !hasOverlay);

            SetVisible(settingsOverlay, activeOverlay == OverlayMode.Settings);
            SetVisible(scoresOverlay, activeOverlay == OverlayMode.Scores);
            SetVisible(creditsOverlay, activeOverlay == OverlayMode.Credits);

            // Main menu sub-navigation
            SetVisible(mainRootMenu, !inPlaySubmenu);
            SetVisible(mainPlaySubmenu, inPlaySubmenu);

            // In-game docked panels
            SetVisible(pausePanel, phase == BioBuzzMatchManager.MatchPhase.Paused);
            SetVisible(summaryPanel, phase == BioBuzzMatchManager.MatchPhase.Finished);
            SetVisible(countdownBadge, phase == BioBuzzMatchManager.MatchPhase.Countdown);

            if (fpsLabel != null) SetVisible(fpsLabel, matchManager.ShowFps);

            RefreshGamepadBadge();
            RefreshMatchSetup();
            RefreshLiveScoreboard();
            RefreshSummaryPanel();
            RefreshSettingsOverlay();
            RefreshScoresOverlay();
        }

        private void RefreshGamepadBadge()
        {
            if (gamepadStatusPill == null || gamepadStatusText == null) return;
            bool hasPad = Gamepad.all.Count > 0;
            gamepadStatusPill.EnableInClassList("gamepad-pill--connected", hasPad);
            gamepadStatusText.text = hasPad ? $"手柄已连接 ({Gamepad.all[0].displayName})" : "PS5 / 键盘模式";
        }

        private void RefreshMatchSetup()
        {
            if (matchManager == null) return;

            bool isTimed = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.TimedChallenge;
            if (btnSetupModeCycle != null)
            {
                btnSetupModeCycle.text = isTimed ? "计时挑战 2:00 TeleOp" : "自由练习 Free Practice";
            }

            if (btnSetupCamCycle != null)
            {
                btnSetupCamCycle.text = GetCameraDisplayName(matchManager.PreferredCameraPreset);
            }

            if (btnSetupDriveCycle != null && matchManager.RobotDrive != null)
            {
                btnSetupDriveCycle.text = matchManager.RobotDrive.IsFieldCentric ? "无头场地系 (Field)" : "车头朝向系 (Robot)";
            }

            if (btnSetupAimToggle != null && matchManager.RobotShooter != null)
            {
                btnSetupAimToggle.EnableInClassList("mosim-toggle-track--on", matchManager.RobotShooter.IsAutoAimEnabled);
            }

            if (matchManager.CameraRig != null)
            {
                float fov = matchManager.CameraRig.DriverStationFov;
                sliderSetupFov?.SetValueWithoutNotify(fov);
                if (valSetupFov != null) valSetupFov.text = Mathf.RoundToInt(fov).ToString();
            }

            if (setupModeRuleTitle != null)
            {
                setupModeRuleTitle.text = isTimed ? "计时挑战（BIOBUZZ 官方 2:00 手动阶段）" : "自由练习（无限时长 · 随时复位）";
            }

            if (setupModeRuleDesc != null)
            {
                setupModeRuleDesc.text = isTimed
                    ? "严格 2:00 手动计时（3 秒发车、1:00 Nectar 阶段提示、最后 30 秒 Endgame），实时统计 Hive 翻转 +20 分，终场自动结算 Cell/Garden/Park 并录入排行榜。"
                    : "无倒计时限制，保留实时 Hive 翻转记分与弹仓状态，适合反复练习麦轮走位、顺墙花铲与自动瞄准节奏，随时可重置全场。";
            }

            if (setupBestScoreLabel != null)
            {
                setupBestScoreLabel.text = $"{matchManager.BestTimedScore} 分";
            }
        }

        private void RefreshLiveScoreboard()
        {
            if (matchManager == null) return;

            bool isTimed = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.TimedChallenge;
            if (scoreboardTitle != null)
            {
                scoreboardTitle.text = isTimed
                    ? "BioBuzz Simulator  ·  2:00 计时挑战"
                    : "BioBuzz Simulator  ·  自由练习";
            }

            // Scores (official BIOBUZZ live score starts cleanly at 0; Hive Tip awards +20)
            int redLive = matchManager.LiveScore;
            if (redScoreValue != null)
            {
                if (redLive != lastDisplayedRedScore)
                {
                    redScoreValue.text = redLive.ToString();
                    if (lastDisplayedRedScore >= 0 && redLive > lastDisplayedRedScore)
                    {
                        scorePulseEndTime = Time.time + 0.35f;
                        redScoreValue.AddToClassList("sb-big-score--pulse");
                    }
                    lastDisplayedRedScore = redLive;
                }
                if (Time.time > scorePulseEndTime)
                {
                    redScoreValue.RemoveFromClassList("sb-big-score--pulse");
                }
            }

            if (blueScoreValue != null) blueScoreValue.text = matchManager.BlueLiveScore.ToString();
            if (hudTipCount != null) hudTipCount.text = matchManager.HiveTipCount.ToString();

            // Clock & progress stripe
            if (clockText != null)
            {
                float sec = isTimed ? matchManager.RemainingSeconds : matchManager.ElapsedSeconds;
                clockText.text = FormatClock(sec, countDown: isTimed);
                bool urgent = isTimed && matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Playing && sec <= 30f;
                clockText.EnableInClassList("sb-clock-text--urgent", urgent);
            }

            if (clockProgressFill != null)
            {
                float pct = isTimed
                    ? Mathf.Clamp01(matchManager.RemainingSeconds / Mathf.Max(1f, matchManager.TeleOpDuration)) * 100f
                    : 100f;
                clockProgressFill.style.width = Length.Percent(pct);
                clockProgressFill.EnableInClassList("sb-progress-fill--practice", !isTimed);
                clockProgressFill.EnableInClassList("sb-progress-fill--amber", isTimed && matchManager.RemainingSeconds <= 60f && matchManager.RemainingSeconds > 30f);
                clockProgressFill.EnableInClassList("sb-progress-fill--endgame", isTimed && matchManager.RemainingSeconds <= 30f);
            }

            // Bottom mini sub-tab directly under clock
            if (subtabStageText != null)
            {
                switch (matchManager.CurrentTeleOpStage)
                {
                    case BioBuzzMatchManager.TeleOpStage.Practice:
                        subtabStageText.text = "FREE ∞";
                        break;
                    case BioBuzzMatchManager.TeleOpStage.NectarUnlocked:
                        subtabStageText.text = "NECTAR";
                        break;
                    case BioBuzzMatchManager.TeleOpStage.Endgame:
                        subtabStageText.text = "ENDGAME";
                        break;
                    case BioBuzzMatchManager.TeleOpStage.TimeUp:
                        subtabStageText.text = "FINAL";
                        break;
                    default:
                        subtabStageText.text = "TELEOP";
                        break;
                }
            }

            if (subtabEomText != null)
            {
                subtabEomText.text = $"终盘 +{matchManager.EndOfMatchBonus}";
            }

            // VESPA 19705 compact integrated indicators
            var shooter = matchManager.RobotShooter;
            var drive = matchManager.RobotDrive;

            if (shooter != null)
            {
                int held = shooter.HeldPollenCount;
                if (hudHopperCount != null) hudHopperCount.text = $"{held}/4";
                for (int i = 0; i < 4; i++)
                {
                    hopperDots[i]?.EnableInClassList("sb-dot--filled", i < held);
                }

                if (indAutoAim != null && indAutoAimText != null)
                {
                    bool autoOn = shooter.IsAutoAimEnabled;
                    indAutoAimText.text = autoOn ? "自瞄" : "手动";
                    indAutoAim.EnableInClassList("sb-gold-badge--muted", !autoOn);
                }
            }

            if (indDriveScoop != null && indDriveScoopText != null)
            {
                bool scoopOut = shooter != null && shooter.IsScoopDeployed;
                if (scoopOut)
                {
                    indDriveScoopText.text = "花铲";
                    indDriveScoop.AddToClassList("sb-gold-badge--alert");
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--muted");
                }
                else
                {
                    bool fc = drive == null || drive.IsFieldCentric;
                    indDriveScoopText.text = fc ? "无头" : "车头";
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--alert");
                    indDriveScoop.EnableInClassList("sb-gold-badge--muted", !fc);
                }
            }

            // Countdown & Hive Tip toast
            if (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Countdown && countdownNumLabel != null)
            {
                int secLeft = Mathf.CeilToInt(Mathf.Max(0.01f, matchManager.CountdownRemaining));
                countdownNumLabel.text = secLeft.ToString();
            }

            if (hiveTipToast != null && !hiveTipToast.ClassListContains("hidden") && Time.time >= toastHideTime)
            {
                hiveTipToast.AddToClassList("hidden");
            }
        }

        private void RefreshSummaryPanel()
        {
            if (matchManager == null) return;
            if (summaryTotalScore != null) summaryTotalScore.text = matchManager.TotalScore.ToString();
            if (summaryBestScore != null) summaryBestScore.text = $"历史最高 BEST: {matchManager.BestTimedScore}";
            if (summaryNewBest != null) SetVisible(summaryNewBest, matchManager.IsNewBestScore);

            if (summaryHiveRow != null) summaryHiveRow.text = $"{matchManager.HiveTipCount} 次 · +{matchManager.HiveTipPoints}";
            if (summaryCellRow != null) summaryCellRow.text = $"{matchManager.RaisedCellBallCount} 颗 · +{matchManager.RaisedCellPoints}";
            if (summaryGardenRow != null) summaryGardenRow.text = $"{matchManager.RedGardenBallCount} 颗 · +{matchManager.RedGardenPoints}";
            if (summaryParkRow != null) summaryParkRow.text = matchManager.IsRobotParked ? "已停靠 · +5" : "未停靠 · +0";
        }

        private void RefreshSettingsOverlay()
        {
            if (matchManager == null) return;

            tabControls?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Controls);
            tabKeybinds?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Keybinds);
            tabDisplay?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Display);

            SetVisible(paneControls, activeSettingsTab == SettingsTab.Controls);
            SetVisible(paneKeybinds, activeSettingsTab == SettingsTab.Keybinds);
            SetVisible(paneDisplay, activeSettingsTab == SettingsTab.Display);

            if (matchManager.RobotDrive != null)
            {
                if (btnSetDriveMode != null)
                {
                    btnSetDriveMode.text = matchManager.RobotDrive.IsFieldCentric ? "无头场地系 (Field)" : "车头朝向系 (Robot)";
                }
                float slowPct = matchManager.RobotDrive.SlowModeMultiplier * 100f;
                sliderSlowSpeed?.SetValueWithoutNotify(slowPct);
                if (valSlowSpeed != null) valSlowSpeed.text = $"{Mathf.RoundToInt(slowPct)}%";

                float dzPct = matchManager.RobotDrive.StickDeadzone * 100f;
                sliderDeadzone?.SetValueWithoutNotify(dzPct);
                if (valDeadzone != null) valDeadzone.text = matchManager.RobotDrive.StickDeadzone.ToString("0.00");
            }

            if (matchManager.RobotShooter != null && btnSetAutoAim != null)
            {
                btnSetAutoAim.EnableInClassList("mosim-toggle-track--on", matchManager.RobotShooter.IsAutoAimEnabled);
            }

            if (btnSetDefaultCam != null)
            {
                btnSetDefaultCam.text = GetCameraDisplayName(matchManager.PreferredCameraPreset);
            }

            if (matchManager.CameraRig != null)
            {
                float fov = matchManager.CameraRig.DriverStationFov;
                sliderFov?.SetValueWithoutNotify(fov);
                if (valFov != null) valFov.text = Mathf.RoundToInt(fov).ToString();
            }

            if (btnSetShowFps != null)
            {
                btnSetShowFps.EnableInClassList("mosim-toggle-track--on", matchManager.ShowFps);
            }

            RefreshKeybindButtons();
        }

        private void StartKeybindListening(BioBuzzKeybinds.ActionId action)
        {
            matchManager?.PlayUiClick();
            listeningAction = action;
            BioBuzzKeybinds.IsListeningForRebind = true;
            RefreshKeybindButtons();
        }

        private void CancelKeybindListening()
        {
            listeningAction = null;
            BioBuzzKeybinds.IsListeningForRebind = false;
            RefreshKeybindButtons();
        }

        private bool HandleKeybindCapture()
        {
            if (!listeningAction.HasValue) return false;
            Keyboard kb = Keyboard.current;
            if (kb == null) return true;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                CancelKeybindListening();
                return true;
            }

            if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)
            {
                BioBuzzKeybinds.SetKey(listeningAction.Value, Key.None);
                matchManager?.PlayUiClick();
                CancelKeybindListening();
                return true;
            }

            foreach (var keyCtrl in kb.allKeys)
            {
                if (keyCtrl == null || !keyCtrl.wasPressedThisFrame) continue;
                Key pressed = keyCtrl.keyCode;
                if (pressed == Key.None || pressed == Key.Escape || pressed == Key.Backspace || pressed == Key.Delete)
                    continue;

                BioBuzzKeybinds.SetKey(listeningAction.Value, pressed);
                matchManager?.PlayUiClick();
                CancelKeybindListening();
                return true;
            }

            return true;
        }

        private void RefreshKeybindButtons()
        {
            foreach (var kv in rebindButtons)
            {
                BioBuzzKeybinds.ActionId act = kv.Key;
                Button btn = kv.Value;
                if (btn == null) continue;

                bool isListening = listeningAction.HasValue && listeningAction.Value == act;
                Key bound = BioBuzzKeybinds.GetKey(act);

                btn.EnableInClassList("rebind-btn--listening", isListening);
                btn.EnableInClassList("rebind-btn--empty", !isListening && bound == Key.None);
                btn.text = isListening ? "请按键..." : BioBuzzKeybinds.FormatKeyLabel(bound);
            }

            if (keybindListenHint != null)
            {
                keybindListenHint.text = listeningAction.HasValue
                    ? "正在监听键盘：请按任意键绑定 · Backspace 清空 · Esc 取消"
                    : "提示：点击按钮后按任意键绑定 · Backspace 清空 · Esc 取消";
            }
        }

        private void RefreshScoresOverlay()
        {
            if (matchManager == null) return;

            if (scoresBestVal != null) scoresBestVal.text = matchManager.BestTimedScore.ToString();
            if (scoresMaxTipsVal != null) scoresMaxTipsVal.text = matchManager.BestHiveTips.ToString();
            if (scoresMatchesVal != null) scoresMatchesVal.text = matchManager.MatchesCompleted.ToString();

            if (scoresTableContainer == null) return;
            scoresTableContainer.Clear();

            var history = matchManager.ScoreHistory;
            bool hasRows = history != null && history.Count > 0;
            SetVisible(scoresEmptyNote, !hasRows);

            if (!hasRows) return;

            for (int i = 0; i < history.Count; i++)
            {
                var r = history[i];
                var row = new VisualElement();
                row.AddToClassList("score-entry-row");

                var rankLbl = new Label($"#{i + 1}");
                rankLbl.AddToClassList("score-entry-rank");

                var scoreLbl = new Label($"{r.FinalScore} 分");
                scoreLbl.AddToClassList("score-entry-score");

                var detailLbl = new Label($"Hive 翻转 {r.HiveTips} 次 (+{r.HiveTips * 20})  ·  终盘结算 +{r.EndOfMatchBonus}");
                detailLbl.AddToClassList("score-entry-detail");

                var timeLbl = new Label(r.Timestamp);
                timeLbl.AddToClassList("score-entry-time");

                row.Add(rankLbl);
                row.Add(scoreLbl);
                row.Add(detailLbl);
                row.Add(timeLbl);
                scoresTableContainer.Add(row);
            }
        }

        private void UpdateFpsCounter()
        {
            fpsAccum += Time.unscaledDeltaTime;
            fpsFrames++;
            if (Time.unscaledTime >= nextFpsUpdateTime)
            {
                int fps = fpsAccum > 0.0001f ? Mathf.RoundToInt(fpsFrames / fpsAccum) : 60;
                if (fpsLabel != null) fpsLabel.text = $"FPS: {fps}";
                fpsAccum = 0f;
                fpsFrames = 0;
                nextFpsUpdateTime = Time.unscaledTime + 0.35f;
            }
        }

        private static string GetCameraDisplayName(ArenaCameraRig.CameraPreset preset)
        {
            switch (preset)
            {
                case ArenaCameraRig.CameraPreset.Broadcast: return "转播视角 (Broadcast)";
                case ArenaCameraRig.CameraPreset.RobotFollow: return "跟车视角 (Follow)";
                case ArenaCameraRig.CameraPreset.TopDown: return "顶视俯瞰 (Top-Down)";
                case ArenaCameraRig.CameraPreset.FreeOrbit: return "自由环绕 (Free)";
                case ArenaCameraRig.CameraPreset.RedDriverStation:
                default: return "红方驾驶台 (Driver)";
            }
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            el.EnableInClassList("hidden", !visible);
        }

        private static string FormatClock(float totalSeconds, bool countDown)
        {
            int secs = countDown
                ? Mathf.Max(0, Mathf.CeilToInt(totalSeconds))
                : Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
            int m = secs / 60;
            int s = secs % 60;
            return $"{m}:{s:00}";
        }
    }
}
