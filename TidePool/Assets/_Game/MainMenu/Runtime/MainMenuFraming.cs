using UnityEngine;

namespace TidePool.MainMenu
{
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class MainMenuFraming : MonoBehaviour
    {
        private Camera view;

        private void OnEnable() => view = GetComponent<Camera>();

        // Keep the stage aligned with the 1600×900 CanvasScaler in Expand mode.
        private void Update() => view.orthographicSize = Mathf.Max(4.5f, 8f / view.aspect);
    }
}
