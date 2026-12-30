using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Game
{
    public enum AutoCurveMode
    {
        CubicBezier = 0,
        QuadraticBezier = 1,
        StraightLine = 2
    }

    public enum AutoHeadingMode
    {
        Linear = 0,
        Tangent = 1,
        Constant = 2
    }

    public enum AutoScoopAction
    {
        Keep = 0, // Hold current scoop state (no auto-deploy or auto-retract)
        Down = 1, // Deploy scoop
        Up = 2    // Retract scoop
    }

    public enum AutoOriginPreset
    {
        BottomLeftPedro = 0, // SW corner (-72", -72"): standard PedroPathing 0..144 in
        FieldCenter = 1,     // Center (0, 0): FTC official / RoadRunner -72..+72 in
        TopLeft = 2,         // NW corner (-72", +72")
        BottomRight = 3,     // SE corner (+72", -72")
        TopRight = 4,        // NE corner (+72", +72")
        Custom = 5           // User-defined origin position and axis rotation
    }

    [Serializable]
    public class AutoWaypoint
    {
        public float x;
        public float z;
        public float headingDeg = 90f;

        // Curve leading INTO this waypoint from previous waypoint
        public AutoCurveMode curveMode = AutoCurveMode.CubicBezier;
        public AutoHeadingMode headingMode = AutoHeadingMode.Linear;
        public float ctrl1X;
        public float ctrl1Z;
        public float ctrl2X;
        public float ctrl2Z;
        public float speedScale = 0.85f;

        // Parallel actions while traversing the curve INTO this waypoint
        public bool intakeDuringMove = true;
        public AutoScoopAction moveScoopAction = AutoScoopAction.Keep;
        public bool autoAimDuringMove = true;

        // Dwell / stop actions upon arriving at this waypoint
        public float waitSeconds = 0f;
        public bool fireAtPoint = false;
        public float fireDurationSeconds = 1.5f;
        public bool outtakeAtPoint = false;
        public float outtakeDurationSeconds = 0.5f;
        public AutoScoopAction pointScoopAction = AutoScoopAction.Keep;

        public Vector2 Pos => new Vector2(x, z);
        public Vector2 Ctrl1 => new Vector2(ctrl1X, ctrl1Z);
        public Vector2 Ctrl2 => new Vector2(ctrl2X, ctrl2Z);

        public const float StandaloneScoopActuationSeconds = 0.25f;

        public float TotalDwellSeconds
        {
            get
            {
                float d = Mathf.Max(0f, waitSeconds);
                if (fireAtPoint) d += Mathf.Clamp(fireDurationSeconds, 0.25f, 8f);
                if (outtakeAtPoint) d += Mathf.Clamp(outtakeDurationSeconds, 0.2f, 5f);
                if (d < 0.005f && pointScoopAction != AutoScoopAction.Keep)
                {
                    d = StandaloneScoopActuationSeconds;
                }
                return d;
            }
        }

        public AutoWaypoint Clone()
        {
            return (AutoWaypoint)MemberwiseClone();
        }
    }

    [Serializable]
    public class AutoRobotRoutine
    {
        public bool enabled = true;
        public VespaRobotVariant robotVariant = VespaRobotVariant.VespaGen2Tornado;
        public float startDelaySeconds = 0f;
        public List<AutoWaypoint> waypoints = new List<AutoWaypoint>();

        public AutoRobotRoutine Clone()
        {
            var copy = new AutoRobotRoutine
            {
                enabled = enabled,
                robotVariant = robotVariant,
                startDelaySeconds = startDelaySeconds,
                waypoints = new List<AutoWaypoint>(waypoints.Count)
            };
            for (int i = 0; i < waypoints.Count; i++)
            {
                copy.waypoints.Add(waypoints[i].Clone());
            }
            return copy;
        }
    }

    [Serializable]
    public class BioBuzzAutoPlanData
    {
        public int version = 1;
        public string planName = "19705 Dual 8-Ball Hive Tip";
        public AutoOriginPreset originPreset = AutoOriginPreset.BottomLeftPedro;
        public float originWorldX = -1.8288f;
        public float originWorldZ = -1.8288f;
        public float originHeadingOffsetDeg = 0f;
        public AutoRobotRoutine red1 = new AutoRobotRoutine();
        public AutoRobotRoutine red2 = new AutoRobotRoutine();

        public BioBuzzAutoPlanData Clone()
        {
            return new BioBuzzAutoPlanData
            {
                version = version,
                planName = planName,
                originPreset = originPreset,
                originWorldX = originWorldX,
                originWorldZ = originWorldZ,
                originHeadingOffsetDeg = originHeadingOffsetDeg,
                red1 = red1 != null ? red1.Clone() : new AutoRobotRoutine(),
                red2 = red2 != null ? red2.Clone() : new AutoRobotRoutine()
            };
        }
    }

    public struct AutoSamplePose
    {
        public bool Active;
        public Vector2 Pos;
        public float YawDeg;
        public int WaypointIndex;
        public bool IsWaiting;
        public bool IsFiring;
        public bool IsIntaking;
        public bool IsScoopDown;
        public bool Finished;
    }

    public struct AutoCollisionConflict
    {
        public float TimeSec;
        public Vector2 Midpoint;
        public float CenterDistanceM;
    }

    public struct AutoTimelineAnalysis
    {
        public float Red1DurationSec;
        public float Red2DurationSec;
        public float MinClearanceM;
        public float FirstConflictTimeSec;
        public List<AutoCollisionConflict> Conflicts;
        public bool HasConflict => Conflicts != null && Conflicts.Count > 0;
    }

    /// <summary>
    /// PedroPathing-compatible Bezier curve math, 30-second timeline kinematics & dual-robot
    /// collision predictor, preset factory, PlayerPrefs JSON store, and PedroPathing Java exporter.
    /// </summary>
    public static class BioBuzzAutoPlanner
    {
        public const float AutoDurationSeconds = 30f;
        public const float HalfFieldM = 1.8288f;
        public const float FieldSizeM = 3.6576f;
        public const float TileSizeM = 0.6096f;
        public const float RobotSafeClampM = 1.665f; // Allows chassis flush against walls & Flowers for Garden/Flower pickup
        public const float RobotCollisionRadiusM = 0.225f; // ~45 cm diagonal envelope per FTC 18-in robot
        public const float RobotCollisionThresholdM = 0.44f;
        public const float MetersToInches = 1f / 0.0254f;

        private const string PlanPrefsKey = "BioBuzzSim_AutoPlanJson_v3";

        public static float GetNominalMaxSpeedMps(VespaRobotVariant variant)
        {
            switch (variant)
            {
                case VespaRobotVariant.VespaGen2Tornado: return 2.16f;
                case VespaRobotVariant.VespaRi3D: return 2.34f;
                default: return 2.28f;
            }
        }

        public static Vector2 ClampToField(Vector2 p)
        {
            return new Vector2(
                Mathf.Clamp(p.x, -RobotSafeClampM, RobotSafeClampM),
                Mathf.Clamp(p.y, -RobotSafeClampM, RobotSafeClampM));
        }

        // Exact PedroPathing coordinate conversion (0..144 in; 0 deg = +X toward Blue, +90 deg = +Z North)
        public static Vector2 WorldToPedroInches(Vector2 worldXZ)
        {
            return new Vector2(
                (worldXZ.x + HalfFieldM) * MetersToInches,
                (worldXZ.y + HalfFieldM) * MetersToInches);
        }

        public static Vector2 PedroInchesToWorld(Vector2 pedroIn)
        {
            float wx = pedroIn.x / MetersToInches - HalfFieldM;
            float wz = pedroIn.y / MetersToInches - HalfFieldM;
            return ClampToField(new Vector2(wx, wz));
        }

        public static float UnityYawToPedroHeadingDeg(float unityYawDeg)
        {
            if (!float.IsFinite(unityYawDeg)) return 0f;
            return Mathf.DeltaAngle(0f, 90f - unityYawDeg);
        }

        public static float PedroHeadingToUnityYawDeg(float pedroDeg)
        {
            if (!float.IsFinite(pedroDeg)) return 0f;
            return Mathf.Repeat(90f - pedroDeg, 360f);
        }

        public static Vector2 GetPresetOriginWorld(AutoOriginPreset preset)
        {
            switch (preset)
            {
                case AutoOriginPreset.FieldCenter: return Vector2.zero;
                case AutoOriginPreset.TopLeft:     return new Vector2(-HalfFieldM,  HalfFieldM);
                case AutoOriginPreset.BottomRight: return new Vector2( HalfFieldM, -HalfFieldM);
                case AutoOriginPreset.TopRight:    return new Vector2( HalfFieldM,  HalfFieldM);
                case AutoOriginPreset.BottomLeftPedro:
                default:                           return new Vector2(-HalfFieldM, -HalfFieldM);
            }
        }

        public static void ApplyOriginPreset(BioBuzzAutoPlanData plan, AutoOriginPreset preset)
        {
            if (plan == null) return;
            plan.originPreset = preset;
            if (preset != AutoOriginPreset.Custom)
            {
                Vector2 org = GetPresetOriginWorld(preset);
                plan.originWorldX = org.x;
                plan.originWorldZ = org.y;
                plan.originHeadingOffsetDeg = 0f;
            }
            SanitizeOrigin(plan);
        }

        public static void SetOriginToPose(BioBuzzAutoPlanData plan, Vector2 worldXZ, float unityYawDeg, bool alignAxisWithHeading)
        {
            if (plan == null) return;
            plan.originPreset = AutoOriginPreset.Custom;
            plan.originWorldX = SafeClamp(worldXZ.x, -HalfFieldM, HalfFieldM, -HalfFieldM);
            plan.originWorldZ = SafeClamp(worldXZ.y, -HalfFieldM, HalfFieldM, -HalfFieldM);
            if (alignAxisWithHeading)
            {
                plan.originHeadingOffsetDeg = UnityYawToPedroHeadingDeg(unityYawDeg);
            }
            SanitizeOrigin(plan);
        }

        public static void CopyOrigin(BioBuzzAutoPlanData from, BioBuzzAutoPlanData to)
        {
            if (from == null || to == null) return;
            to.originPreset = from.originPreset;
            to.originWorldX = from.originWorldX;
            to.originWorldZ = from.originWorldZ;
            to.originHeadingOffsetDeg = from.originHeadingOffsetDeg;
            SanitizeOrigin(to);
        }

        public static void SanitizeOrigin(BioBuzzAutoPlanData plan)
        {
            if (plan == null) return;
            int p = (int)plan.originPreset;
            if (p < 0 || p > (int)AutoOriginPreset.Custom)
            {
                plan.originPreset = AutoOriginPreset.BottomLeftPedro;
            }
            if (plan.originPreset != AutoOriginPreset.Custom)
            {
                Vector2 org = GetPresetOriginWorld(plan.originPreset);
                plan.originWorldX = org.x;
                plan.originWorldZ = org.y;
            }
            else
            {
                plan.originWorldX = SafeClamp(plan.originWorldX, -HalfFieldM, HalfFieldM, -HalfFieldM);
                plan.originWorldZ = SafeClamp(plan.originWorldZ, -HalfFieldM, HalfFieldM, -HalfFieldM);
            }
            plan.originHeadingOffsetDeg = float.IsFinite(plan.originHeadingOffsetDeg)
                ? Mathf.DeltaAngle(0f, plan.originHeadingOffsetDeg)
                : 0f;
        }

        public static Vector2 WorldToCustomInches(BioBuzzAutoPlanData plan, Vector2 worldXZ)
        {
            if (plan == null) return WorldToPedroInches(worldXZ);
            float dx = (worldXZ.x - plan.originWorldX) * MetersToInches;
            float dy = (worldXZ.y - plan.originWorldZ) * MetersToInches;
            float rad = plan.originHeadingOffsetDeg * Mathf.Deg2Rad;
            if (Mathf.Abs(rad) < 1e-5f) return new Vector2(dx, dy);
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(dx * c + dy * s, -dx * s + dy * c);
        }

        public static Vector2 CustomInchesToWorld(BioBuzzAutoPlanData plan, Vector2 customIn)
        {
            if (plan == null) return PedroInchesToWorld(customIn);
            float rad = plan.originHeadingOffsetDeg * Mathf.Deg2Rad;
            float dx, dy;
            if (Mathf.Abs(rad) < 1e-5f)
            {
                dx = customIn.x;
                dy = customIn.y;
            }
            else
            {
                float c = Mathf.Cos(rad);
                float s = Mathf.Sin(rad);
                dx = customIn.x * c - customIn.y * s;
                dy = customIn.x * s + customIn.y * c;
            }
            float wx = plan.originWorldX + dx / MetersToInches;
            float wz = plan.originWorldZ + dy / MetersToInches;
            return ClampToField(new Vector2(wx, wz));
        }

        public static float UnityYawToCustomHeadingDeg(BioBuzzAutoPlanData plan, float unityYawDeg)
        {
            float stdDeg = UnityYawToPedroHeadingDeg(unityYawDeg);
            if (plan == null) return stdDeg;
            return Mathf.DeltaAngle(0f, stdDeg - plan.originHeadingOffsetDeg);
        }

        public static float CustomHeadingToUnityYawDeg(BioBuzzAutoPlanData plan, float customHeadingDeg)
        {
            if (!float.IsFinite(customHeadingDeg)) return 0f;
            float off = plan != null ? plan.originHeadingOffsetDeg : 0f;
            return PedroHeadingToUnityYawDeg(customHeadingDeg + off);
        }

        public static Vector2 EvaluateSegment(AutoWaypoint prev, AutoWaypoint next, float t)
        {
            t = Mathf.Clamp01(t);
            Vector2 p0 = prev.Pos;
            Vector2 p3 = next.Pos;

            switch (next.curveMode)
            {
                case AutoCurveMode.StraightLine:
                    return Vector2.LerpUnclamped(p0, p3, t);

                case AutoCurveMode.QuadraticBezier:
                {
                    Vector2 c = next.Ctrl1;
                    float u = 1f - t;
                    return (u * u) * p0 + (2f * u * t) * c + (t * t) * p3;
                }

                case AutoCurveMode.CubicBezier:
                default:
                {
                    Vector2 c1 = next.Ctrl1;
                    Vector2 c2 = next.Ctrl2;
                    float u = 1f - t;
                    float uu = u * u;
                    float tt = t * t;
                    return (uu * u) * p0 + (3f * uu * t) * c1 + (3f * u * tt) * c2 + (tt * t) * p3;
                }
            }
        }

        public static Vector2 EvaluateTangent(AutoWaypoint prev, AutoWaypoint next, float t)
        {
            t = Mathf.Clamp01(t);
            Vector2 p0 = prev.Pos;
            Vector2 p3 = next.Pos;

            switch (next.curveMode)
            {
                case AutoCurveMode.StraightLine:
                    return p3 - p0;

                case AutoCurveMode.QuadraticBezier:
                {
                    Vector2 c = next.Ctrl1;
                    return 2f * (1f - t) * (c - p0) + 2f * t * (p3 - c);
                }

                case AutoCurveMode.CubicBezier:
                default:
                {
                    Vector2 c1 = next.Ctrl1;
                    Vector2 c2 = next.Ctrl2;
                    float u = 1f - t;
                    return 3f * u * u * (c1 - p0) + 6f * u * t * (c2 - c1) + 3f * t * t * (p3 - c2);
                }
            }
        }

        public static float EvaluateHeadingDeg(AutoWaypoint prev, AutoWaypoint next, float t)
        {
            switch (next.headingMode)
            {
                case AutoHeadingMode.Constant:
                    return next.headingDeg;

                case AutoHeadingMode.Tangent:
                {
                    Vector2 tan = EvaluateTangent(prev, next, t);
                    if (tan.sqrMagnitude < 1e-6f) tan = next.Pos - prev.Pos;
                    if (tan.sqrMagnitude < 1e-6f) return next.headingDeg;
                    return Mathf.Repeat(Mathf.Atan2(tan.x, tan.y) * Mathf.Rad2Deg, 360f);
                }

                case AutoHeadingMode.Linear:
                default:
                {
                    float delta = Mathf.DeltaAngle(prev.headingDeg, next.headingDeg);
                    return Mathf.Repeat(prev.headingDeg + delta * Mathf.Clamp01(t), 360f);
                }
            }
        }

        public static float EstimateSegmentLengthM(AutoWaypoint prev, AutoWaypoint next, int steps = 28)
        {
            float len = 0f;
            Vector2 last = prev.Pos;
            for (int i = 1; i <= steps; i++)
            {
                Vector2 cur = EvaluateSegment(prev, next, i / (float)steps);
                len += Vector2.Distance(last, cur);
                last = cur;
            }
            return len;
        }

        public static float EstimateSegmentTravelTimeSec(AutoWaypoint prev, AutoWaypoint next, VespaRobotVariant variant)
        {
            float dist = EstimateSegmentLengthM(prev, next, 24);
            float rotDeg = Mathf.Abs(Mathf.DeltaAngle(prev.headingDeg, next.headingDeg));
            float rotTime = rotDeg / 260f;
            if (dist < 0.01f) return Mathf.Max(0.12f, rotTime + 0.10f);

            float vMax = GetNominalMaxSpeedMps(variant) * Mathf.Clamp(next.speedScale, 0.25f, 1f);
            // Realistic trapezoidal accel/decel + slight curvature slowdown factor
            float curveFactor = next.curveMode == AutoCurveMode.StraightLine ? 1.0f : 0.84f;
            float vEff = Mathf.Max(0.32f, vMax * curveFactor);
            float accelOverhead = 0.42f;
            return Mathf.Max(dist / vEff + accelOverhead, rotTime + 0.15f);
        }

        public static void AutoPopulateDefaultHandles(AutoWaypoint prev, AutoWaypoint next, float lateralBendM = 0f)
        {
            Vector2 p0 = prev.Pos;
            Vector2 p1 = next.Pos;
            Vector2 d = p1 - p0;
            Vector2 perp = d.sqrMagnitude > 1e-5f ? new Vector2(-d.y, d.x).normalized : Vector2.up;

            Vector2 c1 = ClampToField(Vector2.Lerp(p0, p1, 0.33f) + perp * lateralBendM);
            Vector2 c2 = ClampToField(Vector2.Lerp(p0, p1, 0.67f) + perp * lateralBendM);

            if (next.curveMode == AutoCurveMode.QuadraticBezier)
            {
                Vector2 mid = ClampToField(Vector2.Lerp(p0, p1, 0.50f) + perp * lateralBendM);
                next.ctrl1X = mid.x;
                next.ctrl1Z = mid.y;
                next.ctrl2X = mid.x;
                next.ctrl2Z = mid.y;
            }
            else
            {
                next.ctrl1X = c1.x;
                next.ctrl1Z = c1.y;
                next.ctrl2X = c2.x;
                next.ctrl2Z = c2.y;
            }
        }

        public static float ComputeRoutineTotalTimeSec(AutoRobotRoutine routine, List<float> outArrivalTimes = null)
        {
            outArrivalTimes?.Clear();
            if (routine == null || !routine.enabled || routine.waypoints == null || routine.waypoints.Count == 0)
            {
                return 0f;
            }

            float t = Mathf.Max(0f, routine.startDelaySeconds);
            outArrivalTimes?.Add(t);
            t += routine.waypoints[0].TotalDwellSeconds;

            for (int i = 1; i < routine.waypoints.Count; i++)
            {
                t += EstimateSegmentTravelTimeSec(routine.waypoints[i - 1], routine.waypoints[i], routine.robotVariant);
                outArrivalTimes?.Add(t);
                t += routine.waypoints[i].TotalDwellSeconds;
            }

            return t;
        }

        public static AutoSamplePose SampleRoutineAtTime(AutoRobotRoutine routine, float timeSec)
        {
            var res = new AutoSamplePose();
            if (routine == null || !routine.enabled || routine.waypoints == null || routine.waypoints.Count == 0)
            {
                res.Active = false;
                return res;
            }

            res.Active = true;
            AutoWaypoint w0 = routine.waypoints[0];
            float cursor = Mathf.Max(0f, routine.startDelaySeconds);
            bool scoopDown = false;

            if (timeSec <= cursor)
            {
                res.Pos = w0.Pos;
                res.YawDeg = w0.headingDeg;
                res.WaypointIndex = 0;
                res.IsWaiting = cursor > 0.001f;
                res.IsScoopDown = scoopDown;
                return res;
            }

            if (w0.pointScoopAction == AutoScoopAction.Down) scoopDown = true;
            else if (w0.pointScoopAction == AutoScoopAction.Up) scoopDown = false;

            float dwell0 = w0.TotalDwellSeconds;
            if (timeSec <= cursor + dwell0)
            {
                float dt = timeSec - cursor;
                float wait0 = Mathf.Max(0f, w0.waitSeconds);
                float fireDur0 = w0.fireAtPoint ? Mathf.Clamp(w0.fireDurationSeconds, 0.25f, 8f) : 0f;
                res.Pos = w0.Pos;
                res.YawDeg = w0.headingDeg;
                res.WaypointIndex = 0;
                res.IsWaiting = dt < wait0;
                res.IsFiring = w0.fireAtPoint && dt >= wait0 && dt <= wait0 + fireDur0;
                res.IsScoopDown = scoopDown;
                return res;
            }
            cursor += dwell0;

            float lastYawDeg = w0.headingDeg;
            for (int i = 1; i < routine.waypoints.Count; i++)
            {
                AutoWaypoint prev = routine.waypoints[i - 1];
                AutoWaypoint next = routine.waypoints[i];
                if (next.moveScoopAction == AutoScoopAction.Down) scoopDown = true;
                else if (next.moveScoopAction == AutoScoopAction.Up) scoopDown = false;

                float segDur = EstimateSegmentTravelTimeSec(prev, next, routine.robotVariant);
                float endYawDeg = EvaluateHeadingDeg(prev, next, 1f);

                if (timeSec <= cursor + segDur)
                {
                    float u = segDur > 0.001f ? Mathf.Clamp01((timeSec - cursor) / segDur) : 1f;
                    // Smooth ease-in-out progress approximates trapezoidal velocity profile
                    float smoothU = u * u * (3f - 2f * u);
                    res.Pos = EvaluateSegment(prev, next, smoothU);
                    res.YawDeg = EvaluateHeadingDeg(prev, next, smoothU);
                    res.WaypointIndex = i;
                    res.IsIntaking = next.intakeDuringMove;
                    res.IsScoopDown = scoopDown;
                    return res;
                }
                cursor += segDur;
                lastYawDeg = endYawDeg;

                if (next.pointScoopAction == AutoScoopAction.Down) scoopDown = true;
                else if (next.pointScoopAction == AutoScoopAction.Up) scoopDown = false;

                float dwell = next.TotalDwellSeconds;
                if (timeSec <= cursor + dwell)
                {
                    float dt = timeSec - cursor;
                    float waitD = Mathf.Max(0f, next.waitSeconds);
                    float fireDurD = next.fireAtPoint ? Mathf.Clamp(next.fireDurationSeconds, 0.25f, 8f) : 0f;
                    res.Pos = next.Pos;
                    res.YawDeg = endYawDeg;
                    res.WaypointIndex = i;
                    res.IsWaiting = dt < waitD;
                    res.IsFiring = next.fireAtPoint && dt >= waitD && dt <= waitD + fireDurD;
                    res.IsScoopDown = scoopDown;
                    return res;
                }
                cursor += dwell;
            }

            AutoWaypoint last = routine.waypoints[routine.waypoints.Count - 1];
            res.Pos = last.Pos;
            res.YawDeg = lastYawDeg;
            res.WaypointIndex = routine.waypoints.Count - 1;
            res.IsScoopDown = scoopDown;
            res.Finished = true;
            return res;
        }

        public static AutoTimelineAnalysis AnalyzePlan(BioBuzzAutoPlanData plan)
        {
            var analysis = new AutoTimelineAnalysis
            {
                MinClearanceM = 99f,
                FirstConflictTimeSec = -1f,
                Conflicts = new List<AutoCollisionConflict>()
            };
            if (plan == null) return analysis;

            analysis.Red1DurationSec = ComputeRoutineTotalTimeSec(plan.red1);
            analysis.Red2DurationSec = ComputeRoutineTotalTimeSec(plan.red2);

            bool r1Ready = plan.red1 != null && plan.red1.enabled && plan.red1.waypoints != null && plan.red1.waypoints.Count > 0;
            bool r2Ready = plan.red2 != null && plan.red2.enabled && plan.red2.waypoints != null && plan.red2.waypoints.Count > 0;
            if (!r1Ready || !r2Ready)
            {
                analysis.MinClearanceM = 0f;
                return analysis;
            }

            bool inConflictWindow = false;
            float maxCheckT = Mathf.Min(AutoDurationSeconds, Mathf.Max(analysis.Red1DurationSec, analysis.Red2DurationSec) + 0.5f);
            for (float t = 0f; t <= maxCheckT; t += 0.10f)
            {
                AutoSamplePose s1 = SampleRoutineAtTime(plan.red1, t);
                AutoSamplePose s2 = SampleRoutineAtTime(plan.red2, t);
                if (!s1.Active || !s2.Active) continue;

                float d = Vector2.Distance(s1.Pos, s2.Pos);
                if (d < analysis.MinClearanceM) analysis.MinClearanceM = d;

                if (d < RobotCollisionThresholdM)
                {
                    if (!inConflictWindow)
                    {
                        inConflictWindow = true;
                        if (analysis.FirstConflictTimeSec < 0f) analysis.FirstConflictTimeSec = t;
                        analysis.Conflicts.Add(new AutoCollisionConflict
                        {
                            TimeSec = t,
                            Midpoint = 0.5f * (s1.Pos + s2.Pos),
                            CenterDistanceM = d
                        });
                    }
                }
                else if (d > RobotCollisionThresholdM + 0.06f)
                {
                    inConflictWindow = false;
                }
            }

            return analysis;
        }

        // =====================================================================
        // BUILT-IN PRESETS (0 = Blank Default, 1 = Dual 8-Ball Tip, 2 = Flower Sweep)
        // =====================================================================

        public static BioBuzzAutoPlanData CreatePreset(int presetIndex)
        {
            switch (presetIndex)
            {
                case 1: return CreatePresetDual8BallHiveTip();
                case 2: return CreatePresetFlowerSweepAndSupport();
                default: return CreatePresetBlankStarter();
            }
        }

        public static BioBuzzAutoPlanData CreatePresetDual8BallHiveTip()
        {
            var plan = new BioBuzzAutoPlanData
            {
                planName = "19705 Dual 8-Ball Hive Tip + Park",
                red1 = new AutoRobotRoutine
                {
                    enabled = true,
                    robotVariant = VespaRobotVariant.VespaGen2Tornado,
                    startDelaySeconds = 0f,
                    waypoints = new List<AutoWaypoint>()
                },
                red2 = new AutoRobotRoutine
                {
                    enabled = true,
                    robotVariant = VespaRobotVariant.VespaGen1,
                    startDelaySeconds = 0.8f,
                    waypoints = new List<AutoWaypoint>()
                }
            };

            // Red 1 (VESPA 2 TORNADO): Start Tile A2 -> Shoot 4 preload -> Sweep Audience side -> Park Tile A5
            var r1p0 = new AutoWaypoint { x = -1.58f, z = -0.92f, headingDeg = 90f };
            var r1p1 = new AutoWaypoint
            {
                x = -1.24f, z = -0.84f, headingDeg = 60f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.46f, ctrl1Z = -0.92f, ctrl2X = -1.36f, ctrl2Z = -0.88f,
                speedScale = 0.85f, intakeDuringMove = true, autoAimDuringMove = true,
                waitSeconds = 0.35f, fireAtPoint = true, fireDurationSeconds = 1.9f
            };
            var r1p2 = new AutoWaypoint
            {
                x = -1.48f, z = -0.305f, headingDeg = 270f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.08f, ctrl1Z = -0.68f, ctrl2X = -1.16f, ctrl2Z = -0.305f,
                speedScale = 0.70f, intakeDuringMove = true, moveScoopAction = AutoScoopAction.Down, autoAimDuringMove = true,
                waitSeconds = 0.85f, pointScoopAction = AutoScoopAction.Keep
            };
            var r1p3 = new AutoWaypoint
            {
                x = -1.32f, z = -0.78f, headingDeg = 55f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.16f, ctrl1Z = -0.42f, ctrl2X = -1.16f, ctrl2Z = -0.68f,
                speedScale = 0.80f, intakeDuringMove = true, moveScoopAction = AutoScoopAction.Up, autoAimDuringMove = true,
                waitSeconds = 0.30f, fireAtPoint = true, fireDurationSeconds = 1.6f
            };
            var r1p4 = new AutoWaypoint
            {
                x = -1.32f, z = 0.56f, headingDeg = 90f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -0.96f, ctrl1Z = -0.35f, ctrl2X = -1.04f, ctrl2Z = 0.34f,
                speedScale = 0.85f, intakeDuringMove = false, autoAimDuringMove = true
            };
            plan.red1.waypoints.AddRange(new[] { r1p0, r1p1, r1p2, r1p3, r1p4 });

            // Red 2 (VESPA Gen-1): Start Tile A4 -> Stagger 0.8s -> Curve to rear-facing Hive sweet spot -> Fire 4 -> Park North edge of Tile A5!
            var r2p0 = new AutoWaypoint { x = -1.58f, z = 0.34f, headingDeg = 90f };
            var r2p1 = new AutoWaypoint
            {
                x = -1.24f, z = 0.34f, headingDeg = 265f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.44f, ctrl1Z = 0.34f, ctrl2X = -1.34f, ctrl2Z = 0.34f,
                speedScale = 0.80f, intakeDuringMove = false, autoAimDuringMove = true,
                waitSeconds = 0.70f, fireAtPoint = true, fireDurationSeconds = 2.0f
            };
            var r2p2 = new AutoWaypoint
            {
                x = -1.46f, z = 1.24f, headingDeg = 90f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.18f, ctrl1Z = 0.68f, ctrl2X = -1.28f, ctrl2Z = 1.04f,
                speedScale = 0.78f, intakeDuringMove = false, autoAimDuringMove = true
            };
            plan.red2.waypoints.AddRange(new[] { r2p0, r2p1, r2p2 });

            return plan;
        }

        public static BioBuzzAutoPlanData CreatePresetFlowerSweepAndSupport()
        {
            var plan = new BioBuzzAutoPlanData
            {
                planName = "North Flower Sweep + Audience Sniper",
                red1 = new AutoRobotRoutine
                {
                    enabled = true,
                    robotVariant = VespaRobotVariant.VespaGen2Tornado,
                    startDelaySeconds = 0f,
                    waypoints = new List<AutoWaypoint>()
                },
                red2 = new AutoRobotRoutine
                {
                    enabled = true,
                    robotVariant = VespaRobotVariant.VespaRi3D,
                    startDelaySeconds = 0.4f,
                    waypoints = new List<AutoWaypoint>()
                }
            };

            // Red 1 (VESPA 2): Audience sniper + mid-field collect + Park
            var r1p0 = new AutoWaypoint { x = -1.58f, z = -0.92f, headingDeg = 90f };
            var r1p1 = new AutoWaypoint
            {
                x = -1.18f, z = -0.88f, headingDeg = 55f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.42f, ctrl1Z = -0.92f, ctrl2X = -1.30f, ctrl2Z = -0.90f,
                speedScale = 0.88f, autoAimDuringMove = true,
                waitSeconds = 0.30f, fireAtPoint = true, fireDurationSeconds = 1.8f
            };
            var r1p2 = new AutoWaypoint
            {
                x = -0.35f, z = -1.32f, headingDeg = 100f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Tangent,
                ctrl1X = -0.92f, ctrl1Z = -1.18f, ctrl2X = -0.64f, ctrl2Z = -1.36f,
                speedScale = 0.78f, intakeDuringMove = true, autoAimDuringMove = true,
                waitSeconds = 0.35f, fireAtPoint = true, fireDurationSeconds = 1.6f
            };
            var r1p3 = new AutoWaypoint
            {
                x = -1.32f, z = 0.56f, headingDeg = 90f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.05f, ctrl1Z = -1.05f, ctrl2X = -1.10f, ctrl2Z = 0.14f,
                speedScale = 0.85f, intakeDuringMove = false, autoAimDuringMove = true
            };
            plan.red1.waypoints.AddRange(new[] { r1p0, r1p1, r1p2, r1p3 });

            // Red 2 (Ri3D): North corridor -> Aim chassis directly at Red Hive -> Fire 4 -> Park North edge of A5
            var r2p0 = new AutoWaypoint { x = -1.58f, z = 0.34f, headingDeg = 90f };
            var r2p1 = new AutoWaypoint
            {
                x = -1.36f, z = 0.32f, headingDeg = 112f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.50f, ctrl1Z = 0.34f, ctrl2X = -1.42f, ctrl2Z = 0.32f,
                speedScale = 0.80f, autoAimDuringMove = false,
                waitSeconds = 0.40f, fireAtPoint = true, fireDurationSeconds = 1.9f
            };
            var r2p2 = new AutoWaypoint
            {
                x = -0.914f, z = 1.48f, headingDeg = 0f,
                curveMode = AutoCurveMode.CubicBezier, headingMode = AutoHeadingMode.Linear,
                ctrl1X = -1.16f, ctrl1Z = 0.76f, ctrl2X = -0.914f, ctrl2Z = 1.18f,
                speedScale = 0.70f, intakeDuringMove = true, moveScoopAction = AutoScoopAction.Down,
                waitSeconds = 0.85f, pointScoopAction = AutoScoopAction.Keep
            };
            var r2p3 = new AutoWaypoint
            {
                x = -1.46f, z = 1.24f, headingDeg = 90f,
                curveMode = AutoCurveMode.StraightLine, headingMode = AutoHeadingMode.Linear,
                speedScale = 0.80f, intakeDuringMove = false, moveScoopAction = AutoScoopAction.Up
            };
            plan.red2.waypoints.AddRange(new[] { r2p0, r2p1, r2p2, r2p3 });

            return plan;
        }

        public static BioBuzzAutoPlanData CreatePresetBlankStarter()
        {
            var plan = new BioBuzzAutoPlanData
            {
                planName = "Blank Auto Plan",
                red1 = new AutoRobotRoutine
                {
                    enabled = true,
                    robotVariant = VespaRobotVariant.VespaGen2Tornado,
                    startDelaySeconds = 0f,
                    waypoints = new List<AutoWaypoint>
                    {
                        new AutoWaypoint { x = -1.58f, z = -0.92f, headingDeg = 90f }
                    }
                },
                red2 = new AutoRobotRoutine
                {
                    enabled = true,
                    robotVariant = VespaRobotVariant.VespaGen1,
                    startDelaySeconds = 0f,
                    waypoints = new List<AutoWaypoint>
                    {
                        new AutoWaypoint { x = -1.58f, z = 0.34f, headingDeg = 90f }
                    }
                }
            };
            return plan;
        }

        // =====================================================================
        // PERSISTENCE (PlayerPrefs + JSON Import/Export)
        // =====================================================================

        public static BioBuzzAutoPlanData LoadSavedOrDefault()
        {
            string raw = PlayerPrefs.GetString(PlanPrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(raw) && TryDeserializeJson(raw, out BioBuzzAutoPlanData parsed))
            {
                return parsed;
            }
            return CreatePresetBlankStarter();
        }

        public static void SavePlan(BioBuzzAutoPlanData plan)
        {
            if (plan == null) return;
            string json = JsonUtility.ToJson(plan, false);
            PlayerPrefs.SetString(PlanPrefsKey, json);
            PlayerPrefs.Save();
        }

        public static string SerializeJson(BioBuzzAutoPlanData plan)
        {
            return plan != null ? JsonUtility.ToJson(plan, true) : "{}";
        }

        public static bool TryDeserializeJson(string json, out BioBuzzAutoPlanData plan)
        {
            plan = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var parsed = JsonUtility.FromJson<BioBuzzAutoPlanData>(json);
                if (parsed == null || parsed.red1 == null || parsed.red1.waypoints == null || parsed.red1.waypoints.Count == 0)
                {
                    return false;
                }
                parsed.red1.enabled = true;
                if (parsed.red2 == null)
                {
                    parsed.red2 = new AutoRobotRoutine { enabled = false };
                }
                SanitizeOrigin(parsed);
                SanitizeRoutine(parsed.red1);
                SanitizeRoutine(parsed.red2);
                if (parsed.red2.waypoints.Count == 0)
                {
                    parsed.red2.enabled = false;
                }
                plan = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static float SafeClamp(float val, float min, float max, float fallback)
        {
            return float.IsFinite(val) ? Mathf.Clamp(val, min, max) : fallback;
        }

        private static void SanitizeRoutine(AutoRobotRoutine r)
        {
            if (r == null) return;
            r.startDelaySeconds = SafeClamp(r.startDelaySeconds, 0f, 20f, 0f);
            int varInt = (int)r.robotVariant;
            if (varInt < 0 || varInt > 2) r.robotVariant = VespaRobotVariant.VespaGen2Tornado;
            if (r.waypoints == null) r.waypoints = new List<AutoWaypoint>();
            for (int i = 0; i < r.waypoints.Count; i++)
            {
                AutoWaypoint w = r.waypoints[i];
                if (w == null)
                {
                    r.waypoints[i] = new AutoWaypoint { x = -1.58f, z = -0.92f, headingDeg = 90f };
                    continue;
                }
                w.x = SafeClamp(w.x, -RobotSafeClampM, RobotSafeClampM, -1.58f);
                w.z = SafeClamp(w.z, -RobotSafeClampM, RobotSafeClampM, -0.92f);
                w.headingDeg = float.IsFinite(w.headingDeg) ? Mathf.Repeat(w.headingDeg, 360f) : 90f;
                w.ctrl1X = SafeClamp(w.ctrl1X, -HalfFieldM, HalfFieldM, w.x);
                w.ctrl1Z = SafeClamp(w.ctrl1Z, -HalfFieldM, HalfFieldM, w.z);
                w.ctrl2X = SafeClamp(w.ctrl2X, -HalfFieldM, HalfFieldM, w.x);
                w.ctrl2Z = SafeClamp(w.ctrl2Z, -HalfFieldM, HalfFieldM, w.z);
                w.speedScale = SafeClamp(w.speedScale, 0.25f, 1f, 0.85f);
                w.waitSeconds = SafeClamp(w.waitSeconds, 0f, 15f, 0f);
                w.fireDurationSeconds = SafeClamp(w.fireDurationSeconds, 0.25f, 8f, 1.5f);
                w.outtakeDurationSeconds = SafeClamp(w.outtakeDurationSeconds, 0.2f, 5f, 0.5f);
                if ((int)w.curveMode < 0 || (int)w.curveMode > 2) w.curveMode = AutoCurveMode.CubicBezier;
                if ((int)w.headingMode < 0 || (int)w.headingMode > 2) w.headingMode = AutoHeadingMode.Linear;
                if ((int)w.moveScoopAction < 0 || (int)w.moveScoopAction > 2) w.moveScoopAction = AutoScoopAction.Keep;
                if ((int)w.pointScoopAction < 0 || (int)w.pointScoopAction > 2) w.pointScoopAction = AutoScoopAction.Keep;
            }
        }

        // =====================================================================
        // PEDROPATHING JAVA CODE EXPORTER (Supports Custom Team Origin + Radians)
        // =====================================================================

        public static string ExportPedroPathingJava(AutoRobotRoutine routine, string className = "BioBuzzAutoPaths", BioBuzzAutoPlanData planOrigin = null)
        {
            var sb = new StringBuilder(1024);
            var inv = CultureInfo.InvariantCulture;
            if (planOrigin != null) SanitizeOrigin(planOrigin);
            AutoOriginPreset originPreset = planOrigin != null ? planOrigin.originPreset : AutoOriginPreset.BottomLeftPedro;
            Vector2 originFieldIn = planOrigin != null
                ? WorldToPedroInches(new Vector2(planOrigin.originWorldX, planOrigin.originWorldZ))
                : Vector2.zero;
            float originRotDeg = planOrigin != null ? planOrigin.originHeadingOffsetDeg : 0f;

            sb.AppendLine("// Exported from BioBuzzSim v1.2.2 — PedroPathing Bezier PathBuilder");
            sb.AppendLine($"// Origin: {originPreset} (Field X={originFieldIn.x.ToString("F2", inv)} in, Y={originFieldIn.y.ToString("F2", inv)} in, AxisRot={originRotDeg.ToString("F1", inv)} deg)");

            if (routine == null || routine.waypoints == null || routine.waypoints.Count == 0)
            {
                sb.AppendLine($"public final class {className} {{");
                sb.AppendLine("    // Empty routine");
                sb.AppendLine("}");
                return sb.ToString();
            }

            sb.AppendLine($"// Robot: {routine.robotVariant} | Start Delay: {routine.startDelaySeconds.ToString("F2", inv)} s");
            sb.AppendLine($"public final class {className} {{");

            Vector2 startIn = WorldToCustomInches(planOrigin, routine.waypoints[0].Pos);
            float startHead = UnityYawToCustomHeadingDeg(planOrigin, routine.waypoints[0].headingDeg);
            sb.AppendLine($"    public static final Pose START_POSE = new Pose({startIn.x.ToString("F2", inv)}, {startIn.y.ToString("F2", inv)}, Math.toRadians({startHead.ToString("F1", inv)}));");
            AutoWaypoint w0 = routine.waypoints[0];
            if (w0.TotalDwellSeconds > 0.01f || w0.pointScoopAction != AutoScoopAction.Keep)
            {
                sb.AppendLine($"    // Start actions: wait={w0.waitSeconds.ToString("F1", inv)}s, fire={w0.fireAtPoint}({w0.fireDurationSeconds.ToString("F1", inv)}s), pointScoop={w0.pointScoopAction}");
            }
            sb.AppendLine();
            sb.AppendLine("    public static PathChain buildChain(Follower follower) {");
            if (routine.waypoints.Count < 2)
            {
                sb.AppendLine("        // Start-only routine (add waypoints to generate PedroPathing segments)");
                sb.AppendLine("        return null;");
                sb.AppendLine("    }");
                sb.AppendLine("}");
                return sb.ToString();
            }
            sb.AppendLine("        return follower.pathBuilder()");

            for (int i = 1; i < routine.waypoints.Count; i++)
            {
                AutoWaypoint p0 = routine.waypoints[i - 1];
                AutoWaypoint p1 = routine.waypoints[i];
                Vector2 a = WorldToCustomInches(planOrigin, p0.Pos);
                Vector2 b = WorldToCustomInches(planOrigin, p1.Pos);
                Vector2 c1 = WorldToCustomInches(planOrigin, p1.Ctrl1);
                Vector2 c2 = WorldToCustomInches(planOrigin, p1.Ctrl2);

                if (p1.curveMode == AutoCurveMode.StraightLine)
                {
                    sb.AppendLine($"            .addPath(new BezierLine(new Pose({a.x.ToString("F2", inv)}, {a.y.ToString("F2", inv)}), new Pose({b.x.ToString("F2", inv)}, {b.y.ToString("F2", inv)})))");
                }
                else if (p1.curveMode == AutoCurveMode.QuadraticBezier)
                {
                    sb.AppendLine($"            .addPath(new BezierCurve(new Pose({a.x.ToString("F2", inv)}, {a.y.ToString("F2", inv)}), new Pose({c1.x.ToString("F2", inv)}, {c1.y.ToString("F2", inv)}), new Pose({b.x.ToString("F2", inv)}, {b.y.ToString("F2", inv)})))");
                }
                else
                {
                    sb.AppendLine($"            .addPath(new BezierCurve(new Pose({a.x.ToString("F2", inv)}, {a.y.ToString("F2", inv)}), new Pose({c1.x.ToString("F2", inv)}, {c1.y.ToString("F2", inv)}), new Pose({c2.x.ToString("F2", inv)}, {c2.y.ToString("F2", inv)}), new Pose({b.x.ToString("F2", inv)}, {b.y.ToString("F2", inv)})))");
                }

                float h0 = UnityYawToCustomHeadingDeg(planOrigin, p0.headingDeg);
                float h1 = UnityYawToCustomHeadingDeg(planOrigin, p1.headingDeg);
                if (p1.headingMode == AutoHeadingMode.Tangent)
                {
                    sb.AppendLine("            .setTangentHeadingInterpolation()");
                }
                else if (p1.headingMode == AutoHeadingMode.Constant)
                {
                    sb.AppendLine($"            .setConstantHeadingInterpolation(Math.toRadians({h1.ToString("F1", inv)}))");
                }
                else
                {
                    sb.AppendLine($"            .setLinearHeadingInterpolation(Math.toRadians({h0.ToString("F1", inv)}), Math.toRadians({h1.ToString("F1", inv)}))");
                }

                if (p1.TotalDwellSeconds > 0.01f || p1.moveScoopAction != AutoScoopAction.Keep || p1.pointScoopAction != AutoScoopAction.Keep)
                {
                    sb.AppendLine($"            // Waypoint {i} actions: moveScoop={p1.moveScoopAction}, wait={p1.waitSeconds.ToString("F1", inv)}s, fire={p1.fireAtPoint}({p1.fireDurationSeconds.ToString("F1", inv)}s), pointScoop={p1.pointScoopAction}");
                }
            }

            sb.AppendLine("            .build();");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }
    }
}
