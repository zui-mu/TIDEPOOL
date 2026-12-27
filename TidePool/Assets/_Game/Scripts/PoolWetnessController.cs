using UnityEngine;

//根据泳池水位更新地面材质的湿润程度
public class PoolWetnessController : MonoBehaviour
{
    [SerializeField] private Transform waterFrame;

    [SerializeField]
    private Renderer[] deckRenderers =
        new Renderer[0];

    [SerializeField] private float wetWaterHeight = -0.3f;
    [SerializeField] private float dryWaterHeight = -1.8f;

    [SerializeField] private float wettingSpeed = 0.5f;
    [SerializeField] private float dryingSpeed = 0.1f;

    [SerializeField, Range(0f, 1f)]
    private float currentWetness = 1f;

    private MaterialPropertyBlock propertyBlock;

    private static readonly int WetnessId =
        Shader.PropertyToID("_Wetness");

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        if (waterFrame == null)
        {
            return;
        }

        // Unity can reload scripts during Play without calling Awake again.
        //脚本重载后，如果材质属性块丢失就重新创建
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }

        //把水面高度映射为 0 到 1 的目标湿润度，0 为干燥，1 为完全湿润
        float targetWetness = Mathf.InverseLerp(
            dryWaterHeight,
            wetWaterHeight,
            waterFrame.position.y
        );

        //根据地面正在变湿还是变干，选择对应的变化速度
        float changeSpeed;

        if (targetWetness > currentWetness)
        {
            changeSpeed = wettingSpeed;
        }
        else
        {
            changeSpeed = dryingSpeed;
        }

        //逐帧逼近目标湿润度，避免水位变化时材质突然切换
        currentWetness = Mathf.MoveTowards(
            currentWetness,
            targetWetness,
            changeSpeed * Time.deltaTime
        );

        //更新各地面渲染器的 _Wetness 参数，并保留属性块里的其他参数
        foreach (Renderer deckRenderer in deckRenderers)
        {
            if (deckRenderer == null)
            {
                continue;
            }

            deckRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetFloat(
                WetnessId,
                currentWetness
            );

            deckRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}