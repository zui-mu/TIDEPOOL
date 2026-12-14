using UnityEngine;

//水位接近地面时，将池边湿痕平滑过渡为整片地面湿透
// Fade the pool-edge wetness pattern into a uniformly soaked deck as water reaches its top.
[DefaultExecutionOrder(900)]
public sealed class FloodSurfaceState : MonoBehaviour
{
    public PoolWaterCycle cycle;
    public Renderer[] deckRenderers;
    public float beginFullWetHeight=-.12f;
    public float fullWetHeight=.02f;
    public float FloodBlend {get;private set;}
    MaterialPropertyBlock block;
    static readonly int Wet=Shader.PropertyToID("_FloodWetness");

    void LateUpdate()
    {
        if(!cycle || deckRenderers==null)return;
        if(block==null)block=new MaterialPropertyBlock();
        //将两个水位阈值之间的高度映射为 0 到 1，并平滑过渡
        FloodBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(beginFullWetHeight,fullWetHeight,cycle.WaterHeight));
        //逐个更新地面渲染器的 _FloodWetness，保留其他材质参数
        foreach(var renderer in deckRenderers)
        {
            if(!renderer)continue;
            renderer.GetPropertyBlock(block);block.SetFloat(Wet,FloodBlend);renderer.SetPropertyBlock(block);
        }
    }
    //组件禁用时清除整片湿透的效果权重
    void OnDisable()
    {
        if(deckRenderers==null)return;
        if(block==null)block=new MaterialPropertyBlock();
        foreach(var renderer in deckRenderers)
        {
            if(!renderer)continue;
            renderer.GetPropertyBlock(block);block.SetFloat(Wet,0);renderer.SetPropertyBlock(block);
        }
        FloodBlend=0;
    }
}