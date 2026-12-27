using UnityEngine;
using AbstractOcclusion.WebGpuWater;

//玩家进入干区时，将相机视点限制在干区内
// CameraFollow runs first. Keep the viewing point in the dry air when the player enters it.
[DefaultExecutionOrder(1000)]
public sealed class DryRegionCameraGuard : MonoBehaviour
{
    public Transform player;
    public WaterExclusionVolume dryRegion;
    [Min(.05f)] public float wallClearance = .18f;
    public bool IsPlayerInside { get; private set; }
    Renderer[] playerRenderers;
    bool[] previousHidden;
    bool hidden;

    //记录角色各渲染器原有的隐藏状态
    void Awake()
    {
        if (!player) return;
        playerRenderers = player.GetComponentsInChildren<Renderer>();
        previousHidden = new bool[playerRenderers.Length];
        for (int i = 0; i < playerRenderers.Length; i++) previousHidden[i] = playerRenderers[i].forceRenderingOff;
    }

    //进入干区时隐藏角色，离开时恢复原有的显示状态
    void SetHidden(bool value)
    {
        if (value == hidden || playerRenderers == null) return;
        hidden = value;
        for (int i = 0; i < playerRenderers.Length; i++)
            if (playerRenderers[i]) playerRenderers[i].forceRenderingOff = value || previousHidden[i];
    }

    //组件禁用时解除临时隐藏
    void OnDisable() { SetHidden(false); }

    //在跟随相机更新后检查干区，并在需要时调整视点
    void LateUpdate()
    {
        if (!player || !dryRegion || !dryRegion.isActiveAndEnabled)
        {
            IsPlayerInside = false;
            SetHidden(false);
            return;
        }
        //将玩家位置转换到干区局部坐标，判断是否在盒形范围内
        Vector3 p = dryRegion.transform.InverseTransformPoint(player.position);
        Vector3 h = dryRegion.size * .5f;
        IsPlayerInside = Mathf.Abs(p.x) < h.x && Mathf.Abs(p.y) < h.y && Mathf.Abs(p.z) < h.z;
        SetHidden(IsPlayerInside);
        if (!IsPlayerInside) return;
        // The normal six metre orbit cannot fit in a four metre air pocket. Use an eye-height
        // viewing point here; CameraFollow still supplies the right-mouse yaw and pitch.
        //将视点抬到玩家上方并限制在干区内，给墙壁预留安全距离
        Vector3 c = dryRegion.transform.InverseTransformPoint(player.position + Vector3.up * .65f);
        Vector3 safe = Vector3.Max(Vector3.one * .05f, h - Vector3.one * wallClearance);
        c.x = Mathf.Clamp(c.x, -safe.x, safe.x);
        c.y = Mathf.Clamp(c.y, -safe.y, safe.y);
        c.z = Mathf.Clamp(c.z, -safe.z, safe.z);
        transform.position = dryRegion.transform.TransformPoint(c);
    }
}