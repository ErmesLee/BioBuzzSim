using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using BioBuzzSim.Game;

namespace BioBuzzSim.UI
{
    /// <summary>
    /// Interactive GPU-accelerated 2D FTC BIOBUZZ top-down PedroPathing Bezier field canvas.
    /// Left-click empty field to add waypoint; drag waypoints, Bezier handles (C1/C2), or heading arrows;
    /// right-click any non-start waypoint to delete. Renders true-scale animated 2D robot footprints
    /// along the 0..30s timeline with live Red 1 / Red 2 collision conflict rings.
    /// </summary>
    public class BioBuzzAutoFieldCanvas : VisualElement
    {
        private enum DragTargetKind
        {
            None = 0,
            Waypoint = 1,
            Control1 = 2,
            Control2 = 3,
            HeadingArrow = 4
        }

        private BioBuzzAutoPlanData plan;
        private AutoTimelineAnalysis analysis;
        private int activeRobotIndex; // 0 = Red 1, 1 = Red 2
        private int selectedWaypointIndex;
        private float previewTimeSec;

        private DragTargetKind dragKind = DragTargetKind.None;
        private int dragWpIndex = -1;
        private int activePointerId = -1;

        private Rect fieldRect; // Square 12x12 ft drawing rect inside this element

        public event Action OnPlanModified;
        public event Action<int, int> OnSelectionChanged; // (robotIndex, wpIndex)
        public event Action OnOriginPicked;

        private Vector2 CanvasToFieldWorld(Vector2 canvasPt)
        {
            float u = Mathf.Clamp01((canvasPt.x - fieldRect.x) / Mathf.Max(1f, fieldRect.width));
            float v = Mathf.Clamp01((canvasPt.y - fieldRect.y) / Mathf.Max(1f, fieldRect.height));
            float wx = u * BioBuzzAutoPlanner.FieldSizeM - BioBuzzAutoPlanner.HalfFieldM;
            float wz = BioBuzzAutoPlanner.HalfFieldM - v * BioBuzzAutoPlanner.FieldSizeM;
            return new Vector2(wx, wz);
        }

        public BioBuzzAutoFieldCanvas()
        {
            pickingMode = PickingMode.Position;
            focusable = false;
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        }

        public void SetState(BioBuzzAutoPlanData planData, AutoTimelineAnalysis timelineAnalysis, int activeRobot, int selectedWp, float previewTime)
        {
            plan = planData;
            analysis = timelineAnalysis;
            activeRobotIndex = Mathf.Clamp(activeRobot, 0, 1);
            selectedWaypointIndex = selectedWp;
            previewTimeSec = Mathf.Clamp(previewTime, 0f, BioBuzzAutoPlanner.AutoDurationSeconds);
            MarkDirtyRepaint();
        }

        private AutoRobotRoutine GetRoutine(int robotIdx)
        {
            if (plan == null) return null;
            return robotIdx == 1 ? plan.red2 : plan.red1;
        }

        private Rect ComputeFieldRect()
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w <= 8f || h <= 8f) return new Rect(0, 0, 400, 400);
            float pad = 16f;
            float side = Mathf.Max(64f, Mathf.Min(w - pad * 2f, h - pad * 2f));
            float ox = (w - side) * 0.5f;
            float oy = (h - side) * 0.5f;
            return new Rect(ox, oy, side, side);
        }

        // World XZ -> Canvas px (Red Wall -X on Left, Blue Wall +X on Right, North +Z on Top, South -Z on Bottom)
        private Vector2 WorldToCanvas(Vector2 worldXZ)
        {
            float u = (worldXZ.x + BioBuzzAutoPlanner.HalfFieldM) / BioBuzzAutoPlanner.FieldSizeM;
            float v = (BioBuzzAutoPlanner.HalfFieldM - worldXZ.y) / BioBuzzAutoPlanner.FieldSizeM;
            return new Vector2(fieldRect.x + u * fieldRect.width, fieldRect.y + v * fieldRect.height);
        }

        private Vector2 CanvasToWorld(Vector2 canvasPt)
        {
            float u = (canvasPt.x - fieldRect.x) / Mathf.Max(1f, fieldRect.width);
            float v = (canvasPt.y - fieldRect.y) / Mathf.Max(1f, fieldRect.height);
            float wx = u * BioBuzzAutoPlanner.FieldSizeM - BioBuzzAutoPlanner.HalfFieldM;
            float wz = BioBuzzAutoPlanner.HalfFieldM - v * BioBuzzAutoPlanner.FieldSizeM;
            return BioBuzzAutoPlanner.ClampToField(new Vector2(wx, wz));
        }

        private float MetersToPixels(float meters)
        {
            return (meters / BioBuzzAutoPlanner.FieldSizeM) * fieldRect.width;
        }

        private Vector2 UnityYawToCanvasDir(float unityYawDeg)
        {
            float rad = unityYawDeg * Mathf.Deg2Rad;
            // World forward: (+sin(yaw), +cos(yaw)) in (X, Z) -> Canvas: (+sin(yaw), -cos(yaw))
            return new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
        }

        private float CanvasDirToUnityYaw(Vector2 canvasDir)
        {
            if (canvasDir.sqrMagnitude < 1e-5f) return 90f;
            // Canvas (+dx, +dy) corresponds to World (+dx, -dy)
            return Mathf.Repeat(Mathf.Atan2(canvasDir.x, -canvasDir.y) * Mathf.Rad2Deg, 360f);
        }

        // =====================================================================
        // POINTER INTERACTION (Click to Add, Drag Waypoints / Bezier Handles / Heading, Right-Click Delete)
        // =====================================================================

        private void OnPointerDown(PointerDownEvent evt)
        {
            // Commit and blur any focused numeric TextField BEFORE switching waypoint/robot selection
            panel?.focusController?.focusedElement?.Blur();
            if (plan == null) return;
            fieldRect = ComputeFieldRect();
            Vector2 p = evt.localPosition;

            if (!fieldRect.Contains(p)) return;

            AutoRobotRoutine active = GetRoutine(activeRobotIndex);

            // Right-click deletes a non-start waypoint on active robot
            if (evt.button == 1)
            {
                if (active != null && active.enabled && active.waypoints != null && active.waypoints.Count > 1)
                {
                    for (int i = active.waypoints.Count - 1; i >= 1; i--)
                    {
                        if (Vector2.Distance(WorldToCanvas(active.waypoints[i].Pos), p) <= 15f)
                        {
                            active.waypoints.RemoveAt(i);
                            if (i < active.waypoints.Count)
                            {
                                BioBuzzAutoPlanner.AutoPopulateDefaultHandles(active.waypoints[i - 1], active.waypoints[i], 0f);
                            }
                            selectedWaypointIndex = Mathf.Clamp(selectedWaypointIndex, 0, active.waypoints.Count - 1);
                            OnSelectionChanged?.Invoke(activeRobotIndex, selectedWaypointIndex);
                            OnPlanModified?.Invoke();
                            MarkDirtyRepaint();
                            evt.StopPropagation();
                            return;
                        }
                    }
                }
                return;
            }

            if (evt.button != 0) return;

            // Shift + Left-Click anywhere on the 2D field sets Custom Coordinate Origin (0, 0)
            if (evt.shiftKey)
            {
                Vector2 pickedOrigin = CanvasToFieldWorld(p);
                BioBuzzAutoPlanner.SetOriginToPose(plan, pickedOrigin, 90f, alignAxisWithHeading: false);
                OnOriginPicked?.Invoke();
                OnPlanModified?.Invoke();
                MarkDirtyRepaint();
                evt.StopPropagation();
                return;
            }

            // 1. Check heading arrow tip of currently selected waypoint
            if (active != null && active.enabled && active.waypoints != null &&
                selectedWaypointIndex >= 0 && selectedWaypointIndex < active.waypoints.Count)
            {
                AutoWaypoint sw = active.waypoints[selectedWaypointIndex];
                Vector2 wpPx = WorldToCanvas(sw.Pos);
                Vector2 arrowTip = wpPx + UnityYawToCanvasDir(sw.headingDeg) * 30f;
                if (Vector2.Distance(arrowTip, p) <= 13f)
                {
                    BeginDrag(DragTargetKind.HeadingArrow, selectedWaypointIndex, evt.pointerId);
                    evt.StopPropagation();
                    return;
                }
            }

            // 2. Check Bezier control handles (C1 / C2) on active robot
            if (active != null && active.enabled && active.waypoints != null)
            {
                for (int i = 1; i < active.waypoints.Count; i++)
                {
                    AutoWaypoint wp = active.waypoints[i];
                    if (wp.curveMode == AutoCurveMode.StraightLine) continue;

                    if (Vector2.Distance(WorldToCanvas(wp.Ctrl1), p) <= 13f)
                    {
                        selectedWaypointIndex = i;
                        OnSelectionChanged?.Invoke(activeRobotIndex, i);
                        BeginDrag(DragTargetKind.Control1, i, evt.pointerId);
                        evt.StopPropagation();
                        return;
                    }
                    if (wp.curveMode == AutoCurveMode.CubicBezier &&
                        Vector2.Distance(WorldToCanvas(wp.Ctrl2), p) <= 13f)
                    {
                        selectedWaypointIndex = i;
                        OnSelectionChanged?.Invoke(activeRobotIndex, i);
                        BeginDrag(DragTargetKind.Control2, i, evt.pointerId);
                        evt.StopPropagation();
                        return;
                    }
                }
            }

            // 3. Check waypoints of active robot
            if (active != null && active.enabled && active.waypoints != null)
            {
                for (int i = active.waypoints.Count - 1; i >= 0; i--)
                {
                    if (Vector2.Distance(WorldToCanvas(active.waypoints[i].Pos), p) <= 15f)
                    {
                        selectedWaypointIndex = i;
                        OnSelectionChanged?.Invoke(activeRobotIndex, i);
                        BeginDrag(DragTargetKind.Waypoint, i, evt.pointerId);
                        MarkDirtyRepaint();
                        evt.StopPropagation();
                        return;
                    }
                }
            }

            // 4. Check waypoints of OTHER robot to allow quick click-switching between Red 1 & Red 2
            int otherIdx = activeRobotIndex == 0 ? 1 : 0;
            AutoRobotRoutine other = GetRoutine(otherIdx);
            if (other != null && other.enabled && other.waypoints != null)
            {
                for (int i = other.waypoints.Count - 1; i >= 0; i--)
                {
                    if (Vector2.Distance(WorldToCanvas(other.waypoints[i].Pos), p) <= 14f)
                    {
                        activeRobotIndex = otherIdx;
                        selectedWaypointIndex = i;
                        OnSelectionChanged?.Invoke(activeRobotIndex, selectedWaypointIndex);
                        BeginDrag(DragTargetKind.Waypoint, i, evt.pointerId);
                        MarkDirtyRepaint();
                        evt.StopPropagation();
                        return;
                    }
                }
            }

            // 5. Empty field click -> Append a new PedroPathing Cubic Bezier waypoint on active robot!
            if (active != null && active.enabled && active.waypoints != null)
            {
                Vector2 worldPos = CanvasToWorld(p);
                var newWp = new AutoWaypoint
                {
                    x = worldPos.x,
                    z = worldPos.y,
                    curveMode = AutoCurveMode.CubicBezier,
                    headingMode = AutoHeadingMode.Linear,
                    speedScale = 0.85f,
                    intakeDuringMove = true,
                    autoAimDuringMove = true
                };

                if (active.waypoints.Count > 0)
                {
                    AutoWaypoint prev = active.waypoints[active.waypoints.Count - 1];
                    Vector2 d = worldPos - prev.Pos;
                    newWp.headingDeg = d.sqrMagnitude > 0.01f
                        ? Mathf.Repeat(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 360f)
                        : prev.headingDeg;
                    BioBuzzAutoPlanner.AutoPopulateDefaultHandles(prev, newWp, 0.14f);
                }
                else
                {
                    newWp.headingDeg = 90f;
                }

                active.waypoints.Add(newWp);
                selectedWaypointIndex = active.waypoints.Count - 1;
                OnSelectionChanged?.Invoke(activeRobotIndex, selectedWaypointIndex);
                OnPlanModified?.Invoke();
                BeginDrag(DragTargetKind.Waypoint, selectedWaypointIndex, evt.pointerId);
                MarkDirtyRepaint();
                evt.StopPropagation();
            }
        }

        private void BeginDrag(DragTargetKind kind, int wpIdx, int pointerId)
        {
            dragKind = kind;
            dragWpIndex = wpIdx;
            activePointerId = pointerId;
            this.CapturePointer(pointerId);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (dragKind == DragTargetKind.None || plan == null) return;
            if (activePointerId >= 0 && evt.pointerId != activePointerId) return;

            fieldRect = ComputeFieldRect();
            AutoRobotRoutine active = GetRoutine(activeRobotIndex);
            if (active == null || active.waypoints == null || dragWpIndex < 0 || dragWpIndex >= active.waypoints.Count)
            {
                return;
            }

            AutoWaypoint wp = active.waypoints[dragWpIndex];
            Vector2 p = evt.localPosition;

            if (dragKind == DragTargetKind.Waypoint)
            {
                Vector2 nextWorld = CanvasToWorld(p);
                Vector2 delta = nextWorld - wp.Pos;
                wp.x = nextWorld.x;
                wp.z = nextWorld.y;

                // Keep adjacent Bezier handles smoothly attached while dragging a waypoint
                if (dragWpIndex > 0)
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
                if (dragWpIndex + 1 < active.waypoints.Count)
                {
                    AutoWaypoint nxt = active.waypoints[dragWpIndex + 1];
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
            }
            else if (dragKind == DragTargetKind.Control1)
            {
                Vector2 w = CanvasToWorld(p);
                wp.ctrl1X = w.x;
                wp.ctrl1Z = w.y;
                if (wp.curveMode == AutoCurveMode.QuadraticBezier)
                {
                    wp.ctrl2X = w.x;
                    wp.ctrl2Z = w.y;
                }
            }
            else if (dragKind == DragTargetKind.Control2)
            {
                Vector2 w = CanvasToWorld(p);
                wp.ctrl2X = w.x;
                wp.ctrl2Z = w.y;
            }
            else if (dragKind == DragTargetKind.HeadingArrow)
            {
                Vector2 wpPx = WorldToCanvas(wp.Pos);
                Vector2 dir = p - wpPx;
                if (dir.sqrMagnitude > 16f)
                {
                    wp.headingDeg = Mathf.Round(CanvasDirToUnityYaw(dir));
                }
            }

            OnPlanModified?.Invoke();
            MarkDirtyRepaint();
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (activePointerId >= 0 && evt.pointerId == activePointerId)
            {
                if (this.HasPointerCapture(activePointerId))
                {
                    this.ReleasePointer(activePointerId);
                }
                dragKind = DragTargetKind.None;
                dragWpIndex = -1;
                activePointerId = -1;
            }
        }

        private void OnPointerCaptureOut(PointerCaptureOutEvent evt)
        {
            dragKind = DragTargetKind.None;
            dragWpIndex = -1;
            activePointerId = -1;
        }

        // =====================================================================
        // VECTOR RENDERING (Painter2D — 12x12 ft Official Field + Bezier Curves + Live Ghosts)
        // =====================================================================

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            fieldRect = ComputeFieldRect();
            Painter2D p = mgc.painter2D;
            if (p == null) return;

            DrawArenaBase(p);

            if (plan == null) return;

            DrawCoordinateOriginGizmo(p);

            // Draw inactive robot path underneath, active robot path on top
            int backIdx = activeRobotIndex == 0 ? 1 : 0;
            DrawRobotPath(p, GetRoutine(backIdx), backIdx, isActive: false);
            DrawRobotPath(p, GetRoutine(activeRobotIndex), activeRobotIndex, isActive: true);

            // Draw detected 2D collision conflict rings
            if (analysis.HasConflict)
            {
                for (int i = 0; i < analysis.Conflicts.Count; i++)
                {
                    Vector2 cp = WorldToCanvas(analysis.Conflicts[i].Midpoint);
                    DrawConflictMarker(p, cp);
                }
            }

            // Draw live scrubbed 2D true-scale robot footprints along 0..30s timeline
            DrawRobotGhost(p, plan.red1, previewTimeSec, new Color(0.94f, 0.27f, 0.27f, 0.92f));
            DrawRobotGhost(p, plan.red2, previewTimeSec, new Color(0.96f, 0.62f, 0.04f, 0.92f));

            // Draw true-scale chassis + front scoop outline at the currently selected waypoint
            // so users see exact wall/Flower clearance while dragging or typing coordinates!
            DrawSelectedWaypointFootprint(p, GetRoutine(activeRobotIndex));
        }

        private void DrawCoordinateOriginGizmo(Painter2D p)
        {
            if (plan == null) return;
            Vector2 orgPx = WorldToCanvas(new Vector2(plan.originWorldX, plan.originWorldZ));
            float rad = plan.originHeadingOffsetDeg * Mathf.Deg2Rad;
            // Standard East (+X) in canvas is (+1, 0); Standard North (+Y) in canvas is (0, -1).
            // Rotating CCW by rad in field frame maps custom +X to (cos, -sin) and custom +Y to (-sin, -cos).
            Vector2 xDir = new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad));
            Vector2 yDir = new Vector2(-Mathf.Sin(rad), -Mathf.Cos(rad));

            float axisLen = 28f;
            Vector2 xTip = orgPx + xDir * axisLen;
            Vector2 yTip = orgPx + yDir * axisLen;

            // +X axis (warm red-orange)
            DrawOriginAxisArrow(p, orgPx, xTip, xDir, new Color(0.98f, 0.42f, 0.36f, 0.95f));
            // +Y axis (bright mint-cyan)
            DrawOriginAxisArrow(p, orgPx, yTip, yDir, new Color(0.20f, 0.90f, 0.65f, 0.95f));

            // Origin ring (0, 0)
            FillCircle(p, orgPx, 5.2f, new Color(0.06f, 0.09f, 0.14f, 0.95f));
            StrokeCircle(p, orgPx, 5.2f, new Color(0.99f, 0.95f, 0.55f, 0.98f), 2.2f);
            FillCircle(p, orgPx, 2.0f, new Color(0.99f, 0.95f, 0.55f, 1f));
        }

        private static void DrawOriginAxisArrow(Painter2D p, Vector2 origin, Vector2 tip, Vector2 dir, Color col)
        {
            Vector2 perp = new Vector2(-dir.y, dir.x);
            p.strokeColor = col;
            p.lineWidth = 2.4f;
            DrawLine(p, origin, tip);
            p.BeginPath();
            p.MoveTo(tip - dir * 6.5f + perp * 4.0f);
            p.LineTo(tip);
            p.LineTo(tip - dir * 6.5f - perp * 4.0f);
            p.Stroke();
        }

        private void DrawSelectedWaypointFootprint(Painter2D p, AutoRobotRoutine routine)
        {
            if (routine == null || !routine.enabled || routine.waypoints == null) return;
            if (selectedWaypointIndex < 0 || selectedWaypointIndex >= routine.waypoints.Count) return;

            AutoWaypoint wp = routine.waypoints[selectedWaypointIndex];
            Vector2 center = WorldToCanvas(wp.Pos);
            Vector2 fwd = UnityYawToCanvasDir(wp.headingDeg);
            Vector2 right = new Vector2(-fwd.y, fwd.x);

            float halfW = MetersToPixels(0.185f);
            float frontL = MetersToPixels(0.220f);
            float rearL = MetersToPixels(0.195f);

            Vector2 fl = center + fwd * frontL - right * halfW;
            Vector2 fr = center + fwd * frontL + right * halfW;
            Vector2 br = center - fwd * rearL + right * halfW;
            Vector2 bl = center - fwd * rearL - right * halfW;

            p.strokeColor = new Color(1f, 1f, 1f, 0.55f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(fl); p.LineTo(fr); p.LineTo(br); p.LineTo(bl);
            p.ClosePath();
            p.Stroke();

            // Front scoop reach bracket (+11 cm ahead of front bumper) so Flower alignment is unmistakable
            float scoopW = MetersToPixels(0.095f);
            float scoopReach = MetersToPixels(0.320f);
            Vector2 sL0 = center + fwd * frontL - right * scoopW;
            Vector2 sR0 = center + fwd * frontL + right * scoopW;
            Vector2 sL1 = center + fwd * scoopReach - right * scoopW;
            Vector2 sR1 = center + fwd * scoopReach + right * scoopW;

            p.strokeColor = new Color(0.22f, 0.90f, 0.52f, 0.72f);
            p.lineWidth = 1.8f;
            p.BeginPath();
            p.MoveTo(sL0); p.LineTo(sL1); p.LineTo(sR1); p.LineTo(sR0);
            p.Stroke();
        }

        private void DrawArenaBase(Painter2D p)
        {
            float tilePx = fieldRect.width / 6f;

            // 6x6 EVA Foam Tiles checkerboard
            for (int gx = 0; gx < 6; gx++)
            {
                for (int gy = 0; gy < 6; gy++)
                {
                    bool alt = ((gx + gy) & 1) == 0;
                    p.fillColor = alt ? new Color(0.14f, 0.17f, 0.24f, 1f) : new Color(0.17f, 0.20f, 0.28f, 1f);
                    FillRect(p, fieldRect.x + gx * tilePx, fieldRect.y + gy * tilePx, tilePx, tilePx);
                }
            }

            // Red Garden (Tile A1: bottom-left) & Blue Garden (Tile F6: top-right)
            p.fillColor = new Color(0.86f, 0.15f, 0.22f, 0.22f);
            FillRect(p, fieldRect.x, fieldRect.y + 5f * tilePx, tilePx, tilePx);
            StrokeRect(p, fieldRect.x + 1f, fieldRect.y + 5f * tilePx + 1f, tilePx - 2f, tilePx - 2f, new Color(0.94f, 0.27f, 0.27f, 0.72f), 2f);

            p.fillColor = new Color(0.15f, 0.45f, 0.92f, 0.22f);
            FillRect(p, fieldRect.x + 5f * tilePx, fieldRect.y, tilePx, tilePx);
            StrokeRect(p, fieldRect.x + 5f * tilePx + 1f, fieldRect.y + 1f, tilePx - 2f, tilePx - 2f, new Color(0.23f, 0.56f, 0.98f, 0.72f), 2f);

            // Red Loading Zone / Auto Park (Tile A5: gx=0, gy=1) & Blue Loading Zone (Tile F2: gx=5, gy=4)
            p.fillColor = new Color(0.96f, 0.32f, 0.18f, 0.20f);
            FillRect(p, fieldRect.x, fieldRect.y + 1f * tilePx, tilePx, tilePx);
            StrokeRect(p, fieldRect.x + 2f, fieldRect.y + 1f * tilePx + 2f, tilePx - 4f, tilePx - 4f, new Color(0.98f, 0.45f, 0.25f, 0.85f), 2.5f);

            p.fillColor = new Color(0.18f, 0.52f, 0.96f, 0.20f);
            FillRect(p, fieldRect.x + 5f * tilePx, fieldRect.y + 4f * tilePx, tilePx, tilePx);
            StrokeRect(p, fieldRect.x + 5f * tilePx + 2f, fieldRect.y + 4f * tilePx + 2f, tilePx - 4f, tilePx - 4f, new Color(0.32f, 0.65f, 1f, 0.85f), 2.5f);

            // Subtle 6x6 grid lines
            p.strokeColor = new Color(1f, 1f, 1f, 0.10f);
            p.lineWidth = 1f;
            for (int i = 1; i < 6; i++)
            {
                DrawLine(p, new Vector2(fieldRect.x + i * tilePx, fieldRect.y), new Vector2(fieldRect.x + i * tilePx, fieldRect.yMax));
                DrawLine(p, new Vector2(fieldRect.x, fieldRect.y + i * tilePx), new Vector2(fieldRect.xMax, fieldRect.y + i * tilePx));
            }

            // Center line
            p.strokeColor = new Color(1f, 1f, 1f, 0.24f);
            p.lineWidth = 1.8f;
            DrawLine(p, new Vector2(fieldRect.center.x, fieldRect.y), new Vector2(fieldRect.center.x, fieldRect.yMax));

            // Center A-Frame & Dual Hive obstacle footprint
            Vector2 afTL = WorldToCanvas(new Vector2(-0.63f, 0.50f));
            Vector2 afBR = WorldToCanvas(new Vector2(0.63f, -0.50f));
            float afW = afBR.x - afTL.x;
            float afH = afBR.y - afTL.y;
            p.fillColor = new Color(0.06f, 0.08f, 0.13f, 0.78f);
            FillRect(p, afTL.x, afTL.y, afW, afH);
            StrokeRect(p, afTL.x, afTL.y, afW, afH, new Color(0.65f, 0.72f, 0.82f, 0.75f), 2f);

            // Red Hive (left half of center) & Blue Hive (right half of center)
            p.fillColor = new Color(0.88f, 0.18f, 0.24f, 0.55f);
            FillRect(p, afTL.x + 5f, afTL.y + 6f, afW * 0.44f, afH - 12f);
            p.fillColor = new Color(0.16f, 0.46f, 0.94f, 0.55f);
            FillRect(p, afTL.x + afW * 0.56f - 5f, afTL.y + 6f, afW * 0.44f, afH - 12f);

            // 4 Official Flowers (A3, B6, E1, F4)
            Vector2[] flowers =
            {
                new Vector2(-1.7138f, -0.3048f),
                new Vector2(-0.9144f,  1.7138f),
                new Vector2( 0.9144f, -1.7138f),
                new Vector2( 1.7138f,  0.3048f)
            };
            float fRad = Mathf.Max(6.5f, MetersToPixels(0.11f));
            for (int i = 0; i < flowers.Length; i++)
            {
                Vector2 fp = WorldToCanvas(flowers[i]);
                FillCircle(p, fp, fRad, new Color(0.13f, 0.77f, 0.37f, 0.92f));
                FillCircle(p, fp, fRad * 0.52f, new Color(0.98f, 0.80f, 0.08f, 0.96f));
                StrokeCircle(p, fp, fRad, new Color(0.05f, 0.35f, 0.18f, 1f), 1.6f);
            }

            // Red & Blue Garden wall-row Pollen balls (exact BioBuzzArena starting positions)
            float ballRad = Mathf.Max(3.4f, MetersToPixels(0.036f));
            float[] redGardenXs = { -1.7638f, -1.6877f, -1.6116f, -1.5354f };
            float[] blueGardenXs = { 1.7638f, 1.6877f, 1.6116f, 1.5354f };
            for (int i = 0; i < 4; i++)
            {
                Vector2 rp = WorldToCanvas(new Vector2(redGardenXs[i], -1.7738f));
                FillCircle(p, rp, ballRad, new Color(0.98f, 0.82f, 0.12f, 0.92f));
                StrokeCircle(p, rp, ballRad, new Color(0.25f, 0.18f, 0.02f, 0.9f), 1.0f);

                Vector2 bp = WorldToCanvas(new Vector2(blueGardenXs[i], 1.7738f));
                FillCircle(p, bp, ballRad, new Color(0.98f, 0.82f, 0.12f, 0.92f));
                StrokeCircle(p, bp, ballRad, new Color(0.25f, 0.18f, 0.02f, 0.9f), 1.0f);
            }

            // Perimeter walls (Red wall highlighted on Left, Blue wall on Right)
            StrokeRect(p, fieldRect.x, fieldRect.y, fieldRect.width, fieldRect.height, new Color(0.70f, 0.76f, 0.85f, 0.85f), 2.5f);
            p.strokeColor = new Color(0.94f, 0.24f, 0.28f, 0.95f);
            p.lineWidth = 4.5f;
            DrawLine(p, new Vector2(fieldRect.x, fieldRect.y), new Vector2(fieldRect.x, fieldRect.yMax));
            p.strokeColor = new Color(0.22f, 0.54f, 0.98f, 0.95f);
            DrawLine(p, new Vector2(fieldRect.xMax, fieldRect.y), new Vector2(fieldRect.xMax, fieldRect.yMax));
        }

        private void DrawRobotPath(Painter2D p, AutoRobotRoutine routine, int robotIdx, bool isActive)
        {
            if (routine == null || !routine.enabled || routine.waypoints == null || routine.waypoints.Count == 0) return;

            Color mainCol = robotIdx == 0
                ? (isActive ? new Color(0.96f, 0.25f, 0.32f, 1f) : new Color(0.96f, 0.25f, 0.32f, 0.45f))
                : (isActive ? new Color(0.98f, 0.68f, 0.10f, 1f) : new Color(0.98f, 0.68f, 0.10f, 0.45f));

            // 1. Draw Bezier path segments
            for (int i = 1; i < routine.waypoints.Count; i++)
            {
                AutoWaypoint prev = routine.waypoints[i - 1];
                AutoWaypoint next = routine.waypoints[i];
                bool segSelected = isActive && i == selectedWaypointIndex;

                // Subtle glow under selected segment
                if (segSelected)
                {
                    p.strokeColor = new Color(mainCol.r, mainCol.g, mainCol.b, 0.28f);
                    p.lineWidth = 9f;
                    StrokeCurve(p, prev, next);
                }

                p.strokeColor = mainCol;
                p.lineWidth = segSelected ? 4.2f : (isActive ? 3.2f : 2.2f);
                StrokeCurve(p, prev, next);

                // Direction chevron at curve midpoint t=0.52
                Vector2 midW = BioBuzzAutoPlanner.EvaluateSegment(prev, next, 0.52f);
                Vector2 tanW = BioBuzzAutoPlanner.EvaluateTangent(prev, next, 0.52f);
                if (tanW.sqrMagnitude > 1e-5f)
                {
                    Vector2 midPx = WorldToCanvas(midW);
                    Vector2 dirPx = new Vector2(tanW.x, -tanW.y).normalized;
                    Vector2 perpPx = new Vector2(-dirPx.y, dirPx.x);
                    p.strokeColor = Color.white;
                    p.lineWidth = isActive ? 2.2f : 1.5f;
                    p.BeginPath();
                    p.MoveTo(midPx - dirPx * 7f + perpPx * 5.5f);
                    p.LineTo(midPx + dirPx * 3f);
                    p.LineTo(midPx - dirPx * 7f - perpPx * 5.5f);
                    p.Stroke();
                }

                // Draw Bezier control handles & tangent arms for active robot
                if (isActive && next.curveMode != AutoCurveMode.StraightLine)
                {
                    Vector2 aPx = WorldToCanvas(prev.Pos);
                    Vector2 bPx = WorldToCanvas(next.Pos);
                    Vector2 c1Px = WorldToCanvas(next.Ctrl1);
                    Vector2 c2Px = WorldToCanvas(next.Ctrl2);

                    p.strokeColor = new Color(0.22f, 0.74f, 0.97f, segSelected ? 0.85f : 0.40f);
                    p.lineWidth = segSelected ? 1.8f : 1.2f;
                    if (next.curveMode == AutoCurveMode.QuadraticBezier)
                    {
                        DrawLine(p, aPx, c1Px);
                        DrawLine(p, bPx, c1Px);
                        DrawHandleDot(p, c1Px, segSelected);
                    }
                    else
                    {
                        DrawLine(p, aPx, c1Px);
                        DrawLine(p, bPx, c2Px);
                        DrawHandleDot(p, c1Px, segSelected);
                        DrawHandleDot(p, c2Px, segSelected);
                    }
                }
            }

            // 2. Draw Waypoints, Action Badges & Heading Arrows
            for (int i = 0; i < routine.waypoints.Count; i++)
            {
                AutoWaypoint wp = routine.waypoints[i];
                Vector2 wpPx = WorldToCanvas(wp.Pos);
                bool sel = isActive && i == selectedWaypointIndex;

                // Heading direction arrow
                Vector2 hDir = UnityYawToCanvasDir(wp.headingDeg);
                float arrowLen = sel ? 30f : 20f;
                Vector2 tip = wpPx + hDir * arrowLen;
                p.strokeColor = sel ? new Color(0.98f, 0.84f, 0.16f, 1f) : new Color(1f, 1f, 1f, isActive ? 0.78f : 0.35f);
                p.lineWidth = sel ? 2.8f : 1.8f;
                DrawLine(p, wpPx, tip);
                if (sel)
                {
                    FillCircle(p, tip, 5.5f, new Color(0.98f, 0.84f, 0.16f, 1f));
                    StrokeCircle(p, tip, 5.5f, new Color(0.08f, 0.10f, 0.16f, 1f), 1.5f);
                }

                // Node body
                float r = sel ? 10.5f : (i == 0 ? 9f : 7.5f);
                if (sel)
                {
                    FillCircle(p, wpPx, r + 4.5f, new Color(1f, 1f, 1f, 0.25f));
                }
                FillCircle(p, wpPx, r, i == 0 ? new Color(0.08f, 0.12f, 0.20f, 1f) : mainCol);
                StrokeCircle(p, wpPx, r, sel ? Color.white : (i == 0 ? mainCol : new Color(0.08f, 0.10f, 0.16f, 1f)), sel ? 2.6f : 2.0f);

                // Action badges around waypoint node (Fire = Gold, Wait = Cyan, Scoop Down = Green, Scoop Up = Purple)
                if (wp.fireAtPoint)
                {
                    FillCircle(p, wpPx + new Vector2(r + 3f, -r - 1f), 4.2f, new Color(1f, 0.82f, 0.12f, 1f));
                }
                if (wp.waitSeconds > 0.05f)
                {
                    FillCircle(p, wpPx + new Vector2(-r - 3f, -r - 1f), 3.8f, new Color(0.22f, 0.80f, 0.98f, 1f));
                }
                bool anyScoopDown = wp.pointScoopAction == AutoScoopAction.Down || (i > 0 && wp.moveScoopAction == AutoScoopAction.Down);
                bool anyScoopUp = wp.pointScoopAction == AutoScoopAction.Up || (i > 0 && wp.moveScoopAction == AutoScoopAction.Up);
                if (anyScoopDown)
                {
                    FillCircle(p, wpPx + new Vector2(0f, r + 4f), 3.8f, new Color(0.18f, 0.84f, 0.44f, 1f));
                }
                else if (anyScoopUp)
                {
                    FillCircle(p, wpPx + new Vector2(0f, r + 4f), 3.8f, new Color(0.75f, 0.52f, 0.99f, 1f));
                }
            }
        }

        private void DrawRobotGhost(Painter2D p, AutoRobotRoutine routine, float timeSec, Color tint)
        {
            AutoSamplePose pose = BioBuzzAutoPlanner.SampleRoutineAtTime(routine, timeSec);
            if (!pose.Active) return;

            Vector2 center = WorldToCanvas(pose.Pos);
            Vector2 fwd = UnityYawToCanvasDir(pose.YawDeg);
            Vector2 right = new Vector2(-fwd.y, fwd.x);

            // True-scale ~37 cm x 41 cm FTC robot footprint
            float halfW = MetersToPixels(0.185f);
            float halfL = MetersToPixels(0.205f);

            Vector2 fl = center + fwd * halfL - right * halfW;
            Vector2 fr = center + fwd * halfL + right * halfW;
            Vector2 br = center - fwd * halfL + right * halfW;
            Vector2 bl = center - fwd * halfL - right * halfW;

            p.fillColor = new Color(tint.r, tint.g, tint.b, 0.28f);
            p.BeginPath();
            p.MoveTo(fl); p.LineTo(fr); p.LineTo(br); p.LineTo(bl);
            p.ClosePath();
            p.Fill();

            p.strokeColor = tint;
            p.lineWidth = 2.6f;
            p.BeginPath();
            p.MoveTo(fl); p.LineTo(fr); p.LineTo(br); p.LineTo(bl);
            p.ClosePath();
            p.Stroke();

            // Highlight front intake edge in bright white/gold
            p.strokeColor = pose.IsFiring ? new Color(1f, 0.86f, 0.15f, 1f) : Color.white;
            p.lineWidth = 3.5f;
            DrawLine(p, fl, fr);

            // Show deployed Flower Scoop reach bracket during 2D timeline preview
            if (pose.IsScoopDown)
            {
                float scoopLen = MetersToPixels(0.11f);
                float scoopHalfW = MetersToPixels(0.088f);
                Vector2 sbl = center + fwd * halfL - right * scoopHalfW;
                Vector2 sbr = center + fwd * halfL + right * scoopHalfW;
                Vector2 sfl = center + fwd * (halfL + scoopLen) - right * scoopHalfW;
                Vector2 sfr = center + fwd * (halfL + scoopLen) + right * scoopHalfW;
                p.strokeColor = new Color(0.22f, 0.92f, 0.50f, 0.92f);
                p.lineWidth = 2.0f;
                p.BeginPath();
                p.MoveTo(sbl); p.LineTo(sfl); p.LineTo(sfr); p.LineTo(sbr);
                p.Stroke();
            }

            // Firing indicator line toward Red Hive
            if (pose.IsFiring)
            {
                Vector2 redHivePx = WorldToCanvas(new Vector2(-0.18f, -0.18f));
                p.strokeColor = new Color(1f, 0.85f, 0.15f, 0.85f);
                p.lineWidth = 2.2f;
                DrawLine(p, center, redHivePx);
            }
        }

        private void DrawConflictMarker(Painter2D p, Vector2 pt)
        {
            float rad = MetersToPixels(BioBuzzAutoPlanner.RobotCollisionRadiusM);
            FillCircle(p, pt, rad, new Color(0.95f, 0.12f, 0.18f, 0.26f));
            StrokeCircle(p, pt, rad, new Color(1f, 0.22f, 0.26f, 0.96f), 2.5f);
            p.strokeColor = Color.white;
            p.lineWidth = 2.4f;
            DrawLine(p, pt + new Vector2(-6f, -6f), pt + new Vector2(6f, 6f));
            DrawLine(p, pt + new Vector2(6f, -6f), pt + new Vector2(-6f, 6f));
        }

        private void DrawHandleDot(Painter2D p, Vector2 pt, bool emphasized)
        {
            float r = emphasized ? 6.2f : 4.6f;
            FillCircle(p, pt, r, new Color(0.14f, 0.76f, 0.98f, emphasized ? 1f : 0.65f));
            StrokeCircle(p, pt, r, new Color(0.06f, 0.10f, 0.16f, 1f), 1.5f);
        }

        private void StrokeCurve(Painter2D p, AutoWaypoint prev, AutoWaypoint next)
        {
            const int steps = 28;
            p.BeginPath();
            p.MoveTo(WorldToCanvas(prev.Pos));
            for (int s = 1; s <= steps; s++)
            {
                p.LineTo(WorldToCanvas(BioBuzzAutoPlanner.EvaluateSegment(prev, next, s / (float)steps)));
            }
            p.Stroke();
        }

        private static void DrawLine(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void FillRect(Painter2D p, float x, float y, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        private static void StrokeRect(Painter2D p, float x, float y, float w, float h, Color col, float lw)
        {
            p.strokeColor = col;
            p.lineWidth = lw;
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Stroke();
        }

        private static void FillCircle(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void StrokeCircle(Painter2D p, Vector2 c, float r, Color col, float lw)
        {
            p.strokeColor = col;
            p.lineWidth = lw;
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.ClosePath();
            p.Stroke();
        }
    }
}
