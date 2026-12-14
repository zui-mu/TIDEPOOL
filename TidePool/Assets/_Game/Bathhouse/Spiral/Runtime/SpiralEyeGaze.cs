using UnityEngine;

//悬眼追视、受击转身与结局注视
namespace TidePool.Bathhouse
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(Animator))]
    public sealed class SpiralEyeGaze : MonoBehaviour
    {
        private static readonly int Watching = Animator.StringToHash("Watching");
        private const float RestYaw = 32f;
        private const float TrackingSpeed = 260f;
        private const float FinaleTrackingSpeed = 380f;
        private const float HeadOffset = .15f;
        private const float ExitGrace = .25f;
        private const float MinimumWatchTime = .85f;
        private const float FacingThreshold = .94f;
        private const float WetFloorWatchRadius = 5.5f;

        [SerializeField] private Transform globe;
        [SerializeField] private CharacterController player;
        [SerializeField, Range(0f, 1f)] private float gazeWeight;
        [SerializeField] private Transform stairSpace;
        [SerializeField] private Vector2 sectorAngles;
        [SerializeField] private Vector2 treadHeights;
        [SerializeField, Range(75f, 179f)] private float maximumYaw = 150f;
        [SerializeField, Range(35f, 85f)] private float maximumPitch = 58f;

        private Animator animator;
        private Quaternion authoredRotation;
        private Quaternion restRotation;
        private Quaternion trackingRotation;
        private bool initialized;
        private bool inside;
        private bool watchingWetFloor;
        private bool watching;
        private bool turnedAway;
        private bool lookingForFinale;
        private Quaternion awayRotation;
        private float minimumWatchEnd;
        private float returnAt;
        public Transform Globe => globe;

        //检查追视状态、眼球朝向以及视线是否被挡
        public bool IsWatchingPlayer
        {
            get
            {
                if (!isActiveAndEnabled || lookingForFinale || turnedAway || !watching || !player.enabled ||
                    (!watchingWetFloor && (!inside || !IsOnTreads())))
                    return false;
                Vector3 toHead = PlayerHead() - globe.position;
                if (Vector3.Dot(globe.forward, toHead.normalized) < FacingThreshold)
                    return false;
                return SightIsClear(globe.position + toHead);
            }
        }

        //受击后计算背对玩家的朝向，并结束普通追视
        internal void TurnAway()
        {
            if (!initialized || turnedAway) return;
            Vector3 away = Vector3.ProjectOnPlane(globe.position - PlayerHead(), Vector3.up);
            if (away.sqrMagnitude < .0001f) away = -globe.forward;
            awayRotation = Quaternion.Inverse(globe.parent.rotation) * Quaternion.LookRotation(away);
            turnedAway = true;
            inside = watching = watchingWetFloor = false;
            animator.SetBool(Watching, false);
        }

        //结局开始后，眼球改为追看指定位置
        internal void LookForFinale(Vector3 point)
        {
            lookingForFinale = true;
            RotateForFinale(globe, point);
        }

        internal void EndFinaleLook() => lookingForFinale = false;

        //以固定角速度平滑转向结局目标
        internal static void RotateForFinale(Transform eye, Vector3 point)
        {
            Vector3 direction = point - eye.position;
            if (direction.sqrMagnitude < .0001f) return;

            Quaternion target = Quaternion.FromToRotation(eye.forward, direction) * eye.rotation;
            eye.rotation = Quaternion.RotateTowards(eye.rotation, target, FinaleTrackingSpeed * Time.deltaTime);
        }

        //绑定眼球、玩家和楼梯追视范围
        public void Configure(Transform eyeGlobe, CharacterController playerBody, Transform stairs,
            Vector2 angleBounds, Vector2 heightBounds)
        {
            globe = eyeGlobe;
            player = playerBody;
            stairSpace = stairs;
            sectorAngles = angleBounds;
            treadHeights = heightBounds;
        }

        //检查组件绑定，初始化眼球的静止朝向
        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (!globe || !globe.parent || !player || !animator.runtimeAnimatorController)
            {
                enabled = false;
                return;
            }

            authoredRotation = globe.localRotation;
            restRotation = authoredRotation * Quaternion.Euler(0f, RestYaw, 0f);
            trackingRotation = restRotation;
            globe.localRotation = restRotation;
            initialized = true;
        }

        //玩家进入或停留在触发区时，检查是否站在指定踏步
        private void OnTriggerEnter(Collider other) => CheckPlayer(other);

        private void OnTriggerStay(Collider other) => CheckPlayer(other);

        private void CheckPlayer(Collider other)
        {
            if (turnedAway || !isActiveAndEnabled || other != player || !IsOnTreads()) return;
            inside = true;
            StartWatching();
        }

        //湿地面追视，检查玩家和眼球的高度、距离及视线
        internal void SetWetFloorWatch(bool wet)
        {
            if (!initialized || !isActiveAndEnabled || turnedAway || !stairSpace || !player) return;
            Bounds capsule = player.bounds;
            Vector3 feet = capsule.center - Vector3.up * capsule.extents.y;
            Vector3 head = PlayerHead();
            bool shouldWatch = wet && player.enabled && stairSpace.InverseTransformPoint(feet).y < .32f &&
                stairSpace.InverseTransformPoint(globe.position).y < 4.8f &&
                (head - globe.position).sqrMagnitude <= WetFloorWatchRadius * WetFloorWatchRadius && SightIsClear(head);
            if (shouldWatch == watchingWetFloor) return;
            watchingWetFloor = shouldWatch;
            if (shouldWatch) StartWatching();
            else if (!inside) WaitBeforeRest();
        }

        //用线段检测视线遮挡，忽略触发器
        private bool SightIsClear(Vector3 head) =>
            !Physics.Linecast(globe.position, head, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            hit.collider.transform.IsChildOf(player.transform);

        //开启追视动画，记录最短注视时间
        private void StartWatching()
        {
            if (watching) return;

            if (gazeWeight <= .001f)
                trackingRotation = GetTargetRotation();
            minimumWatchEnd = Time.time + MinimumWatchTime;
            watching = true;
            animator.SetBool(Watching, true);
        }

        //玩家离开时解除踏步触发，湿地面仍可维持追视
        private void OnTriggerExit(Collider other)
        {
            if (isActiveAndEnabled && other == player)
                Leave();
        }

        private void Leave()
        {
            if (!inside) return;
            inside = false;
            if (!watchingWetFloor) WaitBeforeRest();
        }

        //等待最短注视时间和离开后的宽限时间都结束
        private void WaitBeforeRest() => returnAt = Mathf.Max(minimumWatchEnd, Time.time + ExitGrace);

        //更新眼球朝向，处理受击背对、普通追视和回正
        private void LateUpdate()
        {
            if (!globe || lookingForFinale) return;
            if (turnedAway)
            {
                globe.localRotation = Quaternion.RotateTowards(globe.localRotation, awayRotation,
                    TrackingSpeed * Time.deltaTime);
                return;
            }
            if (inside && (!player || !player.enabled || !IsOnTreads()))
                Leave();
            if (watching && ((!inside && !watchingWetFloor && Time.time >= returnAt) || !player || !player.enabled))
            {
                watching = false;
                inside = false;
                animator.SetBool(Watching, false);
            }

            if (watching)
                trackingRotation = Quaternion.RotateTowards(trackingRotation, GetTargetRotation(),
                    TrackingSpeed * Time.deltaTime);

            // The controller blends only the weight. The globe has a single rotation writer.
            globe.localRotation = Quaternion.Slerp(restRotation, trackingRotation, gazeWeight);
        }

        //用脚部高度和楼梯扇区角度确认玩家所在的踏步范围
        private bool IsOnTreads()
        {
            if (!stairSpace) return true;
            Bounds capsule = player.bounds;
            Vector3 foot = capsule.center - Vector3.up * capsule.extents.y;
            Vector3 local = stairSpace.InverseTransformPoint(foot);
            if (local.y < treadHeights.x - .55f || local.y > treadHeights.y + .70f)
                return false;
            float angle = Mathf.Atan2(local.x, -local.z) * Mathf.Rad2Deg;
            float center = (sectorAngles.x + sectorAngles.y) * .5f;
            return Mathf.Abs(Mathf.DeltaAngle(center, angle)) <= (sectorAngles.y - sectorAngles.x) * .5f;
        }

        //计算朝向玩家头部的目标旋转，限制左右和上下转角
        private Quaternion GetTargetRotation()
        {
            Vector3 direction = globe.parent.InverseTransformDirection(PlayerHead() - globe.position);
            direction = Quaternion.Inverse(authoredRotation) * direction;
            if (direction.sqrMagnitude < .0001f) return trackingRotation;

            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float horizontal = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
            float pitch = -Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg;
            return authoredRotation * Quaternion.Euler(
                Mathf.Clamp(pitch, -maximumPitch, maximumPitch),
                Mathf.Clamp(yaw, -maximumYaw, maximumYaw), 0f);
        }

        //用角色碰撞体顶部估算头部位置
        private Vector3 PlayerHead()
        {
            Bounds capsule = player.bounds;
            return new Vector3(capsule.center.x, capsule.max.y - HeadOffset, capsule.center.z);
        }

        //禁用组件时清理追视状态，恢复静止或背对朝向
        private void OnDisable()
        {
            if (!initialized) return;
            inside = watching = watchingWetFloor = lookingForFinale = false;
            gazeWeight = 0f;
            if (animator && animator.isInitialized)
            {
                animator.SetBool(Watching, false);
                animator.Play("Base Layer.Rest", 0, 0f);
            }
            if (globe) globe.localRotation = turnedAway ? awayRotation : restRotation;
        }
    }
}