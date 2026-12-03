using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TidePool.Settings
{
    public static class GameSettingsPanelCheck
    {
        public static void Run()
        {
            const string path = "Assets/_Game/Settings/Prefabs/SettingsPanel.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(prefab, "The reusable SettingsPanel prefab has not been installed.");
            Require(prefab.GetComponent("SettingsPanel"), "The shared prefab needs its panel controller.");
            var canvas = prefab.GetComponent<Canvas>();
            Require(canvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay, "The panel needs an overlay canvas.");
            Require(prefab.GetComponent<GraphicRaycaster>(), "The settings canvas requires a raycaster.");
            Require(prefab.GetComponentsInChildren<Slider>(true).Length == 4,
                "The panel must have three volume sliders and one brightness slider.");
            Require(Find(prefab, "Audio Page") && Find(prefab, "Display Page"), "Both pages must be authored.");
            Require(Find(prefab, "Dialog") && Find(prefab, "Dialog Confirm"), "Both confirmations need the shared modal.");
            Require(Find(prefab, "Resume") && Find(prefab, "Return to Login"), "Both gameplay actions must be present.");
            var scrim = Find(prefab, "Scrim").GetComponent<Image>();
            Require(scrim && scrim.raycastTarget, "The full canvas scrim must prevent click-through.");
            Debug.Log("GameSettingsPanelCheck passed.");
        }

        private static Transform Find(GameObject root, string name)
        {
            return Array.Find(root.GetComponentsInChildren<Transform>(true), item => item.name == name);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
