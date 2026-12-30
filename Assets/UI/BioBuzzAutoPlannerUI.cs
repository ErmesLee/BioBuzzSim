using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using BioBuzzSim.Game;
using BioBuzzSim.Robot;

namespace BioBuzzSim.UI
{
    /// <summary>
    /// Full-screen Team 19705 MoSim-styled 2D PedroPathing Bezier Autonomous Planner controller.
    /// Defaults to a clean blank route (Start poses only), supports direct keyboard numeric input
    /// alongside every slider plus exact X/Y inch coordinates, live 0..30s timeline scrubbing and
    /// collision checking, JSON / PedroPathing Java export, and 30s Auto Sandbox / 2:30 Full Match launch.
    /// </summary>
    public class BioBuzzAutoPlannerUI
    {
        private readonly BioBuzzMatchManager matchManager;
        private readonly Action onBackClicked;
        private readonly Action onLaunchSandbox;
        private readonly Action onLaunchFull230;

        private BioBuzzAutoPlanData plan;
        private AutoTimelineAnalysis analysis;
        private readonly List<float> arrivalTimes = new List<float>(16);

        private int activeRobotIndex; // 0 = Red 1, 1 = Red 2
        private int selectedWpIndex;
        private int currentPresetIndex; // 0 = Blank, 1 = Dual 8-Ball Tip, 2 = Flower + Sniper
        private float previewTimeSec;
        private bool isPreviewPlaying;
        private float toastClearTime;

        // UI Elements
        public VisualElement RootWindow { get; private set; }
        public Button BtnBack { get; private set; }
        public Button BtnPreset { get; private set; }
        public Button BtnCopyJson { get; private set; }
        public Button BtnPasteJson { get; private set; }
        public Button BtnExportJava { get; private set; }
        public Button BtnPlayPreview { get; private set; }
        public Button BtnTabRed1 { get; private set; }
        public Button BtnTabRed2 { get; private set; }
        public Button BtnLaunchSandbox { get; private set; }
        public Button BtnLaunchFull230 { get; private set; }

        private Label lblTitle;
        private Label lblSubtitle;
        private Label lblToast;
        private Label lblLegend;
        private BioBuzzAutoFieldCanvas fieldCanvas;

        private Slider sliderTimeline;
        private Label lblTimelineReadout;
        private Label lblRed1Eta;
        private Label lblRed2Eta;
        private Button btnCollisionPill;

        private VisualElement rowEnableRed2;
        private Label lblEnableRed2;
        private Button btnToggleRed2;
        private Label lblRobotVar;
        private Button btnCycleRobotVar;
        private Label lblStartDelay;
        private Slider sliderStartDelay;
        private TextField inputStartDelay;

        private Label lblOriginPreset;
        private Button btnCycleOriginPreset;
        private Label lblOriginOffset;
        private TextField inputOriginX;
        private TextField inputOriginY;
        private TextField inputOriginRot;
        private Button btnOriginFromWp;
        private Button btnOriginZeroStart;

        public static int LastTextFieldKeyHandledFrame { get; private set; } = -1;

        private VisualElement wpCard;
        private Label lblWpHeader;
        private Label lblWpEta;
        private Button btnWpAdd;
        private Button btnWpDel;
        private Button btnWpReset;

        private Label lblCoords;
        private TextField inputPosX;
        private TextField inputPosY;

        private Label lblHeading;
        private Slider sliderHeading;
        private TextField inputHeading;

        private VisualElement segmentSection;
        private Label lblCurveMode;
        private Button btnCycleCurveMode;
        private Label lblHeadingMode;
        private Button btnCycleHeadingMode;
        private Label lblSpeed;
        private Slider sliderSpeed;
        private TextField inputSpeed;
        private Label lblTransit;
        private Button chipIntake;
        private Button chipAutoAim;
        private Label lblMoveScoop;
        private Button chipMoveScoopKeep;
        private Button chipMoveScoopDown;
        private Button chipMoveScoopUp;

        private Label lblWait;
        private Slider sliderWait;
        private TextField inputWait;
        private Label lblFire;
        private Button btnToggleFire;
        private VisualElement rowFireDur;
        private Label lblFireDur;
        private Slider sliderFireDur;
        private TextField inputFireDur;
        private Label lblPointScoop;
        private Button chipPtScoopKeep;
        private Button chipPtScoopDown;
        private Button chipPtScoopUp;
        private Label lblPointActs;
        private Button chipOuttakePoint;

        private Label lblFooterHint;

        public BioBuzzAutoPlannerUI(
            VisualElement host,
            BioBuzzMatchManager manager,
            Action onBack,
            Action onRunSandbox,
            Action onRunFull230)
        {
            matchManager = manager;
            onBackClicked = onBack;
            onLaunchSandbox = onRunSandbox;
            onLaunchFull230 = onRunFull230;

            plan = (matchManager != null && matchManager.ActiveAutoPlan != null)
                ? matchManager.ActiveAutoPlan
                : BioBuzzAutoPlanner.LoadSavedOrDefault();

            BuildLayout(host);
            RecomputeAnalysisAndRefresh();
        }

        public void OnOpened()
        {
            if (matchManager != null && matchManager.ActiveAutoPlan != null)
            {
                plan = matchManager.ActiveAutoPlan;
            }
            isPreviewPlaying = false;
            previewTimeSec = 0f;
            var activeR = GetActiveRoutine();
            int wpCount = activeR?.waypoints?.Count ?? 0;
            if (wpCount > 1 && selectedWpIndex == 0)
            {
                selectedWpIndex = 1;
            }
            selectedWpIndex = Mathf.Clamp(selectedWpIndex, 0, Mathf.Max(0, wpCount - 1));
            RecomputeAnalysisAndRefresh();
        }

        public void OnClosed()
        {
            isPreviewPlaying = false;
            CommitPlanToManager(save: true);
        }

        public void UpdateTick(float unscaledDt)
        {
            if (toastClearTime > 0f && Time.unscaledTime >= toastClearTime)
            {
                toastClearTime = 0f;
                lblToast?.AddToClassList("hidden");
            }

            if (!isPreviewPlaying) return;

            previewTimeSec += unscaledDt * 2.5f;
            float maxPlay = Mathf.Clamp(Mathf.Max(analysis.Red1DurationSec, analysis.Red2DurationSec) + 1.0f, 5f, BioBuzzAutoPlanner.AutoDurationSeconds);
            if (previewTimeSec >= maxPlay)
            {
                previewTimeSec = 0f;
            }

            sliderTimeline?.SetValueWithoutNotify(previewTimeSec);
            if (lblTimelineReadout != null)
            {
                lblTimelineReadout.text = $"{previewTimeSec:F1}s / 30.0s";
            }
            fieldCanvas?.SetState(plan, analysis, activeRobotIndex, selectedWpIndex, previewTimeSec);
        }

        public void RefreshLocalization()
        {
            RecomputeAnalysisAndRefresh();
        }

        public void TriggerPresetCycle()
        {
            BioBuzzAutoPlanData prevPlan = plan;
            currentPresetIndex = (currentPresetIndex + 1) % 3;
            plan = BioBuzzAutoPlanner.CreatePreset(currentPresetIndex);
            BioBuzzAutoPlanner.CopyOrigin(prevPlan, plan);
            activeRobotIndex = 0;
            selectedWpIndex = Mathf.Min(1, Mathf.Max(0, plan.red1.waypoints.Count - 1));
            previewTimeSec = 0f;
            isPreviewPlaying = false;
            CommitPlanToManager(save: true);
            matchManager?.PlayUiClick();
            ShowToast(BioBuzzLocalization.F("auto_toast_preset", GetPresetShortName(currentPresetIndex)), isError: false);
            RecomputeAnalysisAndRefresh();
        }

        public void TogglePreviewPlayback()
        {
            matchManager?.PlayUiClick();
            isPreviewPlaying = !isPreviewPlaying;
            RefreshTimelineBar();
        }

        private AutoRobotRoutine GetActiveRoutine()
        {
            if (plan == null) plan = BioBuzzAutoPlanner.CreatePresetBlankStarter();
            return activeRobotIndex == 1 ? plan.red2 : plan.red1;
        }

        private AutoWaypoint GetSelectedWaypoint()
        {
            var r = GetActiveRoutine();
            if (r == null || !r.enabled || r.waypoints == null || r.waypoints.Count == 0) return null;
            selectedWpIndex = Mathf.Clamp(selectedWpIndex, 0, r.waypoints.Count - 1);
            return r.waypoints[selectedWpIndex];
        }

        private void CommitPlanToManager(bool save)
        {
            if (plan == null) return;
            if (matchManager != null) matchManager.SetActiveAutoPlan(plan, save);
            else if (save) BioBuzzAutoPlanner.SavePlan(plan);
        }

        private void ShowToast(string msg, bool isError)
        {
            if (lblToast == null) return;
            lblToast.text = msg;
            lblToast.RemoveFromClassList("hidden");
            lblToast.EnableInClassList("auto-toast--err", isError);
            toastClearTime = Time.unscaledTime + 3.4f;
        }

        // =====================================================================
        // LAYOUT CONSTRUCTION (Team 19705 MoSim Red-Black Aesthetic)
        // =====================================================================

        private void BuildLayout(VisualElement host)
        {
            host.Clear();

            RootWindow = new VisualElement { name = "AutoPlannerWindow" };
            RootWindow.AddToClassList("auto-window");
            host.Add(RootWindow);

            // 1. HEADER BAR
            var header = new VisualElement();
            header.AddToClassList("auto-header");
            RootWindow.Add(header);

            BtnBack = new Button(() =>
            {
                OnClosed();
                onBackClicked?.Invoke();
            }) { name = "BtnAutoBack" };
            BtnBack.AddToClassList("mosim-blue-btn");
            BtnBack.AddToClassList("auto-back-btn");
            var backIcon = new VisualElement();
            backIcon.AddToClassList("svg-icon");
            backIcon.AddToClassList("icon-arrow-left");
            var backLbl = new Label { name = "AutoBackLabel" };
            backLbl.AddToClassList("mosim-blue-btn-label");
            BtnBack.Add(backIcon);
            BtnBack.Add(backLbl);
            header.Add(BtnBack);

            var titleCol = new VisualElement();
            titleCol.AddToClassList("auto-title-col");
            lblTitle = new Label();
            lblTitle.AddToClassList("auto-title");
            lblSubtitle = new Label();
            lblSubtitle.AddToClassList("auto-subtitle");
            titleCol.Add(lblTitle);
            titleCol.Add(lblSubtitle);
            header.Add(titleCol);

            var toolActions = new VisualElement();
            toolActions.AddToClassList("auto-header-tools");

            BtnPreset = MakeToolButton("BtnAutoPreset", TriggerPresetCycle);
            BtnCopyJson = MakeToolButton("BtnAutoCopyJson", () =>
            {
                GUIUtility.systemCopyBuffer = BioBuzzAutoPlanner.SerializeJson(plan);
                matchManager?.PlayUiClick();
                ShowToast(BioBuzzLocalization.T("auto_toast_json_copied"), isError: false);
            });
            BtnPasteJson = MakeToolButton("BtnAutoPasteJson", () =>
            {
                if (BioBuzzAutoPlanner.TryDeserializeJson(GUIUtility.systemCopyBuffer, out BioBuzzAutoPlanData parsed))
                {
                    plan = parsed;
                    activeRobotIndex = 0;
                    selectedWpIndex = 0;
                    previewTimeSec = 0f;
                    isPreviewPlaying = false;
                    CommitPlanToManager(save: true);
                    matchManager?.PlayUiConfirm();
                    ShowToast(BioBuzzLocalization.T("auto_toast_json_pasted"), isError: false);
                    RecomputeAnalysisAndRefresh();
                }
                else
                {
                    matchManager?.PlayUiBack();
                    ShowToast(BioBuzzLocalization.T("auto_toast_json_invalid"), isError: true);
                }
            });
            BtnExportJava = MakeToolButton("BtnAutoExportJava", () =>
            {
                var r = GetActiveRoutine();
                string cls = activeRobotIndex == 0 ? "Red1AutoPaths" : "Red2AutoPaths";
                GUIUtility.systemCopyBuffer = BioBuzzAutoPlanner.ExportPedroPathingJava(r, cls, plan);
                matchManager?.PlayUiConfirm();
                string who = activeRobotIndex == 0 ? "RED 1" : "RED 2";
                ShowToast(BioBuzzLocalization.F("auto_toast_java_copied", who), isError: false);
            });
            BtnExportJava.AddToClassList("auto-tool-btn--accent");

            toolActions.Add(BtnPreset);
            toolActions.Add(BtnCopyJson);
            toolActions.Add(BtnPasteJson);
            toolActions.Add(BtnExportJava);
            header.Add(toolActions);

            var divider = new VisualElement();
            divider.AddToClassList("mosim-header-divider");
            RootWindow.Add(divider);

            lblToast = new Label();
            lblToast.AddToClassList("auto-toast");
            lblToast.AddToClassList("hidden");
            RootWindow.Add(lblToast);

            // 2. TWO-COLUMN SPLIT BODY
            var split = new VisualElement();
            split.AddToClassList("auto-split");
            RootWindow.Add(split);

            // LEFT COLUMN: Legend + 2D Field Canvas + Timeline Scrubber
            var leftCol = new VisualElement();
            leftCol.AddToClassList("auto-left-col");
            split.Add(leftCol);

            lblLegend = new Label();
            lblLegend.AddToClassList("auto-legend");
            leftCol.Add(lblLegend);

            var canvasFrame = new VisualElement();
            canvasFrame.AddToClassList("auto-canvas-frame");
            fieldCanvas = new BioBuzzAutoFieldCanvas { name = "AutoFieldCanvas" };
            fieldCanvas.AddToClassList("auto-field-canvas");
            fieldCanvas.OnPlanModified += () =>
            {
                CommitPlanToManager(save: true);
                RecomputeAnalysisAndRefresh();
            };
            fieldCanvas.OnSelectionChanged += (rIdx, wpIdx) =>
            {
                activeRobotIndex = rIdx;
                selectedWpIndex = wpIdx;
                matchManager?.PlayUiClick();
                RecomputeAnalysisAndRefresh();
            };
            fieldCanvas.OnOriginPicked += () =>
            {
                matchManager?.PlayUiClick();
                ShowToast(BioBuzzLocalization.T("auto_toast_origin_set"), isError: false);
            };
            canvasFrame.Add(fieldCanvas);
            leftCol.Add(canvasFrame);

            // Timeline & Collision Strip
            var tlCard = new VisualElement();
            tlCard.AddToClassList("auto-timeline-card");
            leftCol.Add(tlCard);

            var tlTopRow = new VisualElement();
            tlTopRow.AddToClassList("auto-tl-row");
            BtnPlayPreview = new Button(TogglePreviewPlayback) { name = "BtnAutoPlayPreview" };
            BtnPlayPreview.AddToClassList("mosim-mini-blue-btn");
            BtnPlayPreview.AddToClassList("auto-play-btn");
            sliderTimeline = new Slider(0f, BioBuzzAutoPlanner.AutoDurationSeconds) { name = "SliderAutoTimeline" };
            sliderTimeline.AddToClassList("mosim-slider");
            sliderTimeline.AddToClassList("auto-tl-slider");
            sliderTimeline.RegisterValueChangedCallback(evt =>
            {
                isPreviewPlaying = false;
                previewTimeSec = evt.newValue;
                if (lblTimelineReadout != null) lblTimelineReadout.text = $"{previewTimeSec:F1}s / 30.0s";
                fieldCanvas?.SetState(plan, analysis, activeRobotIndex, selectedWpIndex, previewTimeSec);
                RefreshTimelineBar();
            });
            lblTimelineReadout = new Label("0.0s / 30.0s");
            lblTimelineReadout.AddToClassList("slider-val-pill");
            lblTimelineReadout.AddToClassList("auto-tl-val");

            tlTopRow.Add(BtnPlayPreview);
            tlTopRow.Add(sliderTimeline);
            tlTopRow.Add(lblTimelineReadout);
            tlCard.Add(tlTopRow);

            var tlBottomRow = new VisualElement();
            tlBottomRow.AddToClassList("auto-tl-stats-row");
            lblRed1Eta = new Label();
            lblRed1Eta.AddToClassList("auto-eta-pill");
            lblRed1Eta.AddToClassList("auto-eta-pill--red1");
            lblRed2Eta = new Label();
            lblRed2Eta.AddToClassList("auto-eta-pill");
            lblRed2Eta.AddToClassList("auto-eta-pill--red2");
            btnCollisionPill = new Button(() =>
            {
                if (analysis.HasConflict)
                {
                    isPreviewPlaying = false;
                    previewTimeSec = Mathf.Clamp(analysis.FirstConflictTimeSec, 0f, BioBuzzAutoPlanner.AutoDurationSeconds);
                    sliderTimeline?.SetValueWithoutNotify(previewTimeSec);
                    matchManager?.PlayUiClick();
                    RecomputeAnalysisAndRefresh();
                }
            }) { name = "BtnAutoCollisionPill" };
            btnCollisionPill.AddToClassList("auto-col-pill");

            tlBottomRow.Add(lblRed1Eta);
            tlBottomRow.Add(lblRed2Eta);
            tlBottomRow.Add(btnCollisionPill);
            tlCard.Add(tlBottomRow);

            // RIGHT COLUMN: Scrollable Inspector (Robot Slot + Waypoint Properties with Direct Numeric Input)
            var rightCol = new VisualElement();
            rightCol.AddToClassList("auto-right-col");
            split.Add(rightCol);

            var tabRow = new VisualElement();
            tabRow.AddToClassList("auto-robot-tabs");
            BtnTabRed1 = new Button(() => SelectRobotTab(0)) { name = "BtnAutoTabRed1" };
            BtnTabRed1.AddToClassList("auto-robot-tab");
            BtnTabRed1.AddToClassList("auto-robot-tab--red1");
            BtnTabRed2 = new Button(() => SelectRobotTab(1)) { name = "BtnAutoTabRed2" };
            BtnTabRed2.AddToClassList("auto-robot-tab");
            BtnTabRed2.AddToClassList("auto-robot-tab--red2");
            tabRow.Add(BtnTabRed1);
            tabRow.Add(BtnTabRed2);
            rightCol.Add(tabRow);

            var inspectorScroll = new ScrollView(ScrollViewMode.Vertical);
            inspectorScroll.AddToClassList("auto-inspector-scroll");
            inspectorScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            inspectorScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            rightCol.Add(inspectorScroll);

            // Card A: Routine Settings
            var routineCard = new VisualElement();
            routineCard.AddToClassList("auto-card");
            inspectorScroll.Add(routineCard);

            rowEnableRed2 = MakeRow(out lblEnableRed2);
            btnToggleRed2 = MakeToggleButton("BtnAutoToggleRed2", () =>
            {
                if (plan?.red2 == null) return;
                plan.red2.enabled = !plan.red2.enabled;
                if (plan.red2.enabled && plan.red2.waypoints.Count == 0)
                {
                    plan.red2 = BioBuzzAutoPlanner.CreatePresetBlankStarter().red2;
                }
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                RecomputeAnalysisAndRefresh();
            });
            rowEnableRed2.Add(btnToggleRed2);
            routineCard.Add(rowEnableRed2);

            var rowVar = MakeRow(out lblRobotVar);
            btnCycleRobotVar = new Button(() =>
            {
                var r = GetActiveRoutine();
                int next = ((int)r.robotVariant + 1) % BioBuzzMatchManager.RobotVariantCount;
                r.robotVariant = (VespaRobotVariant)next;
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                RecomputeAnalysisAndRefresh();
            }) { name = "BtnAutoRobotVar" };
            btnCycleRobotVar.AddToClassList("auto-inline-btn");
            rowVar.Add(btnCycleRobotVar);
            routineCard.Add(rowVar);

            var rowDelay = MakeSliderInputRow(
                "InputAutoDelay", out lblStartDelay, out sliderStartDelay, out inputStartDelay,
                0f, 15f, "s", decimals: 1,
                onValue: v =>
                {
                    float snapped = Mathf.Round(Mathf.Clamp(v, 0f, 15f) * 10f) * 0.1f;
                    GetActiveRoutine().startDelaySeconds = snapped;
                    CommitPlanToManager(save: true);
                    RecomputeAnalysisAndRefresh();
                });
            routineCard.Add(rowDelay);

            // Card A2: Coordinate Origin / Zero-Point Settings (Custom Team Frame for UI & PedroPathing Export)
            var originCard = new VisualElement();
            originCard.AddToClassList("auto-card");
            inspectorScroll.Add(originCard);

            var rowOriginPreset = MakeRow(out lblOriginPreset);
            btnCycleOriginPreset = new Button(() =>
            {
                if (plan == null) return;
                AutoOriginPreset next = plan.originPreset == AutoOriginPreset.Custom
                    ? AutoOriginPreset.BottomLeftPedro
                    : (AutoOriginPreset)(((int)plan.originPreset + 1) % 5);
                BioBuzzAutoPlanner.ApplyOriginPreset(plan, next);
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                RecomputeAnalysisAndRefresh();
            }) { name = "BtnAutoOriginPreset" };
            btnCycleOriginPreset.AddToClassList("auto-inline-btn");
            rowOriginPreset.Add(btnCycleOriginPreset);
            originCard.Add(rowOriginPreset);

            var rowOriginOffset = MakeRow(out lblOriginOffset);
            var originWrap = new VisualElement();
            originWrap.AddToClassList("auto-coords-wrap");
            var oxTag = new Label("X");
            oxTag.AddToClassList("auto-axis-tag");
            inputOriginX = MakeNumericField("InputAutoOriginX", val => ApplyOriginInput(axis: 0, val));
            inputOriginX.AddToClassList("auto-num-field--sm");
            var oyTag = new Label("Y");
            oyTag.AddToClassList("auto-axis-tag");
            inputOriginY = MakeNumericField("InputAutoOriginY", val => ApplyOriginInput(axis: 1, val));
            inputOriginY.AddToClassList("auto-num-field--sm");
            var orTag = new Label("θ");
            orTag.AddToClassList("auto-axis-tag");
            inputOriginRot = MakeNumericField("InputAutoOriginRot", val => ApplyOriginInput(axis: 2, val));
            inputOriginRot.AddToClassList("auto-num-field--sm");
            var degUnit = new Label("°");
            degUnit.AddToClassList("auto-unit-lbl");
            originWrap.Add(oxTag);
            originWrap.Add(inputOriginX);
            originWrap.Add(oyTag);
            originWrap.Add(inputOriginY);
            originWrap.Add(orTag);
            originWrap.Add(inputOriginRot);
            originWrap.Add(degUnit);
            rowOriginOffset.Add(originWrap);
            originCard.Add(rowOriginOffset);

            var originActions = new VisualElement();
            originActions.AddToClassList("auto-wp-actions");
            btnOriginFromWp = MakeSmallActionBtn("BtnAutoOriginFromWp", () =>
            {
                var wp = GetSelectedWaypoint();
                if (plan == null || wp == null) return;
                BioBuzzAutoPlanner.SetOriginToPose(plan, wp.Pos, wp.headingDeg, alignAxisWithHeading: false);
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                ShowToast(BioBuzzLocalization.T("auto_toast_origin_set"), isError: false);
                RecomputeAnalysisAndRefresh();
            });
            btnOriginZeroStart = MakeSmallActionBtn("BtnAutoOriginZeroStart", () =>
            {
                var r = GetActiveRoutine();
                if (plan == null || r == null || r.waypoints == null || r.waypoints.Count == 0) return;
                AutoWaypoint s = r.waypoints[0];
                BioBuzzAutoPlanner.SetOriginToPose(plan, s.Pos, s.headingDeg, alignAxisWithHeading: true);
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                ShowToast(BioBuzzLocalization.T("auto_toast_origin_start"), isError: false);
                RecomputeAnalysisAndRefresh();
            });
            originActions.Add(btnOriginFromWp);
            originActions.Add(btnOriginZeroStart);
            originCard.Add(originActions);

            // Card B: Selected Waypoint Inspector
            wpCard = new VisualElement();
            wpCard.AddToClassList("auto-card");
            inspectorScroll.Add(wpCard);

            var wpHeadRow = new VisualElement();
            wpHeadRow.AddToClassList("auto-wp-head-row");
            lblWpHeader = new Label();
            lblWpHeader.AddToClassList("auto-wp-title");
            lblWpEta = new Label();
            lblWpEta.AddToClassList("auto-wp-eta");
            wpHeadRow.Add(lblWpHeader);
            wpHeadRow.Add(lblWpEta);
            wpCard.Add(wpHeadRow);

            var wpActions = new VisualElement();
            wpActions.AddToClassList("auto-wp-actions");
            btnWpAdd = MakeSmallActionBtn("BtnAutoWpAdd", AddWaypointAtTail);
            btnWpDel = MakeSmallActionBtn("BtnAutoWpDel", DeleteSelectedWaypoint);
            btnWpReset = MakeSmallActionBtn("BtnAutoWpReset", ResetActiveRobotRoutine);
            wpActions.Add(btnWpAdd);
            wpActions.Add(btnWpDel);
            wpActions.Add(btnWpReset);
            wpCard.Add(wpActions);

            // Direct Editable X / Y PedroPathing Coordinates (in inches 6.4..137.6)
            var rowCoords = MakeRow(out lblCoords);
            var coordsWrap = new VisualElement();
            coordsWrap.AddToClassList("auto-coords-wrap");
            var xTag = new Label("X");
            xTag.AddToClassList("auto-axis-tag");
            inputPosX = MakeNumericField("InputAutoPosX", val => ApplyCoordInput(isX: true, val));
            var yTag = new Label("Y");
            yTag.AddToClassList("auto-axis-tag");
            inputPosY = MakeNumericField("InputAutoPosY", val => ApplyCoordInput(isX: false, val));
            var inUnit = new Label("in");
            inUnit.AddToClassList("auto-unit-lbl");
            coordsWrap.Add(xTag);
            coordsWrap.Add(inputPosX);
            coordsWrap.Add(yTag);
            coordsWrap.Add(inputPosY);
            coordsWrap.Add(inUnit);
            rowCoords.Add(coordsWrap);
            wpCard.Add(rowCoords);

            // Heading Slider + Direct Numeric Input
            var rowHead = MakeSliderInputRow(
                "InputAutoHeading", out lblHeading, out sliderHeading, out inputHeading,
                0f, 359f, "°", decimals: 0,
                onValue: v =>
                {
                    var wp = GetSelectedWaypoint();
                    if (wp == null) return;
                    wp.headingDeg = Mathf.Round(Mathf.Repeat(v, 360f));
                    CommitPlanToManager(save: true);
                    RecomputeAnalysisAndRefresh();
                });
            wpCard.Add(rowHead);

            // Segment-only properties
            segmentSection = new VisualElement();
            wpCard.Add(segmentSection);

            var rowCurve = MakeRow(out lblCurveMode);
            btnCycleCurveMode = new Button(() =>
            {
                var r = GetActiveRoutine();
                var wp = GetSelectedWaypoint();
                if (wp == null || selectedWpIndex <= 0) return;
                AutoCurveMode prevMode = wp.curveMode;
                wp.curveMode = (AutoCurveMode)(((int)wp.curveMode + 1) % 3);
                if (wp.curveMode != AutoCurveMode.StraightLine)
                {
                    AutoWaypoint prev = r.waypoints[selectedWpIndex - 1];
                    bool needsFreshHandles =
                        prevMode == AutoCurveMode.StraightLine ||
                        wp.curveMode == AutoCurveMode.QuadraticBezier ||
                        (wp.curveMode == AutoCurveMode.CubicBezier && Vector2.Distance(wp.Ctrl1, wp.Ctrl2) < 0.02f) ||
                        Vector2.Distance(wp.Ctrl1, prev.Pos) < 0.04f ||
                        Vector2.Distance(wp.Ctrl1, wp.Pos) < 0.04f;
                    if (needsFreshHandles)
                    {
                        BioBuzzAutoPlanner.AutoPopulateDefaultHandles(prev, wp, 0.14f);
                    }
                }
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                RecomputeAnalysisAndRefresh();
            }) { name = "BtnAutoCurveMode" };
            btnCycleCurveMode.AddToClassList("auto-inline-btn");
            rowCurve.Add(btnCycleCurveMode);
            segmentSection.Add(rowCurve);

            var rowHMode = MakeRow(out lblHeadingMode);
            btnCycleHeadingMode = new Button(() =>
            {
                var wp = GetSelectedWaypoint();
                if (wp == null || selectedWpIndex <= 0) return;
                wp.headingMode = (AutoHeadingMode)(((int)wp.headingMode + 1) % 3);
                CommitPlanToManager(save: true);
                matchManager?.PlayUiClick();
                RecomputeAnalysisAndRefresh();
            }) { name = "BtnAutoHeadingMode" };
            btnCycleHeadingMode.AddToClassList("auto-inline-btn");
            rowHMode.Add(btnCycleHeadingMode);
            segmentSection.Add(rowHMode);

            var rowSpd = MakeSliderInputRow(
                "InputAutoSpeed", out lblSpeed, out sliderSpeed, out inputSpeed,
                25f, 100f, "%", decimals: 0,
                onValue: v =>
                {
                    var wp = GetSelectedWaypoint();
                    if (wp == null) return;
                    wp.speedScale = Mathf.Round(Mathf.Clamp(v, 25f, 100f)) / 100f;
                    CommitPlanToManager(save: true);
                    RecomputeAnalysisAndRefresh();
                });
            segmentSection.Add(rowSpd);

            var rowTransit = MakeRow(out lblTransit);
            var transitChips = new VisualElement();
            transitChips.AddToClassList("auto-chips-wrap");
            chipIntake = MakeChipButton("ChipAutoIntake", () => ToggleWpBool(w => w.intakeDuringMove = !w.intakeDuringMove));
            chipAutoAim = MakeChipButton("ChipAutoAimMove", () => ToggleWpBool(w => w.autoAimDuringMove = !w.autoAimDuringMove));
            transitChips.Add(chipIntake);
            transitChips.Add(chipAutoAim);
            rowTransit.Add(transitChips);
            segmentSection.Add(rowTransit);

            // Explicit 3-State In-Transit Scoop Action: Keep / Down / Up
            var rowMoveScoop = MakeRow(out lblMoveScoop);
            var moveScoopChips = new VisualElement();
            moveScoopChips.AddToClassList("auto-chips-wrap");
            chipMoveScoopKeep = MakeChipButton("ChipMoveScoopKeep", () => ToggleWpBool(w => w.moveScoopAction = AutoScoopAction.Keep));
            chipMoveScoopDown = MakeChipButton("ChipMoveScoopDown", () => ToggleWpBool(w => w.moveScoopAction = AutoScoopAction.Down));
            chipMoveScoopUp = MakeChipButton("ChipMoveScoopUp", () => ToggleWpBool(w => w.moveScoopAction = AutoScoopAction.Up));
            moveScoopChips.Add(chipMoveScoopKeep);
            moveScoopChips.Add(chipMoveScoopDown);
            moveScoopChips.Add(chipMoveScoopUp);
            rowMoveScoop.Add(moveScoopChips);
            segmentSection.Add(rowMoveScoop);

            // Dwell / At-Point Actions
            var rowWait = MakeSliderInputRow(
                "InputAutoWait", out lblWait, out sliderWait, out inputWait,
                0f, 15f, "s", decimals: 1,
                onValue: v =>
                {
                    var wp = GetSelectedWaypoint();
                    if (wp == null) return;
                    wp.waitSeconds = Mathf.Round(Mathf.Clamp(v, 0f, 15f) * 10f) * 0.1f;
                    CommitPlanToManager(save: true);
                    RecomputeAnalysisAndRefresh();
                });
            wpCard.Add(rowWait);

            var rowFire = MakeRow(out lblFire);
            btnToggleFire = MakeToggleButton("BtnAutoToggleFire", () => ToggleWpBool(w => w.fireAtPoint = !w.fireAtPoint));
            rowFire.Add(btnToggleFire);
            wpCard.Add(rowFire);

            rowFireDur = MakeSliderInputRow(
                "InputAutoFireDur", out lblFireDur, out sliderFireDur, out inputFireDur,
                0.3f, 8.0f, "s", decimals: 1,
                onValue: v =>
                {
                    var wp = GetSelectedWaypoint();
                    if (wp == null) return;
                    wp.fireDurationSeconds = Mathf.Round(Mathf.Clamp(v, 0.3f, 8.0f) * 10f) * 0.1f;
                    CommitPlanToManager(save: true);
                    RecomputeAnalysisAndRefresh();
                });
            wpCard.Add(rowFireDur);

            // Explicit 3-State Independent At-Point Scoop Action: Keep / Down / Up
            var rowPtScoop = MakeRow(out lblPointScoop);
            var ptScoopChips = new VisualElement();
            ptScoopChips.AddToClassList("auto-chips-wrap");
            chipPtScoopKeep = MakeChipButton("ChipPtScoopKeep", () => ToggleWpBool(w => w.pointScoopAction = AutoScoopAction.Keep));
            chipPtScoopDown = MakeChipButton("ChipPtScoopDown", () => ToggleWpBool(w => w.pointScoopAction = AutoScoopAction.Down));
            chipPtScoopUp = MakeChipButton("ChipPtScoopUp", () => ToggleWpBool(w => w.pointScoopAction = AutoScoopAction.Up));
            ptScoopChips.Add(chipPtScoopKeep);
            ptScoopChips.Add(chipPtScoopDown);
            ptScoopChips.Add(chipPtScoopUp);
            rowPtScoop.Add(ptScoopChips);
            wpCard.Add(rowPtScoop);

            var rowPtAct = MakeRow(out lblPointActs);
            var ptChips = new VisualElement();
            ptChips.AddToClassList("auto-chips-wrap");
            chipOuttakePoint = MakeChipButton("ChipAutoOuttakePoint", () => ToggleWpBool(w => w.outtakeAtPoint = !w.outtakeAtPoint));
            ptChips.Add(chipOuttakePoint);
            rowPtAct.Add(ptChips);
            wpCard.Add(rowPtAct);

            // 3. FOOTER LAUNCH BAR
            var footer = new VisualElement();
            footer.AddToClassList("auto-footer");
            RootWindow.Add(footer);

            lblFooterHint = new Label();
            lblFooterHint.AddToClassList("auto-footer-hint");
            footer.Add(lblFooterHint);

            var launchBtns = new VisualElement();
            launchBtns.AddToClassList("auto-launch-btns");

            BtnLaunchSandbox = new Button(() =>
            {
                CommitPlanToManager(save: true);
                isPreviewPlaying = false;
                onLaunchSandbox?.Invoke();
            }) { name = "BtnAutoLaunchSandbox" };
            BtnLaunchSandbox.AddToClassList("auto-launch-btn");
            BtnLaunchSandbox.AddToClassList("auto-launch-btn--sandbox");

            BtnLaunchFull230 = new Button(() =>
            {
                CommitPlanToManager(save: true);
                isPreviewPlaying = false;
                onLaunchFull230?.Invoke();
            }) { name = "BtnAutoLaunchFull230" };
            BtnLaunchFull230.AddToClassList("auto-launch-btn");
            BtnLaunchFull230.AddToClassList("auto-launch-btn--primary");

            launchBtns.Add(BtnLaunchSandbox);
            launchBtns.Add(BtnLaunchFull230);
            footer.Add(launchBtns);
        }

        // =====================================================================
        // ACTIONS & REFRESH
        // =====================================================================

        private void ApplyOriginInput(int axis, float val)
        {
            if (plan == null) return;
            BioBuzzAutoPlanner.SanitizeOrigin(plan);
            if (axis == 0)
            {
                float clampedIn = Mathf.Clamp(val, 0f, 144f);
                plan.originPreset = AutoOriginPreset.Custom;
                plan.originWorldX = clampedIn / BioBuzzAutoPlanner.MetersToInches - BioBuzzAutoPlanner.HalfFieldM;
            }
            else if (axis == 1)
            {
                float clampedIn = Mathf.Clamp(val, 0f, 144f);
                plan.originPreset = AutoOriginPreset.Custom;
                plan.originWorldZ = clampedIn / BioBuzzAutoPlanner.MetersToInches - BioBuzzAutoPlanner.HalfFieldM;
            }
            else
            {
                plan.originHeadingOffsetDeg = Mathf.DeltaAngle(0f, val);
            }
            BioBuzzAutoPlanner.SanitizeOrigin(plan);
            CommitPlanToManager(save: true);
            RecomputeAnalysisAndRefresh();
        }

        private void ApplyCoordInput(bool isX, float inchesVal)
        {
            var r = GetActiveRoutine();
            var wp = GetSelectedWaypoint();
            if (r == null || wp == null) return;

            Vector2 curIn = BioBuzzAutoPlanner.WorldToCustomInches(plan, wp.Pos);
            if (isX) curIn.x = inchesVal;
            else curIn.y = inchesVal;

            Vector2 nextWorld = BioBuzzAutoPlanner.CustomInchesToWorld(plan, curIn);
            Vector2 delta = nextWorld - wp.Pos;
            wp.x = nextWorld.x;
            wp.z = nextWorld.y;

            // Keep Bezier handles smoothly attached when editing coordinates by hand
            if (selectedWpIndex > 0)
            {
                if (wp.curveMode == AutoCurveMode.CubicBezier)
                {
                    Vector2 c2 = BioBuzzAutoPlanner.ClampToField(wp.Ctrl2 + delta);
                    wp.ctrl2X = c2.x;
                    wp.ctrl2Z = c2.y;
                }
                else if (wp.curveMode == AutoCurveMode.QuadraticBezier)
                {
                    Vector2 c1 = BioBuzzAutoPlanner.ClampToField(wp.Ctrl1 + delta * 0.5f);
                    wp.ctrl1X = c1.x;
                    wp.ctrl1Z = c1.y;
                }
            }
            if (selectedWpIndex + 1 < r.waypoints.Count)
            {
                AutoWaypoint nxt = r.waypoints[selectedWpIndex + 1];
                if (nxt.curveMode == AutoCurveMode.CubicBezier)
                {
                    Vector2 c1 = BioBuzzAutoPlanner.ClampToField(nxt.Ctrl1 + delta);
                    nxt.ctrl1X = c1.x;
                    nxt.ctrl1Z = c1.y;
                }
                else if (nxt.curveMode == AutoCurveMode.QuadraticBezier)
                {
                    Vector2 c1 = BioBuzzAutoPlanner.ClampToField(nxt.Ctrl1 + delta * 0.5f);
                    nxt.ctrl1X = c1.x;
                    nxt.ctrl1Z = c1.y;
                }
            }

            CommitPlanToManager(save: true);
            RecomputeAnalysisAndRefresh();
        }

        private void SelectRobotTab(int idx)
        {
            activeRobotIndex = Mathf.Clamp(idx, 0, 1);
            var r = GetActiveRoutine();
            selectedWpIndex = (r != null && r.waypoints.Count > 1) ? 1 : 0;
            matchManager?.PlayUiClick();
            RecomputeAnalysisAndRefresh();
        }

        private void ToggleWpBool(Action<AutoWaypoint> mutator)
        {
            var wp = GetSelectedWaypoint();
            if (wp == null) return;
            mutator(wp);
            CommitPlanToManager(save: true);
            matchManager?.PlayUiClick();
            RecomputeAnalysisAndRefresh();
        }

        private void AddWaypointAtTail()
        {
            var r = GetActiveRoutine();
            if (r == null || !r.enabled) return;
            Vector2 targetPos;
            float head = 90f;
            if (r.waypoints.Count == 0)
            {
                targetPos = activeRobotIndex == 0 ? new Vector2(-1.58f, -0.92f) : new Vector2(-1.58f, 0.34f);
            }
            else
            {
                AutoWaypoint last = r.waypoints[r.waypoints.Count - 1];
                targetPos = BioBuzzAutoPlanner.ClampToField(last.Pos + new Vector2(0.32f, activeRobotIndex == 0 ? 0.18f : -0.18f));
                head = last.headingDeg;
            }

            var wp = new AutoWaypoint
            {
                x = targetPos.x,
                z = targetPos.y,
                headingDeg = head,
                curveMode = AutoCurveMode.CubicBezier,
                headingMode = AutoHeadingMode.Linear,
                speedScale = 0.85f,
                intakeDuringMove = true,
                autoAimDuringMove = true
            };
            if (r.waypoints.Count > 0)
            {
                BioBuzzAutoPlanner.AutoPopulateDefaultHandles(r.waypoints[r.waypoints.Count - 1], wp, 0.12f);
            }
            r.waypoints.Add(wp);
            selectedWpIndex = r.waypoints.Count - 1;
            CommitPlanToManager(save: true);
            matchManager?.PlayUiClick();
            RecomputeAnalysisAndRefresh();
        }

        private void DeleteSelectedWaypoint()
        {
            var r = GetActiveRoutine();
            if (r == null || r.waypoints == null || selectedWpIndex <= 0 || selectedWpIndex >= r.waypoints.Count) return;
            r.waypoints.RemoveAt(selectedWpIndex);
            if (selectedWpIndex < r.waypoints.Count)
            {
                BioBuzzAutoPlanner.AutoPopulateDefaultHandles(r.waypoints[selectedWpIndex - 1], r.waypoints[selectedWpIndex], 0f);
            }
            selectedWpIndex = Mathf.Clamp(selectedWpIndex - 1, 0, r.waypoints.Count - 1);
            CommitPlanToManager(save: true);
            matchManager?.PlayUiBack();
            RecomputeAnalysisAndRefresh();
        }

        private void ResetActiveRobotRoutine()
        {
            BioBuzzAutoPlanData fresh = BioBuzzAutoPlanner.CreatePresetBlankStarter();
            if (activeRobotIndex == 0) plan.red1 = fresh.red1;
            else plan.red2 = fresh.red2;
            selectedWpIndex = 0;
            CommitPlanToManager(save: true);
            matchManager?.PlayUiClick();
            RecomputeAnalysisAndRefresh();
        }

        private void RecomputeAnalysisAndRefresh()
        {
            if (plan == null) return;
            analysis = BioBuzzAutoPlanner.AnalyzePlan(plan);
            var active = GetActiveRoutine();
            BioBuzzAutoPlanner.ComputeRoutineTotalTimeSec(active, arrivalTimes);

            var backLbl = BtnBack?.Q<Label>("AutoBackLabel");
            if (backLbl != null) backLbl.text = BioBuzzLocalization.T("back");
            if (lblTitle != null) lblTitle.text = BioBuzzLocalization.T("auto_title");
            if (lblSubtitle != null) lblSubtitle.text = BioBuzzLocalization.T("auto_subtitle");
            if (BtnPreset != null) BtnPreset.text = BioBuzzLocalization.F("auto_preset_fmt", GetPresetShortName(currentPresetIndex));
            if (BtnCopyJson != null) BtnCopyJson.text = BioBuzzLocalization.T("auto_copy_json");
            if (BtnPasteJson != null) BtnPasteJson.text = BioBuzzLocalization.T("auto_paste_json");
            if (BtnExportJava != null) BtnExportJava.text = BioBuzzLocalization.T("auto_export_java");
            if (lblLegend != null) lblLegend.text = BioBuzzLocalization.T("auto_legend");
            if (lblFooterHint != null) lblFooterHint.text = BioBuzzLocalization.T("auto_footer_hint");
            if (BtnLaunchSandbox != null) BtnLaunchSandbox.text = BioBuzzLocalization.T("auto_launch_sandbox");
            if (BtnLaunchFull230 != null) BtnLaunchFull230.text = BioBuzzLocalization.T("auto_launch_full230");

            if (BtnTabRed1 != null)
            {
                BtnTabRed1.text = BioBuzzLocalization.T("auto_tab_red1");
                BtnTabRed1.EnableInClassList("auto-robot-tab--active", activeRobotIndex == 0);
            }
            if (BtnTabRed2 != null)
            {
                BtnTabRed2.text = BioBuzzLocalization.T("auto_tab_red2");
                BtnTabRed2.EnableInClassList("auto-robot-tab--active", activeRobotIndex == 1);
            }

            rowEnableRed2?.EnableInClassList("hidden", activeRobotIndex != 1);
            if (lblEnableRed2 != null) lblEnableRed2.text = BioBuzzLocalization.T("auto_enable_red2");
            btnToggleRed2?.EnableInClassList("mosim-toggle-track--on", plan.red2 != null && plan.red2.enabled);

            if (lblRobotVar != null) lblRobotVar.text = BioBuzzLocalization.T("auto_robot_lbl");
            if (btnCycleRobotVar != null) btnCycleRobotVar.text = GetVariantShortName(active.robotVariant);

            if (lblStartDelay != null) lblStartDelay.text = BioBuzzLocalization.T("auto_delay_lbl");
            sliderStartDelay?.SetValueWithoutNotify(active.startDelaySeconds);
            SetNumericTextIfNotFocused(inputStartDelay, active.startDelaySeconds.ToString("F1", CultureInfo.InvariantCulture));

            BioBuzzAutoPlanner.SanitizeOrigin(plan);
            if (lblOriginPreset != null) lblOriginPreset.text = BioBuzzLocalization.T("auto_origin_lbl");
            if (btnCycleOriginPreset != null) btnCycleOriginPreset.text = GetOriginPresetName(plan.originPreset);
            if (lblOriginOffset != null) lblOriginOffset.text = BioBuzzLocalization.T("auto_origin_offset_lbl");
            Vector2 orgFieldIn = BioBuzzAutoPlanner.WorldToPedroInches(new Vector2(plan.originWorldX, plan.originWorldZ));
            SetNumericTextIfNotFocused(inputOriginX, orgFieldIn.x.ToString("F1", CultureInfo.InvariantCulture));
            SetNumericTextIfNotFocused(inputOriginY, orgFieldIn.y.ToString("F1", CultureInfo.InvariantCulture));
            SetNumericTextIfNotFocused(inputOriginRot, Mathf.RoundToInt(plan.originHeadingOffsetDeg).ToString(CultureInfo.InvariantCulture));
            if (btnOriginFromWp != null) { btnOriginFromWp.text = BioBuzzLocalization.T("auto_origin_use_wp"); btnOriginFromWp.SetEnabled(active.enabled && active.waypoints != null && active.waypoints.Count > 0); }
            if (btnOriginZeroStart != null) { btnOriginZeroStart.text = BioBuzzLocalization.T("auto_origin_zero_start"); btnOriginZeroStart.SetEnabled(active.enabled && active.waypoints != null && active.waypoints.Count > 0); }

            AutoWaypoint wp = GetSelectedWaypoint();
            bool hasWp = wp != null && active.enabled;
            wpCard?.EnableInClassList("hidden", !hasWp);
            if (btnWpAdd != null) { btnWpAdd.text = BioBuzzLocalization.T("auto_wp_add"); btnWpAdd.SetEnabled(active.enabled); }
            if (btnWpDel != null) { btnWpDel.text = BioBuzzLocalization.T("auto_wp_del"); btnWpDel.SetEnabled(hasWp && selectedWpIndex > 0); }
            if (btnWpReset != null) btnWpReset.text = BioBuzzLocalization.T("auto_wp_reset");

            if (hasWp)
            {
                if (lblWpHeader != null)
                {
                    lblWpHeader.text = selectedWpIndex == 0
                        ? BioBuzzLocalization.T("auto_wp_start")
                        : BioBuzzLocalization.F("auto_wp_num", selectedWpIndex);
                }
                if (lblWpEta != null)
                {
                    float eta = selectedWpIndex < arrivalTimes.Count ? arrivalTimes[selectedWpIndex] : 0f;
                    lblWpEta.text = $"@ {eta:F1}s";
                }
                if (lblCoords != null) lblCoords.text = BioBuzzLocalization.T("auto_coords_lbl");
                Vector2 inches = BioBuzzAutoPlanner.WorldToCustomInches(plan, wp.Pos);
                SetNumericTextIfNotFocused(inputPosX, inches.x.ToString("F1", CultureInfo.InvariantCulture));
                SetNumericTextIfNotFocused(inputPosY, inches.y.ToString("F1", CultureInfo.InvariantCulture));

                if (lblHeading != null) lblHeading.text = BioBuzzLocalization.T("auto_heading_lbl");
                float hDeg = Mathf.Repeat(wp.headingDeg, 360f);
                sliderHeading?.SetValueWithoutNotify(hDeg);
                SetNumericTextIfNotFocused(inputHeading, Mathf.RoundToInt(hDeg).ToString(CultureInfo.InvariantCulture));

                bool isSegment = selectedWpIndex > 0;
                segmentSection?.EnableInClassList("hidden", !isSegment);
                if (isSegment)
                {
                    if (lblCurveMode != null) lblCurveMode.text = BioBuzzLocalization.T("auto_curve_lbl");
                    if (btnCycleCurveMode != null) btnCycleCurveMode.text = GetCurveName(wp.curveMode);

                    if (lblHeadingMode != null) lblHeadingMode.text = BioBuzzLocalization.T("auto_hmode_lbl");
                    if (btnCycleHeadingMode != null) btnCycleHeadingMode.text = GetHeadingModeName(wp.headingMode);

                    if (lblSpeed != null) lblSpeed.text = BioBuzzLocalization.T("auto_speed_lbl");
                    float spdPct = Mathf.Round(wp.speedScale * 100f);
                    sliderSpeed?.SetValueWithoutNotify(spdPct);
                    SetNumericTextIfNotFocused(inputSpeed, Mathf.RoundToInt(spdPct).ToString(CultureInfo.InvariantCulture));

                    if (lblTransit != null) lblTransit.text = BioBuzzLocalization.T("auto_transit_lbl");
                    if (chipIntake != null) { chipIntake.text = BioBuzzLocalization.T("auto_chip_intake"); chipIntake.EnableInClassList("auto-chip--on", wp.intakeDuringMove); }
                    if (chipAutoAim != null) { chipAutoAim.text = BioBuzzLocalization.T("auto_chip_aim"); chipAutoAim.EnableInClassList("auto-chip--on", wp.autoAimDuringMove); }

                    if (lblMoveScoop != null) lblMoveScoop.text = BioBuzzLocalization.T("auto_move_scoop_lbl");
                    if (chipMoveScoopKeep != null) { chipMoveScoopKeep.text = BioBuzzLocalization.T("auto_scoop_keep"); chipMoveScoopKeep.EnableInClassList("auto-chip--on", wp.moveScoopAction == AutoScoopAction.Keep); }
                    if (chipMoveScoopDown != null) { chipMoveScoopDown.text = BioBuzzLocalization.T("auto_scoop_down"); chipMoveScoopDown.EnableInClassList("auto-chip--on", wp.moveScoopAction == AutoScoopAction.Down); }
                    if (chipMoveScoopUp != null) { chipMoveScoopUp.text = BioBuzzLocalization.T("auto_scoop_up"); chipMoveScoopUp.EnableInClassList("auto-chip--on", wp.moveScoopAction == AutoScoopAction.Up); }
                }

                if (lblWait != null) lblWait.text = BioBuzzLocalization.T("auto_wait_lbl");
                sliderWait?.SetValueWithoutNotify(wp.waitSeconds);
                SetNumericTextIfNotFocused(inputWait, wp.waitSeconds.ToString("F1", CultureInfo.InvariantCulture));

                if (lblFire != null) lblFire.text = BioBuzzLocalization.T("auto_fire_lbl");
                btnToggleFire?.EnableInClassList("mosim-toggle-track--on", wp.fireAtPoint);

                rowFireDur?.EnableInClassList("hidden", !wp.fireAtPoint);
                if (lblFireDur != null) lblFireDur.text = BioBuzzLocalization.T("auto_fire_dur_lbl");
                sliderFireDur?.SetValueWithoutNotify(wp.fireDurationSeconds);
                SetNumericTextIfNotFocused(inputFireDur, wp.fireDurationSeconds.ToString("F1", CultureInfo.InvariantCulture));

                if (lblPointScoop != null) lblPointScoop.text = BioBuzzLocalization.T("auto_point_scoop_lbl");
                if (chipPtScoopKeep != null) { chipPtScoopKeep.text = BioBuzzLocalization.T("auto_scoop_keep"); chipPtScoopKeep.EnableInClassList("auto-chip--on", wp.pointScoopAction == AutoScoopAction.Keep); }
                if (chipPtScoopDown != null) { chipPtScoopDown.text = BioBuzzLocalization.T("auto_scoop_down"); chipPtScoopDown.EnableInClassList("auto-chip--on", wp.pointScoopAction == AutoScoopAction.Down); }
                if (chipPtScoopUp != null) { chipPtScoopUp.text = BioBuzzLocalization.T("auto_scoop_up"); chipPtScoopUp.EnableInClassList("auto-chip--on", wp.pointScoopAction == AutoScoopAction.Up); }

                if (lblPointActs != null) lblPointActs.text = BioBuzzLocalization.T("auto_point_act_lbl");
                if (chipOuttakePoint != null) { chipOuttakePoint.text = BioBuzzLocalization.T("auto_chip_outtake"); chipOuttakePoint.EnableInClassList("auto-chip--on", wp.outtakeAtPoint); }
            }

            RefreshTimelineBar();
            fieldCanvas?.SetState(plan, analysis, activeRobotIndex, selectedWpIndex, previewTimeSec);
        }

        private void RefreshTimelineBar()
        {
            sliderTimeline?.SetValueWithoutNotify(previewTimeSec);
            if (BtnPlayPreview != null)
            {
                BtnPlayPreview.text = BioBuzzLocalization.T(isPreviewPlaying ? "auto_pause_2d" : "auto_play_2d");
            }
            if (lblTimelineReadout != null)
            {
                lblTimelineReadout.text = $"{previewTimeSec:F1}s / 30.0s";
            }

            if (lblRed1Eta != null)
            {
                lblRed1Eta.text = $"R1: {analysis.Red1DurationSec:F1}s";
                lblRed1Eta.EnableInClassList("auto-eta-pill--over", analysis.Red1DurationSec > BioBuzzAutoPlanner.AutoDurationSeconds);
            }
            if (lblRed2Eta != null)
            {
                bool r2On = plan?.red2 != null && plan.red2.enabled;
                lblRed2Eta.text = r2On ? $"R2: {analysis.Red2DurationSec:F1}s" : "R2: OFF";
                lblRed2Eta.EnableInClassList("auto-eta-pill--over", r2On && analysis.Red2DurationSec > BioBuzzAutoPlanner.AutoDurationSeconds);
            }
            if (btnCollisionPill != null)
            {
                bool r2On = plan?.red2 != null && plan.red2.enabled;
                if (!r2On)
                {
                    btnCollisionPill.text = BioBuzzLocalization.T("auto_col_single");
                    btnCollisionPill.EnableInClassList("auto-col-pill--ok", true);
                    btnCollisionPill.EnableInClassList("auto-col-pill--warn", false);
                }
                else if (analysis.HasConflict)
                {
                    btnCollisionPill.text = BioBuzzLocalization.F("auto_col_warn", analysis.FirstConflictTimeSec);
                    btnCollisionPill.EnableInClassList("auto-col-pill--ok", false);
                    btnCollisionPill.EnableInClassList("auto-col-pill--warn", true);
                }
                else
                {
                    btnCollisionPill.text = BioBuzzLocalization.F("auto_col_ok", analysis.MinClearanceM);
                    btnCollisionPill.EnableInClassList("auto-col-pill--ok", true);
                    btnCollisionPill.EnableInClassList("auto-col-pill--warn", false);
                }
            }
        }

        // =====================================================================
        // HELPERS (Direct Keyboard Numeric Input + Slider Sync)
        // =====================================================================

        private static void SetNumericTextIfNotFocused(TextField tf, string text)
        {
            if (tf == null) return;
            var focused = tf.panel?.focusController?.focusedElement as VisualElement;
            if (focused != null && (focused == tf || tf.Contains(focused))) return;
            tf.SetValueWithoutNotify(text);
        }

        private static bool TryParseFloatFlexible(string raw, out float value)
        {
            value = 0f;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string cleaned = raw.Trim().Replace("°", "").Replace("%", "").Replace("s", "").Replace("S", "").Replace("\"", "").Replace(",", ".");
            return float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
        }

        private TextField MakeNumericField(string name, Action<float> onCommit)
        {
            var tf = new TextField { name = name, isDelayed = false };
            tf.AddToClassList("auto-num-field");
            bool skipNextFocusOut = false;

            void Commit()
            {
                if (TryParseFloatFlexible(tf.value, out float parsed))
                {
                    onCommit?.Invoke(parsed);
                }
                else
                {
                    RecomputeAnalysisAndRefresh();
                }
            }

            tf.RegisterCallback<FocusOutEvent>(_ =>
            {
                if (skipNextFocusOut)
                {
                    skipNextFocusOut = false;
                    return;
                }
                Commit();
            });
            tf.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    LastTextFieldKeyHandledFrame = Time.frameCount;
                    skipNextFocusOut = true;
                    tf.Blur();
                    Commit();
                    evt.StopPropagation();
                }
                else if (evt.keyCode == KeyCode.Escape)
                {
                    LastTextFieldKeyHandledFrame = Time.frameCount;
                    skipNextFocusOut = true;
                    tf.Blur();
                    RecomputeAnalysisAndRefresh();
                    evt.StopPropagation();
                }
            });

            return tf;
        }

        private VisualElement MakeSliderInputRow(
            string fieldName,
            out Label lbl,
            out Slider slider,
            out TextField numField,
            float low,
            float high,
            string unitSuffix,
            int decimals,
            Action<float> onValue)
        {
            var row = MakeRow(out lbl);
            var wrap = new VisualElement();
            wrap.AddToClassList("auto-slider-wrap");
            slider = new Slider(low, high);
            slider.AddToClassList("mosim-slider");
            slider.AddToClassList("auto-slider");
            numField = MakeNumericField(fieldName, v => onValue?.Invoke(v));
            var unit = new Label(unitSuffix);
            unit.AddToClassList("auto-unit-lbl");

            Slider sRef = slider;
            TextField fRef = numField;
            string fmt = decimals <= 0 ? "0" : "F" + decimals;
            slider.RegisterValueChangedCallback(evt =>
            {
                fRef.SetValueWithoutNotify(evt.newValue.ToString(fmt, CultureInfo.InvariantCulture));
                onValue?.Invoke(evt.newValue);
            });

            wrap.Add(sRef);
            wrap.Add(fRef);
            wrap.Add(unit);
            row.Add(wrap);
            return row;
        }

        private static Button MakeToolButton(string name, Action onClick)
        {
            var b = new Button(onClick) { name = name };
            b.AddToClassList("auto-tool-btn");
            return b;
        }

        private static Button MakeSmallActionBtn(string name, Action onClick)
        {
            var b = new Button(onClick) { name = name };
            b.AddToClassList("auto-wp-act-btn");
            return b;
        }

        private static Button MakeChipButton(string name, Action onClick)
        {
            var b = new Button(onClick) { name = name };
            b.AddToClassList("auto-chip");
            return b;
        }

        private static Button MakeToggleButton(string name, Action onClick)
        {
            var b = new Button(onClick) { name = name };
            b.AddToClassList("mosim-toggle-track");
            var knob = new VisualElement();
            knob.AddToClassList("mosim-toggle-knob");
            b.Add(knob);
            return b;
        }

        private static VisualElement MakeRow(out Label lbl)
        {
            var row = new VisualElement();
            row.AddToClassList("auto-row");
            lbl = new Label();
            lbl.AddToClassList("auto-row-lbl");
            row.Add(lbl);
            return row;
        }

        private static string GetPresetShortName(int idx)
        {
            switch (idx)
            {
                case 1: return BioBuzzLocalization.T("auto_preset_0");
                case 2: return BioBuzzLocalization.T("auto_preset_1");
                default: return BioBuzzLocalization.T("auto_preset_2");
            }
        }

        private static string GetVariantShortName(VespaRobotVariant v)
        {
            switch (v)
            {
                case VespaRobotVariant.VespaGen2Tornado: return BioBuzzLocalization.T("robot_short_gen2");
                case VespaRobotVariant.VespaRi3D: return BioBuzzLocalization.T("robot_short_ri3d");
                default: return BioBuzzLocalization.T("robot_short_gen1");
            }
        }

        private static string GetCurveName(AutoCurveMode m)
        {
            switch (m)
            {
                case AutoCurveMode.QuadraticBezier: return BioBuzzLocalization.T("auto_curve_quad");
                case AutoCurveMode.StraightLine: return BioBuzzLocalization.T("auto_curve_line");
                default: return BioBuzzLocalization.T("auto_curve_cubic");
            }
        }

        private static string GetHeadingModeName(AutoHeadingMode m)
        {
            switch (m)
            {
                case AutoHeadingMode.Tangent: return BioBuzzLocalization.T("auto_hmode_tangent");
                case AutoHeadingMode.Constant: return BioBuzzLocalization.T("auto_hmode_const");
                default: return BioBuzzLocalization.T("auto_hmode_linear");
            }
        }

        private static string GetOriginPresetName(AutoOriginPreset preset)
        {
            switch (preset)
            {
                case AutoOriginPreset.FieldCenter: return BioBuzzLocalization.T("auto_origin_center");
                case AutoOriginPreset.TopLeft:     return BioBuzzLocalization.T("auto_origin_tl");
                case AutoOriginPreset.BottomRight: return BioBuzzLocalization.T("auto_origin_br");
                case AutoOriginPreset.TopRight:    return BioBuzzLocalization.T("auto_origin_tr");
                case AutoOriginPreset.Custom:      return BioBuzzLocalization.T("auto_origin_custom");
                default:                           return BioBuzzLocalization.T("auto_origin_bl");
            }
        }
    }
}
