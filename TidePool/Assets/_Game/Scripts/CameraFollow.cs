using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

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

    public void PlayGrabImpact() => grabImpactStarted = Time.time;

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

    public void SetShoulderView(Object owner, Vector3 focus, Vector3 offset, Vector3 point, Vector2 angles, float weight)
    {
        if (!OwnsShoulderView(owner)) return;
        aimFocus = focus;
        aimOffset = offset;
        aimPoint = point;
        aimAngles = angles;
        aimWeight = Mathf.Clamp01(weight);
    }

    public void EndShoulderView(Object owner)
    {
        if (OwnsShoulderView(owner)) RestoreShoulderView();
    }

    private void RestoreShoulderView()
    {
        if (viewCamera) viewCamera.fieldOfView = roamFov;
        aimOwner = null;
        aimWeight = 0f;
    }

    private void Start() => InitializeView();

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
    public bool IsCameraObstacle(Collider collider)
    {
        return collider && !collider.isTrigger && collider.transform!=target && !collider.transform.IsChildOf(target);
    }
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
    private void LateUpdate()
    {
        if(!target || TidePool.Settings.SettingsHost.BlocksGameplayInput)return;
        var mouse=Mouse.current;
        if(!aimOwner && mouse!=null && mouse.rightButton.isPressed)
        {
            Vector2 delta=mouse.delta.ReadValue();yaw+=delta.x*mouseSensitivity;
            pitch=Mathf.Clamp(pitch-delta.y*mouseSensitivity,minPitch,maxPitch);
        }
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

        if (aimOwner) viewCamera.fieldOfView = Mathf.Lerp(roamFov, shoulderFov, aimWeight);
        Vector3 focus=target.position+Vector3.up*lookHeight;
        Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
        Vector3 direction=rotation*Vector3.back;
        float requestedDistance = enableScrollZoom ? preferredDistance : distance;
        float castDistance = enableScrollZoom ? Mathf.Max(requestedDistance, currentDistance) : requestedDistance;
        float safeDistance = FindSafeDistance(focus, direction, castDistance);
        IsObstructed = safeDistance < requestedDistance - .01f;
        // Obstructions pull the camera in immediately. Intentional zoom and recovery ease in.
        if(safeDistance<currentDistance){currentDistance=safeDistance;recoveryVelocity=0;}
        else currentDistance=Mathf.SmoothDamp(currentDistance,Mathf.Min(requestedDistance,safeDistance),ref recoveryVelocity,recoveryTime);
        currentDistance=Mathf.Min(currentDistance,safeDistance);
        Vector3 position = focus + direction * currentDistance;
        if (aimOwner)
        {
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
        float impactAge = Time.time - grabImpactStarted;
        const float impactDuration = .22f;
        if (!aimOwner && impactAge < impactDuration)
        {
            float fade = 1f - impactAge / impactDuration;
            rotation *= Quaternion.Euler(.65f * Mathf.Cos(impactAge * 42f) * fade, 0f,
                .85f * Mathf.Sin(impactAge * 48f) * fade);
        }
        transform.SetPositionAndRotation(position, rotation);
        SetHidden(!aimOwner && currentDistance<1.05f);
        if (aimOwner) ShoulderViewUpdated?.Invoke();
    }

    private float FindSafeDistance(Vector3 focus, Vector3 direction, float castDistance)
    {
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
        if(count==hits.Length)
        {
            results=Physics.SphereCastAll(focus,radius,direction,castDistance,collisionLayers,QueryTriggerInteraction.Ignore);
            count=results.Length;
        }
        for(int i=0;i<count;i++)
            if(IsCameraObstacle(results[i].collider))safeDistance=Mathf.Min(safeDistance,Mathf.Max(0,results[i].distance-wallPadding));
        return safeDistance;
    }
    private void SetHidden(bool value)
    {
        if(hidden==value || targetRenderers==null)return;
        hidden=value;
        // This cooperates with DryRegionCameraGuard's independent forceRenderingOff flag.
        for(int i=0;i<targetRenderers.Length;i++)
            if(targetRenderers[i])targetRenderers[i].shadowCastingMode=value?ShadowCastingMode.ShadowsOnly:originalShadowModes[i];
    }
    private void OnDisable()
    {
        if (aimOwner) RestoreShoulderView();
        SetHidden(false);
    }
}
