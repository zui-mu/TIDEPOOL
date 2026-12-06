using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TidePool.Settings
{
    public sealed class SceneBrightness : MonoBehaviour
    {
        [SerializeField] private Volume volume;

        private GameSettingsRuntime settings;
        private ColorAdjustments adjustments;
        private float baseline;
        private bool baseOverride;

        public void Configure(Volume source) => volume = source;

        private void Start()
        {
            settings = GameSettingsRuntime.Instance;
            VolumeProfile profile = volume.profile;
            if (!profile.TryGet(out adjustments))
                adjustments = profile.Add<ColorAdjustments>();
            baseline = adjustments.postExposure.value;
            baseOverride = adjustments.postExposure.overrideState;
        }

        private void LateUpdate()
        {
            if (!settings || !adjustments) return;
            float offset = settings.Brightness;
            adjustments.postExposure.value = baseline + offset;
            adjustments.postExposure.overrideState = baseOverride || offset != 0f;
        }

        private void OnDisable()
        {
            if (!adjustments) return;
            adjustments.postExposure.value = baseline;
            adjustments.postExposure.overrideState = baseOverride;
        }
    }
}
