using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TidePool.Settings;

//随开场演出和涨水进度调整曝光、色调与光照
// Changes a runtime-only copy of the volume. The cold daylight source profile is preserved.
[DefaultExecutionOrder(920)]
public sealed class FloodAtmosphere : MonoBehaviour
{
    public PoolWaterCycle cycle;
    public Volume globalVolume;
    public Light sun;
    public Color floodColor=new Color(.38f,.64f,.86f,1);
    [Range(0,3)] public float darkeningStops=1.5f;
    [Range(0,.4f)] public float finalVignette=.18f;
    public float Blend {get;private set;}
    public float Exposure => adjustment!=null ? adjustment.postExposure.value : 0;
    ColorAdjustments adjustment;
    Vignette vignette;
    float initialExposure,initialVignette,initialSunIntensity;
    Color initialFilter,initialSunColor;
    GameSettingsRuntime settings;

    //获取运行时后处理配置，记录初始曝光、滤色、暗角和光照
    void Awake()
    {
        if(!globalVolume)return;
        VolumeProfile profile=globalVolume.profile;
        if(!profile.TryGet(out adjustment))adjustment=profile.Add<ColorAdjustments>(true);
        if(!profile.TryGet(out vignette))vignette=profile.Add<Vignette>(true);
        initialExposure=adjustment.postExposure.value;initialFilter=adjustment.colorFilter.value;
        initialVignette=vignette.intensity.value;
        if(sun){initialSunColor=sun.color;initialSunIntensity=sun.intensity;}
    }

    //获取全局设置，用于读取玩家调节的亮度
    void Start() => settings = GameSettingsRuntime.Instance;

    //开场时读取演出强度，涨水时按经过时间平滑增加效果
    void LateUpdate()
    {
        if(!cycle || adjustment==null)return;
        float t=0;
        if(cycle.IsPresentingOpening)
            t=cycle.OpeningIntensity;
        else if(cycle.CurrentPhase==PoolWaterCycle.Phase.Filling || cycle.CurrentPhase==PoolWaterCycle.Phase.Flooded)
        {
            float total=cycle.refillSeconds+cycle.platformFloodSeconds+cycle.hallFloodSeconds;
            t=Mathf.SmoothStep(0,1,Mathf.Clamp01(cycle.Elapsed/(total*.85f)));
        }
        Apply(t);
    }

    //按效果强度混合曝光、滤色和暗角，并叠加玩家设置的亮度偏移
    void Apply(float value)
    {
        Blend=value;
        if(adjustment==null)return;
        float offset = settings ? settings.Brightness : 0f;
        adjustment.postExposure.Override(initialExposure-darkeningStops*value+offset);
        adjustment.colorFilter.Override(Color.Lerp(initialFilter,floodColor,value));
        vignette.intensity.Override(Mathf.Lerp(initialVignette,finalVignette,value));
        vignette.smoothness.Override(.6f);
        //随效果增强，让主光偏蓝并降低亮度
        if(sun)
        {
            sun.color=Color.Lerp(initialSunColor,new Color(.45f,.72f,1),value);
            sun.intensity=initialSunIntensity*Mathf.Lerp(1,.55f,value);
        }
    }

    //组件禁用时将涨水效果的混合权重归零
    void OnDisable(){Apply(0);}
}