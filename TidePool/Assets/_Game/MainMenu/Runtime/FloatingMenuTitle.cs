using AbstractOcclusion.WebGpuWater;
using UnityEngine;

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
            float level = Water.WaterHeight;
            if (Volume && Volume.TryGetWaterHeight(position.x, position.z, out float sampled))
                level = Mathf.Clamp(sampled, level - .12f, level + .12f);
            if (!initialized)
            {
                currentLevel = level;
                initialized = true;
            }
            currentLevel = Mathf.Lerp(currentLevel, level, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
            float t = Time.unscaledTime * 1.6f;
            position.y = currentLevel + 2.88f + .055f * Mathf.Sin(t);
            transform.position = position;
            float roll = 1.15f * Mathf.Sin(t * .83f);
            transform.localRotation = Quaternion.Euler(-5f, FacingYaw, roll);

            // Project the water anchor to the menu canvas so refraction cannot obscure the lettering.
            Vector3 viewport = View.WorldToViewportPoint(position);
            var layout = (RectTransform)Wordmark.parent;
            Wordmark.anchoredPosition = Rect.NormalizedToPoint(layout.rect, new Vector2(viewport.x, viewport.y));
            Wordmark.localRotation = Quaternion.Euler(0f, 0f, roll);
        }
    }
}
