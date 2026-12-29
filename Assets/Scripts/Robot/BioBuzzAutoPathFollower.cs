using System;
using UnityEngine;
using BioBuzzSim.Game;

namespace BioBuzzSim.Robot
{
    /// <summary>
    /// Executes a PedroPathing-style Bezier AutoRobotRoutine on a real PhysX VespaDrivetrainController
    /// & VespaTurretAndShooter via RobotControlSource.RemoteInjected (zero teleporting / zero fake physics).
    /// Strictly obeys explicit user commands: persistent 3-state Scoop (Keep / Down / Up, never auto-retracted
    /// behind the user's back), exact waypoint holding with zero hidden waits or detours, pure-pursuit Bezier
    /// tracking, official FTC Auto Leave, and live robot-to-robot physical collision detection.
    /// </summary>
    public class BioBuzzAutoPathFollower : MonoBehaviour
    {
        private enum FollowerStage
        {
            Idle = 0,
            StartDelay = 1,
            FollowingCurve = 2,
            Dwelling = 3,
            Finished = 4
        }

        private const int CurveSamples = 48;
        private static readonly Vector2[] OfficialFlowerPositions =
        {
            new Vector2(-1.7138f, -0.3048f), // West A3
            new Vector2(-0.9144f,  1.7138f), // North B6
            new Vector2( 0.9144f, -1.7138f), // South E1
            new Vector2( 1.7138f,  0.3048f)  // East F4
        };

        private static bool IsDirectlyOnFlower(Vector2 posXZ, float radiusM = 0.24f)
        {
            float r2 = radiusM * radiusM;
            for (int i = 0; i < OfficialFlowerPositions.Length; i++)
            {
                if ((posXZ - OfficialFlowerPositions[i]).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        private VespaDrivetrainController drive;
        private VespaTurretAndShooter shooter;
        private AutoRobotRoutine routine;

        private FollowerStage stage = FollowerStage.Idle;
        private int currentWpIndex;
        private float stageTimer;
        private float posArrivedTimer;
        private float wallStallTimer;
        private float totalElapsed;
        private float segmentEstimatedTime;
        private float dwellTargetYawDeg;
        private Vector2 startPosXZ;
        private Vector2 stallAnchorXZ;
        private bool hasStallAnchor;
        private bool startedNearWestWall;
        private bool startedNearEastWall;
        private bool startedNearSouthWall;
        private bool startedNearNorthWall;

        // Persistent physical scoop state — ONLY modified by explicit AutoScoopAction.Down / Up commands!
        private bool scoopDeployedState;

        // Pre-sampled arc-length curve cache for the active segment
        private readonly Vector2[] samplePts = new Vector2[CurveSamples + 1];
        private readonly float[] sampleArcS = new float[CurveSamples + 1];
        private readonly float[] sampleCurvature = new float[CurveSamples + 1];
        private float segmentTotalLen;
        private int closestSampleIdx;

        // Collision cooldown so a single scrape doesn't spam 20 events
        private float lastCollisionReportTime = -10f;

        public bool IsRunning => stage != FollowerStage.Idle && stage != FollowerStage.Finished;
        public bool IsFinished => stage == FollowerStage.Finished;
        public bool HasLeftWall { get; private set; }
        public int CurrentWaypointIndex => currentWpIndex;
        public int RobotCollisionCount { get; private set; }
        public float FirstCollisionTimeSec { get; private set; } = -1f;
        public string StatusSummary { get; private set; } = "IDLE";

        public event Action<float, Vector3> OnRobotCollision;

        public void BeginRoutine(VespaDrivetrainController targetDrive, VespaTurretAndShooter targetShooter, AutoRobotRoutine targetRoutine)
        {
            drive = targetDrive;
            shooter = targetShooter;
            routine = targetRoutine;

            HasLeftWall = false;
            RobotCollisionCount = 0;
            FirstCollisionTimeSec = -1f;
            lastCollisionReportTime = -10f;
            totalElapsed = 0f;
            stageTimer = 0f;
            posArrivedTimer = 0f;
            wallStallTimer = 0f;
            currentWpIndex = 0;
            scoopDeployedState = false;
            hasStallAnchor = false;
            StatusSummary = "INIT";

            if (drive == null || routine == null || !routine.enabled || routine.waypoints == null || routine.waypoints.Count == 0)
            {
                stage = FollowerStage.Finished;
                StatusSummary = "DISABLED";
                return;
            }

            AutoWaypoint w0 = routine.waypoints[0];
            startPosXZ = w0.Pos;
            stallAnchorXZ = startPosXZ;
            hasStallAnchor = false;
            startedNearWestWall = startPosXZ.x <= -1.52f;
            startedNearEastWall = startPosXZ.x >= 1.52f;
            startedNearSouthWall = startPosXZ.y <= -1.52f;
            startedNearNorthWall = startPosXZ.y >= 1.52f;

            // Place robot cleanly at its chosen starting pose in Field-Centric mode
            drive.SetFieldCentric(true);
            drive.ControlSource = RobotControlSource.RemoteInjected;
            drive.InputLocked = false;
            drive.ResetPose(new Vector3(w0.x, 0.002f, w0.z), Quaternion.Euler(0f, w0.headingDeg, 0f));

            if (shooter != null)
            {
                shooter.ControlSource = RobotControlSource.RemoteInjected;
                shooter.InputLocked = false;
                bool initialAim = w0.fireAtPoint || (routine.waypoints.Count > 1 && routine.waypoints[1].autoAimDuringMove);
                shooter.SetAutoAim(initialAim);
            }

            if (routine.startDelaySeconds > 0.005f)
            {
                stage = FollowerStage.StartDelay;
                StatusSummary = "DELAY";
            }
            else if (w0.TotalDwellSeconds > 0.005f)
            {
                EnterDwellStage(w0, w0.headingDeg);
            }
            else
            {
                AdvanceToNextSegment();
            }
        }

        public void StopRoutine(bool releaseToLocalHardware)
        {
            stage = FollowerStage.Idle;
            StatusSummary = "STOPPED";

            if (drive != null)
            {
                drive.ResetRemoteEdgeState();
                drive.ControlSource = releaseToLocalHardware ? RobotControlSource.LocalHardware : RobotControlSource.RemoteInjected;
            }
            if (shooter != null)
            {
                shooter.ResetRemoteEdgeState();
                shooter.ControlSource = releaseToLocalHardware ? RobotControlSource.LocalHardware : RobotControlSource.RemoteInjected;
            }
            if (!releaseToLocalHardware)
            {
                SendInput(Vector2.zero, 0f, false, false, false, scoopDeployedState, !scoopDeployedState);
            }
        }

        private void ApplyScoopAction(AutoScoopAction action)
        {
            if (action == AutoScoopAction.Down) scoopDeployedState = true;
            else if (action == AutoScoopAction.Up) scoopDeployedState = false;
        }

        private void EnterDwellStage(AutoWaypoint wp, float targetYawDeg)
        {
            ApplyScoopAction(wp.pointScoopAction);
            dwellTargetYawDeg = targetYawDeg;
            stage = FollowerStage.Dwelling;
            stageTimer = 0f;
            posArrivedTimer = 0f;
            wallStallTimer = 0f;
            StatusSummary = $"ACT P{currentWpIndex}";
        }

        private void AdvanceToNextSegment()
        {
            int nextIdx = currentWpIndex + 1;
            if (routine == null || nextIdx >= routine.waypoints.Count)
            {
                stage = FollowerStage.Finished;
                StatusSummary = "DONE";
                // Keep whatever final scoop state the user ended in (do NOT secretly retract!)
                SendInput(Vector2.zero, 0f, false, false, false, scoopDeployedState, !scoopDeployedState);
                return;
            }

            AutoWaypoint prev = routine.waypoints[currentWpIndex];
            AutoWaypoint next = routine.waypoints[nextIdx];
            currentWpIndex = nextIdx;
            stage = FollowerStage.FollowingCurve;
            stageTimer = 0f;
            posArrivedTimer = 0f;
            wallStallTimer = 0f;
            hasStallAnchor = false;
            closestSampleIdx = 0;

            // Apply explicit In-Transit scoop action (Keep preserves existing scoop state untouched!)
            ApplyScoopAction(next.moveScoopAction);

            PreSampleSegment(prev, next);
            segmentEstimatedTime = BioBuzzAutoPlanner.EstimateSegmentTravelTimeSec(prev, next, routine.robotVariant);
            if (shooter != null)
            {
                shooter.SetAutoAim(next.autoAimDuringMove || next.fireAtPoint);
            }
            StatusSummary = $"PATH -> P{currentWpIndex}";
        }

        private void PreSampleSegment(AutoWaypoint prev, AutoWaypoint next)
        {
            float accS = 0f;
            samplePts[0] = BioBuzzAutoPlanner.EvaluateSegment(prev, next, 0f);
            sampleArcS[0] = 0f;
            for (int i = 1; i <= CurveSamples; i++)
            {
                float t = i / (float)CurveSamples;
                samplePts[i] = BioBuzzAutoPlanner.EvaluateSegment(prev, next, t);
                accS += Vector2.Distance(samplePts[i - 1], samplePts[i]);
                sampleArcS[i] = accS;
            }
            segmentTotalLen = Mathf.Max(0.001f, accS);

            sampleCurvature[0] = 0f;
            sampleCurvature[CurveSamples] = 0f;
            for (int i = 1; i < CurveSamples; i++)
            {
                Vector2 v1 = samplePts[i] - samplePts[i - 1];
                Vector2 v2 = samplePts[i + 1] - samplePts[i];
                float l1 = v1.magnitude;
                float l2 = v2.magnitude;
                if (l1 > 1e-4f && l2 > 1e-4f)
                {
                    float dAng = Vector2.Angle(v1, v2) * Mathf.Deg2Rad;
                    sampleCurvature[i] = dAng / Mathf.Max(0.01f, 0.5f * (l1 + l2));
                }
                else
                {
                    sampleCurvature[i] = 0f;
                }
            }
        }

        private void FixedUpdate()
        {
            if (stage == FollowerStage.Idle || drive == null || routine == null) return;

            float dt = Time.fixedDeltaTime;
            totalElapsed += dt;
            stageTimer += dt;

            // Official FTC Auto Leave check: clear whichever perimeter wall(s) the robot started touching
            Vector2 posXZ = new Vector2(drive.transform.position.x, drive.transform.position.z);

            if (!HasLeftWall && Vector2.Distance(posXZ, startPosXZ) > 0.14f)
            {
                bool clearStartWalls =
                    (!startedNearWestWall || posXZ.x > -1.52f) &&
                    (!startedNearEastWall || posXZ.x < 1.52f) &&
                    (!startedNearSouthWall || posXZ.y > -1.52f) &&
                    (!startedNearNorthWall || posXZ.y < 1.52f);
                if (clearStartWalls) HasLeftWall = true;
            }

            if (stage == FollowerStage.Finished)
            {
                SendInput(Vector2.zero, 0f, false, false, false, scoopDeployedState, !scoopDeployedState);
                return;
            }

            if (stage == FollowerStage.StartDelay)
            {
                SendInput(Vector2.zero, 0f, false, false, false, scoopDeployedState, !scoopDeployedState);
                if (stageTimer >= routine.startDelaySeconds)
                {
                    AutoWaypoint w0 = routine.waypoints[0];
                    if (w0.TotalDwellSeconds > 0.005f)
                    {
                        EnterDwellStage(w0, w0.headingDeg);
                    }
                    else
                    {
                        AdvanceToNextSegment();
                    }
                }
                return;
            }

            if (stage == FollowerStage.Dwelling)
            {
                UpdateDwell(posXZ);
                return;
            }

            if (stage == FollowerStage.FollowingCurve)
            {
                UpdateCurveTracking(posXZ);
            }
        }

        private void UpdateCurveTracking(Vector2 posXZ)
        {
            AutoWaypoint prev = routine.waypoints[Mathf.Max(0, currentWpIndex - 1)];
            AutoWaypoint next = routine.waypoints[currentWpIndex];

            Vector2 endPos = next.Pos;
            float distToEnd = Vector2.Distance(posXZ, endPos);
            bool isInPlaceTurn = segmentTotalLen < 0.02f;

            // 1. Advance closest point monotonically along the sampled PedroPathing Bezier curve
            if (isInPlaceTurn)
            {
                closestSampleIdx = CurveSamples;
            }
            else
            {
                int searchEnd = Mathf.Min(CurveSamples, closestSampleIdx + 14);
                float bestDistSq = float.MaxValue;
                int bestIdx = closestSampleIdx;
                for (int i = closestSampleIdx; i <= searchEnd; i++)
                {
                    float dsq = (samplePts[i] - posXZ).sqrMagnitude;
                    if (dsq <= bestDistSq)
                    {
                        bestDistSq = dsq;
                        bestIdx = i;
                    }
                }
                closestSampleIdx = bestIdx;
            }

            float progressT = isInPlaceTurn ? 1f : (closestSampleIdx / (float)CurveSamples);
            float remainingArc = isInPlaceTurn ? distToEnd : Mathf.Max(0f, segmentTotalLen - sampleArcS[closestSampleIdx]);

            // 2. Pure-Pursuit lookahead point along arc length (use remainingArc so tight U-turns never bypass the curve!)
            float lookaheadDist = Mathf.Lerp(0.14f, 0.30f, Mathf.Clamp01(next.speedScale));
            float targetArc = Mathf.Min(segmentTotalLen, sampleArcS[closestSampleIdx] + lookaheadDist);
            int lookIdx = closestSampleIdx;
            while (lookIdx < CurveSamples && sampleArcS[lookIdx] < targetArc)
            {
                lookIdx++;
            }
            Vector2 targetPos = (isInPlaceTurn || remainingArc < 0.22f || closestSampleIdx >= CurveSamples - 2) ? endPos : samplePts[lookIdx];

            // 3. Centripetal corner speed limit + smooth arrival deceleration
            float maxSpeed = Mathf.Max(0.4f, drive.MaxForwardSpeed * Mathf.Clamp(next.speedScale, 0.25f, 1f));
            float localCurv = Mathf.Max(sampleCurvature[closestSampleIdx], sampleCurvature[lookIdx]);
            float curvLimit = Mathf.Sqrt(3.8f / (localCurv + 0.25f));
            float arriveLimit = Mathf.Sqrt(2f * 3.4f * Mathf.Max(0.01f, Mathf.Min(distToEnd, remainingArc + 0.04f)));
            float desiredSpeed = Mathf.Min(maxSpeed, Mathf.Min(curvLimit, arriveLimit));

            Vector2 toTarget = targetPos - posXZ;
            float toTargetDist = toTarget.magnitude;
            Vector2 worldVelCmd = Vector2.zero;
            if (toTargetDist > 0.008f)
            {
                float gainSpeed = Mathf.Min(desiredSpeed, toTargetDist * 5.2f);
                worldVelCmd = (toTarget / toTargetDist) * gainSpeed;
            }

            float normDenom = Mathf.Max(0.5f, drive.MaxForwardSpeed);
            Vector2 stickMove = WorldVelToDriverStick(worldVelCmd / normDenom);
            if (stickMove.sqrMagnitude > 1f) stickMove.Normalize();

            // 4. PedroPathing Heading Interpolation (Tangent / Linear / Constant)
            float desiredYawDeg = BioBuzzAutoPlanner.EvaluateHeadingDeg(prev, next, progressT);
            float turnCmd = ComputeHeadingTurnCommand(desiredYawDeg);

            // Strictly follow explicit scoopDeployedState (NO secret preDeploy or auto-retract!)
            SendInput(
                stickMove,
                turnCmd,
                intake: next.intakeDuringMove,
                fire: false,
                outtake: false,
                scoopDown: scoopDeployedState,
                scoopUp: !scoopDeployedState);

            // Wall / Flower physical stop detection via displacement anchor (immune to PhysX wall contact micro-jitter!):
            // When a waypoint is flush against a perimeter wall or seated at a Flower, chassis/scoop contact stalls cleanly.
            bool targetOnFlower = IsDirectlyOnFlower(endPos, 0.30f);
            bool nearWall = Mathf.Abs(endPos.x) > 1.48f || Mathf.Abs(endPos.y) > 1.48f;
            float stallRadius = targetOnFlower ? 0.32f : 0.18f;
            if (!isInPlaceTurn && (targetOnFlower || nearWall) && distToEnd < stallRadius && stageTimer > 0.35f)
            {
                if (!hasStallAnchor || Vector2.Distance(posXZ, stallAnchorXZ) > 0.018f)
                {
                    stallAnchorXZ = posXZ;
                    hasStallAnchor = true;
                    wallStallTimer = 0f;
                }
                else
                {
                    wallStallTimer += Time.fixedDeltaTime;
                }
            }
            else
            {
                hasStallAnchor = false;
                wallStallTimer = 0f;
            }

            // 5. Arrival check (tighter 3.2 cm tolerance for dwell/scoop/Flower points; dedicated post-arrival yaw timer)
            float finalYawDeg = BioBuzzAutoPlanner.EvaluateHeadingDeg(prev, next, 1f);
            float finalYawErr = Mathf.Abs(Mathf.DeltaAngle(drive.transform.eulerAngles.y, finalYawDeg));
            float posTol = (next.TotalDwellSeconds > 0.005f || scoopDeployedState || targetOnFlower) ? 0.032f : 0.068f;
            bool arrivedPos = isInPlaceTurn || (distToEnd < posTol && closestSampleIdx >= CurveSamples - 5) || wallStallTimer >= 0.25f;
            if (arrivedPos) posArrivedTimer += Time.fixedDeltaTime;
            else posArrivedTimer = 0f;
            bool arrivedYaw = finalYawErr < 7.5f || posArrivedTimer > 1.1f;
            bool timedOut = stageTimer > Mathf.Max(2.8f, segmentEstimatedTime * 2.1f + 2.2f);

            if ((arrivedPos && arrivedYaw) || timedOut)
            {
                if (next.TotalDwellSeconds > 0.005f)
                {
                    EnterDwellStage(next, finalYawDeg);
                }
                else
                {
                    ApplyScoopAction(next.pointScoopAction);
                    AdvanceToNextSegment();
                }
            }
        }

        private void UpdateDwell(Vector2 posXZ)
        {
            AutoWaypoint wp = routine.waypoints[currentWpIndex];

            // Strict user timing: ZERO hidden waits injected!
            // Only standalone pointScoopAction (when wait=0, fire=false, outtake=false) holds 0.25 s
            // so the physical scoop servo cleanly finishes deploying/retracting before the next move.
            float waitEnd = Mathf.Max(0f, wp.waitSeconds);
            float fireEnd = waitEnd + (wp.fireAtPoint ? Mathf.Clamp(wp.fireDurationSeconds, 0.25f, 8f) : 0f);
            float outtakeEnd = fireEnd + (wp.outtakeAtPoint ? Mathf.Clamp(wp.outtakeDurationSeconds, 0.2f, 5f) : 0f);
            float totalEnd = outtakeEnd;
            if (totalEnd < 0.005f && wp.pointScoopAction != AutoScoopAction.Keep)
            {
                totalEnd = AutoWaypoint.StandaloneScoopActuationSeconds;
            }

            bool doFire = wp.fireAtPoint && stageTimer >= waitEnd && stageTimer < fireEnd;
            bool doOuttake = wp.outtakeAtPoint && stageTimer >= fireEnd && stageTimer < outtakeEnd;
            bool doIntake = !doFire && !doOuttake && ((currentWpIndex > 0 && wp.intakeDuringMove) || scoopDeployedState);

            // Hold EXACTLY at wp.Pos with tight 1.0 cm deadband (never hijacking to a different position!).
            // When seated at a Flower while scoop is down, keep smooth gentle seating force (0.28)
            // so the compliant downhill ramp feeds all 4 balls smoothly into the roller.
            Vector2 posErr = wp.Pos - posXZ;
            float maxHold = (scoopDeployedState && !doFire && !doOuttake && IsDirectlyOnFlower(wp.Pos, 0.30f)) ? 0.28f : 0.48f;
            Vector2 holdStick = posErr.magnitude > 0.010f
                ? WorldVelToDriverStick(Vector2.ClampMagnitude(posErr * 3.2f, maxHold))
                : Vector2.zero;
            float turnCmd = ComputeHeadingTurnCommand(dwellTargetYawDeg);

            if (shooter != null && wp.fireAtPoint)
            {
                shooter.SetAutoAim(true);
            }

            if (doFire) StatusSummary = $"FIRE P{currentWpIndex}";
            else if (doOuttake) StatusSummary = $"OUTTAKE P{currentWpIndex}";
            else if (wp.pointScoopAction == AutoScoopAction.Down && stageTimer < AutoWaypoint.StandaloneScoopActuationSeconds) StatusSummary = $"SCOOP DOWN P{currentWpIndex}";
            else if (wp.pointScoopAction == AutoScoopAction.Up && stageTimer < AutoWaypoint.StandaloneScoopActuationSeconds) StatusSummary = $"SCOOP UP P{currentWpIndex}";
            else StatusSummary = $"WAIT P{currentWpIndex}";

            SendInput(holdStick, turnCmd, doIntake, doFire, doOuttake, scoopDeployedState, !scoopDeployedState);

            if (stageTimer >= totalEnd)
            {
                AdvanceToNextSegment();
            }
        }

        private Vector2 WorldVelToDriverStick(Vector2 worldNormXZ)
        {
            Quaternion inv = Quaternion.Euler(0f, -drive.DriverHeadingOffsetDeg, 0f);
            Vector3 local = inv * new Vector3(worldNormXZ.x, 0f, worldNormXZ.y);
            return new Vector2(local.x, local.z);
        }

        private float ComputeHeadingTurnCommand(float targetYawDeg)
        {
            float errDeg = Mathf.DeltaAngle(drive.transform.eulerAngles.y, targetYawDeg);
            if (Mathf.Abs(errDeg) < 1.2f && Mathf.Abs(drive.YawRateRad) < 0.08f) return 0f;
            float yawRateDeg = drive.YawRateRad * Mathf.Rad2Deg;
            float cmd = errDeg * 0.032f - yawRateDeg * 0.0022f;
            return Mathf.Clamp(cmd, -0.92f, 0.92f);
        }

        private void SendInput(Vector2 move, float turn, bool intake, bool fire, bool outtake, bool scoopDown, bool scoopUp)
        {
            var st = new RobotRemoteInputState
            {
                Move = move,
                Turn = turn,
                IntakeHeld = intake,
                FireHeld = fire,
                OuttakeHeld = outtake,
                ScoopDownHeld = scoopDown,
                ScoopUpHeld = scoopUp,
                HasSeparateScoopUp = true
            };
            drive?.SetRemoteInput(in st);
            shooter?.SetRemoteInput(in st);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsRunning && stage != FollowerStage.Finished) return;
            if (collision == null || collision.rigidbody == null) return;
            var otherDrive = collision.rigidbody.GetComponent<VespaDrivetrainController>();
            if (otherDrive == null || otherDrive == drive) return;

            if (totalElapsed - lastCollisionReportTime >= 0.75f)
            {
                lastCollisionReportTime = totalElapsed;
                RobotCollisionCount++;
                if (FirstCollisionTimeSec < 0f) FirstCollisionTimeSec = totalElapsed;
                Vector3 pt = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
                OnRobotCollision?.Invoke(totalElapsed, pt);
            }
        }
    }
}
