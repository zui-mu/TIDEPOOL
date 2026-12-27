using System.Collections.Generic;
using TidePool.Core;
using TidePool.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

//瞄准与喷水射击
namespace TidePool.Bathhouse
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class BathhouseAimController : MonoBehaviour, IAimMode
    {
        public const string AimLayer = "Bathhouse Aim";
        public const string ClipTimeParameter = "BathhouseShootingTime";
        private static readonly int ClipTime = Animator.StringToHash(ClipTimeParameter);

        [SerializeField] private PlayerMovement movement;
        [SerializeField] private CharacterController capsule;
        [SerializeField] private GirlPlayerAnimation girl;
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private BathhouseWaterJet jet;
        [SerializeField] private MeshCollider stairSurface;
        [SerializeField] private Transform sightTarget;
        [SerializeField] private BoxCollider aimArea;
        [SerializeField] private GameObject hint;
        [SerializeField] private GameObject reticle;
        [SerializeField] private AnimationClip shooting;
        [SerializeField, Min(0)] private int holdFrame = 4;
        [SerializeField, Min(1)] private int emissionFrame = 12;
        [SerializeField, Min(.01f)] private float transitionSeconds = .25f;
        [SerializeField, Range(25, 80)] private float shoulderFov = 43;
        [SerializeField] private Vector3 shoulderOffset = new(.68f, .04f, -.95f);
        [SerializeField] private Vector2 turnLimits = new(24, 19);
        [SerializeField, Min(0)] private float mouseSensitivity = .12f;
        [SerializeField, Min(.01f)] private float standSeconds = .12f;

        private enum AimState { Roaming, Raising, Ready, Shooting }
        private AimState state;
        private Camera view;
        private int aimLayer;
        private float stillTime, poseWeight, shotFrame;
        private bool emitAfterAnimation, emitted, releasedClick;
        private Vector2 lookOffset;
        private Quaternion enteringFacing, aimFacing;
        private Vector3 aimPoint;
        private CursorLockMode previousLock;
        private bool previousCursorVisible;
        private readonly List<RaycastResult> uiHits = new();
        private RectTransform horizontalMark, verticalMark;

        public bool IsAiming => state != AimState.Roaming;
        public bool IsReady => state == AimState.Ready;
        void IAimMode.EndAim() => EndAim();

        private void Awake()
        {
            if (reticle)
            {
                horizontalMark = reticle.transform.Find("Horizontal") as RectTransform;
                verticalMark = reticle.transform.Find("Vertical") as RectTransform;
            }
            if (!movement || !capsule || !girl || !girl.animator || !girl.visualRoot ||
                !cameraFollow || !jet || (!stairSurface && (!aimArea || !sightTarget)) || !shooting ||
                !(view = cameraFollow.GetComponent<Camera>()) ||
                (aimLayer = girl.animator.GetLayerIndex(AimLayer)) < 0 ||
                holdFrame >= emissionFrame || emissionFrame >= shooting.length * shooting.frameRate)
            {
                Debug.LogError("Bathhouse aim is missing its scene or animation bindings.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            if (!movement || !capsule || !girl || !girl.animator || !cameraFollow || !view || !jet)
            {
                enabled = false;
                return;
            }

            //读取键盘和鼠标
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            bool swap = keyboard?.qKey.wasPressedThisFrame == true;
            bool exit = keyboard?.escapeKey.wasPressedThisFrame == true;
            //判断游戏是否暂停
            bool inputBlocked = Time.timeScale == 0 || SettingsHost.BlocksGameplayInput;
            bool canStand = !inputBlocked && movement.isActiveAndEnabled && !movement.IsMovementLocked &&
                capsule.enabled && movement.HasMotionSample && movement.IsGrounded &&
                movement.PlanarVelocity.sqrMagnitude < .035f * .035f && IsOnStairs();
            stillTime = canStand ? stillTime + Time.deltaTime : 0;
            //没瞄准但是静止站着就进入提升提示
            if (hint) hint.SetActive(!IsAiming && stillTime >= standSeconds);

            if (!IsAiming)
            {
                if (swap && !exit && jet.isActiveAndEnabled && stillTime >= standSeconds && !PointerOverUi(mouse))
                    Begin();
                return;
            }
            //强制退出
            // Handle cancellation before reading a click or crossing the committed animation frame.
            if (swap || exit || !canStand || !girl.animator.isActiveAndEnabled || !jet.isActiveAndEnabled ||
                !movement.OwnsMovementInput(this) || !cameraFollow.OwnsShoulderView(this))
            {
                EndAim();
                return;
            }

            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                lookOffset.x = Mathf.Clamp(lookOffset.x + delta.x, -turnLimits.x, turnLimits.x);
                lookOffset.y = Mathf.Clamp(lookOffset.y - delta.y, -turnLimits.y, turnLimits.y);
            }

            float lastFrame = shooting.length * shooting.frameRate;

            switch (state)
            {
                //抬手阶段，过渡瞄准动画混合权重
                case AimState.Raising:
                    poseWeight = Mathf.MoveTowards(poseWeight, 1f, Time.deltaTime / transitionSeconds);
                    if (poseWeight >= 1f) state = AimState.Ready;
                    break;
                //瞄准姿势
                case AimState.Ready:
                    //检测到鼠标，上一帧鼠标左键松开，这一帧左键按下，鼠标没有在界面其它ui元素比如设置上
                    if (mouse != null && releasedClick && mouse.leftButton.wasPressedThisFrame && !PointerOverUi(mouse))
                    {
                        //状态切换为正在射击
                        state = AimState.Shooting;
                        //把动画播放进度重置到“持稳起手帧”（holdFrame），从这一帧开始往后播放发力喷水的动作。
                        shotFrame = holdFrame;
                        //把“本次射击是否已经喷过水”的标记清零，保证这一发待会儿能正常触发喷水。
                        emitted = false;
                    }
                    break;
                //播发射动作
                case AimState.Shooting:
                    //人物动画
                    shotFrame = Mathf.Min(lastFrame, shotFrame + Time.deltaTime * shooting.frameRate);
                    //动作到了出水那一帧emissionFrame
                    if (!emitted && shotFrame >= emissionFrame)
                    {
                        emitted = true;
                        emitAfterAnimation = true;
                    }
                    //喷水动画放完了
                    if (shotFrame >= lastFrame && !emitAfterAnimation)
                    {
                        state = AimState.Ready;
                        shotFrame = holdFrame;
                    }
                    break;
            }
            releasedClick = mouse != null && !mouse.leftButton.isPressed;
            UpdateView();
            float sampleFrame = emitAfterAnimation ? emissionFrame : shotFrame;
            girl.animator.SetFloat(ClipTime, Mathf.Min(.9999f, sampleFrame / lastFrame));
            girl.animator.SetLayerWeight(aimLayer, Mathf.SmoothStep(0f, 1f, poseWeight));
        }

        private bool IsOnStairs()
        {
            if (!stairSurface) return IsInMainEyeArea();
            Bounds bounds = capsule.bounds;
            Vector3 probe = bounds.center;
            probe.y = bounds.min.y + .19f;
            // The saved continuous stair mesh keeps the dry floor and the upper landing out of aim.
            return stairSurface.enabled && stairSurface.Raycast(new Ray(probe, Vector3.down), out _, .41f);
        }

        private bool IsInMainEyeArea()
        {
            if (!aimArea || !aimArea.enabled) return false;
            Vector3 feet = capsule.bounds.center;
            feet.y = capsule.bounds.min.y + .06f;
            return (aimArea.ClosestPoint(feet) - feet).sqrMagnitude < .000001f;
        }

        private void Begin()
        {
            //向移动脚本申请暂时接管并屏蔽普通移动
            if (!movement.TrySuppressMovementInput(this)) return;
            //向摄像机申请开启越肩视角并缩窄视野
            if (!cameraFollow.TryBeginShoulderView(this, shoulderFov))
            {
                movement.ReleaseMovementInput(this);
                return;
            }
            //记下原来的鼠标状态
            previousLock = Cursor.lockState;
            //把鼠标锁定在屏幕中心并隐藏光标
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            enteringFacing = girl.visualRoot.rotation;
            Vector3 focus = ShoulderFocus();
            aimPoint = sightTarget && IsInMainEyeArea() ? sightTarget.position : focus + view.transform.forward * 12f;
            Vector3 forward = Vector3.ProjectOnPlane(aimPoint - focus, Vector3.up);
            aimFacing = forward.sqrMagnitude > .0001f ? Quaternion.LookRotation(forward) : enteringFacing;
            lookOffset = Vector2.zero;
            poseWeight = 0;
            shotFrame = holdFrame;
            releasedClick = false;
            emitted = emitAfterAnimation = false;
            state = AimState.Raising;
            if (hint) hint.SetActive(false);
            if (reticle) reticle.SetActive(true);
            cameraFollow.ShoulderViewUpdated += UpdateShot;
            UpdateView();
        }

        private void UpdateView()
        {
            //动作
            float weight = Mathf.SmoothStep(0f, 1f, poseWeight);
            //朝向：基准朝向＋鼠标水平旋转
            Quaternion turned = aimFacing * Quaternion.Euler(0, lookOffset.x, 0);
            girl.visualRoot.rotation = Quaternion.Slerp(enteringFacing, turned, weight);
            cameraFollow.SetShoulderView(this, ShoulderFocus(), turned * shoulderOffset, aimPoint, lookOffset, weight);
        }

        private Vector3 ShoulderFocus()
        {
            Vector3 focus = capsule.bounds.center;
            focus.y = capsule.bounds.min.y + capsule.bounds.size.y * .84f;
            return focus;
        }

        //获取场景的 UI 事件系统
        private bool PointerOverUi(Mouse mouse)
        {
            var system = EventSystem.current;
            if (!system) return false;
            //所以检测点取屏幕正中心
            Vector2 position = IsAiming ? (Vector2)view.pixelRect.center : mouse?.position.ReadValue() ?? Vector2.zero;
            //向该位置发射 UI 检测射线，只要命中了任何 GraphicRaycaster（常规 2D UI 元素），就返回 true
            system.RaycastAll(new PointerEventData(system) { position = position }, uiHits);
            return uiHits.Exists(hit => hit.module is UnityEngine.UI.GraphicRaycaster);
        }

        //更新射击与准星
        private void UpdateShot()
        {
            if (!movement.OwnsMovementInput(this)) return;
            //从屏幕正中央 (0.5, 0.5) 向前射出一条视线射线。
            Ray sight = view.ViewportPointToRay(new Vector3(.5f, .5f));
            //检查之前在 Shooting 状态里立下的待办旗标：是不是刚好播到出水帧、等着现在喷水？
            if (emitAfterAnimation)
            {
                emitAfterAnimation = false;
                //正式调用喷水组件，沿着这条中心视线发射水柱。
                jet.Fire(sight);
            }
            //计算准星在 3D 世界里的真实落点
            if (!horizontalMark || !verticalMark) return;
            Vector3 endpoint = jet.IsWaterVisible ? jet.LastEndpoint : jet.PreviewEndpoint(sight);
            //把 3D 落点投影到屏幕上，并挪动十字准星
            Vector3 screen = view.WorldToScreenPoint(endpoint);
            bool shown = screen.z > 0f && view.pixelRect.Contains(screen);
            horizontalMark.gameObject.SetActive(shown);
            verticalMark.gameObject.SetActive(shown);
            if (shown && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)reticle.transform, screen, view, out Vector2 point))
                horizontalMark.anchoredPosition = verticalMark.anchoredPosition = point;
        }

        internal void EndAim()
        {
            if (!IsAiming) return;
            state = AimState.Roaming;
            stillTime = 0;
            emitAfterAnimation = emitted = releasedClick = false;
            if (movement) movement.ReleaseMovementInput(this);
            if (cameraFollow)
            {
                cameraFollow.ShoulderViewUpdated -= UpdateShot;
                cameraFollow.EndShoulderView(this);
            }
            if (girl && girl.animator) girl.animator.SetLayerWeight(aimLayer, 0f);
            if (reticle) reticle.SetActive(false);
            if (Cursor.lockState == CursorLockMode.Locked)
                Cursor.lockState = previousLock;
            // The editor can release the lock on Escape before the gameplay update.
            Cursor.visible = previousCursorVisible;
        }

        private void OnDisable()
        {
            EndAim();
            if (hint) hint.SetActive(false);
        }
    }
}
