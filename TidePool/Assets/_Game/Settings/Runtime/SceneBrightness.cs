using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

//将全局亮度设置应用到当前场景的后处理曝光
namespace TidePool.Settings
{
    public sealed class SceneBrightness : MonoBehaviour
    {
        [SerializeField] private Volume volume;

        private GameSettingsRuntime settings;
        private ColorAdjustments adjustments;
        private float baseline;
        private bool baseOverride;

        //绑定当前场景的后处理 Volume
        public void Configure(Volume source) => volume = source;

        //获取或添加颜色调整组件，记录场景原有的曝光值和覆盖状态
        private void Start()
        {
            settings = GameSettingsRuntime.Instance;
            VolumeProfile profile = volume.profile;
            if (!profile.TryGet(out adjustments))
                adjustments = profile.Add<ColorAdjustments>();
            baseline = adjustments.postExposure.value;
            baseOverride = adjustments.postExposure.overrideState;
        }

        //在原曝光值上叠加玩家设置的亮度偏移
        private void LateUpdate()
        {
            if (!settings || !adjustments) return;
            float offset = settings.Brightness;
            adjustments.postExposure.value = baseline + offset;
            //有亮度偏移时启用曝光覆盖，偏移归零时沿用原覆盖状态
            adjustments.postExposure.overrideState = baseOverride || offset != 0f;
        }

        //组件禁用时恢复场景原有的曝光值和覆盖状态
        private void OnDisable()
        {
            if (!adjustments) return;
            adjustments.postExposure.value = baseline;
            adjustments.postExposure.overrideState = baseOverride;
        }
    }
}