using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

//第三人称相机跟随、滚轮缩放、防穿墙与越肩瞄准
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float distance = 6.7f;
    [SerializeField] private float lookHeight = .5f;
    [SerializeField] private float mouseSensitivity = .15f;
    [SerializeField] private float minPitch = 5f;
    [SerializeField] private float maxPitch = 75f;
    [Header("Scroll zoom")]
    [SerializeField] private bool enableScrollZoom;
    [SerializeField, Min(1.1f)] private float minZoomDistance = 1.8f;
    [SerializeField, Min(1.1f)] private float maxZoomDistance = 7.5f;
    [SerializeField, Min(.01f)] private float scrollZoomStep = .65f;
    private float preferredDistance;
    [Header("Camera obstruction")]
    [SerializeField] private LayerMask collisionLayers = Physics.DefaultRaycastLayers;
    [SerializeField,Min(.05f)] private float collisionRadius = .25f;
    [SerializeField,Min(.01f)] private float wallPadding = .06f;
    [SerializeField,Min(.02f)] private float recoveryTime = .2f;
    private float yaw,pitch,currentDistance,recoveryVelocity;
    private Camera viewCamera;
    private RaycastHit[] hits = new RaycastHit[64];
    private Renderer[] targetRenderers;
    private ShadowCastingMode[] originalShadowModes;
    private bool hidden;
    private bool initialized;
    private Object aimOwner;
    private Vector3 aimFocus, aimOffset, aimPoint;
    private Vector2 aimAngles;
    private float aimWeight, roamFov, shoulderFov;
    private float grabImpactStarted = float.NegativeInfinity;
    public bool IsObstructed {get;private set;}
    public float ResolvedDistance => currentDistance;
    public float CollisionRadius {get;private set;}
    public event System.Action ShoulderViewUpdated;
    public bool OwnsShoulderView(Object owner) => owner && aimOwner == owner;

    //记录被巨手抓住的时刻，触发短暂镜头抖动
    public void PlayGrabImpact() => grabImpactStarted = Time.time;

    //申请越肩视角，记录普通视野并防止多个脚本同时接管
    public bool TryBeginShoulderView(Object owner, float fieldOfView)
    {
        InitializeView();
        if (!owner || !isActiveAndEnabled || !viewCamera || (aimOwner && aimOwner != owner)) return false;
        if (aimOwner == owner) return true;
        aimOwner = owner;
        roamFov = viewCamera.fieldOfView;
        shoulderFov = fieldOfView;
        aimWeight = 0f;
        return true;
    }

    //由接管方设置越肩焦点、偏移、瞄点和过渡权重
    public void SetShoulderView(Object owner, Vector3 focus, Vector3 offset, Vector3 point, Vector2 angles, float weight)
    {
        if (!OwnsShoulderView(owner)) return;
        aimFocus = focus;
        aimOffset = offset;
        aimPoint = point;
        aimAngles = angles;
        aimWeight = Mathf.Clamp01(weight);
    }

    //仅由当前接管方结束越肩视角
    public void EndShoulderView(Object owner)
    {
        if (OwnsShoulderView(owner)) RestoreShoulderView();
    }

    //恢复普通视野，清除越肩接管状态
    private void RestoreShoulderView()
    {
        if (viewCamera) viewCamera.fieldOfView = roamFov;
        aimOwner = null;
        aimWeight = 0f;
    }

    private void Start() => InitializeView();

    //读取初始角度和跟随距离，记录角色原有的投影模式
    private void InitializeView()
    {
        if (initialized) return;
        initialized = true;
        yaw=transform.eulerAngles.y;
        pitch=Mathf.Clamp(Mathf.DeltaAngle(0,transform.eulerAngles.x),minPitch,maxPitch);
        preferredDistance = distance;
        currentDistance=distance;viewCamera=GetComponent<Camera>();
        if(target)
        {
            targetRenderers=target.GetComponentsInChildren<Renderer>();
            originalShadowModes=new ShadowCastingMode[targetRenderers.Length];
            for(int i=0;i<targetRenderers.Length;i++) originalShadowModes[i]=targetRenderers[i].shadowCastingMode;
        }
    }
    //筛选相机障碍物，忽略触发器和角色自身的碰撞体
    public bool IsCameraObstacle(Collider collider)
    {
        return collider && !collider.isTrigger && collider.transform!=target && !collider.transform.IsChildOf(target);
    }
    //按安全跟随距离计算开场过渡的目标镜头
    public Pose PrepareOpeningTarget()
    {
        InitializeView();
        if (!target) return new Pose(transform.position, transform.rotation);
        Vector3 focus = target.position + Vector3.up * lookHeight;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 direction = rotation * Vector3.back;
        currentDistance = Mathf.Min(distance, FindSafeDistance(focus, direction, distance));
        recoveryVelocity = 0f;
        return new Pose(focus + direction * currentDistance, rotation);
    }
    //在角色移动更新后统一计算相机位置和旋转
    private void LateUpdate()
    {
        if(!target || TidePool.Settings.SettingsHost.BlocksGameplayInput)return;
        //非瞄准时按住鼠标右键旋转视角，并限制俯仰范围
        var mouse=Mouse.current;
        if(!aimOwner && mouse!=null && mouse.rightButton.isPressed)
        {
            Vector2 delta=mouse.delta.ReadValue();yaw+=delta.x*mouseSensitivity;
            pitch=Mathf.Clamp(pitch-delta.y*mouseSensitivity,minPitch,maxPitch);
        }
        //启用缩放时用滚轮调整期望距离，按需换算 Windows 滚轮值
        if (!aimOwner && enableScrollZoom && mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                if (Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer &&
                    InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                    scroll /= 120f;
                preferredDistance = Mathf.Clamp(preferredDistance - scroll * scrollZoomStep,
                    minZoomDistance, Mathf.Max(minZoomDistance, maxZoomDistance));
            }
        }

        //混合越肩视野角，再计算普通跟随路径上的安全距离
        if (aimOwner) viewCamera.fieldOfView = Mathf.Lerp(roamFov, shoulderFov, aimWeight);
        Vector3 focus=target.position+Vector3.up*lookHeight;
        Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
        Vector3 direction=rotation*Vector3.back;
        float requestedDistance = enableScrollZoom ? preferredDistance : distance;
        float castDistance = enableScrollZoom ? Mathf.Max(requestedDistance, currentDistance) : requestedDistance;
        float safeDistance = FindSafeDistance(focus, direction, castDistance);
        IsObstructed = safeDistance < requestedDistance - .01f;
        //遇到遮挡立即拉近，相机恢复距离和主动缩放时平滑过渡
        // Obstructions pull the camera in immediately. Intentional zoom and recovery ease in.
        if(safeDistance<currentDistance){currentDistance=safeDistance;recoveryVelocity=0;}
        else currentDistance=Mathf.SmoothDamp(currentDistance,Mathf.Min(requestedDistance,safeDistance),ref recoveryVelocity,recoveryTime);
        currentDistance=Mathf.Min(currentDistance,safeDistance);
        Vector3 position = focus + direction * currentDistance;
        if (aimOwner)
        {
            //计算越肩镜头位置并检测遮挡，再把镜头转向瞄点
            Vector3 anchor = Vector3.Lerp(focus, aimFocus, aimWeight);
            Vector3 requested = Vector3.Lerp(position, aimFocus + aimOffset, aimWeight) - anchor;
            float length = requested.magnitude;
            position = anchor;
            if (length > .001f)
            {
                Vector3 cast = requested / length;
                float clear = FindSafeDistance(anchor, cast, length);
                IsObstructed = clear < length - .01f;
                position += cast * clear;
            }
            Vector3 look = aimPoint - position;
            if (look.sqrMagnitude > .001f)
            {
                Vector3 angles = Quaternion.LookRotation(look).eulerAngles;
                var shoulder = Quaternion.Euler(angles.x + aimAngles.y, angles.y + aimAngles.x, 0);
                rotation = Quaternion.Slerp(rotation, shoulder, aimWeight);
            }
        }
        //在普通视角下叠加短暂且逐渐减弱的受击抖动
        float impactAge = Time.time - grabImpactStarted;
        const float impactDuration = .22f;
        if (!aimOwner && impactAge < impactDuration)
        {
            float fade = 1f - impactAge / impactDuration;
            rotation *= Quaternion.Euler(.65f * Mathf.Cos(impactAge * 42f) * fade, 0f,
                .85f * Mathf.Sin(impactAge * 48f) * fade);
        }
        //应用最终镜头，贴近角色时隐藏模型，越肩时通知接管方
        transform.SetPositionAndRotation(position, rotation);
        SetHidden(!aimOwner && currentDistance<1.05f);
        if (aimOwner) ShoulderViewUpdated?.Invoke();
    }

    //用球形投射找出镜头可到达的最远安全位置
    private float FindSafeDistance(Vector3 focus, Vector3 direction, float castDistance)
    {
        //根据近裁剪面的尺寸扩大检测半径，避免画面边缘穿墙
        // Protect the whole near clipping rectangle, not only the camera's centre point.
        float radius=collisionRadius;
        if(viewCamera)
        {
            float halfHeight=viewCamera.nearClipPlane*Mathf.Tan(viewCamera.fieldOfView*.5f*Mathf.Deg2Rad);
            radius=Mathf.Max(radius,halfHeight*Mathf.Sqrt(1+viewCamera.aspect*viewCamera.aspect)+.025f);
        }
        CollisionRadius=radius;
        float safeDistance = castDistance;
        int count=Physics.SphereCastNonAlloc(focus,radius,direction,hits,castDistance,collisionLayers,QueryTriggerInteraction.Ignore);
        RaycastHit[] results=hits;
        //命中缓冲区填满时重新取全部结果，避免漏掉更近的障碍
        if(count==hits.Length)
        {
            results=Physics.SphereCastAll(focus,radius,direction,castDistance,collisionLayers,QueryTriggerInteraction.Ignore);
            count=results.Length;
        }
        for(int i=0;i<count;i++)
            if(IsCameraObstacle(results[i].collider))safeDistance=Mathf.Min(safeDistance,Mathf.Max(0,results[i].distance-wallPadding));
        return safeDistance;
    }
    //贴近角色时仅保留阴影，拉远后恢复原来的投影模式
    private void SetHidden(bool value)
    {
        if(hidden==value || targetRenderers==null)return;
        hidden=value;
        // This cooperates with DryRegionCameraGuard's independent forceRenderingOff flag.
        for(int i=0;i<targetRenderers.Length;i++)
            if(targetRenderers[i])targetRenderers[i].shadowCastingMode=value?ShadowCastingMode.ShadowsOnly:originalShadowModes[i];
    }
    //相机禁用时恢复普通视野和角色显示
    private void OnDisable()
    {
        if (aimOwner) RestoreShoulderView();
        SetHidden(false);
    }
}