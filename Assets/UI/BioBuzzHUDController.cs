using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using BioBuzzSim.Field;
using BioBuzzSim.Game;
using BioBuzzSim.Network;
using BioBuzzSim.Robot;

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
            Credits = 3,
            LanLobby = 4,
            LanguageSplash = 5,
            AutoPlanner = 6
        }

        private enum SettingsTab
        {
            Controls = 0,
            Keybinds = 1,
            Display = 2,
            Changelog = 3
        }

        private enum SettingsDropdownKind
        {
            None = 0,
            Language = 1,
            DisplayMode = 2,
            Resolution = 3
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
        [SerializeField] private BioBuzzLanManager lanManager;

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
        private VisualElement lanLobbyOverlay;
        private VisualElement langSplashOverlay;
        private VisualElement autoPlannerHost;
        private BioBuzzAutoPlannerUI autoPlannerUi;
        private readonly Button[] btnSplashLangs = new Button[BioBuzzLocalization.LanguageCount];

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
        private Button btnSubAutoPlanner;
        private Button btnSubLanPk;
        private Button btnSubBack;

        // Match setup elements
        private Button btnSetupBack;
        private Button btnSetupKeybinds;
        private Button btnRobotGen1;
        private Button btnRobotGen2;
        private Button btnRobotRi3D;
        private Label robotSpecTitle;
        private Label robotSpecDesc;
        private Label setupTip1Body;
        private Label setupTip2Head;
        private Label setupTip2Body;
        private Label setupTip3Body;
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

        private Label summaryTitle;
        private Label summaryCaption;
        private Label summaryTotalScore;
        private Label summaryBestScore;
        private Label summaryNewBest;
        private Label summaryHiveRow;
        private Label summaryCellRow;
        private Label summaryGardenRow;
        private Label summaryParkRow;
        private Label summaryPenaltyRow;
        private Button btnSummaryPlayAgain;
        private Button btnSummarySetup;
        private Button btnSummaryMainMenu;

        private Label scoreboardRobotBrand;
        private Label scoreboardTitle;
        private Label scoreboardVersionRight;
        private Label refereeCardBadge;
        private Label blueRefereeCardBadge;
        private VisualElement indDriveScoop;
        private Label indDriveScoopText;
        private VisualElement hopperInsetBox;
        private readonly VisualElement[] hopperDots = new VisualElement[6];
        private Label hudHopperCount;
        private Label blueScoreValue;
        private VisualElement clockProgressFill;
        private Label clockText;
        private Label redScoreValue;
        private Label hudTipCount;
        private VisualElement hudRpmBox;
        private Label hudRpmValue;
        private int lastDisplayedRpm = -1;
        private float rpmFlashEndTime;
        private VisualElement indAutoAim;
        private Label indAutoAimText;
        private Label subtabStageText;
        private Label subtabEomText;
        private Label fpsLabel;
        private Button btnAutoSpeed;

        private VisualElement hiveTipToast;
        private Label hiveTipToastText;
        private VisualElement countdownBadge;
        private Label countdownSubLabel;
        private Label countdownNumLabel;

        // Settings overlay elements
        private Button btnSettingsBack;
        private Button tabControls;
        private Button tabKeybinds;
        private Button tabDisplay;
        private Button tabChangelog;
        private VisualElement paneControls;
        private VisualElement paneKeybinds;
        private VisualElement paneDisplay;
        private VisualElement paneChangelog;
        private ScrollView changelogScroll;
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
        private Slider sliderVolume;
        private Label valVolume;
        private Button btnSetDisplayMode;
        private Button btnSetResolution;
        private Button btnSetLanguage;
        private VisualElement langDropdownBackdrop;
        private VisualElement langDropdownMenu;
        private ScrollView dropdownScroll;
        private readonly List<Button> dropdownOptionButtons = new List<Button>(16);
        private SettingsDropdownKind openDropdownKind = SettingsDropdownKind.None;
        private SettingsDropdownKind lastClosedDropdownAnchor = SettingsDropdownKind.None;
        private Button btnSettingsReset;
        private enum RebindDevice
        {
            None = 0,
            Keyboard = 1,
            Gamepad = 2
        }

        private Label keybindListenHint;
        private Label secKeybindsLabel;
        private Label settingsGamepadHint;
        private readonly Dictionary<BioBuzzKeybinds.ActionId, Button> rebindButtons = new Dictionary<BioBuzzKeybinds.ActionId, Button>();
        private readonly Dictionary<BioBuzzKeybinds.ActionId, Button> gpRebindButtons = new Dictionary<BioBuzzKeybinds.ActionId, Button>();
        private BioBuzzKeybinds.ActionId? listeningAction;
        private RebindDevice listeningDevice = RebindDevice.None;
        private int listeningStartFrame = -1;

        // Unified Gamepad (PS5 DualSense / XInput) + Arrow-Key UI navigation state
        private struct NavItem
        {
            public VisualElement Element;
            public VisualElement RowHighlight;
            public Action OnConfirm;
            public Action<int> OnHorizontal;
            public Action OnClear;
            public int Column;
            public int Row;
        }

        private readonly List<NavItem> activeNavItems = new List<NavItem>(20);
        private int navIndex;
        private int lastNavContextKey = -1;
        private int lastMainRootIndex;
        private int lastSettingsColumn;
        private int lastLanColumn;

        private const float StickEnterThreshold = 0.55f;
        private const float StickReleaseThreshold = 0.30f;
        private const float NavRepeatInitialDelay = 0.36f;
        private const float NavRepeatInterval = 0.11f;
        private Vector2Int heldNavDir;
        private float nextNavRepeatTime;

        public string FocusedElementName =>
            (navIndex >= 0 && navIndex < activeNavItems.Count && activeNavItems[navIndex].Element != null)
                ? activeNavItems[navIndex].Element.name
                : string.Empty;
        public int ActiveNavCount => activeNavItems.Count;
        public bool IsUiNavigationActive => activeNavItems.Count > 0 && !listeningAction.HasValue;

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
        private Label creditsVersionPill;

        // LAN 1v1~2v2 PK Lobby overlay elements
        private Button btnLanBack;
        private VisualElement lanStatusBanner;
        private Label lanStatusText;
        private Label lanPingBadge;
        private VisualElement lanBrowseView;
        private VisualElement lanRoomView;
        private Label lanLocalIpValue;
        private Button btnLanModeToggle;
        private Button btnLanBrowseRobotToggle;
        private Button btnLanHostCreate;
        private Button btnLanRoomModeToggle;
        private Button btnLanRoomRobotToggle;
        private VisualElement lanRoomHostModeRow;
        private Button btnLanStartMatch;
        private Button btnLanHostClose;
        private Label lanRedCountPill;
        private Label lanBlueCountPill;
        private Label lanRoomInfoNote;
        private readonly Button[] btnLanSlots = new Button[BioBuzzLanManager.MaxSlots];
        private readonly Label[] lanSlotPlayers = new Label[BioBuzzLanManager.MaxSlots];
        private readonly Label[] lanSlotBadges = new Label[BioBuzzLanManager.MaxSlots];
        private Button btnLanRefresh;
        private Label lanScanStatusLabel;
        private ScrollView lanRoomsList;
        private Label lanRoomsEmpty;
        private VisualElement lanDirectConnectSection;
        private TextField inputLanIp;
        private Button btnLanJoinIp;
        private Button btnLanDisconnect;
        private readonly List<(Button btn, string hostIp, int port)> lanRoomButtons = new List<(Button, string, int)>();
        private string defaultVersionRightText = "v1.2.2 · LGXXXXXX";

        private bool inPlaySubmenu;
        private OverlayMode activeOverlay = OverlayMode.None;
        private SettingsTab activeSettingsTab = SettingsTab.Controls;

        private float toastHideTime;
        private float scorePulseEndTime;
        private float blueScorePulseEndTime;
        private int lastDisplayedRedScore = -1;
        private int lastDisplayedBlueScore = -1;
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
            if (!lanManager)
            {
                lanManager = FindAnyObjectByType<BioBuzzLanManager>();
            }
            if (!lanManager && matchManager != null)
            {
                lanManager = matchManager.gameObject.AddComponent<BioBuzzLanManager>();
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
                matchManager.OnAllianceHiveTipScored += HandleAllianceHiveTipScored;
                matchManager.OnMatchFinished += HandleMatchFinished;
            }

            if (lanManager != null)
            {
                lanManager.OnLanStateChanged += HandleLanStateChanged;
            }

            BioBuzzLocalization.OnLanguageChanged += HandleLanguageChanged;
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
                matchManager.OnAllianceHiveTipScored -= HandleAllianceHiveTipScored;
                matchManager.OnMatchFinished -= HandleMatchFinished;
            }

            if (lanManager != null)
            {
                lanManager.OnLanStateChanged -= HandleLanStateChanged;
            }

            BioBuzzLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(BioBuzzLocalization.Language _)
        {
            ApplyStaticLocalization();
            RefreshChangelogCards();
            RefreshAllUI();
        }

        private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
        {
            if (version == uiVersion && Root == root)
            {
                return;
            }

            uiVersion = version;
            Root = root;
            lastNavContextKey = -1;
            activeNavItems.Clear();
            if (Root == null) return;

            BioBuzzLocalization.EnsureInitialized();
            QueryElements(Root);
            BindInteractions();
            ApplyStaticLocalization();
            RefreshChangelogCards();
            if (!BioBuzzLocalization.HasConfirmedLanguage && langSplashOverlay != null)
            {
                activeOverlay = OverlayMode.LanguageSplash;
            }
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
            HandleGamepadAndKeyboardNavigation();
            UpdateFpsCounter();

            if (activeOverlay == OverlayMode.LanLobby)
            {
                RefreshLanLobbyLiveStatus();
            }
            else if (activeOverlay == OverlayMode.AutoPlanner)
            {
                autoPlannerUi?.UpdateTick(Time.unscaledDeltaTime);
            }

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
            CloseSettingsDropdown(playSound: false);
            activeOverlay = OverlayMode.Settings;
            activeSettingsTab = (SettingsTab)Mathf.Clamp(tabIndex, 0, 3);
            if (activeSettingsTab == SettingsTab.Changelog && changelogScroll != null)
            {
                changelogScroll.scrollOffset = Vector2.zero;
            }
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

        public void OpenLanLobby()
        {
            matchManager?.PlayUiClick();
            activeOverlay = OverlayMode.LanLobby;
            if (lanManager != null)
            {
                lanManager.StartRoomBrowser();
                if (inputLanIp != null && string.IsNullOrWhiteSpace(inputLanIp.value))
                {
                    inputLanIp.SetValueWithoutNotify(lanManager.LastTargetIp);
                }
            }
            RefreshAllUI();
        }

        public void OpenAutoPlanner()
        {
            matchManager?.PlayUiClick();
            activeOverlay = OverlayMode.AutoPlanner;
            autoPlannerUi?.OnOpened();
            RefreshAllUI();
        }

        public void CloseOverlays()
        {
            CancelKeybindListening();
            CloseSettingsDropdown(playSound: false);
            if (activeOverlay != OverlayMode.None)
            {
                if (activeOverlay == OverlayMode.LanguageSplash)
                {
                    ConfirmSplashLanguage(BioBuzzLocalization.CurrentLanguage);
                    return;
                }
                bool wasLanLobby = activeOverlay == OverlayMode.LanLobby;
                if (activeOverlay == OverlayMode.AutoPlanner)
                {
                    autoPlannerUi?.OnClosed();
                }
                matchManager?.PlayUiBack();
                activeOverlay = OverlayMode.None;
                if (wasLanLobby && lanManager != null)
                {
                    lanManager.StopRoomBrowser();
                    if (!lanManager.IsInLanMatch && lanManager.CurrentState != BioBuzzLanManager.LanState.Idle)
                    {
                        lanManager.Disconnect(returnToMainMenu: false);
                    }
                }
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
            lanLobbyOverlay = root.Q<VisualElement>("LanLobbyOverlay");
            langSplashOverlay = root.Q<VisualElement>("LanguageSplashOverlay");
            autoPlannerHost = root.Q<VisualElement>("AutoPlannerHost");
            if (autoPlannerHost != null)
            {
                autoPlannerUi = new BioBuzzAutoPlannerUI(
                    autoPlannerHost,
                    matchManager,
                    onBack: CloseOverlays,
                    onRunSandbox: () =>
                    {
                        activeOverlay = OverlayMode.None;
                        matchManager?.StartAutoSandbox();
                    },
                    onRunFull230: () =>
                    {
                        activeOverlay = OverlayMode.None;
                        matchManager?.StartFullMatch230();
                    });
            }
            for (int i = 0; i < BioBuzzLocalization.LanguageCount; i++)
            {
                btnSplashLangs[i] = root.Q<Button>($"BtnSplashLang{i}");
            }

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
            btnSubAutoPlanner = root.Q<Button>("BtnSubAutoPlanner");
            btnSubLanPk = root.Q<Button>("BtnSubLanPk");
            btnSubBack = root.Q<Button>("BtnSubBack");

            btnSetupBack = root.Q<Button>("BtnSetupBack");
            btnSetupKeybinds = root.Q<Button>("BtnSetupKeybinds");
            btnRobotGen1 = root.Q<Button>("BtnRobotGen1");
            btnRobotGen2 = root.Q<Button>("BtnRobotGen2");
            btnRobotRi3D = root.Q<Button>("BtnRobotRi3D");
            robotSpecTitle = root.Q<Label>("RobotSpecTitle");
            robotSpecDesc = root.Q<Label>("RobotSpecDesc");
            setupTip1Body = root.Q<Label>("SetupTip1Body");
            setupTip2Head = root.Q<Label>("SetupTip2Head");
            setupTip2Body = root.Q<Label>("SetupTip2Body");
            setupTip3Body = root.Q<Label>("SetupTip3Body");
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

            summaryTitle = root.Q<Label>("SummaryTitle");
            summaryCaption = root.Q<Label>("SummaryCaption");
            summaryTotalScore = root.Q<Label>("SummaryTotalScore");
            summaryBestScore = root.Q<Label>("SummaryBestScore");
            summaryNewBest = root.Q<Label>("SummaryNewBest");
            summaryHiveRow = root.Q<Label>("SummaryHiveRow");
            summaryCellRow = root.Q<Label>("SummaryCellRow");
            summaryGardenRow = root.Q<Label>("SummaryGardenRow");
            summaryParkRow = root.Q<Label>("SummaryParkRow");
            summaryPenaltyRow = root.Q<Label>("SummaryPenaltyRow");
            btnSummaryPlayAgain = root.Q<Button>("BtnSummaryPlayAgain");
            btnSummarySetup = root.Q<Button>("BtnSummarySetup");
            btnSummaryMainMenu = root.Q<Button>("BtnSummaryMainMenu");

            scoreboardRobotBrand = root.Q<Label>("ScoreboardRobotBrand");
            scoreboardTitle = root.Q<Label>("ScoreboardTitle");
            scoreboardVersionRight = root.Q<Label>("ScoreboardVersionRight");
            if (scoreboardVersionRight != null && !string.IsNullOrEmpty(scoreboardVersionRight.text))
            {
                defaultVersionRightText = scoreboardVersionRight.text;
            }
            refereeCardBadge = root.Q<Label>("RefereeCardBadge");
            blueRefereeCardBadge = root.Q<Label>("BlueRefereeCardBadge");
            indDriveScoop = root.Q<VisualElement>("IndDriveScoop");
            indDriveScoopText = root.Q<Label>("IndDriveScoopText");
            hopperInsetBox = root.Q<VisualElement>("HopperInsetBox");
            for (int i = 0; i < 6; i++)
            {
                hopperDots[i] = root.Q<VisualElement>($"HopperDot{i}");
            }
            hudHopperCount = root.Q<Label>("HudHopperCount");
            blueScoreValue = root.Q<Label>("BlueScoreValue");
            clockProgressFill = root.Q<VisualElement>("ClockProgressFill");
            clockText = root.Q<Label>("ClockText");
            redScoreValue = root.Q<Label>("RedScoreValue");
            hudTipCount = root.Q<Label>("HudTipCount");
            hudRpmBox = root.Q<VisualElement>("HudRpmBox");
            hudRpmValue = root.Q<Label>("HudRpmValue");
            indAutoAim = root.Q<VisualElement>("IndAutoAim");
            indAutoAimText = root.Q<Label>("IndAutoAimText");
            subtabStageText = root.Q<Label>("SubtabStageText");
            subtabEomText = root.Q<Label>("SubtabEomText");
            fpsLabel = root.Q<Label>("FpsLabel");
            btnAutoSpeed = root.Q<Button>("BtnAutoSpeed");

            hiveTipToast = root.Q<VisualElement>("HiveTipToast");
            hiveTipToastText = root.Q<Label>("HiveTipToastText");
            countdownBadge = root.Q<VisualElement>("CountdownBadge");
            countdownSubLabel = root.Q<Label>("Loc_countdown_sub");
            countdownNumLabel = root.Q<Label>("CountdownNum");

            btnSettingsBack = root.Q<Button>("BtnSettingsBack");
            tabControls = root.Q<Button>("TabControls");
            tabKeybinds = root.Q<Button>("TabKeybinds");
            tabDisplay = root.Q<Button>("TabDisplay");
            tabChangelog = root.Q<Button>("TabChangelog");
            paneControls = root.Q<VisualElement>("PaneControls");
            paneKeybinds = root.Q<VisualElement>("PaneKeybinds");
            paneDisplay = root.Q<VisualElement>("PaneDisplay");
            paneChangelog = root.Q<VisualElement>("PaneChangelog");
            changelogScroll = root.Q<ScrollView>("ChangelogScroll");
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
            sliderVolume = root.Q<Slider>("SliderVolume");
            valVolume = root.Q<Label>("ValVolume");
            btnSetDisplayMode = root.Q<Button>("BtnSetDisplayMode");
            btnSetResolution = root.Q<Button>("BtnSetResolution");
            btnSetLanguage = root.Q<Button>("BtnSetLanguage");
            langDropdownBackdrop = root.Q<VisualElement>("LangDropdownBackdrop");
            langDropdownMenu = root.Q<VisualElement>("LangDropdownMenu");
            openDropdownKind = SettingsDropdownKind.None;
            btnSettingsReset = root.Q<Button>("BtnSettingsReset");
            keybindListenHint = root.Q<Label>("KeybindListenHint");
            secKeybindsLabel = root.Q<Label>("Loc_sec_keybinds");
            settingsGamepadHint = root.Q<Label>("SettingsGamepadHint");

            rebindButtons.Clear();
            gpRebindButtons.Clear();
            foreach (BioBuzzKeybinds.ActionId act in Enum.GetValues(typeof(BioBuzzKeybinds.ActionId)))
            {
                var btn = root.Q<Button>($"BtnBind_{act}");
                if (btn != null) rebindButtons[act] = btn;

                var gpBtn = root.Q<Button>($"BtnGpBind_{act}");
                if (gpBtn != null) gpRebindButtons[act] = gpBtn;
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
            creditsVersionPill = root.Q<Label>("CreditsVersionPill");

            btnLanBack = root.Q<Button>("BtnLanBack");
            lanStatusBanner = root.Q<VisualElement>("LanStatusBanner");
            lanStatusText = root.Q<Label>("LanStatusText");
            lanPingBadge = root.Q<Label>("LanPingBadge");
            lanBrowseView = root.Q<VisualElement>("LanBrowseView");
            lanRoomView = root.Q<VisualElement>("LanRoomView");
            lanLocalIpValue = root.Q<Label>("LanLocalIpValue");
            btnLanModeToggle = root.Q<Button>("BtnLanModeToggle");
            btnLanBrowseRobotToggle = root.Q<Button>("BtnLanBrowseRobotToggle");
            btnLanHostCreate = root.Q<Button>("BtnLanHostCreate");
            btnLanRoomModeToggle = root.Q<Button>("BtnLanRoomModeToggle");
            btnLanRoomRobotToggle = root.Q<Button>("BtnLanRoomRobotToggle");
            lanRoomHostModeRow = root.Q<VisualElement>("LanRoomHostModeRow");
            btnLanStartMatch = root.Q<Button>("BtnLanStartMatch");
            btnLanHostClose = root.Q<Button>("BtnLanHostClose");
            lanRedCountPill = root.Q<Label>("LanRedCountPill");
            lanBlueCountPill = root.Q<Label>("LanBlueCountPill");
            lanRoomInfoNote = root.Q<Label>("LanRoomInfoNote");
            for (int s = 0; s < BioBuzzLanManager.MaxSlots; s++)
            {
                btnLanSlots[s] = root.Q<Button>($"BtnLanSlot{s}");
                lanSlotPlayers[s] = root.Q<Label>($"LanSlotPlayer{s}");
                lanSlotBadges[s] = root.Q<Label>($"LanSlotBadge{s}");
            }
            btnLanRefresh = root.Q<Button>("BtnLanRefresh");
            lanScanStatusLabel = root.Q<Label>("LanScanStatusLabel");
            lanRoomsList = root.Q<ScrollView>("LanRoomsList");
            lanRoomsEmpty = root.Q<Label>("LanRoomsEmpty");
            lanDirectConnectSection = root.Q<VisualElement>("LanDirectConnectSection");
            inputLanIp = root.Q<TextField>("InputLanIp");
            btnLanJoinIp = root.Q<Button>("BtnLanJoinIp");
            btnLanDisconnect = root.Q<Button>("BtnLanDisconnect");
            if (inputLanIp != null && lanManager != null)
            {
                inputLanIp.SetValueWithoutNotify(lanManager.LastTargetIp);
            }
        }

        private void BindInteractions()
        {
            // Prevent UI Toolkit's default Navigation events from double-firing alongside our unified gamepad/arrow controller
            Root.RegisterCallback<NavigationMoveEvent>(evt => evt.StopPropagation(), TrickleDown.TrickleDown);
            Root.RegisterCallback<NavigationSubmitEvent>(evt => evt.StopPropagation(), TrickleDown.TrickleDown);
            Root.RegisterCallback<NavigationCancelEvent>(evt => evt.StopPropagation(), TrickleDown.TrickleDown);

            // Main Menu
            if (btnMainPlay != null) btnMainPlay.clicked += () => { matchManager?.PlayUiClick(); OpenPlaySubmenu(true); };
            if (btnMainScores != null) btnMainScores.clicked += OpenScores;
            if (btnMainSettings != null) btnMainSettings.clicked += () => OpenSettings(0);
            if (btnMainCredits != null) btnMainCredits.clicked += OpenCredits;
            if (btnMainQuit != null) btnMainQuit.clicked += () => matchManager?.QuitApplication();
            if (btnTopScores != null) btnTopScores.clicked += OpenScores;
            if (btnTopSettings != null) btnTopSettings.clicked += () => OpenSettings(0);

            if (btnSubFreePractice != null) btnSubFreePractice.clicked += () => { if (lanManager != null && lanManager.IsInRoom) lanManager.Disconnect(false); matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.FreePractice); };
            if (btnSubTimedChallenge != null) btnSubTimedChallenge.clicked += () => { if (lanManager != null && lanManager.IsInRoom) lanManager.Disconnect(false); matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge); };
            if (btnSubAutoPlanner != null) btnSubAutoPlanner.clicked += OpenAutoPlanner;
            if (btnSubLanPk != null) btnSubLanPk.clicked += OpenLanLobby;
            if (btnSubBack != null) btnSubBack.clicked += () => { matchManager?.PlayUiBack(); OpenPlaySubmenu(false); };
            if (btnAutoSpeed != null) btnAutoSpeed.clicked += () => matchManager?.CycleAutoPlaybackSpeed();

            // Hover selection highlight on main menu rails (MoSim signature white box follows cursor)
            BindRailSelection(new[] { btnMainPlay, btnMainScores, btnMainSettings, btnMainCredits, btnMainQuit });
            BindRailSelection(new[] { btnSubFreePractice, btnSubTimedChallenge, btnSubAutoPlanner, btnSubLanPk, btnSubBack });
            BindHoverNavSync(new VisualElement[]
            {
                btnSetupBack, btnSetupKeybinds, btnRobotGen1, btnRobotGen2, btnRobotRi3D, btnSetupModeCycle, btnSetupCamCycle, btnSetupDriveCycle, btnSetupAimToggle, sliderSetupFov, btnSetupStart,
                btnPauseResume, btnPauseRestart, btnPauseSettings, btnPauseScores, btnPauseSetup, btnPauseMainMenu,
                btnSummaryPlayAgain, btnSummarySetup, btnSummaryMainMenu,
                btnSetDriveMode, btnSetAutoAim, sliderSlowSpeed, sliderDeadzone,
                btnSetDisplayMode, btnSetResolution, btnSetLanguage,
                btnSetDefaultCam, sliderFov, btnSetShowFps, sliderVolume, btnSettingsReset,
                btnSettingsBack, tabControls, tabKeybinds, tabDisplay, tabChangelog,
                btnScoresBack, btnScoresClear, btnCreditsBack, btnCreditsClose,
                btnLanBack, btnLanModeToggle, btnLanBrowseRobotToggle, btnLanHostCreate, btnLanRoomModeToggle, btnLanRoomRobotToggle, btnLanStartMatch, btnLanHostClose, btnLanRefresh, btnLanJoinIp, btnLanDisconnect,
                btnLanSlots[0], btnLanSlots[1], btnLanSlots[2], btnLanSlots[3]
            });
            if (autoPlannerUi != null)
            {
                BindHoverNavSync(new VisualElement[]
                {
                    autoPlannerUi.BtnBack, autoPlannerUi.BtnPreset, autoPlannerUi.BtnPlayPreview,
                    autoPlannerUi.BtnLaunchSandbox, autoPlannerUi.BtnLaunchFull230
                });
            }
            foreach (var kv in rebindButtons)
            {
                BindSingleHoverNavSync(kv.Value);
            }
            foreach (var kv in gpRebindButtons)
            {
                BindSingleHoverNavSync(kv.Value);
            }

            // Match Setup
            if (btnSetupBack != null) btnSetupBack.clicked += () => { inPlaySubmenu = true; matchManager?.ShowMainMenu(); };
            if (btnSetupKeybinds != null) btnSetupKeybinds.clicked += () => OpenSettings(1);
            if (btnRobotGen1 != null) btnRobotGen1.clicked += () => SelectRobotVariant(VespaRobotVariant.VespaGen1);
            if (btnRobotGen2 != null) btnRobotGen2.clicked += () => SelectRobotVariant(VespaRobotVariant.VespaGen2Tornado);
            if (btnRobotRi3D != null) btnRobotRi3D.clicked += () => SelectRobotVariant(VespaRobotVariant.VespaRi3D);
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
            if (btnPauseRestart != null) btnPauseRestart.clicked += () =>
            {
                if (matchManager != null && matchManager.IsLanMode)
                {
                    if (lanManager != null && lanManager.IsHosting) lanManager.HostStartMatch();
                }
                else
                {
                    matchManager?.RestartCurrentMode();
                }
            };
            if (btnPauseSettings != null) btnPauseSettings.clicked += () => OpenSettings(0);
            if (btnPauseScores != null) btnPauseScores.clicked += OpenScores;
            if (btnPauseSetup != null) btnPauseSetup.clicked += () =>
            {
                if (matchManager != null && matchManager.IsAutoMode)
                {
                    matchManager.ShowMainMenu();
                    OpenAutoPlanner();
                }
                else
                {
                    matchManager?.ShowMatchSetup();
                }
            };
            if (btnPauseMainMenu != null) btnPauseMainMenu.clicked += () =>
            {
                inPlaySubmenu = false;
                if (matchManager != null && matchManager.IsLanMode && lanManager != null)
                {
                    lanManager.Disconnect(returnToMainMenu: true);
                }
                else
                {
                    matchManager?.ShowMainMenu();
                }
            };

            // Summary Dock
            if (btnSummaryPlayAgain != null) btnSummaryPlayAgain.clicked += () =>
            {
                if (matchManager != null && matchManager.IsLanMode)
                {
                    if (lanManager != null && lanManager.IsHosting) lanManager.HostStartMatch();
                }
                else
                {
                    matchManager?.RestartCurrentMode();
                }
            };
            if (btnSummarySetup != null) btnSummarySetup.clicked += () =>
            {
                if (matchManager != null && matchManager.IsLanMode && lanManager != null && lanManager.IsHosting)
                {
                    lanManager.HostReturnToLobby();
                    OpenLanLobby();
                }
                else if (matchManager != null && matchManager.IsAutoMode)
                {
                    matchManager.ShowMainMenu();
                    OpenAutoPlanner();
                }
                else
                {
                    matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge);
                }
            };
            if (btnSummaryMainMenu != null) btnSummaryMainMenu.clicked += () =>
            {
                inPlaySubmenu = false;
                if (matchManager != null && matchManager.IsLanMode && lanManager != null)
                {
                    lanManager.Disconnect(returnToMainMenu: true);
                }
                else
                {
                    matchManager?.ShowMainMenu();
                }
            };

            // Settings Overlay
            if (btnSettingsBack != null) btnSettingsBack.clicked += CloseOverlays;
            if (tabControls != null) tabControls.clicked += () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Controls; RefreshAllUI(); };
            if (tabKeybinds != null) tabKeybinds.clicked += () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Keybinds; RefreshAllUI(); };
            if (tabDisplay != null) tabDisplay.clicked += () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Display; RefreshAllUI(); };
            if (tabChangelog != null) tabChangelog.clicked += () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Changelog; if (changelogScroll != null) changelogScroll.scrollOffset = Vector2.zero; RefreshAllUI(); };
            if (btnSetDriveMode != null) btnSetDriveMode.clicked += ToggleDriveMode;
            if (btnSetAutoAim != null) btnSetAutoAim.clicked += ToggleAutoAim;
            if (btnSetDefaultCam != null) btnSetDefaultCam.clicked += CyclePreferredCamera;
            if (btnSetShowFps != null) btnSetShowFps.clicked += ToggleShowFps;
            if (btnSetDisplayMode != null) btnSetDisplayMode.clicked += () => ToggleSettingsDropdown(SettingsDropdownKind.DisplayMode);
            if (btnSetResolution != null) btnSetResolution.clicked += () => ToggleSettingsDropdown(SettingsDropdownKind.Resolution);
            if (btnSetLanguage != null) btnSetLanguage.clicked += () => ToggleSettingsDropdown(SettingsDropdownKind.Language);
            if (langDropdownBackdrop != null)
            {
                langDropdownBackdrop.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target == langDropdownBackdrop)
                    {
                        CloseSettingsDropdown(playSound: true);
                        evt.StopPropagation();
                    }
                });
            }
            if (btnSettingsReset != null) btnSettingsReset.clicked += TriggerSettingsReset;

            foreach (var kv in rebindButtons)
            {
                BioBuzzKeybinds.ActionId act = kv.Key;
                kv.Value.clicked += () => StartKeybindListening(act, RebindDevice.Keyboard);
            }
            foreach (var kv in gpRebindButtons)
            {
                BioBuzzKeybinds.ActionId act = kv.Key;
                kv.Value.clicked += () => StartKeybindListening(act, RebindDevice.Gamepad);
            }

            if (sliderSlowSpeed != null)
            {
                sliderSlowSpeed.RegisterValueChangedCallback(evt =>
                {
                    var drv = matchManager?.LocalRobotDrive;
                    if (drv != null)
                    {
                        drv.SlowModeMultiplier = evt.newValue / 100f;
                    }
                    if (valSlowSpeed != null) valSlowSpeed.text = $"{Mathf.RoundToInt(evt.newValue)}%";
                });
            }

            if (sliderDeadzone != null)
            {
                sliderDeadzone.RegisterValueChangedCallback(evt =>
                {
                    float dz = evt.newValue / 100f;
                    var drv = matchManager?.LocalRobotDrive;
                    if (drv != null)
                    {
                        drv.StickDeadzone = dz;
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

            if (sliderVolume != null)
            {
                sliderVolume.RegisterValueChangedCallback(evt =>
                {
                    matchManager?.SetMasterVolume(evt.newValue / 100f);
                    if (valVolume != null) valVolume.text = $"{Mathf.RoundToInt(evt.newValue)}%";
                });
            }

            // Scores Overlay
            if (btnScoresBack != null) btnScoresBack.clicked += CloseOverlays;
            if (btnScoresClear != null) btnScoresClear.clicked += () => { matchManager?.ClearScoreHistory(); RefreshScoresOverlay(); };

            // Credits Overlay
            if (btnCreditsBack != null) btnCreditsBack.clicked += CloseOverlays;
            if (btnCreditsClose != null) btnCreditsClose.clicked += CloseOverlays;

            // LAN Lobby Overlay (Browse View + 4-Slot 2v2 Room View)
            if (btnLanBack != null) btnLanBack.clicked += CloseOverlays;
            if (btnLanModeToggle != null) btnLanModeToggle.clicked += () =>
            {
                if (lanManager == null) return;
                matchManager?.PlayUiClick();
                lanManager.SetHostMode(!lanManager.HostTimedPk);
                RefreshLanLobbyOverlay();
            };
            if (btnLanBrowseRobotToggle != null) btnLanBrowseRobotToggle.clicked += ToggleLanRobotVariant;
            if (btnLanRoomModeToggle != null) btnLanRoomModeToggle.clicked += () =>
            {
                if (lanManager == null || !lanManager.IsHosting) return;
                matchManager?.PlayUiClick();
                lanManager.SetHostMode(!lanManager.HostTimedPk);
                RefreshLanLobbyOverlay();
            };
            if (btnLanRoomRobotToggle != null) btnLanRoomRobotToggle.clicked += ToggleLanRobotVariant;
            if (btnLanHostCreate != null) btnLanHostCreate.clicked += () =>
            {
                if (lanManager == null) return;
                matchManager?.PlayUiClick();
                lanManager.StartHost(lanManager.HostTimedPk);
                RefreshLanLobbyOverlay();
            };
            if (btnLanHostClose != null) btnLanHostClose.clicked += () =>
            {
                if (lanManager == null) return;
                matchManager?.PlayUiBack();
                lanManager.Disconnect(returnToMainMenu: false);
                lanManager.StartRoomBrowser();
                RefreshLanLobbyOverlay();
            };
            if (btnLanStartMatch != null) btnLanStartMatch.clicked += () =>
            {
                if (lanManager != null && lanManager.CanHostStartMatch)
                {
                    lanManager.HostStartMatch();
                }
            };
            for (int s = 0; s < BioBuzzLanManager.MaxSlots; s++)
            {
                int slotIdx = s;
                if (btnLanSlots[s] != null)
                {
                    btnLanSlots[s].clicked += () =>
                    {
                        if (lanManager != null && lanManager.TrySelectSlot(slotIdx))
                        {
                            matchManager?.PlayUiClick();
                            RefreshLanLobbyOverlay();
                        }
                    };
                }
            }
            if (btnLanRefresh != null) btnLanRefresh.clicked += () =>
            {
                matchManager?.PlayUiClick();
                lanManager?.RefreshRoomSearchNow();
                RefreshLanLobbyOverlay();
            };
            if (btnLanJoinIp != null) btnLanJoinIp.clicked += () =>
            {
                if (lanManager == null) return;
                matchManager?.PlayUiClick();
                string ip = inputLanIp != null ? inputLanIp.value : "127.0.0.1";
                lanManager.StartClient(ip);
                RefreshLanLobbyOverlay();
            };
            if (btnLanDisconnect != null) btnLanDisconnect.clicked += () =>
            {
                if (lanManager == null) return;
                matchManager?.PlayUiBack();
                lanManager.Disconnect(returnToMainMenu: false);
                lanManager.StartRoomBrowser();
                RefreshLanLobbyOverlay();
            };
            if (inputLanIp != null)
            {
                inputLanIp.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                    {
                        lanManager?.StartClient(inputLanIp.value);
                        RefreshLanLobbyOverlay();
                        evt.StopPropagation();
                    }
                });
            }

            // First-launch 6-language welcome splash buttons
            for (int i = 0; i < BioBuzzLocalization.LanguageCount; i++)
            {
                BioBuzzLocalization.Language picked = (BioBuzzLocalization.Language)i;
                if (btnSplashLangs[i] != null)
                {
                    BindSingleHoverNavSync(btnSplashLangs[i]);
                    btnSplashLangs[i].clicked += () => ConfirmSplashLanguage(picked);
                }
            }
        }

        private void ConfirmSplashLanguage(BioBuzzLocalization.Language lang)
        {
            BioBuzzLocalization.ConfirmLanguage(lang);
            matchManager?.PlayUiConfirm();
            activeOverlay = OverlayMode.None;
            ApplyStaticLocalization();
            RefreshChangelogCards();
            RefreshAllUI();
        }

        private void BindRailSelection(Button[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                Button btn = items[i];
                if (btn == null) continue;
                btn.RegisterCallback<MouseEnterEvent>(_ =>
                {
                    SyncNavSelectionToElement(btn);
                });
            }
        }

        private void BindHoverNavSync(VisualElement[] elements)
        {
            for (int i = 0; i < elements.Length; i++)
            {
                BindSingleHoverNavSync(elements[i]);
            }
        }

        private void BindSingleHoverNavSync(VisualElement el)
        {
            if (el == null) return;
            el.RegisterCallback<MouseEnterEvent>(_ => SyncNavSelectionToElement(el));
        }

        private void SyncNavSelectionToElement(VisualElement el)
        {
            if (el == null || activeNavItems.Count == 0) return;
            for (int i = 0; i < activeNavItems.Count; i++)
            {
                if (activeNavItems[i].Element == el)
                {
                    navIndex = i;
                    if (activeOverlay == OverlayMode.None && matchManager != null &&
                        matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.MainMenu && !inPlaySubmenu)
                    {
                        lastMainRootIndex = i;
                    }
                    ApplyNavFocusVisuals();
                    return;
                }
            }
        }

        private void SelectRobotVariant(VespaRobotVariant variant)
        {
            if (matchManager == null) return;
            matchManager.SetSelectedRobotVariant(variant);
            RefreshMatchSetup();
            RefreshLanLobbyOverlay();
        }

        private void ToggleLanRobotVariant()
        {
            if (matchManager == null) return;
            matchManager.PlayUiClick();
            int nextIdx = ((int)matchManager.SelectedRobotVariant + 1) % BioBuzzMatchManager.RobotVariantCount;
            var next = (VespaRobotVariant)nextIdx;
            if (lanManager != null)
            {
                lanManager.SetLocalRobotVariant(next);
            }
            else
            {
                matchManager.SetSelectedRobotVariant(next, playSound: false);
            }
            RefreshMatchSetup();
            RefreshLanLobbyOverlay();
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

        private void CyclePreferredCamera() => CyclePreferredCamera(1);

        private void CyclePreferredCamera(int delta)
        {
            if (matchManager == null) return;
            int idx = 0;
            for (int i = 0; i < SelectableCameras.Length; i++)
            {
                if (SelectableCameras[i] == matchManager.PreferredCameraPreset)
                {
                    idx = (i + delta + SelectableCameras.Length) % SelectableCameras.Length;
                    break;
                }
            }
            matchManager.SetPreferredCameraPreset(SelectableCameras[idx]);
            RefreshMatchSetup();
            RefreshSettingsOverlay();
        }

        private void ToggleDriveMode()
        {
            var drv = matchManager?.LocalRobotDrive;
            if (drv == null) return;
            matchManager.PlayUiClick();
            drv.SetFieldCentric(!drv.IsFieldCentric);
            RefreshMatchSetup();
            RefreshSettingsOverlay();
        }

        private void ToggleAutoAim()
        {
            var sht = matchManager?.LocalRobotShooter;
            if (sht == null) return;
            matchManager.PlayUiClick();
            sht.SetAutoAim(!sht.IsAutoAimEnabled);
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

        private void ToggleSettingsDropdown(SettingsDropdownKind kind)
        {
            if (openDropdownKind == kind)
            {
                CloseSettingsDropdown(playSound: true);
            }
            else
            {
                OpenSettingsDropdown(kind, playSound: true);
            }
        }

        private void OpenSettingsDropdown(SettingsDropdownKind kind, bool playSound)
        {
            if (kind == SettingsDropdownKind.None || langDropdownBackdrop == null || langDropdownMenu == null)
            {
                CloseSettingsDropdown(playSound);
                return;
            }

            bool changed = openDropdownKind != kind;
            openDropdownKind = kind;
            SetVisible(langDropdownBackdrop, true);

            if (playSound && changed)
            {
                matchManager?.PlayUiClick();
            }

            PopulateSettingsDropdownOptions(kind);
            PositionSettingsDropdownMenu(kind);
            RefreshDisplayDropdownButtonTexts();
            RebuildNavigationForCurrentContext(forceReset: true);

            // Schedule a post-layout ScrollTo so long lists (e.g. Resolutions) scroll the current item into view.
            if (dropdownScroll != null && dropdownScroll.panel != null && navIndex >= 0 && navIndex < activeNavItems.Count)
            {
                VisualElement targetOpt = activeNavItems[navIndex].Element;
                targetOpt?.schedule.Execute(() =>
                {
                    if (openDropdownKind != SettingsDropdownKind.None && dropdownScroll != null &&
                        dropdownScroll.panel != null && targetOpt != null && targetOpt.panel != null)
                    {
                        dropdownScroll.ScrollTo(targetOpt);
                    }
                });
            }
        }

        private void CloseSettingsDropdown(bool playSound)
        {
            SettingsDropdownKind prevKind = openDropdownKind;
            bool wasOpen = prevKind != SettingsDropdownKind.None;
            openDropdownKind = SettingsDropdownKind.None;
            if (langDropdownBackdrop != null)
            {
                SetVisible(langDropdownBackdrop, false);
            }

            if (playSound && wasOpen)
            {
                matchManager?.PlayUiBack();
            }

            RefreshDisplayDropdownButtonTexts();
            if (wasOpen)
            {
                lastClosedDropdownAnchor = prevKind;
                RebuildNavigationForCurrentContext(forceReset: true);
            }
        }

        private void RefreshDisplayDropdownButtonTexts()
        {
            if (btnSetDisplayMode != null)
            {
                btnSetDisplayMode.text = FormatDisplayModeButtonText();
            }
            if (btnSetResolution != null)
            {
                btnSetResolution.text = FormatResolutionButtonText();
            }
            if (btnSetLanguage != null)
            {
                btnSetLanguage.text = FormatLanguageButtonText();
            }
        }

        private string FormatDisplayModeButtonText()
        {
            string arrow = openDropdownKind == SettingsDropdownKind.DisplayMode ? "▴" : "▾";
            var mode = matchManager != null ? matchManager.DisplayMode : BioBuzzMatchManager.DisplayWindowMode.ExclusiveFullScreen;
            return $"{GetDisplayModeShortName(mode)}  {arrow}";
        }

        private string FormatResolutionButtonText()
        {
            string arrow = openDropdownKind == SettingsDropdownKind.Resolution ? "▴" : "▾";
            string label = matchManager != null ? matchManager.CurrentResolutionLabel : "1920 × 1080  (16:9)";
            return $"{label}  {arrow}";
        }

        private string FormatLanguageButtonText()
        {
            string arrow = openDropdownKind == SettingsDropdownKind.Language ? "▴" : "▾";
            return $"{BioBuzzLocalization.CurrentLanguageNativeName}  {arrow}";
        }

        private static string GetDisplayModeShortName(BioBuzzMatchManager.DisplayWindowMode mode)
        {
            switch (mode)
            {
                case BioBuzzMatchManager.DisplayWindowMode.BorderlessFullscreen:
                    return BioBuzzLocalization.T("disp_borderless");
                case BioBuzzMatchManager.DisplayWindowMode.Windowed:
                    return BioBuzzLocalization.T("disp_windowed");
                default:
                    return BioBuzzLocalization.T("disp_exclusive");
            }
        }

        private static string GetDisplayModeOptionLabel(BioBuzzMatchManager.DisplayWindowMode mode)
        {
            switch (mode)
            {
                case BioBuzzMatchManager.DisplayWindowMode.BorderlessFullscreen:
                    return BioBuzzLocalization.T("disp_borderless_opt");
                case BioBuzzMatchManager.DisplayWindowMode.Windowed:
                    return BioBuzzLocalization.T("disp_windowed_opt");
                default:
                    return BioBuzzLocalization.T("disp_exclusive_opt");
            }
        }

        private void PopulateSettingsDropdownOptions(SettingsDropdownKind kind)
        {
            if (langDropdownMenu == null) return;
            langDropdownMenu.Clear();
            dropdownOptionButtons.Clear();

            dropdownScroll = new ScrollView(ScrollViewMode.Vertical);
            dropdownScroll.AddToClassList("lang-dropdown-scroll");
            dropdownScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            dropdownScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            langDropdownMenu.Add(dropdownScroll);

            if (kind == SettingsDropdownKind.Language)
            {
                BioBuzzLocalization.Language current = BioBuzzLocalization.CurrentLanguage;
                for (int i = 0; i < BioBuzzLocalization.LanguageCount; i++)
                {
                    var lang = (BioBuzzLocalization.Language)i;
                    bool isSelected = lang == current;
                    string label = isSelected
                        ? $"✓  {BioBuzzLocalization.GetLanguageNativeName(lang)}"
                        : $"    {BioBuzzLocalization.GetLanguageNativeName(lang)}";

                    var optBtn = new Button(() => SelectLanguageFromDropdown(lang))
                    {
                        name = $"BtnLangOpt_{lang}",
                        text = label
                    };
                    optBtn.AddToClassList("lang-dropdown-option");
                    if (isSelected) optBtn.AddToClassList("lang-dropdown-option--selected");
                    BindSingleHoverNavSync(optBtn);

                    dropdownScroll.Add(optBtn);
                    dropdownOptionButtons.Add(optBtn);
                }
            }
            else if (kind == SettingsDropdownKind.DisplayMode)
            {
                var current = matchManager != null
                    ? matchManager.DisplayMode
                    : BioBuzzMatchManager.DisplayWindowMode.ExclusiveFullScreen;
                BioBuzzMatchManager.DisplayWindowMode[] modes =
                {
                    BioBuzzMatchManager.DisplayWindowMode.ExclusiveFullScreen,
                    BioBuzzMatchManager.DisplayWindowMode.BorderlessFullscreen,
                    BioBuzzMatchManager.DisplayWindowMode.Windowed
                };

                for (int i = 0; i < modes.Length; i++)
                {
                    var mode = modes[i];
                    bool isSelected = mode == current;
                    string label = isSelected
                        ? $"✓  {GetDisplayModeOptionLabel(mode)}"
                        : $"    {GetDisplayModeOptionLabel(mode)}";

                    var optBtn = new Button(() => SelectDisplayModeFromDropdown(mode))
                    {
                        name = $"BtnDispModeOpt_{mode}",
                        text = label
                    };
                    optBtn.AddToClassList("lang-dropdown-option");
                    if (isSelected) optBtn.AddToClassList("lang-dropdown-option--selected");
                    BindSingleHoverNavSync(optBtn);

                    dropdownScroll.Add(optBtn);
                    dropdownOptionButtons.Add(optBtn);
                }
            }
            else if (kind == SettingsDropdownKind.Resolution && matchManager != null)
            {
                var list = matchManager.AvailableResolutions;
                for (int i = 0; i < list.Count; i++)
                {
                    var opt = list[i];
                    bool isSelected = opt.Width == matchManager.ResolutionWidth && opt.Height == matchManager.ResolutionHeight;
                    string label = isSelected ? $"✓  {opt.Label}" : $"    {opt.Label}";

                    int w = opt.Width;
                    int h = opt.Height;
                    var optBtn = new Button(() => SelectResolutionFromDropdown(w, h))
                    {
                        name = $"BtnResOpt_{w}x{h}",
                        text = label
                    };
                    optBtn.AddToClassList("lang-dropdown-option");
                    if (isSelected) optBtn.AddToClassList("lang-dropdown-option--selected");
                    BindSingleHoverNavSync(optBtn);

                    dropdownScroll.Add(optBtn);
                    dropdownOptionButtons.Add(optBtn);
                }
            }
        }

        private void PositionSettingsDropdownMenu(SettingsDropdownKind kind)
        {
            if (langDropdownBackdrop == null || langDropdownMenu == null) return;

            Button anchorBtn = kind == SettingsDropdownKind.DisplayMode ? btnSetDisplayMode
                             : kind == SettingsDropdownKind.Resolution ? btnSetResolution
                             : btnSetLanguage;
            if (anchorBtn == null) return;

            Rect btnWorld = anchorBtn.worldBound;
            if (btnWorld.width < 10f || btnWorld.height < 10f) return;

            Vector2 topLeftLocal = langDropdownBackdrop.WorldToLocal(new Vector2(btnWorld.xMin, btnWorld.yMax + 6f));
            float minW = kind == SettingsDropdownKind.DisplayMode ? 286f : 230f;
            float menuWidth = Mathf.Max(minW, btnWorld.width);
            float estHeight = Mathf.Min(320f, dropdownOptionButtons.Count * 36f + 16f);
            float backdropHeight = langDropdownBackdrop.layout.height;
            float backdropWidth = langDropdownBackdrop.layout.width;

            float topY = topLeftLocal.y;
            if (backdropHeight > 0f && topY + estHeight > backdropHeight - 16f)
            {
                Vector2 aboveLocal = langDropdownBackdrop.WorldToLocal(new Vector2(btnWorld.xMin, btnWorld.yMin - estHeight - 6f));
                topY = Mathf.Max(12f, aboveLocal.y);
            }

            float leftX = topLeftLocal.x;
            if (backdropWidth > 0f && leftX + menuWidth > backdropWidth - 16f)
            {
                leftX = Mathf.Max(12f, backdropWidth - menuWidth - 16f);
            }

            langDropdownMenu.style.left = leftX;
            langDropdownMenu.style.top = topY;
            langDropdownMenu.style.width = menuWidth;
        }

        private void SelectLanguageFromDropdown(BioBuzzLocalization.Language lang)
        {
            matchManager?.PlayUiClick();
            CloseSettingsDropdown(playSound: false);
            BioBuzzLocalization.SetLanguage(lang);
        }

        private void SelectDisplayModeFromDropdown(BioBuzzMatchManager.DisplayWindowMode mode)
        {
            matchManager?.PlayUiClick();
            CloseSettingsDropdown(playSound: false);
            matchManager?.SetDisplayMode(mode);
            RefreshSettingsOverlay();
        }

        private void SelectResolutionFromDropdown(int width, int height)
        {
            matchManager?.PlayUiClick();
            CloseSettingsDropdown(playSound: false);
            matchManager?.SetDisplayResolution(width, height);
            RefreshSettingsOverlay();
        }

        private void ApplyStaticLocalization()
        {
            if (Root == null) return;

            // Auto-localize every static UXML TextElement whose name begins with "Loc_"
            Root.Query<TextElement>().ForEach(el =>
            {
                if (!string.IsNullOrEmpty(el.name) && el.name.StartsWith("Loc_", StringComparison.Ordinal))
                {
                    el.text = BioBuzzLocalization.T(el.name.Substring(4));
                }
            });

            // Named interactive buttons, tabs, tooltips, and dedicated labels
            if (btnTopScores != null) btnTopScores.tooltip = BioBuzzLocalization.T("tooltip_scores");
            if (btnTopSettings != null) btnTopSettings.tooltip = BioBuzzLocalization.T("tooltip_settings");

            if (btnMainPlay != null) btnMainPlay.text = BioBuzzLocalization.T("menu_play");
            if (btnMainScores != null) btnMainScores.text = BioBuzzLocalization.T("menu_scores");
            if (btnMainSettings != null) btnMainSettings.text = BioBuzzLocalization.T("menu_settings");
            if (btnMainCredits != null) btnMainCredits.text = BioBuzzLocalization.T("menu_credits");
            if (btnMainQuit != null) btnMainQuit.text = BioBuzzLocalization.T("menu_quit");

            if (btnSubFreePractice != null) btnSubFreePractice.text = BioBuzzLocalization.T("menu_free_practice");
            if (btnSubTimedChallenge != null) btnSubTimedChallenge.text = BioBuzzLocalization.T("menu_timed_challenge");
            if (btnSubAutoPlanner != null) btnSubAutoPlanner.text = BioBuzzLocalization.T("menu_auto_planner");
            if (btnSubLanPk != null) btnSubLanPk.text = BioBuzzLocalization.T("menu_lan_pk");
            if (btnSubBack != null) btnSubBack.text = BioBuzzLocalization.T("back");
            autoPlannerUi?.RefreshLocalization();

            if (btnSetupKeybinds != null) btnSetupKeybinds.text = BioBuzzLocalization.T("setup_keybinds_btn");
            if (btnSetupStart != null) btnSetupStart.text = BioBuzzLocalization.T("setup_start_btn");

            if (btnPauseResume != null) btnPauseResume.text = BioBuzzLocalization.T("pause_resume");
            if (btnPauseSettings != null) btnPauseSettings.text = BioBuzzLocalization.T("pause_settings");
            if (btnPauseScores != null) btnPauseScores.text = BioBuzzLocalization.T("pause_scores");
            if (btnPauseSetup != null) btnPauseSetup.text = BioBuzzLocalization.T("pause_setup");

            if (summaryNewBest != null) summaryNewBest.text = BioBuzzLocalization.T("sum_new_best");
            if (btnSummaryPlayAgain != null) btnSummaryPlayAgain.text = BioBuzzLocalization.T("sum_play_again");

            if (tabControls != null) tabControls.text = BioBuzzLocalization.T("tab_controls");
            if (tabKeybinds != null) tabKeybinds.text = BioBuzzLocalization.T("tab_keybinds");
            if (tabDisplay != null) tabDisplay.text = BioBuzzLocalization.T("tab_display");
            if (tabChangelog != null) tabChangelog.text = BioBuzzLocalization.T("tab_changelog");

            if (scoresEmptyNote != null) scoresEmptyNote.text = BioBuzzLocalization.T("scores_empty");
            if (btnScoresClear != null) btnScoresClear.text = BioBuzzLocalization.T("scores_clear");

            if (creditsVersionPill != null) creditsVersionPill.text = BioBuzzLocalization.T("credits_ver_val");
            if (btnCreditsClose != null) btnCreditsClose.text = BioBuzzLocalization.T("credits_close");

            if (btnLanHostCreate != null) btnLanHostCreate.text = BioBuzzLocalization.T("lan_host_start");
            if (btnLanHostClose != null) btnLanHostClose.text = BioBuzzLocalization.T("lan_host_stop");
            if (btnLanStartMatch != null) btnLanStartMatch.text = BioBuzzLocalization.T("lan_start_pk");
            if (btnLanRefresh != null) btnLanRefresh.text = BioBuzzLocalization.T("lan_refresh");
            if (lanRoomsEmpty != null) lanRoomsEmpty.text = BioBuzzLocalization.T("lan_rooms_empty");
            if (btnLanJoinIp != null) btnLanJoinIp.text = BioBuzzLocalization.T("lan_join_ip");
            if (btnLanDisconnect != null) btnLanDisconnect.text = BioBuzzLocalization.T("lan_disconnect");
        }

        private void RefreshChangelogCards()
        {
            if (changelogScroll == null) return;
            changelogScroll.Clear();

            var entries = BioBuzzLocalization.ChangelogEntries;
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                var card = new VisualElement();
                card.AddToClassList("changelog-card");
                if (e.IsLatest) card.AddToClassList("changelog-card--latest");

                var head = new VisualElement();
                head.AddToClassList("changelog-card-head");

                var ver = new Label(e.Version);
                ver.AddToClassList("changelog-ver");

                var badge = new Label(BioBuzzLocalization.T(e.BadgeKey));
                badge.AddToClassList("changelog-badge");
                if (e.IsLatest) badge.AddToClassList("changelog-badge--gold");

                var date = new Label(e.DateAuthor);
                date.AddToClassList("changelog-date");

                head.Add(ver);
                head.Add(badge);
                head.Add(date);
                card.Add(head);

                for (int b = 0; b < e.BulletKeys.Length; b++)
                {
                    var line = new Label(BioBuzzLocalization.T(e.BulletKeys[b]));
                    line.AddToClassList("changelog-line");
                    card.Add(line);
                }

                changelogScroll.Add(card);
            }
        }

        private static bool AnyGamepadStartPressedThisFrame()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (pads[i] != null && pads[i].startButton.wasPressedThisFrame) return true;
            }
            return false;
        }

        private static bool AnyGamepadSouthPressedThisFrame()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (pads[i] != null && pads[i].buttonSouth.wasPressedThisFrame) return true;
            }
            return false;
        }

        private static bool AnyGamepadEastPressedThisFrame()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (pads[i] != null && pads[i].buttonEast.wasPressedThisFrame) return true;
            }
            return false;
        }

        private static bool AnyGamepadWestPressedThisFrame()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (pads[i] != null && pads[i].buttonWest.wasPressedThisFrame) return true;
            }
            return false;
        }

        private static bool AnyGamepadShoulderPressedThisFrame(bool right)
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad gp = pads[i];
                if (gp == null) continue;
                if (right ? gp.rightShoulder.wasPressedThisFrame : gp.leftShoulder.wasPressedThisFrame) return true;
            }
            return false;
        }

        private bool IsAnyTextFieldFocused()
        {
            var focused = Root?.focusController?.focusedElement as VisualElement;
            if (focused == null) return false;
            if (focused is TextField) return true;
            VisualElement cur = focused.parent;
            while (cur != null)
            {
                if (cur is TextField) return true;
                cur = cur.parent;
            }
            return false;
        }

        private void HandleEscapeAndShortcuts()
        {
            Keyboard kb = Keyboard.current;

            // Strictly Options (startButton) on PS5/Gamepad or Esc on Keyboard toggles Pause UI while driving
            bool pauseOrEscPressed = (kb != null && kb.escapeKey.wasPressedThisFrame) ||
                                     AnyGamepadStartPressedThisFrame();
            if (!pauseOrEscPressed) return;
            if (Time.frameCount == BioBuzzAutoPlannerUI.LastTextFieldKeyHandledFrame) return;

            if (IsAnyTextFieldFocused())
            {
                Root?.focusController?.focusedElement?.Blur();
                matchManager?.PlayUiBack();
                return;
            }

            CancelOrBackUi(allowPauseDuringPlay: true);
        }

        public void CancelOrBackUi(bool allowPauseDuringPlay = false)
        {
            if (matchManager == null) return;

            if (listeningAction.HasValue)
            {
                CancelKeybindListening();
                return;
            }

            if (openDropdownKind != SettingsDropdownKind.None)
            {
                CloseSettingsDropdown(playSound: true);
                return;
            }

            if (IsAnyTextFieldFocused())
            {
                Root?.focusController?.focusedElement?.Blur();
                matchManager?.PlayUiBack();
                return;
            }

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
                        matchManager.PlayUiBack();
                        OpenPlaySubmenu(false);
                    }
                    break;

                case BioBuzzMatchManager.MatchPhase.MatchSetup:
                    inPlaySubmenu = true;
                    matchManager.ShowMainMenu();
                    break;

                case BioBuzzMatchManager.MatchPhase.Playing:
                case BioBuzzMatchManager.MatchPhase.Countdown:
                    if (matchManager.IsLanMode && matchManager.IsLanPauseMenuOpen)
                    {
                        matchManager.ResumeMatch();
                    }
                    else if (allowPauseDuringPlay)
                    {
                        matchManager.PauseMatch();
                    }
                    break;

                case BioBuzzMatchManager.MatchPhase.Paused:
                    matchManager.ResumeMatch();
                    break;

                case BioBuzzMatchManager.MatchPhase.Finished:
                    if (matchManager.IsLanMode)
                    {
                        if (lanManager != null && lanManager.IsHosting)
                        {
                            lanManager.HostReturnToLobby();
                            OpenLanLobby();
                        }
                        else
                        {
                            inPlaySubmenu = false;
                            lanManager?.Disconnect(true);
                        }
                    }
                    else if (matchManager.IsAutoMode)
                    {
                        matchManager.ShowMainMenu();
                        OpenAutoPlanner();
                    }
                    else
                    {
                        matchManager.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge);
                    }
                    break;
            }
        }

        private void HandleGamepadAndKeyboardNavigation()
        {
            bool textFieldFocused = IsAnyTextFieldFocused();

            // Strictly lock all UI navigation while actively driving (Playing/Countdown with no overlay);
            // the player must press Options / Esc to open the Pause UI before navigating menus.
            bool lanPausedOpen = matchManager != null && matchManager.IsLanMode && matchManager.IsLanPauseMenuOpen;
            if (activeOverlay == OverlayMode.None && matchManager != null && !lanPausedOpen &&
                (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Playing ||
                 matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Countdown))
            {
                heldNavDir = Vector2Int.zero;
                return;
            }

            if (activeNavItems.Count == 0)
            {
                heldNavDir = Vector2Int.zero;
                return;
            }

            Keyboard kb = Keyboard.current;

            // Settings tab switching via PS5 L1 / R1 (left/right bumpers across all connected gamepads)
            if (activeOverlay == OverlayMode.Settings)
            {
                if (AnyGamepadShoulderPressedThisFrame(right: false))
                {
                    CycleSettingsTab(-1);
                    return;
                }
                if (AnyGamepadShoulderPressedThisFrame(right: true))
                {
                    CycleSettingsTab(1);
                    return;
                }
            }

            // Back / Cancel via PS5 Circle (buttonEast) — even if InputLanIp has text focus, Circle blurs it!
            if (AnyGamepadEastPressedThisFrame())
            {
                CancelOrBackUi(allowPauseDuringPlay: false);
                return;
            }

            // Clear keybind via PS5 Square (buttonWest) when focused on a Keybinds button
            if (AnyGamepadWestPressedThisFrame())
            {
                if (navIndex >= 0 && navIndex < activeNavItems.Count && activeNavItems[navIndex].OnClear != null)
                {
                    activeNavItems[navIndex].OnClear.Invoke();
                    return;
                }
            }

            // Confirm via PS5 Cross (buttonSouth) or Keyboard Enter (do not hijack Enter while typing in a TextField)
            bool justHandledTextKey = Time.frameCount == BioBuzzAutoPlannerUI.LastTextFieldKeyHandledFrame;
            bool confirmPressed = AnyGamepadSouthPressedThisFrame() ||
                                  (!textFieldFocused && !justHandledTextKey && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame));
            if (confirmPressed)
            {
                if (textFieldFocused) Root?.focusController?.focusedElement?.Blur();
                ConfirmUiSelection();
                return;
            }

            // Read directional navigation (All connected Gamepad Left Sticks + D-Pads + Keyboard Arrow Keys)
            Vector2Int rawDir = ReadUiNavigationDirection(kb, allowKeyboard: !textFieldFocused);
            if (rawDir == Vector2Int.zero)
            {
                heldNavDir = Vector2Int.zero;
                return;
            }

            if (textFieldFocused)
            {
                Root?.focusController?.focusedElement?.Blur();
            }

            float now = Time.unscaledTime;
            if (rawDir != heldNavDir)
            {
                heldNavDir = rawDir;
                nextNavRepeatTime = now + NavRepeatInitialDelay;
                NavigateUi(rawDir.x, rawDir.y);
            }
            else if (now >= nextNavRepeatTime)
            {
                nextNavRepeatTime = now + NavRepeatInterval;
                NavigateUi(rawDir.x, rawDir.y);
            }
        }

        private Vector2Int ReadUiNavigationDirection(Keyboard kb, bool allowKeyboard)
        {
            int dx = 0;
            int dy = 0; // +1 = down (next item), -1 = up (previous item)

            // Scan ALL connected gamepads (USB/BT DualSense, XInput, etc.) so secondary/virtual pads never steal UI focus
            var pads = Gamepad.all;
            Vector2 strongestStick = Vector2.zero;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad gp = pads[i];
                if (gp == null) continue;

                if (gp.dpad.up.isPressed) dy -= 1;
                if (gp.dpad.down.isPressed) dy += 1;
                if (gp.dpad.left.isPressed) dx -= 1;
                if (gp.dpad.right.isPressed) dx += 1;

                Vector2 stick = gp.leftStick.ReadValue();
                if (stick.sqrMagnitude > strongestStick.sqrMagnitude)
                {
                    strongestStick = stick;
                }
            }

            if (dx == 0 && dy == 0 && strongestStick.sqrMagnitude > 0.001f)
            {
                float xThresh = heldNavDir.x != 0 ? StickReleaseThreshold : StickEnterThreshold;
                float yThresh = heldNavDir.y != 0 ? StickReleaseThreshold : StickEnterThreshold;

                if (Mathf.Abs(strongestStick.y) >= Mathf.Abs(strongestStick.x))
                {
                    if (strongestStick.y > yThresh) dy = -1;
                    else if (strongestStick.y < -yThresh) dy = 1;
                }
                else
                {
                    if (strongestStick.x > xThresh) dx = 1;
                    else if (strongestStick.x < -xThresh) dx = -1;
                }
            }

            if (allowKeyboard && dx == 0 && dy == 0 && kb != null)
            {
                if (kb.upArrowKey.isPressed) dy -= 1;
                if (kb.downArrowKey.isPressed) dy += 1;
                if (kb.leftArrowKey.isPressed) dx -= 1;
                if (kb.rightArrowKey.isPressed) dx += 1;
            }

            // Favor single cardinal axis per step for clean menu movement
            if (dy != 0) dx = 0;
            return new Vector2Int(Mathf.Clamp(dx, -1, 1), Mathf.Clamp(dy, -1, 1));
        }

        public void CycleSettingsTab(int delta)
        {
            if (activeOverlay != OverlayMode.Settings) return;
            CancelKeybindListening();
            matchManager?.PlayUiClick();
            openDropdownKind = SettingsDropdownKind.None;
            lastClosedDropdownAnchor = SettingsDropdownKind.None;
            if (langDropdownBackdrop != null) SetVisible(langDropdownBackdrop, false);
            RefreshDisplayDropdownButtonTexts();
            int next = ((int)activeSettingsTab + delta + 4) % 4;
            activeSettingsTab = (SettingsTab)next;
            if (activeSettingsTab == SettingsTab.Changelog && changelogScroll != null)
            {
                changelogScroll.scrollOffset = Vector2.zero;
            }
            RefreshAllUI();
        }

        public void ConfirmUiSelection()
        {
            if (activeNavItems.Count == 0) return;
            navIndex = Mathf.Clamp(navIndex, 0, activeNavItems.Count - 1);
            Root?.focusController?.focusedElement?.Blur();
            activeNavItems[navIndex].OnConfirm?.Invoke();
        }

        private void FocusNavElement(VisualElement target, bool playSound = true)
        {
            if (target == null) return;
            for (int i = 0; i < activeNavItems.Count; i++)
            {
                if (activeNavItems[i].Element == target)
                {
                    navIndex = i;
                    if (playSound) matchManager?.PlayUiClick();
                    ApplyNavFocusVisuals();
                    return;
                }
            }
        }

        private VisualElement GetSelectedRobotTileElement()
        {
            if (matchManager == null) return btnRobotGen1;
            switch (matchManager.SelectedRobotVariant)
            {
                case VespaRobotVariant.VespaGen2Tornado: return btnRobotGen2;
                case VespaRobotVariant.VespaRi3D: return btnRobotRi3D;
                default: return btnRobotGen1;
            }
        }

        private bool IsRobotTileElement(VisualElement el)
        {
            return el != null && (el == btnRobotGen1 || el == btnRobotGen2 || el == btnRobotRi3D);
        }

        private void StepMatchSetupRobotTile(int dx)
        {
            if (matchManager == null) return;
            int curVar = navIndex >= 0 && navIndex < activeNavItems.Count
                ? (activeNavItems[navIndex].Element == btnRobotGen2 ? 1
                   : activeNavItems[navIndex].Element == btnRobotRi3D ? 2 : 0)
                : (int)matchManager.SelectedRobotVariant;

            int nextVar = (curVar + dx + BioBuzzMatchManager.RobotVariantCount) % BioBuzzMatchManager.RobotVariantCount;
            SelectRobotVariant((VespaRobotVariant)nextVar);
            VisualElement nextTile = nextVar == 1 ? btnRobotGen2 : (nextVar == 2 ? btnRobotRi3D : btnRobotGen1);
            FocusNavElement(nextTile, playSound: false);
        }

        public void NavigateUi(int dx, int dy)
        {
            int count = activeNavItems.Count;
            if (count == 0) return;

            navIndex = Mathf.Clamp(navIndex, 0, count - 1);
            Root?.focusController?.focusedElement?.Blur();
            NavItem cur = activeNavItems[navIndex];

            // Horizontal action: adjust slider / cycle inline setting OR jump columns / header tabs
            if (dx != 0)
            {
                if (cur.OnHorizontal != null)
                {
                    cur.OnHorizontal.Invoke(dx);
                    return;
                }

                // If currently on a Top Header row (Row == -1, e.g. Settings Back + 4 Tabs), step cleanly within Row == -1
                if (cur.Row == -1)
                {
                    var headerIndices = new List<int>(6);
                    for (int i = 0; i < count; i++)
                    {
                        if (activeNavItems[i].Row == -1) headerIndices.Add(i);
                    }
                    if (headerIndices.Count > 1)
                    {
                        int pos = headerIndices.IndexOf(navIndex);
                        int nextPos = (pos + dx + headerIndices.Count) % headerIndices.Count;
                        navIndex = headerIndices[nextPos];
                        matchManager?.PlayUiClick();
                        ApplyNavFocusVisuals();
                    }
                    return;
                }

                // Scores / Credits 2-button overlays: Left/Right also toggles cleanly between the two buttons
                if (activeOverlay == OverlayMode.Scores || activeOverlay == OverlayMode.Credits)
                {
                    navIndex = (navIndex + dx + count) % count;
                    matchManager?.PlayUiClick();
                    ApplyNavFocusVisuals();
                    return;
                }

                // Multi-column horizontal jump (Settings grids, Language Splash 3x2, LAN Lobby 2-col, Summary row)
                int maxCol = 0;
                for (int i = 0; i < count; i++)
                {
                    if (activeNavItems[i].Row >= 0 && activeNavItems[i].Column > maxCol) maxCol = activeNavItems[i].Column;
                }

                if (maxCol > 0)
                {
                    int colCount = maxCol + 1;
                    int startCol = cur.Column < 0 ? (dx > 0 ? 0 : maxCol) : cur.Column;
                    int bestIdx = -1;

                    // First prefer another body column on the EXACT SAME ROW in direction dx
                    for (int step = 1; step <= colCount; step++)
                    {
                        int candCol = (startCol + dx * step + colCount * 4) % colCount;
                        if (candCol == cur.Column) continue;
                        for (int i = 0; i < count; i++)
                        {
                            if (activeNavItems[i].Row >= 0 && activeNavItems[i].Column == candCol && activeNavItems[i].Row == cur.Row)
                            {
                                bestIdx = i;
                                break;
                            }
                        }
                        if (bestIdx >= 0) break;
                    }

                    // Fallback: closest body row in the next available column in direction dx
                    if (bestIdx < 0)
                    {
                        for (int step = 1; step <= colCount; step++)
                        {
                            int targetCol = (startCol + dx * step + colCount * 4) % colCount;
                            if (targetCol == cur.Column) continue;
                            int bestRowDist = int.MaxValue;
                            for (int i = 0; i < count; i++)
                            {
                                if (activeNavItems[i].Row < 0 || activeNavItems[i].Column != targetCol) continue;
                                int dist = Mathf.Abs(activeNavItems[i].Row - cur.Row);
                                if (dist < bestRowDist)
                                {
                                    bestRowDist = dist;
                                    bestIdx = i;
                                }
                            }
                            if (bestIdx >= 0) break;
                        }
                    }

                    if (bestIdx >= 0 && bestIdx != navIndex)
                    {
                        navIndex = bestIdx;
                        if (activeOverlay == OverlayMode.Settings && activeNavItems[navIndex].Column >= 0)
                        {
                            lastSettingsColumn = activeNavItems[navIndex].Column;
                        }
                        else if (activeOverlay == OverlayMode.LanLobby && activeNavItems[navIndex].Column >= 0)
                        {
                            lastLanColumn = activeNavItems[navIndex].Column;
                        }
                        matchManager?.PlayUiClick();
                        ApplyNavFocusVisuals();
                    }
                }
                return;
            }

            if (dy == 0) return;

            // On Settings -> Changelog tab, Up/Down smoothly scrolls the release notes ScrollView!
            if (activeOverlay == OverlayMode.Settings && activeSettingsTab == SettingsTab.Changelog && changelogScroll != null)
            {
                Vector2 off = changelogScroll.scrollOffset;
                float maxScrollY = Mathf.Max(0f, changelogScroll.contentContainer.layout.height - changelogScroll.contentViewport.layout.height);
                off.y = maxScrollY > 1f
                    ? Mathf.Clamp(off.y + dy * 110f, 0f, maxScrollY)
                    : Mathf.Max(0f, off.y + dy * 110f);
                changelogScroll.scrollOffset = off;
                return;
            }

            // MatchSetup special vertical flow: skip past sibling horizontal robot tiles in 1 vertical step!
            if (activeOverlay == OverlayMode.None && matchManager != null &&
                matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.MatchSetup)
            {
                if (IsRobotTileElement(cur.Element))
                {
                    FocusNavElement(dy < 0 ? btnSetupKeybinds : btnSetupModeCycle, playSound: true);
                    return;
                }
                if (cur.Element == btnSetupKeybinds && dy > 0)
                {
                    FocusNavElement(GetSelectedRobotTileElement(), playSound: true);
                    return;
                }
                if (cur.Element == btnSetupModeCycle && dy < 0)
                {
                    FocusNavElement(GetSelectedRobotTileElement(), playSound: true);
                    return;
                }
            }

            // Check if current screen uses a multi-column vertical grid (Settings, LAN Lobby, or Language Splash 3x2)
            bool hasMultiColVertical =
                (activeOverlay == OverlayMode.Settings && openDropdownKind == SettingsDropdownKind.None) ||
                activeOverlay == OverlayMode.LanLobby ||
                activeOverlay == OverlayMode.LanguageSplash;

            if (!hasMultiColVertical)
            {
                navIndex = (navIndex + dy + count) % count;
                if (activeOverlay == OverlayMode.None && matchManager != null &&
                    matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.MainMenu && !inPlaySubmenu)
                {
                    lastMainRootIndex = navIndex;
                }
                matchManager?.PlayUiClick();
                ApplyNavFocusVisuals();
                return;
            }

            // Column-aware vertical movement with optional Top Header (Row == -1) & Bottom Footer (Column < 0 && Row >= 0)
            int activeColPref = activeOverlay == OverlayMode.LanLobby ? lastLanColumn : lastSettingsColumn;
            int colToFollow = (cur.Row >= 0 && cur.Column >= 0) ? cur.Column : activeColPref;

            int headerAnchorIdx = -1;
            int footerIdx = -1;
            var colIndices = new List<int>(12);

            for (int i = 0; i < count; i++)
            {
                NavItem it = activeNavItems[i];
                if (it.Row == -1)
                {
                    if (headerAnchorIdx < 0) headerAnchorIdx = i;
                    if (activeOverlay == OverlayMode.Settings && it.Column == (int)activeSettingsTab + 1)
                    {
                        headerAnchorIdx = i; // Land cleanly on the currently active Settings tab!
                    }
                }
                else if (it.Column < 0)
                {
                    footerIdx = i;
                }
                else if (it.Column == colToFollow)
                {
                    colIndices.Add(i);
                }
            }

            // If saved column isn't present in this view (e.g. switched tabs), fall back to column 0
            if (colIndices.Count == 0)
            {
                for (int i = 0; i < count; i++)
                {
                    if (activeNavItems[i].Row >= 0 && activeNavItems[i].Column == 0) colIndices.Add(i);
                }
            }

            if (colIndices.Count == 0)
            {
                navIndex = (navIndex + dy + count) % count;
            }
            else if (cur.Row == -1)
            {
                // Leaving Top Header bar -> Down enters first body item of active column, Up jumps to Footer or last body item
                if (dy > 0) navIndex = colIndices[0];
                else navIndex = footerIdx >= 0 ? footerIdx : colIndices[colIndices.Count - 1];
            }
            else if (cur.Column < 0)
            {
                // Leaving bottom Footer (Reset Defaults) -> Up goes to last item of active column, Down wraps to Header or first item
                if (dy < 0) navIndex = colIndices[colIndices.Count - 1];
                else navIndex = headerAnchorIdx >= 0 ? headerAnchorIdx : colIndices[0];
            }
            else
            {
                int posInCol = colIndices.IndexOf(navIndex);
                int nextPos = posInCol + dy;
                if (nextPos >= 0 && nextPos < colIndices.Count)
                {
                    navIndex = colIndices[nextPos];
                }
                else if (dy < 0 && activeOverlay == OverlayMode.Settings && activeSettingsTab == SettingsTab.Keybinds &&
                         cur.Column == 0 && cur.Row > 0)
                {
                    // Keybinds Left PS5 column starts at row 6 (rows 0..5 are analog sticks, KB-only in col 1):
                    // Pressing Up from col 0 row 6 steps cleanly into col 1 row 5 instead of skipping rows 0..5!
                    int bridgeIdx = -1;
                    for (int i = 0; i < count; i++)
                    {
                        if (activeNavItems[i].Column == 1 && activeNavItems[i].Row == cur.Row - 1)
                        {
                            bridgeIdx = i;
                            break;
                        }
                    }
                    navIndex = bridgeIdx >= 0 ? bridgeIdx : (headerAnchorIdx >= 0 ? headerAnchorIdx : colIndices[colIndices.Count - 1]);
                }
                else if (dy < 0)
                {
                    // Moving up past top of column -> Top Header bar if present, else Footer, else wrap to bottom of column
                    if (headerAnchorIdx >= 0) navIndex = headerAnchorIdx;
                    else if (footerIdx >= 0) navIndex = footerIdx;
                    else navIndex = colIndices[colIndices.Count - 1];
                }
                else
                {
                    // Moving down past bottom of column -> Footer if present, else Top Header bar, else wrap to top of column
                    if (footerIdx >= 0) navIndex = footerIdx;
                    else if (headerAnchorIdx >= 0) navIndex = headerAnchorIdx;
                    else navIndex = colIndices[0];
                }
            }

            if (activeNavItems[navIndex].Row >= 0 && activeNavItems[navIndex].Column >= 0)
            {
                if (activeOverlay == OverlayMode.Settings) lastSettingsColumn = activeNavItems[navIndex].Column;
                else if (activeOverlay == OverlayMode.LanLobby) lastLanColumn = activeNavItems[navIndex].Column;
            }

            matchManager?.PlayUiClick();
            ApplyNavFocusVisuals();
        }

        private void AddSettingsTopBarNav()
        {
            AddNav(btnSettingsBack, () => CloseOverlays(), col: 0, row: -1, highlightRow: false);
            AddNav(tabControls, () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Controls; RefreshAllUI(); }, col: 1, row: -1, highlightRow: false);
            AddNav(tabKeybinds, () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Keybinds; RefreshAllUI(); }, col: 2, row: -1, highlightRow: false);
            AddNav(tabDisplay, () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Display; RefreshAllUI(); }, col: 3, row: -1, highlightRow: false);
            AddNav(tabChangelog, () => { CancelKeybindListening(); CloseSettingsDropdown(playSound: false); activeSettingsTab = SettingsTab.Changelog; if (changelogScroll != null) changelogScroll.scrollOffset = Vector2.zero; RefreshAllUI(); }, col: 4, row: -1, highlightRow: false);
        }

        private void RebuildNavigationForCurrentContext(bool forceReset = false)
        {
            if (matchManager == null || Root == null) return;

            var phase = matchManager.CurrentPhase;
            bool lanPaused = matchManager.IsLanMode && matchManager.IsLanPauseMenuOpen;
            int lanStateKey = lanManager != null
                ? ((int)lanManager.CurrentState |
                   (lanManager.ActiveSlotMask << 3) |
                   (lanManager.LocalSlotIndex << 7) |
                   (lanManager.CanHostStartMatch ? (1 << 9) : 0))
                : 0;
            int lanRoomCount = lanManager != null ? lanManager.DiscoveredRooms.Count : 0;
            int contextKey = ((int)activeOverlay << 23) | ((int)openDropdownKind << 21) | ((int)activeSettingsTab << 19) | ((int)phase << 15) | ((lanRoomCount & 0x7) << 12) | ((lanStateKey & 0x3FF) << 2) | (lanPaused ? 2 : 0) | (inPlaySubmenu ? 1 : 0);
            bool contextChanged = forceReset || contextKey != lastNavContextKey;
            if (!contextChanged)
            {
                ApplyNavFocusVisuals();
                return;
            }

            VisualElement prevFocusedEl = (navIndex >= 0 && navIndex < activeNavItems.Count) ? activeNavItems[navIndex].Element : null;
            OverlayMode prevOverlayFromKey = lastNavContextKey >= 0 ? (OverlayMode)((lastNavContextKey >> 23) & 0x7) : OverlayMode.None;
            bool preserveFocusInLanLobby = activeOverlay == OverlayMode.LanLobby && prevOverlayFromKey == OverlayMode.LanLobby && !forceReset;

            ClearAllNavFocusVisuals();
            activeNavItems.Clear();
            lastNavContextKey = contextKey;
            int defaultIdx = 0;

            if (activeOverlay == OverlayMode.Settings)
            {
                lastSettingsColumn = 0;
                if (activeSettingsTab == SettingsTab.Controls)
                {
                    AddSettingsTopBarNav();
                    defaultIdx = activeNavItems.Count; // Start inside Controls body (Drive Mode)
                    AddNav(btnSetDriveMode, () => ToggleDriveMode(), col: 0, row: 0);
                    AddSliderNav(sliderSlowSpeed, step: 2f, col: 0, row: 1);
                    AddNav(btnSetAutoAim, () => ToggleAutoAim(), col: 1, row: 0);
                    AddSliderNav(sliderDeadzone, step: 1f, col: 1, row: 1);
                    AddNav(btnSettingsReset, () => TriggerSettingsReset(), col: -1, row: 2, highlightRow: false);
                }
                else if (activeSettingsTab == SettingsTab.Keybinds)
                {
                    AddSettingsTopBarNav();
                    BioBuzzKeybinds.ActionId[] leftActs =
                    {
                        BioBuzzKeybinds.ActionId.MoveForward,
                        BioBuzzKeybinds.ActionId.MoveBackward,
                        BioBuzzKeybinds.ActionId.MoveLeft,
                        BioBuzzKeybinds.ActionId.MoveRight,
                        BioBuzzKeybinds.ActionId.TurnLeft,
                        BioBuzzKeybinds.ActionId.TurnRight,
                        BioBuzzKeybinds.ActionId.AutoFace,
                        BioBuzzKeybinds.ActionId.ResetDefaultHeading,
                        BioBuzzKeybinds.ActionId.ZeroHeading,
                        BioBuzzKeybinds.ActionId.ResetField
                    };
                    BioBuzzKeybinds.ActionId[] rightActs =
                    {
                        BioBuzzKeybinds.ActionId.Intake,
                        BioBuzzKeybinds.ActionId.Fire,
                        BioBuzzKeybinds.ActionId.ScoopDown,
                        BioBuzzKeybinds.ActionId.ScoopUp,
                        BioBuzzKeybinds.ActionId.Outtake,
                        BioBuzzKeybinds.ActionId.SlowMode,
                        BioBuzzKeybinds.ActionId.ToggleDriveMode,
                        BioBuzzKeybinds.ActionId.ToggleAutoAim,
                        BioBuzzKeybinds.ActionId.RpmDown,
                        BioBuzzKeybinds.ActionId.RpmUp
                    };

                    // 4-column Keybinds grid: Col 0 = Left PS5, Col 1 = Left KB, Col 2 = Right PS5, Col 3 = Right KB
                    for (int r = 0; r < leftActs.Length; r++)
                    {
                        BioBuzzKeybinds.ActionId act = leftActs[r];
                        if (gpRebindButtons.TryGetValue(act, out Button gpBtn))
                        {
                            AddNav(gpBtn, () => StartKeybindListening(act, RebindDevice.Gamepad), col: 0, row: r, onClear: () => ClearSingleGamepadBind(act));
                        }
                        if (rebindButtons.TryGetValue(act, out Button kbBtn))
                        {
                            AddNav(kbBtn, () => StartKeybindListening(act, RebindDevice.Keyboard), col: 1, row: r, onClear: () => ClearSingleKeybind(act));
                        }
                    }
                    for (int r = 0; r < rightActs.Length; r++)
                    {
                        BioBuzzKeybinds.ActionId act = rightActs[r];
                        if (gpRebindButtons.TryGetValue(act, out Button gpBtn))
                        {
                            AddNav(gpBtn, () => StartKeybindListening(act, RebindDevice.Gamepad), col: 2, row: r, onClear: () => ClearSingleGamepadBind(act));
                        }
                        if (rebindButtons.TryGetValue(act, out Button kbBtn))
                        {
                            AddNav(kbBtn, () => StartKeybindListening(act, RebindDevice.Keyboard), col: 3, row: r, onClear: () => ClearSingleKeybind(act));
                        }
                    }
                    // Start focused on Right PS5 Intake (first PS5 rebindable action)
                    for (int i = 0; i < activeNavItems.Count; i++)
                    {
                        if (activeNavItems[i].Row == 0 && activeNavItems[i].Column == 2)
                        {
                            defaultIdx = i;
                            lastSettingsColumn = 2;
                            break;
                        }
                    }
                    AddNav(btnSettingsReset, () => TriggerSettingsReset(), col: -1, row: 10, highlightRow: false);
                }
                else if (activeSettingsTab == SettingsTab.Display)
                {
                    if (openDropdownKind != SettingsDropdownKind.None && dropdownOptionButtons.Count > 0)
                    {
                        if (openDropdownKind == SettingsDropdownKind.Language)
                        {
                            int curLangIdx = (int)BioBuzzLocalization.CurrentLanguage;
                            for (int i = 0; i < dropdownOptionButtons.Count; i++)
                            {
                                var lang = (BioBuzzLocalization.Language)i;
                                AddNav(dropdownOptionButtons[i], () => SelectLanguageFromDropdown(lang), col: 0, row: i, highlightRow: false);
                            }
                            defaultIdx = Mathf.Clamp(curLangIdx, 0, activeNavItems.Count - 1);
                        }
                        else if (openDropdownKind == SettingsDropdownKind.DisplayMode)
                        {
                            BioBuzzMatchManager.DisplayWindowMode[] modes =
                            {
                                BioBuzzMatchManager.DisplayWindowMode.ExclusiveFullScreen,
                                BioBuzzMatchManager.DisplayWindowMode.BorderlessFullscreen,
                                BioBuzzMatchManager.DisplayWindowMode.Windowed
                            };
                            for (int i = 0; i < dropdownOptionButtons.Count && i < modes.Length; i++)
                            {
                                var mode = modes[i];
                                AddNav(dropdownOptionButtons[i], () => SelectDisplayModeFromDropdown(mode), col: 0, row: i, highlightRow: false);
                                if (matchManager != null && matchManager.DisplayMode == mode) defaultIdx = i;
                            }
                        }
                        else if (openDropdownKind == SettingsDropdownKind.Resolution && matchManager != null)
                        {
                            var resList = matchManager.AvailableResolutions;
                            for (int i = 0; i < dropdownOptionButtons.Count && i < resList.Count; i++)
                            {
                                int w = resList[i].Width;
                                int h = resList[i].Height;
                                AddNav(dropdownOptionButtons[i], () => SelectResolutionFromDropdown(w, h), col: 0, row: i, highlightRow: false);
                                if (w == matchManager.ResolutionWidth && h == matchManager.ResolutionHeight) defaultIdx = i;
                            }
                        }
                    }
                    else
                    {
                        AddSettingsTopBarNav();
                        int idxDispMode = activeNavItems.Count;
                        AddNav(btnSetDisplayMode, () => OpenSettingsDropdown(SettingsDropdownKind.DisplayMode, playSound: true), col: 0, row: 0);
                        int idxRes = activeNavItems.Count;
                        AddNav(btnSetResolution, () => OpenSettingsDropdown(SettingsDropdownKind.Resolution, playSound: true), col: 0, row: 1);
                        int idxLang = activeNavItems.Count;
                        AddNav(btnSetLanguage, () => OpenSettingsDropdown(SettingsDropdownKind.Language, playSound: true), col: 0, row: 2);
                        AddNav(btnSetDefaultCam, () => CyclePreferredCamera(1), col: 1, row: 0);
                        AddSliderNav(sliderFov, step: 1f, col: 1, row: 1);
                        AddNav(btnSetShowFps, () => ToggleShowFps(), col: 1, row: 2);
                        AddSliderNav(sliderVolume, step: 5f, col: 1, row: 3);
                        AddNav(btnSettingsReset, () => TriggerSettingsReset(), col: -1, row: 4, highlightRow: false);

                        // Restore focus directly back to the dropdown trigger button after closing a dropdown!
                        if (lastClosedDropdownAnchor == SettingsDropdownKind.Resolution) defaultIdx = idxRes;
                        else if (lastClosedDropdownAnchor == SettingsDropdownKind.Language) defaultIdx = idxLang;
                        else defaultIdx = idxDispMode;
                        lastClosedDropdownAnchor = SettingsDropdownKind.None;
                    }
                }
                else
                {
                    // Changelog tab: Top Bar navigable with Left/Right + Cross while Up/Down scrolls the release notes cleanly
                    AddSettingsTopBarNav();
                    defaultIdx = 0; // Focus Back button cleanly
                }
            }
            else if (activeOverlay == OverlayMode.Scores)
            {
                AddNav(btnScoresBack, () => CloseOverlays(), col: 0, row: 0, highlightRow: false);
                AddNav(btnScoresClear, () => { matchManager?.ClearScoreHistory(); RefreshScoresOverlay(); }, col: 0, row: 1, highlightRow: false);
            }
            else if (activeOverlay == OverlayMode.LanguageSplash)
            {
                BioBuzzLocalization.Language curLang = BioBuzzLocalization.CurrentLanguage;
                for (int i = 0; i < BioBuzzLocalization.LanguageCount; i++)
                {
                    BioBuzzLocalization.Language lang = (BioBuzzLocalization.Language)i;
                    if (btnSplashLangs[i] != null)
                    {
                        btnSplashLangs[i].EnableInClassList("lang-splash-btn--detected", lang == curLang);
                        AddNav(btnSplashLangs[i], () => ConfirmSplashLanguage(lang), col: i % 3, row: i / 3, highlightRow: false);
                        if (lang == curLang) defaultIdx = activeNavItems.Count - 1;
                    }
                }
            }
            else if (activeOverlay == OverlayMode.AutoPlanner && autoPlannerUi != null)
            {
                AddNav(autoPlannerUi.BtnBack, () => CloseOverlays(), col: 0, row: 0, highlightRow: false);
                AddNav(autoPlannerUi.BtnPreset, () => autoPlannerUi.TriggerPresetCycle(), col: 0, row: 1, highlightRow: false);
                AddNav(autoPlannerUi.BtnPlayPreview, () => autoPlannerUi.TogglePreviewPlayback(), col: 0, row: 2, highlightRow: false);
                AddNav(autoPlannerUi.BtnLaunchSandbox, () => { autoPlannerUi.OnClosed(); activeOverlay = OverlayMode.None; matchManager?.StartAutoSandbox(); }, col: 0, row: 3, highlightRow: false);
                AddNav(autoPlannerUi.BtnLaunchFull230, () => { autoPlannerUi.OnClosed(); activeOverlay = OverlayMode.None; matchManager?.StartFullMatch230(); }, col: 0, row: 4, highlightRow: false);
                defaultIdx = activeNavItems.Count - 2;
            }
            else if (activeOverlay == OverlayMode.Credits)
            {
                AddNav(btnCreditsClose, () => CloseOverlays(), col: 0, row: 0, highlightRow: false);
                AddNav(btnCreditsBack, () => CloseOverlays(), col: 0, row: 1, highlightRow: false);
            }
            else if (activeOverlay == OverlayMode.LanLobby)
            {
                bool inRoom = lanManager != null && lanManager.IsInRoom;
                AddNav(btnLanBack, () => CloseOverlays(), col: 0, row: -1, highlightRow: false);
                defaultIdx = activeNavItems.Count; // Start inside lobby body rather than Back button

                if (inRoom)
                {
                    AddNav(btnLanSlots[0], () => { if (lanManager != null && lanManager.TrySelectSlot(0)) { matchManager?.PlayUiClick(); RefreshLanLobbyOverlay(); } }, col: 0, row: 0, highlightRow: false);
                    AddNav(btnLanSlots[1], () => { if (lanManager != null && lanManager.TrySelectSlot(1)) { matchManager?.PlayUiClick(); RefreshLanLobbyOverlay(); } }, col: 0, row: 1, highlightRow: false);
                    if (lanManager.IsHosting)
                    {
                        AddNav(btnLanRoomModeToggle, () => { matchManager?.PlayUiClick(); lanManager.SetHostMode(!lanManager.HostTimedPk); RefreshLanLobbyOverlay(); }, col: 0, row: 2);
                        if (lanManager.CanHostStartMatch)
                        {
                            AddNav(btnLanStartMatch, () => lanManager.HostStartMatch(), col: 0, row: 3, highlightRow: false);
                            defaultIdx = activeNavItems.Count - 1;
                        }
                        AddNav(btnLanHostClose, () => { matchManager?.PlayUiBack(); lanManager.Disconnect(false); lanManager.StartRoomBrowser(); RefreshLanLobbyOverlay(); }, col: 0, row: 4, highlightRow: false);
                    }

                    AddNav(btnLanSlots[2], () => { if (lanManager != null && lanManager.TrySelectSlot(2)) { matchManager?.PlayUiClick(); RefreshLanLobbyOverlay(); } }, col: 1, row: 0, highlightRow: false);
                    AddNav(btnLanSlots[3], () => { if (lanManager != null && lanManager.TrySelectSlot(3)) { matchManager?.PlayUiClick(); RefreshLanLobbyOverlay(); } }, col: 1, row: 1, highlightRow: false);
                    AddNav(btnLanRoomRobotToggle, () => ToggleLanRobotVariant(), col: 1, row: 2);
                    if (lanManager.IsClient)
                    {
                        AddNav(btnLanDisconnect, () => { matchManager?.PlayUiBack(); lanManager.Disconnect(false); lanManager.StartRoomBrowser(); RefreshLanLobbyOverlay(); }, col: 1, row: 3, highlightRow: false);
                    }
                }
                else
                {
                    AddNav(btnLanModeToggle, () => { if (lanManager != null) { matchManager?.PlayUiClick(); lanManager.SetHostMode(!lanManager.HostTimedPk); RefreshLanLobbyOverlay(); } }, col: 0, row: 0);
                    AddNav(btnLanBrowseRobotToggle, () => ToggleLanRobotVariant(), col: 0, row: 1);
                    AddNav(btnLanHostCreate, () => { if (lanManager != null) { matchManager?.PlayUiClick(); lanManager.StartHost(lanManager.HostTimedPk); RefreshLanLobbyOverlay(); } }, col: 0, row: 2, highlightRow: false);
                    int rightRow = 0;
                    if (btnLanRefresh != null && !btnLanRefresh.ClassListContains("hidden"))
                    {
                        AddNav(btnLanRefresh, () => { matchManager?.PlayUiClick(); lanManager?.RefreshRoomSearchNow(); RefreshLanLobbyOverlay(); }, col: 1, row: rightRow++, highlightRow: false);
                    }
                    for (int i = 0; i < lanRoomButtons.Count; i++)
                    {
                        var rb = lanRoomButtons[i];
                        if (rb.btn != null && rb.btn.enabledSelf)
                        {
                            string ip = rb.hostIp;
                            int port = rb.port;
                            AddNav(rb.btn, () =>
                            {
                                matchManager?.PlayUiClick();
                                inputLanIp?.SetValueWithoutNotify(ip);
                                lanManager?.StartClient(ip, port);
                                RefreshLanLobbyOverlay();
                            }, col: 1, row: rightRow++, highlightRow: false);
                        }
                    }
                    if (btnLanJoinIp != null && !btnLanJoinIp.ClassListContains("hidden"))
                    {
                        AddNav(btnLanJoinIp, () => { if (lanManager != null) { matchManager?.PlayUiClick(); lanManager.StartClient(inputLanIp != null ? inputLanIp.value : "127.0.0.1"); RefreshLanLobbyOverlay(); } }, col: 1, row: rightRow++, highlightRow: false);
                    }
                }

                if (preserveFocusInLanLobby && prevFocusedEl != null)
                {
                    for (int i = 0; i < activeNavItems.Count; i++)
                    {
                        if (activeNavItems[i].Element == prevFocusedEl)
                        {
                            defaultIdx = i;
                            break;
                        }
                    }
                }
            }
            else if (phase == BioBuzzMatchManager.MatchPhase.MainMenu)
            {
                if (!inPlaySubmenu)
                {
                    AddNav(btnMainPlay, () => { matchManager?.PlayUiClick(); OpenPlaySubmenu(true); }, col: 0, row: 0, highlightRow: false);
                    AddNav(btnMainScores, () => OpenScores(), col: 0, row: 1, highlightRow: false);
                    AddNav(btnMainSettings, () => OpenSettings(0), col: 0, row: 2, highlightRow: false);
                    AddNav(btnMainCredits, () => OpenCredits(), col: 0, row: 3, highlightRow: false);
                    AddNav(btnMainQuit, () => matchManager?.QuitApplication(), col: 0, row: 4, highlightRow: false);
                    defaultIdx = Mathf.Clamp(lastMainRootIndex, 0, Mathf.Max(0, activeNavItems.Count - 1));
                }
                else
                {
                    AddNav(btnSubFreePractice, () => matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.FreePractice), col: 0, row: 0, highlightRow: false);
                    AddNav(btnSubTimedChallenge, () => matchManager?.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge), col: 0, row: 1, highlightRow: false);
                    AddNav(btnSubAutoPlanner, () => OpenAutoPlanner(), col: 0, row: 2, highlightRow: false);
                    AddNav(btnSubLanPk, () => OpenLanLobby(), col: 0, row: 3, highlightRow: false);
                    AddNav(btnSubBack, () => { matchManager?.PlayUiBack(); OpenPlaySubmenu(false); }, col: 0, row: 4, highlightRow: false);
                }
            }
            else if (phase == BioBuzzMatchManager.MatchPhase.MatchSetup)
            {
                AddNav(btnSetupBack, () => { inPlaySubmenu = true; matchManager?.ShowMainMenu(); }, col: 0, row: 0, onHorizontal: dx => { if (dx > 0) FocusNavElement(btnSetupModeCycle); }, highlightRow: false);
                AddNav(btnSetupKeybinds, () => OpenSettings(1), col: 0, row: 1, onHorizontal: dx => { if (dx > 0) FocusNavElement(btnSetupModeCycle); }, highlightRow: false);
                AddNav(btnRobotGen1, () => SelectRobotVariant(VespaRobotVariant.VespaGen1), col: 0, row: 2, onHorizontal: dx => StepMatchSetupRobotTile(dx), highlightRow: false);
                AddNav(btnRobotGen2, () => SelectRobotVariant(VespaRobotVariant.VespaGen2Tornado), col: 0, row: 3, onHorizontal: dx => StepMatchSetupRobotTile(dx), highlightRow: false);
                AddNav(btnRobotRi3D, () => SelectRobotVariant(VespaRobotVariant.VespaRi3D), col: 0, row: 4, onHorizontal: dx => StepMatchSetupRobotTile(dx), highlightRow: false);
                AddNav(btnSetupModeCycle, () => ToggleGameMode(), col: 0, row: 5, onHorizontal: _ => ToggleGameMode());
                AddNav(btnSetupCamCycle, () => CyclePreferredCamera(1), col: 0, row: 6, onHorizontal: dx => CyclePreferredCamera(dx));
                AddNav(btnSetupDriveCycle, () => ToggleDriveMode(), col: 0, row: 7, onHorizontal: _ => ToggleDriveMode());
                AddNav(btnSetupAimToggle, () => ToggleAutoAim(), col: 0, row: 8, onHorizontal: _ => ToggleAutoAim());
                AddSliderNav(sliderSetupFov, step: 1f, col: 0, row: 9);
                AddNav(btnSetupStart, () => matchManager?.StartSelectedMatch(), col: 0, row: 10, onHorizontal: dx => { if (dx < 0) FocusNavElement(GetSelectedRobotTileElement()); }, highlightRow: false);
                defaultIdx = Mathf.Max(0, activeNavItems.Count - 1); // Start focused directly on Start Match!
            }
            else if (phase == BioBuzzMatchManager.MatchPhase.Paused || lanPaused)
            {
                AddNav(btnPauseResume, () => matchManager?.ResumeMatch(), col: 0, row: 0, highlightRow: false);
                if (!matchManager.IsLanMode || (lanManager != null && lanManager.IsHosting))
                {
                    AddNav(btnPauseRestart, () =>
                    {
                        if (matchManager.IsLanMode) lanManager?.HostStartMatch();
                        else matchManager?.RestartCurrentMode();
                    }, col: 0, row: 1, highlightRow: false);
                }
                AddNav(btnPauseSettings, () => OpenSettings(0), col: 0, row: 2, highlightRow: false);
                if (!matchManager.IsLanMode)
                {
                    AddNav(btnPauseScores, () => OpenScores(), col: 0, row: 3, highlightRow: false);
                    AddNav(btnPauseSetup, () =>
                    {
                        if (matchManager.IsAutoMode)
                        {
                            matchManager.ShowMainMenu();
                            OpenAutoPlanner();
                        }
                        else
                        {
                            matchManager.ShowMatchSetup();
                        }
                    }, col: 0, row: 4, highlightRow: false);
                }
                AddNav(btnPauseMainMenu, () =>
                {
                    inPlaySubmenu = false;
                    if (matchManager.IsLanMode && lanManager != null) lanManager.Disconnect(true);
                    else matchManager?.ShowMainMenu();
                }, col: 0, row: 5, highlightRow: false);
            }
            else if (phase == BioBuzzMatchManager.MatchPhase.Finished)
            {
                if (!matchManager.IsLanMode)
                {
                    AddNav(btnSummaryPlayAgain, () => matchManager?.RestartCurrentMode(), col: 0, row: 0, highlightRow: false);
                    AddNav(btnSummarySetup, () =>
                    {
                        if (matchManager.IsAutoMode)
                        {
                            matchManager.ShowMainMenu();
                            OpenAutoPlanner();
                        }
                        else
                        {
                            matchManager.ShowMatchSetup(BioBuzzMatchManager.GameMode.TimedChallenge);
                        }
                    }, col: 1, row: 0, highlightRow: false);
                    AddNav(btnSummaryMainMenu, () => { inPlaySubmenu = false; matchManager?.ShowMainMenu(); }, col: 2, row: 0, highlightRow: false);
                }
                else
                {
                    int col = 0;
                    if (lanManager != null && lanManager.IsHosting)
                    {
                        AddNav(btnSummaryPlayAgain, () => lanManager.HostStartMatch(), col: col++, row: 0, highlightRow: false);
                        AddNav(btnSummarySetup, () => { lanManager.HostReturnToLobby(); OpenLanLobby(); }, col: col++, row: 0, highlightRow: false);
                    }
                    AddNav(btnSummaryMainMenu, () => { inPlaySubmenu = false; lanManager?.Disconnect(true); }, col: col, row: 0, highlightRow: false);
                }
            }

            navIndex = activeNavItems.Count > 0 ? Mathf.Clamp(defaultIdx, 0, activeNavItems.Count - 1) : 0;
            ApplyNavFocusVisuals();
        }

        private void AddNav(VisualElement el, Action onConfirm, int col, int row, Action<int> onHorizontal = null, Action onClear = null, bool highlightRow = true)
        {
            if (el == null) return;
            VisualElement rowParent = highlightRow ? FindAncestorWithClass(el, "mosim-setting-row") : null;
            activeNavItems.Add(new NavItem
            {
                Element = el,
                RowHighlight = rowParent,
                OnConfirm = onConfirm,
                OnHorizontal = onHorizontal,
                OnClear = onClear,
                Column = col,
                Row = row
            });
        }

        private void AddSliderNav(Slider slider, float step, int col, int row)
        {
            if (slider == null) return;
            AddNav(
                slider,
                onConfirm: () => matchManager?.PlayUiClick(),
                col: col,
                row: row,
                onHorizontal: dx =>
                {
                    float next = Mathf.Clamp(slider.value + dx * step, slider.lowValue, slider.highValue);
                    if (!Mathf.Approximately(next, slider.value))
                    {
                        slider.value = next;
                        matchManager?.PlayUiClick();
                    }
                },
                highlightRow: true);
        }

        private static VisualElement FindAncestorWithClass(VisualElement el, string className)
        {
            VisualElement cur = el?.parent;
            while (cur != null)
            {
                if (cur.ClassListContains(className)) return cur;
                cur = cur.parent;
            }
            return null;
        }

        private void ClearAllNavFocusVisuals()
        {
            for (int i = 0; i < activeNavItems.Count; i++)
            {
                activeNavItems[i].Element?.RemoveFromClassList("gp-focus");
                activeNavItems[i].Element?.RemoveFromClassList("mosim-menu-item--selected");
                activeNavItems[i].RowHighlight?.RemoveFromClassList("gp-focus-row");
            }
        }

        private void ApplyNavFocusVisuals()
        {
            bool isMenuRail = activeOverlay == OverlayMode.None && matchManager != null &&
                              matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.MainMenu;

            for (int i = 0; i < activeNavItems.Count; i++)
            {
                bool selected = i == navIndex;
                NavItem item = activeNavItems[i];
                if (item.Element == null) continue;

                if (isMenuRail && item.Element.ClassListContains("mosim-menu-item"))
                {
                    item.Element.EnableInClassList("mosim-menu-item--selected", selected);
                    item.Element.RemoveFromClassList("gp-focus");
                }
                else
                {
                    item.Element.EnableInClassList("gp-focus", selected);
                    if (selected && openDropdownKind != SettingsDropdownKind.None &&
                        dropdownScroll != null && dropdownScroll.panel != null && item.Element.panel != null)
                    {
                        dropdownScroll.ScrollTo(item.Element);
                    }
                }

                item.RowHighlight?.EnableInClassList("gp-focus-row", selected);
            }
        }

        private void TriggerSettingsReset()
        {
            CancelKeybindListening();
            if (activeSettingsTab == SettingsTab.Keybinds)
            {
                matchManager?.PlayUiClick();
                BioBuzzKeybinds.ClearAllForVariant(BioBuzzKeybinds.ActiveRobotVariant);
            }
            else
            {
                matchManager?.ResetSettingsToDefaults();
            }
            RefreshAllUI();
        }

        private void ClearSingleKeybind(BioBuzzKeybinds.ActionId act)
        {
            BioBuzzKeybinds.SetKey(act, Key.None);
            matchManager?.PlayUiClick();
            RefreshKeybindButtons();
        }

        private void ClearSingleGamepadBind(BioBuzzKeybinds.ActionId act)
        {
            BioBuzzKeybinds.SetGamepadBind(act, BioBuzzKeybinds.GamepadBind.None);
            matchManager?.PlayUiClick();
            RefreshKeybindButtons();
        }

        private void HandlePhaseChanged(BioBuzzMatchManager.MatchPhase phase)
        {
            if (activeOverlay != OverlayMode.LanguageSplash)
            {
                activeOverlay = OverlayMode.None;
            }
            if (phase == BioBuzzMatchManager.MatchPhase.Playing || phase == BioBuzzMatchManager.MatchPhase.Countdown)
            {
                activeOverlay = OverlayMode.None;
                lastDisplayedRedScore = -1;
                lastDisplayedBlueScore = -1;
                Root?.focusController?.focusedElement?.Blur();
            }
            RefreshAllUI();
        }

        private void HandleHiveTipScored(int tipCount)
        {
            if (matchManager != null && matchManager.IsLanMode) return; // Handled with alliance colors by HandleAllianceHiveTipScored
            ShowHiveTipToast(isRed: true, tipCount: tipCount, showAllianceTag: false);
        }

        private void HandleAllianceHiveTipScored(bool isRed, int tipCount)
        {
            if (matchManager == null || !matchManager.IsLanMode) return;
            ShowHiveTipToast(isRed, tipCount, showAllianceTag: true);
        }

        private void ShowHiveTipToast(bool isRed, int tipCount, bool showAllianceTag)
        {
            if (hiveTipToast == null) return;
            if (hiveTipToastText != null)
            {
                string prefix = showAllianceTag ? BioBuzzLocalization.T(isRed ? "ref_side_red" : "ref_side_blue") + " " : string.Empty;
                hiveTipToastText.text = $"+20   {prefix}HIVE TIP #{tipCount}!";
            }
            hiveTipToast.EnableInClassList("tip-toast--red", showAllianceTag && isRed);
            hiveTipToast.EnableInClassList("tip-toast--blue", showAllianceTag && !isRed);
            hiveTipToast.RemoveFromClassList("hidden");
            toastHideTime = Time.time + 2.2f;
            if (isRed)
            {
                scorePulseEndTime = Time.time + 0.40f;
                redScoreValue?.AddToClassList("sb-big-score--pulse");
            }
            else
            {
                blueScorePulseEndTime = Time.time + 0.40f;
                blueScoreValue?.AddToClassList("sb-big-score--pulse");
            }
        }

        private void HandleLanStateChanged()
        {
            if (lanManager == null) return;
            if (lanManager.IsInLanMatch && activeOverlay == OverlayMode.LanLobby)
            {
                activeOverlay = OverlayMode.None;
            }
            else if (lanManager.CurrentState == BioBuzzLanManager.LanState.ClientLobby &&
                     matchManager != null && matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.MainMenu &&
                     activeOverlay == OverlayMode.None)
            {
                activeOverlay = OverlayMode.LanLobby;
            }
            RefreshAllUI();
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
            SetVisible(lanLobbyOverlay, activeOverlay == OverlayMode.LanLobby);
            SetVisible(langSplashOverlay, activeOverlay == OverlayMode.LanguageSplash);
            SetVisible(autoPlannerHost, activeOverlay == OverlayMode.AutoPlanner);

            // Main menu sub-navigation
            SetVisible(mainRootMenu, !inPlaySubmenu);
            SetVisible(mainPlaySubmenu, inPlaySubmenu);

            // In-game docked panels
            bool showPause = phase == BioBuzzMatchManager.MatchPhase.Paused || (matchManager.IsLanMode && matchManager.IsLanPauseMenuOpen);
            SetVisible(pausePanel, showPause);
            SetVisible(summaryPanel, phase == BioBuzzMatchManager.MatchPhase.Finished);
            SetVisible(countdownBadge, phase == BioBuzzMatchManager.MatchPhase.Countdown);

            if (showPause)
            {
                bool isLan = matchManager.IsLanMode;
                bool isHost = lanManager != null && lanManager.IsHosting;
                SetVisible(btnPauseRestart, !isLan || isHost);
                SetVisible(btnPauseScores, !isLan);
                SetVisible(btnPauseSetup, !isLan);
                if (btnPauseRestart != null) btnPauseRestart.text = BioBuzzLocalization.T(isLan ? "pause_restart_pk" : "pause_restart");
                if (btnPauseSetup != null) btnPauseSetup.text = BioBuzzLocalization.T(matchManager.IsAutoMode ? "pause_edit_auto" : "pause_setup");
                if (btnPauseMainMenu != null) btnPauseMainMenu.text = BioBuzzLocalization.T(isLan ? "pause_disconnect" : "pause_main_menu");
            }

            if (fpsLabel != null) SetVisible(fpsLabel, matchManager.ShowFps);

            RefreshGamepadBadge();
            RefreshMatchSetup();
            RefreshLiveScoreboard();
            RefreshSummaryPanel();
            RefreshSettingsOverlay();
            RefreshScoresOverlay();
            RefreshLanLobbyOverlay();
            RebuildNavigationForCurrentContext();
        }

        private void RefreshGamepadBadge()
        {
            if (gamepadStatusPill == null || gamepadStatusText == null) return;
            bool hasPad = Gamepad.all.Count > 0;
            gamepadStatusPill.EnableInClassList("gamepad-pill--connected", hasPad);
            gamepadStatusText.text = hasPad
                ? BioBuzzLocalization.F("gp_connected", Gamepad.all[0].displayName)
                : BioBuzzLocalization.T("gp_ready");
        }

        private void RefreshMatchSetup()
        {
            if (matchManager == null) return;

            var selVar = matchManager.SelectedRobotVariant;
            btnRobotGen1?.EnableInClassList("robot-tile--selected", selVar == VespaRobotVariant.VespaGen1);
            btnRobotGen2?.EnableInClassList("robot-tile--selected", selVar == VespaRobotVariant.VespaGen2Tornado);
            btnRobotRi3D?.EnableInClassList("robot-tile--selected", selVar == VespaRobotVariant.VespaRi3D);
            if (robotSpecTitle != null)
            {
                string key = selVar == VespaRobotVariant.VespaGen2Tornado ? "robot_gen2_spec_title"
                           : selVar == VespaRobotVariant.VespaRi3D ? "robot_ri3d_spec_title"
                           : "robot_spec_title";
                robotSpecTitle.text = BioBuzzLocalization.T(key);
            }
            if (robotSpecDesc != null)
            {
                string key = selVar == VespaRobotVariant.VespaGen2Tornado ? "robot_gen2_spec_desc"
                           : selVar == VespaRobotVariant.VespaRi3D ? "robot_ri3d_spec_desc"
                           : "robot_spec_desc";
                robotSpecDesc.text = BioBuzzLocalization.T(key);
            }
            if (setupTip1Body != null)
            {
                string key = selVar == VespaRobotVariant.VespaGen2Tornado ? "tip1_body_gen2"
                           : selVar == VespaRobotVariant.VespaRi3D ? "tip1_body_ri3d"
                           : "tip1_body";
                setupTip1Body.text = BioBuzzLocalization.T(key);
            }
            if (setupTip2Head != null)
            {
                string key = selVar == VespaRobotVariant.VespaGen2Tornado ? "tip2_head_gen2"
                           : selVar == VespaRobotVariant.VespaRi3D ? "tip2_head_ri3d"
                           : "tip2_head";
                setupTip2Head.text = BioBuzzLocalization.T(key);
            }
            if (setupTip2Body != null)
            {
                string key = selVar == VespaRobotVariant.VespaGen2Tornado ? "tip2_body_gen2"
                           : selVar == VespaRobotVariant.VespaRi3D ? "tip2_body_ri3d"
                           : "tip2_body";
                setupTip2Body.text = BioBuzzLocalization.T(key);
            }
            if (setupTip3Body != null)
            {
                setupTip3Body.text = BioBuzzLocalization.T(selVar == VespaRobotVariant.VespaRi3D ? "tip3_body_ri3d" : "tip3_body");
            }

            bool isTimed = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.TimedChallenge;
            if (btnSetupModeCycle != null)
            {
                btnSetupModeCycle.text = BioBuzzLocalization.T(isTimed ? "mode_timed" : "mode_free");
            }

            if (btnSetupCamCycle != null)
            {
                btnSetupCamCycle.text = GetCameraDisplayName(matchManager.PreferredCameraPreset);
            }

            if (btnSetupDriveCycle != null && matchManager.LocalRobotDrive != null)
            {
                btnSetupDriveCycle.text = BioBuzzLocalization.T(matchManager.LocalRobotDrive.IsFieldCentric ? "drive_field" : "drive_robot");
            }

            if (btnSetupAimToggle != null && matchManager.LocalRobotShooter != null)
            {
                btnSetupAimToggle.EnableInClassList("mosim-toggle-track--on", matchManager.LocalRobotShooter.IsAutoAimEnabled);
            }

            if (matchManager.CameraRig != null)
            {
                float fov = matchManager.CameraRig.DriverStationFov;
                sliderSetupFov?.SetValueWithoutNotify(fov);
                if (valSetupFov != null) valSetupFov.text = Mathf.RoundToInt(fov).ToString();
            }

            if (setupModeRuleTitle != null)
            {
                setupModeRuleTitle.text = BioBuzzLocalization.T(isTimed ? "rule_timed_title" : "rule_free_title");
            }

            if (setupModeRuleDesc != null)
            {
                setupModeRuleDesc.text = BioBuzzLocalization.T(isTimed ? "rule_timed_desc" : "rule_free_desc");
            }

            if (setupBestScoreLabel != null)
            {
                setupBestScoreLabel.text = BioBuzzLocalization.F("pts_fmt", matchManager.BestTimedScore);
            }
        }

        private void RefreshLiveScoreboard()
        {
            if (matchManager == null) return;

            bool isLan = matchManager.IsLanMode;
            bool isTimed = matchManager.IsTimedMode;
            bool isAutoSandbox = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.AutoSandbox;
            bool isFull230 = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.FullMatch230;
            bool inAutoPhase = matchManager.IsInAutoPeriod || matchManager.IsInAutoTransition ||
                               (matchManager.IsAutoMode && matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Countdown);

            if (btnAutoSpeed != null)
            {
                bool showSpeed = isAutoSandbox && matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Playing && matchManager.IsInAutoPeriod;
                SetVisible(btnAutoSpeed, showSpeed);
                if (showSpeed)
                {
                    SetTextIfChanged(btnAutoSpeed, BioBuzzLocalization.F("auto_speed_btn", matchManager.AutoPlaybackSpeed));
                }
            }

            if (scoreboardTitle != null)
            {
                string nextTitle;
                if (isLan)
                {
                    string modeLabel = BioBuzzLocalization.T(isTimed ? "lan_mode_short_pk" : "lan_mode_short_free");
                    nextTitle = BioBuzzLocalization.F(matchManager.LocalPlayerIsBlue ? "sb_lan_blue" : "sb_lan_red", modeLabel);
                }
                else if (isAutoSandbox)
                {
                    nextTitle = BioBuzzLocalization.T("sb_title_auto_sandbox");
                }
                else if (isFull230)
                {
                    nextTitle = BioBuzzLocalization.T(inAutoPhase ? "sb_title_full_auto" : "sb_title_full_teleop");
                }
                else
                {
                    nextTitle = BioBuzzLocalization.T(isTimed ? "sb_title_timed" : "sb_title_free");
                }
                SetTextIfChanged(scoreboardTitle, nextTitle);
            }

            if (scoreboardVersionRight != null)
            {
                string nextVer;
                if (isLan && lanManager != null)
                {
                    nextVer = lanManager.IsClient
                        ? $"PING {lanManager.PingMs} ms"
                        : "HOST · 50Hz";
                }
                else
                {
                    nextVer = defaultVersionRightText;
                }
                SetTextIfChanged(scoreboardVersionRight, nextVer);
            }

            // Scores (official BIOBUZZ live score starts cleanly at 0; Hive Tip & Opponent Major Fouls award +20)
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

            int blueLive = matchManager.BlueLiveScore;
            if (blueScoreValue != null)
            {
                if (blueLive != lastDisplayedBlueScore)
                {
                    blueScoreValue.text = blueLive.ToString();
                    if (lastDisplayedBlueScore >= 0 && blueLive > lastDisplayedBlueScore)
                    {
                        blueScorePulseEndTime = Time.time + 0.45f;
                        blueScoreValue.AddToClassList("sb-big-score--pulse");
                    }
                    lastDisplayedBlueScore = blueLive;
                }
                if (Time.time > blueScorePulseEndTime)
                {
                    blueScoreValue.RemoveFromClassList("sb-big-score--pulse");
                }
            }
            if (hudTipCount != null) SetTextIfChanged(hudTipCount, matchManager.LocalHiveTipCount.ToString());

            // Scoreboard top-strip official G407 foul / Yellow Card / Red Card badges (Red + Blue)
            UpdateCardBadge(refereeCardBadge, isRedBadge: true, isLan, matchManager.HasRedCard, matchManager.YellowCardCount, matchManager.MajorFoulCount, matchManager.OpponentPenaltyPoints);
            UpdateCardBadge(blueRefereeCardBadge, isRedBadge: false, isLan, matchManager.BlueHasRedCard, matchManager.BlueYellowCardCount, matchManager.BlueMajorFoulCount, matchManager.RedPenaltyBonusPoints);

            // Clock & progress stripe
            if (clockText != null)
            {
                float sec = matchManager.IsInAutoTransition
                    ? matchManager.AutoTransitionRemaining
                    : (isTimed ? matchManager.RemainingSeconds : matchManager.ElapsedSeconds);
                SetTextIfChanged(clockText, FormatClock(sec, countDown: isTimed));
                bool urgent = isTimed && matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Playing &&
                              (inAutoPhase ? sec <= 5f : sec <= 30f);
                clockText.EnableInClassList("sb-clock-text--urgent", urgent);
            }

            if (clockProgressFill != null)
            {
                float denom = matchManager.IsInAutoTransition
                    ? 2.5f
                    : (inAutoPhase ? BioBuzzAutoPlanner.AutoDurationSeconds : Mathf.Max(1f, matchManager.TeleOpDuration));
                float curRem = matchManager.IsInAutoTransition ? matchManager.AutoTransitionRemaining : matchManager.RemainingSeconds;
                float pct = isTimed ? Mathf.Clamp01(curRem / denom) * 100f : 100f;
                clockProgressFill.style.width = Length.Percent(pct);
                clockProgressFill.EnableInClassList("sb-progress-fill--practice", !isTimed);
                clockProgressFill.EnableInClassList("sb-progress-fill--amber", isTimed && !inAutoPhase && matchManager.RemainingSeconds <= 60f && matchManager.RemainingSeconds > 30f);
                clockProgressFill.EnableInClassList("sb-progress-fill--endgame", isTimed && (inAutoPhase ? curRem <= 5f : matchManager.RemainingSeconds <= 30f));
            }

            // Bottom mini sub-tab directly under clock
            if (subtabStageText != null)
            {
                switch (matchManager.CurrentTeleOpStage)
                {
                    case BioBuzzMatchManager.TeleOpStage.Practice:
                        subtabStageText.text = "FREE ∞";
                        break;
                    case BioBuzzMatchManager.TeleOpStage.Autonomous:
                        subtabStageText.text = "AUTO";
                        break;
                    case BioBuzzMatchManager.TeleOpStage.AutoTransition:
                        subtabStageText.text = "NEXT";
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
                string nextEom;
                if (inAutoPhase || isAutoSandbox)
                {
                    nextEom = matchManager.AutoCollisionCount > 0
                        ? BioBuzzLocalization.F("sb_auto_eom_hit", matchManager.AutoCollisionCount)
                        : BioBuzzLocalization.F("sb_auto_eom_ok", matchManager.AutoLeavePoints);
                }
                else if (isLan)
                {
                    nextEom = BioBuzzLocalization.F("sb_eom_lan", matchManager.EndOfMatchBonus, matchManager.BlueEndOfMatchBonus);
                }
                else
                {
                    nextEom = BioBuzzLocalization.F("sb_eom_solo", matchManager.EndOfMatchBonus);
                }
                SetTextIfChanged(subtabEomText, nextEom);
            }

            // Local player's VESPA compact integrated indicators (Host sees Red, Client sees Blue)
            var shooter = matchManager.LocalRobotShooter;
            var drive = matchManager.LocalRobotDrive;

            if (scoreboardRobotBrand != null && shooter != null)
            {
                string brand = shooter.RobotVariant == VespaRobotVariant.VespaGen2Tornado ? "TORNADO"
                             : shooter.RobotVariant == VespaRobotVariant.VespaRi3D ? "Ri3D"
                             : "VESPA";
                SetTextIfChanged(scoreboardRobotBrand, brand);
            }

            if (shooter != null)
            {
                int totalCtrl = shooter.TotalControlledCount;
                int legal = shooter.LegalPollenLimit;
                bool overloaded = totalCtrl > legal;
                bool fullLocked = shooter.IsConfirmedBallsFull && !overloaded;

                if (hudHopperCount != null)
                {
                    string nextHopper = overloaded
                        ? (totalCtrl >= legal + 2 ? $"{totalCtrl}/{legal} !!" : $"{totalCtrl}/{legal} !")
                        : $"{totalCtrl}/{legal}";
                    SetTextIfChanged(hudHopperCount, nextHopper);
                }

                for (int i = 0; i < 4; i++)
                {
                    hopperDots[i]?.EnableInClassList("sb-dot--filled", i < totalCtrl && !fullLocked);
                    hopperDots[i]?.EnableInClassList("sb-dot--full-locked", i < totalCtrl && fullLocked);
                }
                SetVisible(hopperDots[4], totalCtrl >= 5);
                SetVisible(hopperDots[5], totalCtrl >= 6);

                if (hopperInsetBox != null)
                {
                    bool flashOn = overloaded && Mathf.Sin(Time.unscaledTime * 12f) > 0f;
                    hopperInsetBox.EnableInClassList("sb-inset-box--full-locked", fullLocked);
                    hopperInsetBox.EnableInClassList("sb-inset-box--overload", overloaded && !flashOn);
                    hopperInsetBox.EnableInClassList("sb-inset-box--overload-flash", flashOn);
                }

                if (hudRpmValue != null)
                {
                    int rpmInt = Mathf.RoundToInt(shooter.TargetShooterRpm);
                    if (rpmInt != lastDisplayedRpm)
                    {
                        if (lastDisplayedRpm >= 0) rpmFlashEndTime = Time.unscaledTime + 0.32f;
                        lastDisplayedRpm = rpmInt;
                        hudRpmValue.text = rpmInt.ToString();
                    }
                    if (hudRpmBox != null)
                    {
                        hudRpmBox.EnableInClassList("sb-inset-box--rpm-flash", Time.unscaledTime < rpmFlashEndTime);
                    }
                }

                if (indAutoAim != null && indAutoAimText != null)
                {
                    if (shooter.IsFixedForwardShooter)
                    {
                        SetTextIfChanged(indAutoAimText, BioBuzzLocalization.T("ind_fixed_60"));
                        indAutoAim.RemoveFromClassList("sb-gold-badge--deadzone");
                        indAutoAim.EnableInClassList("sb-gold-badge--muted", !shooter.IsChassisAimedAtTarget);
                    }
                    else
                    {
                        bool autoOn = shooter.IsAutoAimEnabled;
                        bool inDeadZone = autoOn && shooter.IsTargetInTurretDeadZone;
                        if (inDeadZone)
                        {
                            SetTextIfChanged(indAutoAimText, BioBuzzLocalization.T("ind_deadzone"));
                            indAutoAim.AddToClassList("sb-gold-badge--deadzone");
                            indAutoAim.RemoveFromClassList("sb-gold-badge--muted");
                        }
                        else
                        {
                            string aimBase = BioBuzzLocalization.T(autoOn ? "ind_aim_on" : "ind_aim_off");
                            string aimLabel = shooter.HasAdjustableHood
                                ? $"{aimBase} {Mathf.RoundToInt(shooter.CurrentHoodElevationDeg)}°"
                                : aimBase;
                            SetTextIfChanged(indAutoAimText, aimLabel);
                            indAutoAim.RemoveFromClassList("sb-gold-badge--deadzone");
                            indAutoAim.EnableInClassList("sb-gold-badge--muted", !autoOn);
                        }
                    }
                }
            }

            if (indDriveScoop != null && indDriveScoopText != null)
            {
                bool nectarJam = shooter != null && shooter.IsNectarJammedInIntake;
                bool scoopOut = shooter != null && shooter.IsScoopDeployed;
                if (nectarJam)
                {
                    bool flash = Mathf.Sin(Time.unscaledTime * 14f) > 0f;
                    SetTextIfChanged(indDriveScoopText, BioBuzzLocalization.T("ind_nectar_jam"));
                    indDriveScoop.EnableInClassList("sb-gold-badge--jam", flash);
                    indDriveScoop.EnableInClassList("sb-gold-badge--alert", !flash);
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--muted");
                }
                else if (scoopOut)
                {
                    SetTextIfChanged(indDriveScoopText, BioBuzzLocalization.T("ind_scoop"));
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--jam");
                    indDriveScoop.AddToClassList("sb-gold-badge--alert");
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--muted");
                }
                else
                {
                    bool fc = drive == null || drive.IsFieldCentric;
                    SetTextIfChanged(indDriveScoopText, BioBuzzLocalization.T(fc ? "ind_field" : "ind_robot"));
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--jam");
                    indDriveScoop.RemoveFromClassList("sb-gold-badge--alert");
                    indDriveScoop.EnableInClassList("sb-gold-badge--muted", !fc);
                }
            }

            // Countdown & Hive Tip toast
            if (matchManager.CurrentPhase == BioBuzzMatchManager.MatchPhase.Countdown)
            {
                if (countdownSubLabel != null)
                {
                    SetTextIfChanged(countdownSubLabel, BioBuzzLocalization.T(matchManager.IsAutoMode ? "auto_countdown_sub" : "countdown_sub"));
                }
                if (countdownNumLabel != null)
                {
                    int secLeft = Mathf.CeilToInt(Mathf.Max(0.01f, matchManager.CountdownRemaining));
                    countdownNumLabel.text = secLeft.ToString();
                }
            }

            if (hiveTipToast != null && !hiveTipToast.ClassListContains("hidden") && Time.time >= toastHideTime)
            {
                hiveTipToast.AddToClassList("hidden");
            }
        }

        private static void UpdateCardBadge(Label badge, bool isRedBadge, bool isLan, bool hasRed, int yellowCards, int fouls, int penaltyGiven)
        {
            if (badge == null) return;
            bool show = (isRedBadge || isLan) && (hasRed || yellowCards > 0 || fouls > 0);
            SetVisible(badge, show);
            if (!show) return;

            string side = isLan ? BioBuzzLocalization.T(isRedBadge ? "side_short_red" : "side_short_blue") : string.Empty;
            string opp = BioBuzzLocalization.T(isRedBadge ? "opp_short_blue" : "opp_short_red");
            if (hasRed) badge.text = BioBuzzLocalization.F("badge_red_dq", side, opp, penaltyGiven);
            else if (yellowCards > 0) badge.text = BioBuzzLocalization.F("badge_yellow", side, opp, penaltyGiven);
            else badge.text = BioBuzzLocalization.F("badge_foul", side, opp, penaltyGiven);

            badge.EnableInClassList("sb-card-badge--red", hasRed);
            badge.EnableInClassList("sb-card-badge--yellow", !hasRed && yellowCards > 0);
            badge.EnableInClassList("sb-card-badge--foul", !hasRed && yellowCards == 0);
        }

        private void RefreshLanLobbyOverlay()
        {
            if (lanManager == null || activeOverlay != OverlayMode.LanLobby) return;

            bool hosting = lanManager.IsHosting;
            bool client = lanManager.IsClient;
            bool inRoom = lanManager.IsInRoom;

            SetVisible(lanBrowseView, !inRoom);
            SetVisible(lanRoomView, inRoom);

            string modeText = BioBuzzLocalization.T(lanManager.HostTimedPk ? "lan_mode_pk" : "lan_mode_free");
            var curSelVar = matchManager != null ? matchManager.SelectedRobotVariant : VespaRobotVariant.VespaGen1;
            string robotText = BioBuzzLocalization.T(
                curSelVar == VespaRobotVariant.VespaGen2Tornado ? "robot_short_gen2"
                : curSelVar == VespaRobotVariant.VespaRi3D ? "robot_short_ri3d"
                : "robot_short_gen1");
            if (lanLocalIpValue != null)
            {
                lanLocalIpValue.text = $"{lanManager.LocalIpDisplay}:{BioBuzzLanManager.DefaultGamePort}";
            }
            if (btnLanModeToggle != null) btnLanModeToggle.text = modeText;
            if (btnLanRoomModeToggle != null) btnLanRoomModeToggle.text = modeText;
            if (btnLanBrowseRobotToggle != null) btnLanBrowseRobotToggle.text = robotText;
            if (btnLanRoomRobotToggle != null) btnLanRoomRobotToggle.text = robotText;

            if (inRoom)
            {
                if (lanRedCountPill != null) lanRedCountPill.text = $"{lanManager.RedOccupiedCount} / 2";
                if (lanBlueCountPill != null) lanBlueCountPill.text = $"{lanManager.BlueOccupiedCount} / 2";

                for (int s = 0; s < BioBuzzLanManager.MaxSlots; s++)
                {
                    var info = lanManager.GetSlotInfo(s);
                    bool isMine = s == lanManager.LocalSlotIndex;
                    Button slotBtn = btnLanSlots[s];
                    Label playerLbl = lanSlotPlayers[s];
                    Label badgeLbl = lanSlotBadges[s];

                    if (slotBtn != null)
                    {
                        slotBtn.EnableInClassList("lan-slot-btn--mine", isMine);
                        slotBtn.EnableInClassList("lan-slot-btn--occupied", info.Occupied && !isMine);
                        slotBtn.EnableInClassList("lan-slot-btn--empty", !info.Occupied);
                    }

                    if (playerLbl != null)
                    {
                        string varTag = info.Variant == VespaRobotVariant.VespaGen2Tornado ? "TORNADO"
                                      : info.Variant == VespaRobotVariant.VespaRi3D ? "Ri3D"
                                      : "Gen-1";
                        playerLbl.text = info.Occupied
                            ? $"{info.PlayerName}  [{varTag}]"
                            : BioBuzzLocalization.T("lan_slot_join_empty");
                        playerLbl.EnableInClassList("lan-slot-player--empty", !info.Occupied);
                    }

                    if (badgeLbl != null)
                    {
                        string badgeText;
                        if (isMine && info.IsHost)
                        {
                            badgeText = $"{BioBuzzLocalization.T("lan_slot_tag_you")} · {BioBuzzLocalization.T("lan_slot_tag_host")}";
                        }
                        else if (isMine)
                        {
                            badgeText = BioBuzzLocalization.T("lan_slot_tag_you");
                        }
                        else if (info.IsHost)
                        {
                            badgeText = BioBuzzLocalization.T("lan_slot_tag_host");
                        }
                        else if (info.Occupied)
                        {
                            badgeText = "READY";
                        }
                        else
                        {
                            badgeText = BioBuzzLocalization.T("lan_room_join");
                        }

                        badgeLbl.text = badgeText;
                        badgeLbl.EnableInClassList("lan-slot-badge--mine", isMine);
                        badgeLbl.EnableInClassList("lan-slot-badge--join", !info.Occupied);
                    }
                }

                SetVisible(lanRoomHostModeRow, hosting);
                SetVisible(btnLanStartMatch, hosting);
                SetVisible(btnLanHostClose, hosting);
                SetVisible(btnLanDisconnect, client);

                if (btnLanStartMatch != null && hosting)
                {
                    bool canStart = lanManager.CanHostStartMatch;
                    btnLanStartMatch.SetEnabled(canStart);
                    btnLanStartMatch.EnableInClassList("lan-action-btn--disabled", !canStart);
                    btnLanStartMatch.text = canStart
                        ? $"{BioBuzzLocalization.T("lan_start_pk")}  ({lanManager.RedOccupiedCount}v{lanManager.BlueOccupiedCount})"
                        : BioBuzzLocalization.T("lan_start_need_both");
                }

                if (lanRoomInfoNote != null)
                {
                    string hint = BioBuzzLocalization.T("lan_room_slots_hint");
                    lanRoomInfoNote.text = hosting
                        ? $"IP: {lanManager.LocalIpDisplay}:{lanManager.ActiveGamePort}  ·  {lanManager.OccupiedPlayerCount}/{BioBuzzLanManager.MaxSlots}\n{hint}"
                        : $"{lanManager.ConnectedPeerLabel}  ·  {lanManager.OccupiedPlayerCount}/{BioBuzzLanManager.MaxSlots}\n{hint}";
                }
            }
            else
            {
                bool connecting = lanManager.CurrentState == BioBuzzLanManager.LanState.Connecting;
                SetVisible(btnLanRefresh, !connecting);
                SetVisible(lanDirectConnectSection, !connecting);
                SetVisible(btnLanJoinIp, !connecting);
                if (inputLanIp != null) inputLanIp.SetEnabled(!connecting);

                lanRoomButtons.Clear();
                if (lanRoomsList != null)
                {
                    lanRoomsList.Clear();
                    var rooms = lanManager.DiscoveredRooms;
                    bool hasRooms = !connecting && rooms != null && rooms.Count > 0;
                    SetVisible(lanRoomsEmpty, !hasRooms && !connecting);
                    SetVisible(lanRoomsList, hasRooms);

                    if (hasRooms)
                    {
                        for (int i = 0; i < rooms.Count; i++)
                        {
                            var room = rooms[i];
                            int maxP = Mathf.Max(2, room.MaxPlayers);
                            bool isFull = room.InMatch || room.PlayerCount >= maxP;
                            var row = new VisualElement();
                            row.AddToClassList("lan-room-entry");
                            if (isFull) row.AddToClassList("lan-room-entry--full");

                            var textCol = new VisualElement();
                            textCol.AddToClassList("lan-room-text-col");

                            string modeTag = BioBuzzLocalization.T(room.TimedPk ? "lan_mode_short_pk" : "lan_mode_short_free");
                            var info = new Label($"{room.HostName}  ·  {modeTag}");
                            info.AddToClassList("lan-room-info");

                            string pingStr = room.PingMs >= 0 ? $"{room.PingMs} ms" : BioBuzzLocalization.T("lan_room_lan");
                            string statusStr = BioBuzzLocalization.F(isFull ? "lan_room_inmatch_fmt" : "lan_room_waiting_fmt", room.PlayerCount, maxP);
                            var sub = new Label($"{statusStr}  ·  {room.HostIp}  ·  {pingStr}");
                            sub.AddToClassList("lan-room-sub");

                            textCol.Add(info);
                            textCol.Add(sub);

                            var joinBtn = new Button(() =>
                            {
                                matchManager?.PlayUiClick();
                                inputLanIp?.SetValueWithoutNotify(room.HostIp);
                                lanManager.StartClient(room.HostIp, room.GamePort);
                                RefreshLanLobbyOverlay();
                            })
                            {
                                text = BioBuzzLocalization.T(isFull ? "lan_room_full" : "lan_room_join")
                            };
                            joinBtn.AddToClassList("mosim-mini-blue-btn");
                            joinBtn.SetEnabled(!isFull);
                            BindSingleHoverNavSync(joinBtn);

                            row.Add(textCol);
                            row.Add(joinBtn);
                            lanRoomsList.Add(row);
                            lanRoomButtons.Add((joinBtn, room.HostIp, room.GamePort));
                        }
                    }
                }
            }

            RefreshLanLobbyLiveStatus();
            RebuildNavigationForCurrentContext();
        }

        private void RefreshLanLobbyLiveStatus()
        {
            if (lanManager == null) return;
            if (lanStatusText != null) lanStatusText.text = lanManager.StatusMessage;
            if (lanStatusBanner != null) lanStatusBanner.EnableInClassList("lan-status-banner--connected", lanManager.IsConnected);
            if (lanPingBadge != null)
            {
                lanPingBadge.text = lanManager.IsClient && lanManager.IsConnected
                    ? $"PING {lanManager.PingMs} ms"
                    : (lanManager.IsHosting ? $"HOST :{lanManager.ActiveGamePort}" : $"UDP {BioBuzzLanManager.DefaultGamePort}");
            }
            if (lanScanStatusLabel != null)
            {
                if (lanManager.IsHosting)
                {
                    lanScanStatusLabel.text = BioBuzzLocalization.T("lan_scan_hosting");
                }
                else if (lanManager.IsClient)
                {
                    lanScanStatusLabel.text = lanManager.IsConnected
                        ? BioBuzzLocalization.F("lan_scan_joined", lanManager.ConnectedPeerLabel)
                        : BioBuzzLocalization.T("lan_scan_connecting");
                }
                else
                {
                    int cnt = lanManager.DiscoveredRooms.Count;
                    int dots = ((int)(Time.unscaledTime * 2.5f)) % 3 + 1;
                    string dotStr = new string('.', dots);
                    lanScanStatusLabel.text = cnt > 0
                        ? BioBuzzLocalization.F("lan_scan_found", cnt, dotStr)
                        : BioBuzzLocalization.F("lan_scan_searching", dotStr);
                }
            }
        }

        private void RefreshSummaryPanel()
        {
            if (matchManager == null) return;

            if (matchManager.IsLanMode)
            {
                string titleText;
                string heroText;
                string subText;
                switch (matchManager.Outcome)
                {
                    case BioBuzzMatchManager.MatchOutcome.RedWinByBlueDQ:
                        titleText = BioBuzzLocalization.T("pk_red_dq_win_title");
                        heroText = BioBuzzLocalization.T("pk_red_dq_win_hero");
                        subText = BioBuzzLocalization.F("pk_red_dq_win_sub", matchManager.TotalScore);
                        break;
                    case BioBuzzMatchManager.MatchOutcome.BlueWinByRedDQ:
                        titleText = BioBuzzLocalization.T("pk_blue_dq_win_title");
                        heroText = BioBuzzLocalization.T("pk_blue_dq_win_hero");
                        subText = BioBuzzLocalization.F("pk_blue_dq_win_sub", matchManager.BlueTotalScore);
                        break;
                    case BioBuzzMatchManager.MatchOutcome.RedWinByScore:
                        titleText = BioBuzzLocalization.T("pk_red_win_title");
                        heroText = $"{matchManager.TotalScore} : {matchManager.BlueTotalScore}";
                        subText = BioBuzzLocalization.T("pk_score_sub");
                        break;
                    case BioBuzzMatchManager.MatchOutcome.BlueWinByScore:
                        titleText = BioBuzzLocalization.T("pk_blue_win_title");
                        heroText = $"{matchManager.TotalScore} : {matchManager.BlueTotalScore}";
                        subText = BioBuzzLocalization.T("pk_score_sub");
                        break;
                    default:
                        titleText = BioBuzzLocalization.T("pk_draw_title");
                        heroText = $"{matchManager.TotalScore} : {matchManager.BlueTotalScore}";
                        subText = BioBuzzLocalization.T("pk_draw_sub");
                        break;
                }

                if (summaryTitle != null) summaryTitle.text = titleText;
                if (summaryCaption != null) summaryCaption.text = BioBuzzLocalization.T("sum_pk_caption");
                if (summaryTotalScore != null) summaryTotalScore.text = heroText;
                if (summaryBestScore != null) summaryBestScore.text = subText;
                if (summaryNewBest != null) SetVisible(summaryNewBest, false);

                if (summaryHiveRow != null) summaryHiveRow.text = BioBuzzLocalization.F("pk_row_hive", matchManager.HiveTipCount, matchManager.HiveTipPoints, matchManager.BlueHiveTipCount, matchManager.BlueHiveTipPoints);
                if (summaryCellRow != null) summaryCellRow.text = BioBuzzLocalization.F("pk_row_ball", matchManager.RaisedCellBallCount, matchManager.RaisedCellPoints, matchManager.BlueRaisedCellBallCount, matchManager.BlueRaisedCellPoints);
                if (summaryGardenRow != null) summaryGardenRow.text = BioBuzzLocalization.F("pk_row_ball", matchManager.RedGardenBallCount, matchManager.RedGardenPoints, matchManager.BlueGardenBallCount, matchManager.BlueGardenPoints);
                if (summaryParkRow != null) summaryParkRow.text = BioBuzzLocalization.F("pk_row_park", $"+{matchManager.ParkPoints}", $"+{matchManager.BlueParkPoints}");
                if (summaryPenaltyRow != null)
                {
                    string redCardStr = BioBuzzLocalization.T(matchManager.HasRedCard ? "pk_card_red" : (matchManager.YellowCardCount > 0 ? "pk_card_yellow" : "pk_card_clean"));
                    string blueCardStr = BioBuzzLocalization.T(matchManager.BlueHasRedCard ? "pk_card_red" : (matchManager.BlueYellowCardCount > 0 ? "pk_card_yellow" : "pk_card_clean"));
                    summaryPenaltyRow.text = BioBuzzLocalization.F("pk_row_penalty", matchManager.MajorFoulCount, redCardStr, matchManager.OpponentPenaltyPoints, matchManager.BlueMajorFoulCount, blueCardStr, matchManager.RedPenaltyBonusPoints);
                }

                bool isHost = lanManager != null && lanManager.IsHosting;
                SetVisible(btnSummaryPlayAgain, isHost);
                SetVisible(btnSummarySetup, isHost);
                if (btnSummarySetup != null) btnSummarySetup.text = BioBuzzLocalization.T("sum_lobby");
                if (btnSummaryMainMenu != null) btnSummaryMainMenu.text = BioBuzzLocalization.T(isHost ? "sum_close_room" : "sum_leave_room");
                return;
            }

            bool isAutoSandboxMode = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.AutoSandbox;
            bool isFullMatch230Mode = matchManager.CurrentMode == BioBuzzMatchManager.GameMode.FullMatch230;
            bool isAutoAny = isAutoSandboxMode || isFullMatch230Mode;

            if (summaryTitle != null)
            {
                summaryTitle.text = BioBuzzLocalization.T(
                    isAutoSandboxMode ? "sum_auto_title"
                    : (isFullMatch230Mode ? "sum_full230_title" : "sum_solo_title"));
            }
            if (summaryCaption != null)
            {
                summaryCaption.text = BioBuzzLocalization.T(isAutoSandboxMode ? "sum_auto_caption" : "sum_solo_caption");
            }
            SetVisible(btnSummaryPlayAgain, true);
            SetVisible(btnSummarySetup, true);
            if (btnSummarySetup != null) btnSummarySetup.text = BioBuzzLocalization.T(isAutoAny ? "sum_edit_auto" : "sum_setup");
            if (btnSummaryMainMenu != null) btnSummaryMainMenu.text = BioBuzzLocalization.T("sum_menu");

            if (summaryTotalScore != null) summaryTotalScore.text = matchManager.HasRedCard ? "DQ" : matchManager.TotalScore.ToString();
            if (summaryBestScore != null)
            {
                summaryBestScore.text = isAutoAny
                    ? BioBuzzLocalization.F("sum_auto_leave_sub", matchManager.AutoLeaveRobotCount, matchManager.AutoLeavePoints, matchManager.AutoParkRobotCount, matchManager.AutoParkPoints)
                    : BioBuzzLocalization.F("sum_best_fmt", matchManager.BestTimedScore);
            }
            if (summaryNewBest != null) SetVisible(summaryNewBest, matchManager.IsNewBestScore);

            if (summaryHiveRow != null) summaryHiveRow.text = BioBuzzLocalization.F("sum_times_fmt", matchManager.HiveTipCount, matchManager.HiveTipPoints);
            if (summaryCellRow != null)
            {
                summaryCellRow.text = isAutoSandboxMode
                    ? BioBuzzLocalization.F("sum_auto_eom_deferred", matchManager.RaisedCellBallCount)
                    : BioBuzzLocalization.F("sum_balls_fmt", matchManager.RaisedCellBallCount, matchManager.RaisedCellPoints);
            }
            if (summaryGardenRow != null)
            {
                summaryGardenRow.text = isAutoSandboxMode
                    ? BioBuzzLocalization.F("sum_auto_eom_deferred", matchManager.RedGardenBallCount)
                    : BioBuzzLocalization.F("sum_balls_fmt", matchManager.RedGardenBallCount, matchManager.RedGardenPoints);
            }
            if (summaryParkRow != null)
            {
                if (isAutoSandboxMode)
                {
                    summaryParkRow.text = BioBuzzLocalization.F("sum_auto_park_row", matchManager.AutoParkRobotCount, matchManager.AutoParkPoints);
                }
                else if (isFullMatch230Mode)
                {
                    summaryParkRow.text = BioBuzzLocalization.F("sum_full_park_row", matchManager.AutoParkPoints, matchManager.ParkPoints);
                }
                else
                {
                    summaryParkRow.text = BioBuzzLocalization.T(matchManager.IsRobotParked ? "sum_parked" : "sum_not_parked");
                }
            }
            if (summaryPenaltyRow != null)
            {
                if (isAutoSandboxMode && !matchManager.HasRedCard && matchManager.MajorFoulCount == 0)
                {
                    summaryPenaltyRow.text = matchManager.AutoCollisionCount > 0
                        ? BioBuzzLocalization.F("sum_auto_col_hit", matchManager.AutoCollisionCount, Mathf.Max(0f, matchManager.AutoFirstCollisionTime))
                        : BioBuzzLocalization.T("sum_auto_col_clean");
                }
                else if (matchManager.HasRedCard)
                {
                    summaryPenaltyRow.text = BioBuzzLocalization.F("sum_foul_red", matchManager.MajorFoulCount, matchManager.OpponentPenaltyPoints);
                }
                else if (matchManager.YellowCardCount > 0)
                {
                    summaryPenaltyRow.text = BioBuzzLocalization.F("sum_foul_yellow", matchManager.MajorFoulCount, matchManager.OpponentPenaltyPoints);
                }
                else if (matchManager.MajorFoulCount > 0)
                {
                    summaryPenaltyRow.text = BioBuzzLocalization.F("sum_foul_only", matchManager.MajorFoulCount, matchManager.OpponentPenaltyPoints);
                }
                else
                {
                    summaryPenaltyRow.text = BioBuzzLocalization.T("sum_foul_clean");
                }
            }
        }

        private void RefreshSettingsOverlay()
        {
            if (matchManager == null) return;

            tabControls?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Controls);
            tabKeybinds?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Keybinds);
            tabDisplay?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Display);
            tabChangelog?.EnableInClassList("mosim-tab-btn--active", activeSettingsTab == SettingsTab.Changelog);

            SetVisible(paneControls, activeSettingsTab == SettingsTab.Controls);
            SetVisible(paneKeybinds, activeSettingsTab == SettingsTab.Keybinds);
            SetVisible(paneDisplay, activeSettingsTab == SettingsTab.Display);
            SetVisible(paneChangelog, activeSettingsTab == SettingsTab.Changelog);
            SetVisible(btnSettingsReset, activeSettingsTab != SettingsTab.Changelog);

            var localDrv = matchManager.LocalRobotDrive;
            if (localDrv != null)
            {
                if (btnSetDriveMode != null)
                {
                    btnSetDriveMode.text = BioBuzzLocalization.T(localDrv.IsFieldCentric ? "drive_field" : "drive_robot");
                }
                float slowPct = localDrv.SlowModeMultiplier * 100f;
                sliderSlowSpeed?.SetValueWithoutNotify(slowPct);
                if (valSlowSpeed != null) valSlowSpeed.text = $"{Mathf.RoundToInt(slowPct)}%";

                float dzPct = localDrv.StickDeadzone * 100f;
                sliderDeadzone?.SetValueWithoutNotify(dzPct);
                if (valDeadzone != null) valDeadzone.text = localDrv.StickDeadzone.ToString("0.00");
            }

            var localSht = matchManager.LocalRobotShooter;
            if (localSht != null && btnSetAutoAim != null)
            {
                btnSetAutoAim.EnableInClassList("mosim-toggle-track--on", localSht.IsAutoAimEnabled);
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

            if (sliderVolume != null)
            {
                float volPct = Mathf.Round(matchManager.MasterVolume * 100f);
                sliderVolume.SetValueWithoutNotify(volPct);
                if (valVolume != null) valVolume.text = $"{Mathf.RoundToInt(volPct)}%";
            }

            RefreshDisplayDropdownButtonTexts();

            if (settingsGamepadHint != null)
            {
                if (activeSettingsTab == SettingsTab.Keybinds)
                {
                    settingsGamepadHint.text = BioBuzzLocalization.T("set_gp_hint_kb");
                }
                else if (activeSettingsTab == SettingsTab.Changelog)
                {
                    settingsGamepadHint.text = BioBuzzLocalization.T("set_gp_hint_cl");
                }
                else
                {
                    settingsGamepadHint.text = BioBuzzLocalization.T("set_gp_hint_std");
                }
            }

            RefreshKeybindButtons();
        }

        private void StartKeybindListening(BioBuzzKeybinds.ActionId action, RebindDevice device)
        {
            matchManager?.PlayUiClick();
            listeningAction = action;
            listeningDevice = device;
            listeningStartFrame = Time.frameCount;
            BioBuzzKeybinds.IsListeningForRebind = true;
            RefreshKeybindButtons();
        }

        private void CancelKeybindListening()
        {
            listeningAction = null;
            listeningDevice = RebindDevice.None;
            listeningStartFrame = -1;
            BioBuzzKeybinds.IsListeningForRebind = false;
            RefreshKeybindButtons();
        }

        private bool HandleKeybindCapture()
        {
            if (!listeningAction.HasValue || listeningDevice == RebindDevice.None) return false;

            // Skip capture on the exact frame listening began so pressing Cross to start PS5 rebinding
            // does not immediately rebind the action to Cross!
            if (Time.frameCount <= listeningStartFrame) return true;

            Keyboard kb = Keyboard.current;

            if (listeningDevice == RebindDevice.Gamepad)
            {
                // Options or Esc cancels PS5 listening (so Circle & Square remain freely bindable!)
                if ((kb != null && kb.escapeKey.wasPressedThisFrame) ||
                    AnyGamepadStartPressedThisFrame())
                {
                    CancelKeybindListening();
                    return true;
                }

                if (kb != null && (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame))
                {
                    BioBuzzKeybinds.SetGamepadBind(listeningAction.Value, BioBuzzKeybinds.GamepadBind.None);
                    matchManager?.PlayUiClick();
                    CancelKeybindListening();
                    return true;
                }

                if (BioBuzzKeybinds.TryCapturePressedGamepadBind(out BioBuzzKeybinds.GamepadBind captured))
                {
                    BioBuzzKeybinds.SetGamepadBind(listeningAction.Value, captured);
                    matchManager?.PlayUiClick();
                    CancelKeybindListening();
                    return true;
                }

                return true;
            }

            // Keyboard listening mode
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) ||
                AnyGamepadEastPressedThisFrame())
            {
                CancelKeybindListening();
                return true;
            }

            if ((kb != null && (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)) ||
                AnyGamepadWestPressedThisFrame())
            {
                BioBuzzKeybinds.SetKey(listeningAction.Value, Key.None);
                matchManager?.PlayUiClick();
                CancelKeybindListening();
                return true;
            }

            if (kb == null) return true;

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
            if (matchManager != null)
            {
                BioBuzzKeybinds.ActiveRobotVariant = matchManager.CurrentActiveLocalRobotVariant;
            }

            if (secKeybindsLabel != null)
            {
                string robotTag = BioBuzzKeybinds.ActiveRobotVariant == VespaRobotVariant.VespaGen2Tornado
                    ? "VESPA 2 TORNADO"
                    : (BioBuzzKeybinds.ActiveRobotVariant == VespaRobotVariant.VespaRi3D ? "Ri3D" : "VESPA Gen-1");
                secKeybindsLabel.text = $"{BioBuzzLocalization.T("sec_keybinds")} · {robotTag}";
            }

            foreach (var kv in rebindButtons)
            {
                BioBuzzKeybinds.ActionId act = kv.Key;
                Button btn = kv.Value;
                if (btn == null) continue;

                bool isListening = listeningDevice == RebindDevice.Keyboard && listeningAction.HasValue && listeningAction.Value == act;
                Key bound = BioBuzzKeybinds.GetKey(act);

                btn.EnableInClassList("rebind-btn--listening", isListening);
                btn.EnableInClassList("rebind-btn--empty", !isListening && bound == Key.None);
                btn.text = isListening ? BioBuzzLocalization.T("kb_press_key") : BioBuzzKeybinds.FormatKeyLabel(bound);
            }

            foreach (var kv in gpRebindButtons)
            {
                BioBuzzKeybinds.ActionId act = kv.Key;
                Button btn = kv.Value;
                if (btn == null) continue;

                bool isListening = listeningDevice == RebindDevice.Gamepad && listeningAction.HasValue && listeningAction.Value == act;
                BioBuzzKeybinds.GamepadBind bound = BioBuzzKeybinds.GetGamepadBind(act);

                btn.EnableInClassList("rebind-btn--listening", isListening);
                btn.EnableInClassList("rebind-btn--empty", !isListening && bound == BioBuzzKeybinds.GamepadBind.None);
                btn.text = isListening ? BioBuzzLocalization.T("kb_press_gp") : BioBuzzKeybinds.FormatGamepadLabel(bound);
            }

            if (keybindListenHint != null)
            {
                if (listeningDevice == RebindDevice.Gamepad)
                {
                    keybindListenHint.text = BioBuzzLocalization.T("kb_hint_gp");
                }
                else if (listeningDevice == RebindDevice.Keyboard)
                {
                    keybindListenHint.text = BioBuzzLocalization.T("kb_hint_kb");
                }
                else
                {
                    keybindListenHint.text = BioBuzzLocalization.T("kb_hint_idle");
                }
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

                var scoreLbl = new Label(BioBuzzLocalization.F("pts_fmt", r.FinalScore));
                scoreLbl.AddToClassList("score-entry-score");

                var detailLbl = new Label(BioBuzzLocalization.F("score_detail_fmt", r.HiveTips, r.HiveTips * 20, r.EndOfMatchBonus));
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
                case ArenaCameraRig.CameraPreset.Broadcast: return BioBuzzLocalization.T("cam_broadcast");
                case ArenaCameraRig.CameraPreset.RobotFollow: return BioBuzzLocalization.T("cam_follow");
                case ArenaCameraRig.CameraPreset.TopDown: return BioBuzzLocalization.T("cam_topdown");
                case ArenaCameraRig.CameraPreset.FreeOrbit: return BioBuzzLocalization.T("cam_free");
                case ArenaCameraRig.CameraPreset.RedDriverStation:
                default: return BioBuzzLocalization.T("cam_driver");
            }
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            el.EnableInClassList("hidden", !visible);
        }

        private static void SetTextIfChanged(TextElement lbl, string value)
        {
            if (lbl != null && !string.Equals(lbl.text, value, StringComparison.Ordinal))
            {
                lbl.text = value;
            }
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
