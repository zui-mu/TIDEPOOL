using UnityEngine;
using UnityEngine.InputSystem;

//跳跃表现接口，处理跳跃请求、起跳许可和地面移动限制
public interface IPlayerJumpHandler
{
    bool HandleJumpRequest(bool hasMovementInput);
    bool SuppressGroundMovement { get; }
    bool CanExecuteAnimatedJump { get; }
    void CancelJump();
}

//玩家移动、跳跃、碰撞与输入接管
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 3f;
    [SerializeField] private float runSpeed = 6f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private Transform cameraTransform;
    [Tooltip("Metres per second squared. Zero preserves the original instant movement.")]
    [SerializeField, Min(0f)] private float acceleration;

    public event System.Action MotionReset;

    private CharacterController controller;
    private float verticalVelocity;
    private Vector3 requestedVelocity;
    private IPlayerJumpHandler jumpHandler;
    private bool animatedLaunchPending;
    private Object movementLockOwner;
    private Object movementInputOwner;
    private int inputReleasedFrame = -1;
    public Vector3 PlanarVelocity { get; private set; }
    public float VerticalSpeed { get; private set; }
    public bool IsGrounded { get; private set; }
    public float WalkSpeed => walkSpeed;
    public float RunSpeed => runSpeed;
    //由目标跳高和重力大小计算起跳速度
    public float JumpTakeoffSpeed => Mathf.Sqrt(Mathf.Max(0f, jumpHeight * -2f * gravity));
    public bool HasMotionSample { get; private set; }
    public bool IsMovementLocked => movementLockOwner;
    public bool IsMovementInputSuppressed => movementInputOwner;
    public bool HitCeiling { get; private set; }
    public uint JumpLaunchSequence { get; private set; }

    private void Awake() { controller = GetComponent<CharacterController>(); }
    //组件禁用时释放移动锁、输入接管状态并清除速度
    private void OnDisable()
    {
        movementLockOwner = null;
        movementInputOwner = null;
        inputReleasedFrame = -1;
        ResetMotion();
    }

    //申请移动锁，成功后清除当前速度并暂停常规移动更新
    public bool TryLockMovement(Object owner)
    {
        if (!owner || !isActiveAndEnabled || !controller || !controller.enabled ||
            (movementLockOwner && movementLockOwner != owner))
            return false;

        if (movementLockOwner == owner)
            return true;

        movementLockOwner = owner;
        ResetMotion();
        IsGrounded = controller.isGrounded;
        HasMotionSample = true;
        return true;
    }

    public bool IsMovementLockedBy(Object owner) => owner && movementLockOwner == owner;
    public bool OwnsMovementInput(Object owner) => owner && movementInputOwner == owner;

    //接管移动输入，清除水平移动请求并取消待执行跳跃
    public bool TrySuppressMovementInput(Object owner)
    {
        if (!owner || !isActiveAndEnabled || !controller.enabled || movementLockOwner ||
            (movementInputOwner && movementInputOwner != owner)) return false;
        if (movementInputOwner == owner) return true;
        movementInputOwner = owner;
        requestedVelocity = Vector3.zero;
        animatedLaunchPending = false;
        jumpHandler?.CancelJump();
        return true;
    }

    //由接管方释放输入，跳过释放当帧的键盘读取
    public void ReleaseMovementInput(Object owner)
    {
        if (!OwnsMovementInput(owner)) return;
        movementInputOwner = null;
        inputReleasedFrame = Time.frameCount;
    }

    //移动锁持有者可通过角色控制器升降，保留碰撞检测
    internal bool TryMoveWhileLocked(Object owner, float targetWorldHeight, out CollisionFlags flags)
    {
        flags = CollisionFlags.None;
        if (!IsMovementLockedBy(owner) || !isActiveAndEnabled || !controller || !controller.enabled ||
            float.IsNaN(targetWorldHeight) || float.IsInfinity(targetWorldHeight))
            return false;

        float delta = targetWorldHeight - transform.position.y;
        if (Mathf.Abs(delta) > 0.00001f)
            flags = controller.Move(delta * Vector3.up);
        IsGrounded = controller.isGrounded || (flags & CollisionFlags.Below) != 0;
        HitCeiling = (flags & CollisionFlags.Above) != 0;
        HasMotionSample = true;
        return true;
    }

    //只有当前持有者可以解除移动锁
    public void ReleaseMovementLock(Object owner)
    {
        if (IsMovementLockedBy(owner))
            movementLockOwner = null;
    }

    //注册跳跃处理器，避免其他处理器覆盖当前绑定
    public bool RegisterJumpHandler(IPlayerJumpHandler handler)
    {
        if (handler == null || (jumpHandler != null && !ReferenceEquals(jumpHandler, handler))) return false;
        jumpHandler = handler;
        return true;
    }
    //注销当前处理器，并清除尚未执行的起跳
    public void UnregisterJumpHandler(IPlayerJumpHandler handler)
    {
        if (!ReferenceEquals(jumpHandler, handler)) return;
        animatedLaunchPending = false;
        jumpHandler = null;
    }
    //在落地且控制可用时登记动画触发的起跳
    public bool QueueAnimatedJump(IPlayerJumpHandler handler)
    {
        if (movementLockOwner || movementInputOwner || !ReferenceEquals(jumpHandler, handler) || !isActiveAndEnabled || !controller ||
            !controller.enabled || !controller.isGrounded || animatedLaunchPending) return false;
        animatedLaunchPending = true;
        return true;
    }
    //由当前跳跃处理器取消待执行的起跳
    public void CancelPendingAnimatedJump(IPlayerJumpHandler handler)
    {
        if (ReferenceEquals(jumpHandler, handler)) animatedLaunchPending = false;
    }
    //清除移动速度、待起跳状态与碰撞采样，并通知监听方
    public void ResetMotion()
    {
        animatedLaunchPending = false;
        requestedVelocity = PlanarVelocity = Vector3.zero;
        VerticalSpeed = verticalVelocity = 0f;
        IsGrounded = HasMotionSample = HitCeiling = false;
        jumpHandler?.CancelJump();
        MotionReset?.Invoke();
    }
    private void Update()
    {
        //玩法输入被拦截时暂停更新，移动锁生效时只采样落地状态
        if (TidePool.Settings.SettingsHost.BlocksGameplayInput) return;
        if (movementLockOwner)
        {
            IsGrounded = controller.enabled && controller.isGrounded;
            HasMotionSample = true;
            return;
        }

        //读取 WASD、左 Shift 和空格键，跳过输入被接管的时段和释放当帧
        var keyboard = Keyboard.current;
        Vector2 input = Vector2.zero;
        bool sprint = false, jump = false;
        if (!movementInputOwner && inputReleasedFrame != Time.frameCount && keyboard != null)
        {
            input.x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            input.y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            sprint = keyboard.leftShiftKey.isPressed;
            jump = keyboard.spaceKey.wasPressedThisFrame;
        }
        if (!controller.enabled) { ResetMotion(); return; }
        if (Time.deltaTime <= 0f) return;
        //落地按空格时先交给跳跃处理器，未接管时直接起跳
        bool launch = false;
        if (controller.isGrounded && jump)
            launch = jumpHandler == null || !jumpHandler.HandleJumpRequest(input.sqrMagnitude > 0f);
        //处理动画起跳请求，再次确认角色落地且允许起跳
        if (animatedLaunchPending)
        {
            animatedLaunchPending = false;
            if (controller.isGrounded && jumpHandler != null && jumpHandler.CanExecuteAnimatedJump)
                launch = true;
            else
                jumpHandler?.CancelJump();
        }
        //以相机的水平朝向为基准计算移动方向，并限制斜向速度
        Vector3 forward = cameraTransform ? cameraTransform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
        Vector3 desired = direction * (sprint ? runSpeed : walkSpeed);
        //跳跃准备阶段保持站定，加速度为零时直接采用目标速度
        bool planted = controller.isGrounded && jumpHandler != null && jumpHandler.SuppressGroundMovement;
        requestedVelocity = planted ? Vector3.zero : acceleration > 0f
            ? Vector3.MoveTowards(requestedVelocity, desired, acceleration * Time.deltaTime)
            : desired;
        //处理贴地速度、起跳速度和每帧重力
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        if (launch)
        {
            verticalVelocity = JumpTakeoffSpeed;
            JumpLaunchSequence++;
        }
        verticalVelocity += gravity * Time.deltaTime;
        //合并水平和垂直速度，用角色控制器执行实际移动
        Vector3 velocity = requestedVelocity;
        velocity.y = verticalVelocity;
        Vector3 before = transform.position;
        CollisionFlags flags = controller.Move(velocity * Time.deltaTime);
        //从实际位移计算速度，并更新落地和碰顶状态
        Vector3 actual = (transform.position - before) / Time.deltaTime;
        PlanarVelocity = Vector3.ProjectOnPlane(actual, Vector3.up);
        VerticalSpeed = actual.y;
        IsGrounded = controller.isGrounded || (flags & CollisionFlags.Below) != 0;
        HitCeiling = (flags & CollisionFlags.Above) != 0;
        //碰顶时清除向上的速度
        if (HitCeiling && verticalVelocity > 0f) verticalVelocity = 0f;
        HasMotionSample = true;
    }
}