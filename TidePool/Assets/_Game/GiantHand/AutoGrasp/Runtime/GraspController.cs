using System;
using UnityEngine;

//巨手自动抓取，负责伸手、接触判定、搬运和收回
namespace TidePool.GiantHand.AutoGrasp
{
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    public sealed class GraspController : MonoBehaviour
    {
        //按等待、伸手、合拢、抬升、停留、放下、张开和收回切换阶段
        private enum Phase { Idle, Reach, Pinch, Lift, Hold, Lower, Open, Return }

        [Header("Scene")]
        [SerializeField] private GiantHandPalmControl palmControl;
        [SerializeField] private GiantHandCircularArmDriver arm;
        [SerializeField] private Transform shoulder;
        [SerializeField] private Transform wrist;
        [SerializeField] private Transform restWristTarget;
        [SerializeField] private CharacterController playerCapsule;
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private GiantHandGrabFeedback feedback;
        [Tooltip("The forward side of this doorway plane is outside the hand's playable area.")]
        [SerializeField] private Transform protectedDoorway;
        [Tooltip("Index, middle, ring, little, thumb.")]
        [SerializeField] private FingerLineView[] fingers = Array.Empty<FingerLineView>();

        [Header("Timing (seconds)")]
        [SerializeField, Min(0.05f)] private float sampleInterval = 1.5f;
        [SerializeField, Min(0.05f)] private float reachTime = 1f;
        [SerializeField, Min(0.05f)] private float wrapTime = 1.4f;
        [SerializeField, Min(0.05f)] private float liftTime = 0.375f;
        [SerializeField, Min(0f)] private float holdTime = 0.5f;
        [SerializeField, Min(0.05f)] private float lowerTime = 0.6f;
        [SerializeField, Min(0.05f)] private float openTime = 1.2f;
        [SerializeField, Min(0.05f)] private float returnTime = 0.9f;
        [SerializeField, Min(0f)] private float restTime = 0.375f;

        [Header("Five-finger calibration")]
        [Tooltip("Wrist pose relative to the player capsule. Forward points toward the shoulder.")]
        [SerializeField] private Vector3 wristOffset;
        [SerializeField] private Quaternion wristOrientation = Quaternion.identity;
        [Tooltip("Offset from the final wrist pose where the fingers start curling, in the same frame as Wrist Offset.")]
        [SerializeField] private Vector3 preGraspOffset = new Vector3(0f, 1.5f, 0f);
        [Tooltip("Per fingertip: azimuth from forward in degrees, height from the capsule center, pad thickness. Index through thumb.")]
        [SerializeField] private Vector3[] contactOffsets = Array.Empty<Vector3>();
        [Tooltip("Initial CCD angles in degrees: spread, base flexion, middle flexion, distal flexion. Index through thumb.")]
        [SerializeField] private Vector4[] fingerSeeds = Array.Empty<Vector4>();
        [SerializeField, Min(0f)] private float fingerRadius = 0.038f;
        [SerializeField, Min(0.001f)] private float fingerTolerance = 0.025f;
        [SerializeField, Min(0f)] private float floorClearance = 0.04f;
        [SerializeField, Min(0f)] private float liftHeight = 0.5f;

        [Header("Diagnostics")]
        [SerializeField] private Phase phase;
        [SerializeField] private string outcome = "Waiting for Play mode";
        [SerializeField] private int fingerContacts;
        [Tooltip("Actual fingertip-to-target distances. Index, middle, ring, little, thumb.")]
        [SerializeField] private float[] fingertipErrors = new float[DigitCount];
        [SerializeField] private float lastLiftDistance;

        private const int DigitCount = 5;
        private const int Thumb = DigitCount - 1;
        private const float ThumbCurlLead = 0.85f;
        private const float WristDescentExponent = 11f;
        private const float CarryPositionTolerance = 0.012f;
        private const float PoseErrorTolerance = 0.005f;
        private const float SolverTolerance = 0.0025f;
        private const float MeshContactSlack = 0.004f;
        private const float MeshContactTolerance = 0.012f;
        private static readonly float[] YawOffsets = { 0f, -20f, 20f, -40f, 40f };
        private static readonly Vector2[] FlexLimits =
        {
            new Vector2(-90f, 0f), new Vector2(-105f, 0f), new Vector2(-85f, 0f)
        };

        //记录单指骨骼、腕部相对位置和 CCD 求解结果
        private sealed class Finger
        {
            public FingerLineView Rig;
            public FingerGripDriver ManualDriver;
            public bool ManualDriverEnabled;
            public Pose AnchorInWrist;
            public FingerCcdSolver Solver;
            public readonly float[] ClosedAngles = new float[4];

            public Pose ParentPose(Pose pose) => new Pose(
                pose.position + pose.rotation * AnchorInWrist.position,
                pose.rotation * AnchorInWrist.rotation);

            //将解算出的三个关节旋转写回手指骨骼
            public void Apply()
            {
                Pose[] poses = Solver.LocalPoses;
                Rig.joint1.localRotation = poses[0].rotation;
                Rig.joint2.localRotation = poses[1].rotation;
                Rig.joint3.localRotation = poses[2].rotation;
            }
        }

        private Finger[] rigFingers;
        private FingerCcdSolver[] solvers;
        private HandClearance clearance;
        private GiantHandPalmControl drivenPalm;
        private GiantHandCircularArmDriver drivenArm;
        private PlayerMovement drivenPlayer;
        private PlayerMovement lockedPlayer;
        private bool ownsRig;
        private float elapsed;
        private double nextSample;
        private double readyAt;
        private float floorY;
        private float closure;
        private float openFrom;
        private float lowerFrom;
        private float returnClosure;
        private float returnToRestDuration;
        private bool returningToRest;
        private CapsuleSnapshot lockedCapsule;
        private CapsuleSnapshot previousAttackCapsule;
        private bool hasAttackCapsule;
        private Vector3 lockedPosition;
        private Quaternion contactFrame;
        private Pose approachFrom;
        private Pose prePinch;
        private Pose pinchWrist;
        private Pose carryFrom;
        private Pose returnFrom;
        private Pose returnVia;
        private Vector3 approachSide;
        private Vector3 openPathOffset;
        private readonly float[] angleScratch = new float[4];
        private readonly RaycastHit[] floorHits = new RaycastHit[12];

        //校验绑定并接管手掌、手臂和手指驱动
        private void OnEnable()
        {
            if (!Application.isPlaying)
                return;
            if (!RigAvailable() || palmControl.DrivenExternally || arm.DrivenExternally ||
                restWristTarget.IsChildOf(shoulder) || fingers == null || fingers.Length != DigitCount ||
                contactOffsets == null || contactOffsets.Length != DigitCount ||
                fingerSeeds == null || fingerSeeds.Length != DigitCount ||
                !TryBuildFingers())
            {
                outcome = "Invalid pinch rig bindings";
                enabled = false;
                return;
            }

            //启用净空检测，并在玩家运动重置时清除旧的接触采样
            clearance = new HandClearance(wrist, fingers);
            drivenPalm = palmControl;
            drivenArm = arm;
            drivenPlayer = playerMovement;
            drivenPlayer.MotionReset += InvalidateAttackSample;
            drivenPalm.DrivenExternally = drivenArm.DrivenExternally = true;
            foreach (Finger finger in rigFingers)
                if (finger.ManualDriver)
                    finger.ManualDriver.enabled = false;

            ownsRig = true;
            fingertipErrors = new float[DigitCount];
            ResetFingers();
            if (PlayerCapsuleSampler.TryCapture(playerCapsule, out CapsuleSnapshot capsule, out _))
                floorY = StandingFloor(capsule);
            Enter(Phase.Idle);
            readyAt = Time.timeAsDouble;
            nextSample = readyAt + sampleInterval;
            outcome = "Waiting for player sample";
        }

        //释放玩家和骨骼控制，恢复各指原有的手动驱动状态
        private void OnDisable()
        {
            if (drivenPlayer) drivenPlayer.MotionReset -= InvalidateAttackSample;
            InvalidateAttackSample();
            ReleasePlayer();
            if (!ownsRig)
                return;
            if (drivenPalm) drivenPalm.DrivenExternally = false;
            if (drivenArm) drivenArm.DrivenExternally = false;
            foreach (Finger finger in rigFingers)
            {
                if (FingerValid(finger.Rig))
                {
                    finger.Solver.Reset();
                    finger.Apply();
                }
                if (finger.ManualDriver)
                    finger.ManualDriver.enabled = finger.ManualDriverEnabled;
            }
            ownsRig = false;
        }

        //每帧检查抓取条件，再按当前阶段驱动巨手
        private void LateUpdate()
        {
            if (!ownsRig)
                return;
            if (!RigAvailable())
            {
                outcome = "Pinch cancelled: a rig or player binding was lost";
                enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            // Reading the pool letter pauses movement without removing the player binding.
            //玩家进入门洞保护区或暂时无法被抓取时，中断当前动作并收手
            bool doorwayProtectsPlayer = playerCapsule.enabled && ReachedProtectedDoorway();
            bool playerCanBeTargeted = !doorwayProtectsPlayer && playerMovement.isActiveAndEnabled && playerCapsule.enabled &&
                (lockedPlayer || !feedback || feedback.CanBeGrabbed);
            if (!playerCanBeTargeted && phase != Phase.Idle && phase != Phase.Return)
            {
                outcome = doorwayProtectsPlayer ? "Grasp cancelled: player entered the doorway" :
                    "Grasp paused: player controls unavailable";
                BeginReturn();
            }

            //按采样间隔安排下一次抓取检查，跳过已错过的采样点
            double now = Time.timeAsDouble;
            bool sampleDue = now >= nextSample;
            if (sampleDue)
            {
                float interval = Mathf.Max(0.05f, sampleInterval);
                nextSample += (Math.Floor((now - nextSample) / interval) + 1d) * interval;
            }
            elapsed += dt;

            switch (phase)
            {
                case Phase.Idle:
                    Pose rest = WorldPose(restWristTarget);
                    if (!clearance.IsClear(rest, solvers, floorY, floorClearance) || !DriveWrist(rest, dt))
                        outcome = "Rest wrist is blocked or out of reach";
                    else if (playerCanBeTargeted && sampleDue && now >= readyAt)
                        BeginReach();
                    break;
                case Phase.Reach:
                    UpdateReach(dt);
                    break;
                case Phase.Pinch:
                    UpdatePinch(dt);
                    break;
                case Phase.Lift:
                    UpdateLift(dt);
                    break;
                case Phase.Hold:
                    if (!TryMoveCarried(liftHeight, dt, out bool holdBlocked) || holdBlocked || elapsed >= holdTime)
                        BeginLower();
                    break;
                case Phase.Lower:
                    UpdateLower(dt);
                    break;
                case Phase.Open:
                    UpdateOpen(dt);
                    break;
                case Phase.Return:
                    UpdateReturn(dt, now);
                    break;
            }
        }

        //把玩家包围盒投影到门洞法线上，判断盒体是否已到达保护平面
        private bool ReachedProtectedDoorway()
        {
            if (!protectedDoorway) return false;

            Bounds bounds = playerCapsule.bounds;
            Vector3 normal = protectedDoorway.forward;
            Vector3 absoluteNormal = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            float support = Vector3.Dot(bounds.extents, absoluteNormal);
            return Vector3.Dot(bounds.center - protectedDoorway.position, normal) + support >= 0f;
        }

        //采样落地玩家的胶囊体，从朝向肩部的方向尝试多个抓取角度
        private void BeginReach()
        {
            if (!playerMovement.IsGrounded ||
                !PlayerCapsuleSampler.TryCapture(playerCapsule, out CapsuleSnapshot capsule, out _))
            {
                outcome = "Waiting for a grounded player";
                return;
            }

            floorY = StandingFloor(capsule);
            Vector3 outward = Vector3.ProjectOnPlane(shoulder.position - capsule.center, capsule.axis);
            if (outward.sqrMagnitude < 1e-6f)
                outward = Vector3.ProjectOnPlane(Vector3.forward, capsule.axis);
            outward.Normalize();
            Quaternion frame = Quaternion.LookRotation(outward, capsule.axis);
            approachFrom = WorldPose(wrist);
            fingerContacts = 0;
            Array.Clear(fingertipErrors, 0, DigitCount);
            int bestSolved = 0;
            foreach (float yaw in YawOffsets)
            {
                if (!TryPlan(capsule, Quaternion.AngleAxis(yaw, capsule.axis) * frame, out int solved))
                {
                    bestSolved = Mathf.Max(bestSolved, solved);
                    continue;
                }
                ResetFingers();
                previousAttackCapsule = capsule;
                hasAttackCapsule = true;
                outcome = "Reaching for claw contact";
                Enter(Phase.Reach);
                return;
            }
            ResetFingers();
            outcome = $"Miss: no clear grasp path (IK {bestSolved}/{DigitCount})";
        }

        //规划预抓、合拢和抬起位置，检查腕部能否到达
        private bool TryPlan(CapsuleSnapshot capsule, Quaternion frame, out int solvedCount)
        {
            solvedCount = 0;
            contactFrame = frame;
            approachSide = frame * Vector3.forward;
            pinchWrist = new Pose(capsule.center + frame * wristOffset,
                frame * wristOrientation.normalized);
            prePinch = new Pose(pinchWrist.position + frame * preGraspOffset, pinchWrist.rotation);
            Pose raised = Translated(pinchWrist, liftHeight);
            if (!arm.IsWristReachable(pinchWrist.position) || !arm.IsWristReachable(raised.position))
                return false;

            //解算各指闭合姿势，至少一根手指解算成功才继续规划
            ResetSolvers();
            for (int i = 0; i < DigitCount; i++)
            {
                Array.Clear(rigFingers[i].ClosedAngles, 0, rigFingers[i].ClosedAngles.Length);
                if (TryFingertipTarget(capsule, i, out Vector3 target) && SolveFinger(i, target, capsule))
                    solvedCount++;
            }
            if (solvedCount == 0)
                return false;

            //沿合拢路径取样，逐点检查可达性和净空
            for (int i = 0; i <= 32; i++)
            {
                float progress = i / 32f;
                SetClosure(progress);
                Pose goal = CloseGoal(progress);
                if (!arm.IsWristReachable(goal.position) || !PoseIsClear(goal, capsule))
                    return false;
            }
            SetClosure(0f);
            //保持手指张开，逐点检查伸手路径
            for (int i = 0; i <= 32; i++)
            {
                Pose goal = Blend(approachFrom, prePinch, i / 32f);
                if (!arm.IsWristReachable(goal.position) || !PoseIsClear(goal, capsule))
                    return false;
            }
            return true;
        }

        //按每根手指的校准参数，在玩家胶囊体附近生成指尖目标
        private bool TryFingertipTarget(CapsuleSnapshot capsule, int digit, out Vector3 target)
        {
            Vector3 offset = contactOffsets[digit];
            Vector3 direction = contactFrame * (Quaternion.AngleAxis(offset.x, Vector3.up) * Vector3.forward);
            return GraspTargetGenerator.TryGetFingertipTarget(capsule, direction, offset.y, offset.z, out target);
        }

        //从预设关节角度开始做 CCD 求解，保存可用的闭合角度
        private bool SolveFinger(int digit, Vector3 tipTarget, CapsuleSnapshot capsule)
        {
            Finger finger = rigFingers[digit];
            Vector4 seed = fingerSeeds[digit];
            for (int i = 0; i < angleScratch.Length; i++)
                angleScratch[i] = seed[i];
            finger.Solver.SetAngles(angleScratch);
            if (!finger.Solver.Solve(finger.ParentPose(pinchWrist), tipTarget, capsule, fingerRadius,
                    Mathf.Min(SolverTolerance, fingerTolerance), 48))
                return false;
            finger.Solver.CopyAnglesTo(finger.ClosedAngles);
            return true;
        }

        //将手腕移向预抓点，路径受阻时收回
        private void UpdateReach(float dt)
        {
            float progress = Progress(reachTime);
            Pose goal = Blend(approachFrom, prePinch, progress);
            if (!AdvanceAttack(goal, 0f, dt))
            {
                outcome = "Miss: reach became obstructed";
                BeginReturn();
                return;
            }
            if (phase == Phase.Reach && progress >= 1f)
                Enter(Phase.Pinch);
        }

        //逐步合拢手指并检测接触，结束仍未抓中时张开
        private void UpdatePinch(float dt)
        {
            float progress = Progress(wrapTime);
            if (!AdvanceAttack(CloseGoal(progress), progress, dt))
            {
                outcome = "Miss: the player moved into the pinch path";
                BeginOpen();
                return;
            }
            if (phase == Phase.Pinch && progress >= 1f)
            {
                outcome = "Miss: no claw touched the player";
                BeginOpen();
            }
        }

        //根据前后两帧姿势和玩家位置检测接触，再应用安全姿势
        private bool AdvanceAttack(Pose goal, float nextClosure, float dt)
        {
            if (!PlayerCapsuleSampler.TryCapture(playerCapsule, out CapsuleSnapshot live, out _))
                return false;

            Pose previousWrist = WorldPose(wrist);
            CapsuleSnapshot before = hasAttackCapsule ? previousAttackCapsule : live;
            previousAttackCapsule = live;
            hasAttackCapsule = true;
            int claw = FindClawContact(previousWrist, goal, nextClosure, before, live, out Pose pose, out float amount);

            if (!PoseIsClear(pose, live) || !DriveWrist(pose, dt))
            {
                SetClosure(closure);
                return false;
            }
            closure = amount;
            ApplyFingers();
            if (claw < 0) return true;
            if (!PoseIsClear(WorldPose(wrist), live)) return false;
            if (!clearance.FingertipTouches(claw, WorldPose(rigFingers[claw].Rig.joint3), live,
                    MeshContactTolerance)) return true;
            //复核单爪接触后锁住玩家，再进入抬升阶段
            if (!playerMovement.TryLockMovement(this)) return false;

            lockedPlayer = playerMovement;
            lockedPosition = playerMovement.transform.position;
            lockedCapsule = live;
            carryFrom = WorldPose(wrist);
            lastLiftDistance = 0f;
            ReadContacts(live);
            outcome = $"Grasp confirmed by claw {claw + 1}";
            Enter(Phase.Lift);
            if (feedback) feedback.OnGrabConfirmed(rigFingers[claw].Rig.tip.position);
            return true;
        }

        //先筛选扫掠可能接触的爪尖，再按子步检查实际接触
        private int FindClawContact(Pose from, Pose to, float nextClosure, CapsuleSnapshot before,
            CapsuleSnapshot live, out Pose pose, out float amount)
        {
            SetClosure(nextClosure);
            int steps = 0;
            int candidates = 0;
            for (int i = 0; i < DigitCount; i++)
            {
                int clawSteps = clearance.ClawSweepSteps(i, WorldPose(rigFingers[i].Rig.joint3),
                    clearance.ClawPose(i, to, solvers[i]), before, live, MeshContactTolerance);
                if (clawSteps == 0) continue;
                steps = Mathf.Max(steps, clawSteps);
                candidates |= 1 << i;
            }

            for (int step = 0; steps > 0 && step <= steps; step++)
            {
                float fraction = (float)step / steps;
                amount = Mathf.Lerp(closure, nextClosure, fraction);
                SetClosure(amount);
                // Interpolate the same wrist and finger pose that will be applied, in the moving capsule frame.
                pose = new Pose(Vector3.Lerp(from.position, to.position, fraction) +
                    (1f - fraction) * (live.center - before.center), Quaternion.Slerp(from.rotation, to.rotation, fraction));
                for (int i = 0; i < DigitCount; i++)
                {
                    if ((candidates & (1 << i)) == 0 || !clearance.FingertipTouches(i,
                            clearance.ClawPose(i, pose, solvers[i]), live, MeshContactTolerance)) continue;
                    if (arm.IsWristReachable(pose.position) && PoseIsClear(pose, live)) return i;
                    break;
                }
            }

            amount = nextClosure;
            pose = to;
            SetClosure(amount);
            return -1;
        }

        //使上一帧的胶囊体采样失效
        private void InvalidateAttackSample() => hasAttackCapsule = false;

        //平滑抬起玩家，抬升受阻时改为放下
        private void UpdateLift(float dt)
        {
            float progress = Progress(liftTime);
            if (!TryMoveCarried(liftHeight * Ease(progress), dt, out bool blocked))
            {
                CancelCarry();
                return;
            }
            if (blocked)
            {
                outcome = "Lift blocked: lowering player";
                BeginLower();
            }
            else if (progress >= 1f)
                Enter(Phase.Hold);
        }

        //以玩家当前抬升高度作为放下动作的起点
        private void BeginLower()
        {
            lowerFrom = lockedPlayer ? lockedPlayer.transform.position.y - lockedPosition.y : 0f;
            Enter(Phase.Lower);
        }

        //逐步将玩家降回原高度，到位或在落地时受阻则张手
        private void UpdateLower(float dt)
        {
            float progress = Progress(lowerTime);
            if (!TryMoveCarried(Mathf.Lerp(lowerFrom, 0f, Ease(progress)), dt, out bool blocked))
            {
                CancelCarry();
                return;
            }
            if (blocked && !lockedPlayer.IsGrounded)
            {
                CancelCarry();
                return;
            }
            if (blocked || progress >= 1f)
                BeginOpen();
        }

        //核对移动锁和胶囊状态，同步移动玩家与手腕并保留碰撞检测
        private bool TryMoveCarried(float height, float dt, out bool blocked)
        {
            blocked = false;
            if (!lockedPlayer || lockedPlayer != playerMovement || !lockedPlayer.IsMovementLockedBy(this) ||
                !PlayerCapsuleSampler.TryCapture(playerCapsule, out CapsuleSnapshot live, out _) ||
                live.radius != lockedCapsule.radius || live.height != lockedCapsule.height ||
                (Vector3.ProjectOnPlane(lockedPlayer.transform.position - lockedPosition, Vector3.up)).sqrMagnitude > 0.0001f)
                return false;

            Pose goal = Translated(carryFrom, height);
            CapsuleSnapshot proposed = lockedCapsule;
            proposed.center += height * Vector3.up;
            if (!PoseIsClear(goal, proposed) || !DriveWrist(goal, dt))
                return false;

            float beforeY = lockedPlayer.transform.position.y;
            float targetY = lockedPosition.y + height;
            if (!lockedPlayer.TryMoveWhileLocked(this, targetY, out CollisionFlags flags))
                return false;
            if (!PlayerCapsuleSampler.TryCapture(playerCapsule, out live, out _))
                return false;

            Vector3 actual = lockedPlayer.transform.position;
            lastLiftDistance = Mathf.Max(lastLiftDistance, actual.y - lockedPosition.y);
            if (Vector3.ProjectOnPlane(actual - lockedPosition, Vector3.up).sqrMagnitude > 0.0001f)
                return false;
            //用实际高度判断是否受阻，再让手腕贴合玩家实际到达的位置
            float deltaY = actual.y - targetY;
            blocked = Mathf.Abs(deltaY) > CarryPositionTolerance ||
                (targetY > beforeY && (flags & CollisionFlags.Above) != 0);
            // The capsule's skin can stop a few millimetres before its target on landing.
            // Follow the achieved height even when this is within the allowed travel error.
            if (Mathf.Abs(deltaY) > 0.0001f)
            {
                goal = Translated(carryFrom, actual.y - lockedPosition.y);
                if (!PoseIsClear(goal, live) || !DriveWrist(goal, dt))
                    return false;
            }
            return true;
        }

        //搬运条件失效时释放玩家并张手
        private void CancelCarry()
        {
            outcome = "Carry cancelled: contact or clearance lost";
            ReleasePlayer();
            BeginOpen();
        }

        //记录当前闭合程度和手腕偏移，避免张手时跳位
        private void BeginOpen()
        {
            openFrom = closure;
            openPathOffset = wrist.position - CloseGoal(closure).position;
            Enter(Phase.Open);
        }

        //逐步伸开手指并检查净空，结束后收回巨手
        private void UpdateOpen(float dt)
        {
            float progress = Progress(openTime);
            float nextClosure = openFrom * (1f - progress);
            SetClosure(nextClosure);
            Pose goal = CloseGoal(nextClosure);
            goal.position += openPathOffset;
            if (!PoseIsSafeWithCurrentPlayer(goal) || !DriveWrist(goal, dt))
            {
                SetClosure(closure);
                outcome = "Opening obstructed: withdrawing hand";
                BeginReturn();
                return;
            }
            closure = nextClosure;
            ApplyFingers();
            if (progress >= 1f)
                BeginReturn(true);
        }

        //释放玩家，并尝试在收回路径上加入抬腕避让点
        private void BeginReturn(bool alreadyWithdrawn = false)
        {
            ReleasePlayer();
            returnFrom = WorldPose(wrist);
            returnVia = new Pose(returnFrom.position + 0.65f * Vector3.up + 0.3f * approachSide,
                returnFrom.rotation);
            if (!arm.IsWristReachable(returnVia.position))
                returnVia.position = returnFrom.position + 0.65f * Vector3.up;
            if (!arm.IsWristReachable(returnVia.position))
                returnVia = returnFrom;
            returnClosure = closure;
            returningToRest = alreadyWithdrawn;
            returnToRestDuration = alreadyWithdrawn ? returnTime : returnTime * 0.65f;
            Enter(Phase.Return);
        }

        //需要时先撤离抓取位置，再回到静止点，受阻时暂停推进
        private void UpdateReturn(float dt, double now)
        {
            if (!returningToRest)
            {
                float retract = Progress(returnTime * 0.35f);
                Pose goal = Blend(returnFrom, returnVia, retract);
                if (!PoseIsSafeWithCurrentPlayer(goal) || !DriveWrist(goal, dt))
                {
                    elapsed = Mathf.Max(0f, elapsed - dt);
                    outcome = "Return blocked: waiting for clearance";
                    return;
                }
                if (retract >= 1f)
                {
                    returnFrom = WorldPose(wrist);
                    returnClosure = closure;
                    elapsed = 0f;
                    returningToRest = true;
                }
                return;
            }
            float progress = Progress(returnToRestDuration);
            float nextClosure = returnClosure * (1f - Ease(progress));
            SetClosure(nextClosure);
            Pose returning = Blend(returnFrom, WorldPose(restWristTarget), progress);
            if (!PoseIsSafeWithCurrentPlayer(returning) || !DriveWrist(returning, dt))
            {
                SetClosure(closure);
                elapsed = Mathf.Max(0f, elapsed - dt);
                outcome = "Return blocked: waiting for clearance";
                return;
            }
            closure = nextClosure;
            ApplyFingers();
            if (progress >= 1f)
            {
                ResetFingers();
                readyAt = now + restTime;
                Enter(Phase.Idle);
            }
        }

        //记录实际接触的手指数和各指尖的目标误差
        private void ReadContacts(CapsuleSnapshot capsule)
        {
            fingerContacts = 0;
            for (int i = 0; i < DigitCount; i++)
            {
                fingertipErrors[i] = TryFingertipTarget(capsule, i, out Vector3 target)
                    ? Vector3.Distance(rigFingers[i].Rig.tip.position, target)
                    : float.PositiveInfinity;
                if (clearance.FingertipTouches(i, WorldPose(rigFingers[i].Rig.joint3), capsule,
                    MeshContactTolerance))
                    fingerContacts++;
            }
        }

        //检查手部与地面、玩家之间的净空，以及手指彼此的间距
        private bool PoseIsClear(Pose pose, CapsuleSnapshot capsule)
        {
            if (!clearance.IsClear(pose, solvers, floorY, floorClearance, capsule, MeshContactSlack))
                return false;
            foreach (Finger finger in rigFingers)
                if (!finger.Solver.IsClear(finger.ParentPose(pose), capsule, fingerRadius))
                    return false;
            for (int i = 0; i < solvers.Length; i++)
                for (int j = 0; j < i; j++)
                    if (!solvers[i].HasClearanceFrom(solvers[j], 2f * fingerRadius))
                        return false;
            return true;
        }

        //按玩家当前胶囊体检查姿势，胶囊体禁用时检查手部和地面
        private bool PoseIsSafeWithCurrentPlayer(Pose pose)
        {
            if (PlayerCapsuleSampler.TryCapture(playerCapsule, out CapsuleSnapshot live, out _))
                return PoseIsClear(pose, live);
            return !playerCapsule.enabled && clearance.IsClear(pose, solvers, floorY, floorClearance);
        }

        //向下探测脚边地面，排除角色自身并筛选可站立表面
        private float StandingFloor(CapsuleSnapshot capsule)
        {
            float feetY = capsule.center.y - 0.5f * capsule.height;
            float planeY = feetY;
            int count = Physics.RaycastNonAlloc(capsule.center, Vector3.down, floorHits,
                0.5f * capsule.height + 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = floorHits[i];
                if (hit.collider && !hit.collider.transform.IsChildOf(playerMovement.transform) &&
                    hit.normal.y > 0.55f && Mathf.Abs(hit.point.y - feetY) <= 0.15f)
                    planeY = Mathf.Max(planeY, hit.point.y);
            }
            return planeY;
        }

        //随手指逐步合拢，让手腕从预抓点下降到夹取点
        private Pose CloseGoal(float progress)
        {
            // Start moving with the fingers, then ease in once the lower links have curled clear.
            float lateDescent = Mathf.Pow(progress, WristDescentExponent) *
                (1f + WristDescentExponent * (1f - progress));
            float descent = 0.5f * (Ease(progress) + lateDescent);
            return new Pose(Vector3.Lerp(prePinch.position, pinchWrist.position, descent), pinchWrist.rotation);
        }

        //应用手腕目标、刷新手臂解算并检查实际位置误差
        private bool DriveWrist(Pose goal, float dt) =>
            palmControl.TryApplyWristGoal(goal, Mathf.Min(dt, 0.05f)) && arm.Refresh() &&
            Vector3.Distance(wrist.position, goal.position) <= PoseErrorTolerance;

        //插值各指闭合角度，让拇指提前弯曲以避开食指
        private void SetClosure(float amount)
        {
            float bend = Ease(amount);
            // Move the thumb farther early in the curl to clear the index finger.
            // Both curves begin and end at the same times.
            float thumbBend = Ease(amount + ThumbCurlLead * amount * (1f - amount));
            for (int i = 0; i < rigFingers.Length; i++)
            {
                Finger finger = rigFingers[i];
                float fingerBend = i == Thumb ? thumbBend : bend;
                for (int angle = 0; angle < angleScratch.Length; angle++)
                    angleScratch[angle] = fingerBend * finger.ClosedAngles[angle];
                finger.Solver.SetAngles(angleScratch);
            }
        }

        private void ApplyFingers()
        {
            foreach (Finger finger in rigFingers)
                finger.Apply();
        }

        private void ResetSolvers()
        {
            foreach (FingerCcdSolver solver in solvers)
                solver.Reset();
        }

        //重置求解器和闭合进度，并把手指恢复到初始姿势
        private void ResetFingers()
        {
            ResetSolvers();
            closure = 0f;
            ApplyFingers();
        }

        //释放玩家移动锁，并通知抓取反馈组件
        private void ReleasePlayer()
        {
            if (!lockedPlayer) return;
            lockedPlayer.ReleaseMovementLock(this);
            lockedPlayer = null;
            if (feedback) feedback.OnGrabReleased();
        }

        //读取三节指骨和指尖位置，为每根手指建立 CCD 求解器
        private bool TryBuildFingers()
        {
            rigFingers = new Finger[fingers.Length];
            solvers = new FingerCcdSolver[fingers.Length];
            Quaternion invWrist = Quaternion.Inverse(wrist.rotation);
            for (int i = 0; i < fingers.Length; i++)
            {
                FingerLineView rig = fingers[i];
                if (!FingerValid(rig))
                    return false;
                Transform parent = rig.joint1.parent;
                var manual = rig.GetComponent<FingerGripDriver>();
                float spread = i == Thumb ? 82f : 65f;
                solvers[i] = new FingerCcdSolver(
                    new[] { LocalPose(rig.joint1), LocalPose(rig.joint2), LocalPose(rig.joint3) },
                    rig.tip.localPosition, parent.InverseTransformDirection(wrist.up),
                    new Vector2(-spread, spread), FlexLimits);
                rigFingers[i] = new Finger
                {
                    Rig = rig,
                    ManualDriver = manual,
                    ManualDriverEnabled = manual && manual.enabled,
                    AnchorInWrist = new Pose(invWrist * (parent.position - wrist.position), invWrist * parent.rotation),
                    Solver = solvers[i]
                };
            }
            return true;
        }

        //检查手臂、玩家和已接管的骨骼绑定是否仍然有效
        private bool RigAvailable()
        {
            if (!palmControl || !palmControl.isActiveAndEnabled || !arm || !arm.isActiveAndEnabled ||
                !shoulder || !wrist || !restWristTarget || !playerCapsule || !playerMovement ||
                !playerMovement.gameObject.activeInHierarchy || playerCapsule.gameObject != playerMovement.gameObject)
                return false;
            if (ownsRig)
            {
                if (drivenPalm != palmControl || drivenArm != arm || drivenPlayer != playerMovement)
                    return false;
                foreach (Finger finger in rigFingers)
                    if (!FingerValid(finger.Rig))
                        return false;
            }
            return true;
        }

        //验证手腕、三个指节和指尖的父子层级
        private bool FingerValid(FingerLineView rig) =>
            wrist && rig && rig.wrist == wrist && rig.joint1 && rig.joint1.parent && rig.joint1.IsChildOf(wrist) &&
            rig.joint2 && rig.joint2.parent == rig.joint1 && rig.joint3 && rig.joint3.parent == rig.joint2 &&
            rig.tip && rig.tip.parent == rig.joint3;

        //切换抓取阶段，并清零该阶段的计时
        private void Enter(Phase next)
        {
            phase = next;
            elapsed = 0f;
        }

        private float Progress(float seconds) => Mathf.Clamp01(elapsed / Mathf.Max(0.05f, seconds));
        private static float Ease(float t) => t * t * (3f - 2f * t);
        private static Pose Blend(Pose a, Pose b, float t) =>
            new Pose(Vector3.Lerp(a.position, b.position, Ease(t)), Quaternion.Slerp(a.rotation, b.rotation, Ease(t)));
        private static Pose Translated(Pose pose, float height) => new Pose(pose.position + height * Vector3.up, pose.rotation);
        private static Pose WorldPose(Transform item) => new Pose(item.position, item.rotation);
        private static Pose LocalPose(Transform item) => new Pose(item.localPosition, item.localRotation);

        //选中物体时绘制静止腕点和当前夹取目标
        private void OnDrawGizmosSelected()
        {
            if (restWristTarget)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(restWristTarget.position, 0.2f);
            }
            if (ownsRig && phase != Phase.Idle && phase != Phase.Return)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(pinchWrist.position, 0.14f);
            }
        }
    }
}