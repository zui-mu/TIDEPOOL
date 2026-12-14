using UnityEngine;

//让主菜单的三维布景与 UI 在不同窗口比例下保持对齐
namespace TidePool.MainMenu
{
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class MainMenuFraming : MonoBehaviour
    {
        private Camera view;

        //启用时获取当前物体上的相机
        private void OnEnable() => view = GetComponent<Camera>();

        // Keep the stage aligned with the 1600×900 CanvasScaler in Expand mode.
        //正交视野半高至少为 4.5，窄窗口时扩大视野以保留布景宽度
        private void Update() => view.orthographicSize = Mathf.Max(4.5f, 8f / view.aspect);
    }
}