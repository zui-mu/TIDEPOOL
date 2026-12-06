using UnityEngine;
using UnityEngine.UI;

namespace TidePool.Settings
{
    public sealed class SettingsGearIcon : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float radius = Mathf.Min(rect.width, rect.height) * .48f;
            const int sides = 32;
            for (int step = 0; step <= sides; step++)
            {
                float angle = 2f * Mathf.PI * step / sides;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float toothRadius = step % 4 == 0 || step % 4 == 1 ? 1f : .76f;
                mesh.AddVert(rect.center + direction * radius * toothRadius, color, Vector2.zero);
                mesh.AddVert(rect.center + direction * radius * .41f, color, Vector2.zero);
                if (step == 0) continue;
                int current = step * 2;
                mesh.AddTriangle(current - 2, current - 1, current);
                mesh.AddTriangle(current, current - 1, current + 1);
            }
        }
    }
}
