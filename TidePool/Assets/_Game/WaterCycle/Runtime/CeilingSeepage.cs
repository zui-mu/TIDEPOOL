using UnityEngine;
using AbstractOcclusion.WebGpuWater;

//根据水位和演出状态生成天花板渗水、水线与涟漪
// Authored roof positions; no external weather asset. Sparse drips develop into threads of water.
public sealed class CeilingSeepage : MonoBehaviour
{
    public PoolWaterCycle cycle;
    public WaterVolume water;
    public WaterExclusionVolume dryRegion;
    public Vector2 poolCenter = new Vector2(0,16);
    public Vector2 poolHalfSize = new Vector2(11,15);
    public Vector3[] ceilingPoints;
    public Material dropletsMaterial;
    public Material streamMaterial;
    [Min(100)] public int maximumParticles=6000;
    public float fullDripsPerSecond=1000;
    public float streamWidth=.035f;
    public float Intensity {get;private set;}
    public int LiveParticles => particles ? particles.particleCount : 0;
    public int VisibleStreams {get;private set;}
    ParticleSystem particles;
    ParticleSystem.Particle[] buffer;
    LineRenderer[] streams;
    float dripBudget,rippleBudget;
    //初始化手动发射的水滴粒子，并预建水线渲染器
    void Awake()
    {
        var go=new GameObject("Roof water droplets");go.transform.SetParent(transform,false);
        particles=go.AddComponent<ParticleSystem>();
        var main=particles.main;main.playOnAwake=false;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=maximumParticles;main.startLifetime=6;main.startSize=new ParticleSystem.MinMaxCurve(.018f,.038f);
        main.startSpeed=0;main.gravityModifier=1;main.startColor=new Color(.66f,.85f,.93f,.6f);
        main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        var emission=particles.emission;emission.enabled=false;
        var shape=particles.shape;shape.enabled=false;
        var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=dropletsMaterial;
        renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.velocityScale=.014f;renderer.lengthScale=3;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        particles.Play();buffer=new ParticleSystem.Particle[maximumParticles];
        //按滴水点数量预建水线，最多 28 条，初始隐藏
        streams=new LineRenderer[Mathf.Min(28,ceilingPoints==null?0:ceilingPoints.Length)];
        for(int i=0;i<streams.Length;i++)
        {
            var thread=new GameObject("Roof seep thread "+i);thread.transform.SetParent(transform,false);
            var line=thread.AddComponent<LineRenderer>();line.sharedMaterial=streamMaterial;
            line.useWorldSpace=true;line.positionCount=12;line.widthMultiplier=streamWidth;
            line.startColor=new Color(.65f,.85f,.94f,.38f);line.endColor=new Color(.65f,.85f,.94f,.23f);
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
            line.enabled=false;streams[i]=line;
        }
    }
    //按水平范围判断位置是否在干区上方
    bool IsDryColumn(Vector3 p)
    {
        if (dryRegion && !dryRegion.isActiveAndEnabled) return false;
        Vector3 center=dryRegion ? dryRegion.transform.position : new Vector3(8,0,39.5f);
        Vector3 half=dryRegion ? Vector3.Scale(dryRegion.size,dryRegion.transform.lossyScale)*.5f : new Vector3(2,12,2);
        return Mathf.Abs(p.x-center.x)<half.x+.08f && Mathf.Abs(p.z-center.z)<half.z+.08f;
    }
    //判断落点是否在泳池范围内，区分池底和池外地面
    bool IsPool(Vector3 p) => Mathf.Abs(p.x-poolCenter.x)<poolHalfSize.x && Mathf.Abs(p.z-poolCenter.y)<poolHalfSize.y;
    //取水面和对应地面中较高的位置作为落点
    float LandingHeight(Vector3 p) => Mathf.Max(cycle.WaterHeight+.08f,IsPool(p)?-3:0);
    // Read the final water height after PoolWaterCycle.Update, regardless of script ordering.
    void LateUpdate()
    {
        if(!cycle || ceilingPoints==null || ceilingPoints.Length==0)return;
        //涨水时逐渐增强渗水，开场期间改用演出指定的强度
        bool flowing=cycle.CurrentPhase==PoolWaterCycle.Phase.Filling && cycle.WaterHeight<cycle.floodedHeight-.03f;
        if(cycle.IsPresentingOpening)
        {
            Intensity=cycle.OpeningIntensity;
            flowing=Intensity>.005f;
        }
        else Intensity=flowing ? Mathf.Lerp(.06f,1,Mathf.SmoothStep(0,1,cycle.Elapsed/25f)) : 0;
        if(!flowing){ResetSeepage();return;}
        // Stretched particles and thread geometry can cross the surface even when their
        // centre point is in air. The shader clips every fragment as the last line of defence.
        //把当前水面高度传给着色器，裁掉水面以下的渗水画面
        Shader.SetGlobalFloat("_TidePoolSeepEnabled",1);
        Shader.SetGlobalFloat("_TidePoolSeepWaterLevel",cycle.WaterHeight+.08f);
        //按强度累计待发射的水滴数量，每帧最多发射 150 滴
        dripBudget+=Mathf.Lerp(70,fullDripsPerSecond,Intensity)*Time.deltaTime;
        int count=Mathf.Min(150,Mathf.FloorToInt(dripBudget));dripBudget-=count;
        for(int i=0;i<count;i++)
        {
            //在随机天花板点附近发射水滴，避开干区和已淹没的位置
            Vector3 p=ceilingPoints[Random.Range(0,ceilingPoints.Length)]+new Vector3(Random.Range(-1.5f,1.5f),0,Random.Range(-1.5f,1.5f));
            if(IsDryColumn(p)||p.y<=cycle.WaterHeight+.15f)continue;
            var ep=new ParticleSystem.EmitParams {position=p,velocity=new Vector3(Random.Range(-.03f,.03f),-Random.Range(.35f,.8f),Random.Range(-.03f,.03f))};
            particles.Emit(ep,1);
        }
        //提前清除进入干区或到达水面、地面的水滴
        int alive=particles.GetParticles(buffer);
        for(int i=0;i<alive;i++) if(IsDryColumn(buffer[i].position)||buffer[i].position.y<=LandingHeight(buffer[i].position)) buffer[i].remainingLifetime=0;
        particles.SetParticles(buffer,alive);
        //按强度逐条显示水线，并调整线宽
        VisibleStreams=0;
        for(int i=0;i<streams.Length;i++)
        {
            Vector3 top=ceilingPoints[(i*17+11)%ceilingPoints.Length];float bottom=LandingHeight(top);
            bool visible=Intensity>.18f+(i/(float)streams.Length)*.7f && !IsDryColumn(top) && top.y>bottom+.1f;
            var line=streams[i];line.enabled=visible;if(!visible)continue;VisibleStreams++;
            line.widthMultiplier=streamWidth*Mathf.Lerp(.25f,1.2f,Intensity);
            //从天花板连到落点，给水线叠加轻微摆动
            for(int j=0;j<line.positionCount;j++)
            {
                float t=j/(float)(line.positionCount-1);
                Vector3 p=Vector3.Lerp(top,new Vector3(top.x,bottom,top.z),t);
                p.x+=Mathf.Sin(t*21+Time.time*2+i)*.018f*t;p.z+=Mathf.Sin(t*15-Time.time*3+i)*.014f*t;
                line.SetPosition(j,p);
            }
        }
        //按渗水强度触发涟漪，避开干区，并根据水位决定是否允许池外涟漪
        rippleBudget+=Mathf.Lerp(1,16,Intensity)*Time.deltaTime;
        if(rippleBudget>=1)
        {
            rippleBudget=0;
            Vector3 p=ceilingPoints[Random.Range(0,ceilingPoints.Length)];
            if(!IsDryColumn(p) && (cycle.WaterHeight>0 || IsPool(p)))water.AddRipple(p.x,p.z,.09f,.008f);
        }
    }
    //停止渗水时清空粒子与计数，隐藏水线并关闭着色器裁剪开关
    public void ResetSeepage()
    {
        Intensity=0;VisibleStreams=0;dripBudget=0;rippleBudget=0;
        Shader.SetGlobalFloat("_TidePoolSeepEnabled",0);
        if(particles && particles.particleCount>0)particles.Clear();
        if(streams!=null)foreach(var l in streams)if(l)l.enabled=false;
    }
    void OnDisable() { ResetSeepage(); }
}