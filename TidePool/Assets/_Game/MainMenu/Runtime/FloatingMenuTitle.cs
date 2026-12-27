using AbstractOcclusion.WebGpuWater;
using UnityEngine;

//主菜单标题随水位起伏
namespace TidePool.MainMenu
{
    internal sealed class FloatingMenuTitle : MonoBehaviour
    {
        internal PoolWaterCycle Water;
        internal WaterVolume Volume;
        internal Camera View;
        internal RectTransform Wordmark;
        internal float FacingYaw;
        private float currentLevel;
        private bool initialized;

        private void LateUpdate()
        {
            if (!Water) return;
            Vector3 position = transform.position;
            //以泳池水位为基准，采样标题所在位置的水面并限制波动范围
            float level = Water.WaterHeight;
            if (Volume && Volume.TryGetWaterHeight(position.x, position.z, out float sampled))
                level = Mathf.Clamp(sampled, level - .12f, level + .12f);
            if (!initialized)
            {
                currentLevel = level;
                initialized = true;
            }
            //用不受时间缩放影响的帧间隔平滑跟随水位
            currentLevel = Mathf.Lerp(currentLevel, level, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
            //在水位上方叠加轻微的上下浮动和左右摇摆
            float t = Time.unscaledTime * 1.6f;
            position.y = currentLevel + 2.88f + .055f * Mathf.Sin(t);
            transform.position = position;
            float roll = 1.15f * Mathf.Sin(t * .83f);
            transform.localRotation = Quaternion.Euler(-5f, FacingYaw, roll);

            //将三维锚点投影到菜单画布，同步字标的位置和摇摆角度
            // Project the water anchor to the menu canvas so refraction cannot obscure the lettering.
            Vector3 viewport = View.WorldToViewportPoint(position);
            var layout = (RectTransform)Wordmark.parent;
            Wordmark.anchoredPosition = Rect.NormalizedToPoint(layout.rect, new Vector2(viewport.x, viewport.y));
            Wordmark.localRotation = Quaternion.Euler(0f, 0f, roll);
        }
    }
}