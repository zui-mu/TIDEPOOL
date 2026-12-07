using System;
using System.Linq;
using TidePool.MainMenu;
using TidePool.Settings;
using TidePool.Settings.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class GameSettingsAuthoring
{
    private const string PanelPath = "Assets/_Game/Settings/Prefabs/SettingsPanel.prefab";
    private const string BathhouseGearPath = "Assets/_Game/Settings/Art/BathhouseSettingsGear.png";
    private const string InputPath = "Assets/InputSystem_Actions.inputactions";

    [MenuItem("Tools/TidePool/Install Shared Settings")]
    private static void InstallFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            InstallAll();
    }

    public static void InstallAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Save open scenes and leave Play Mode before installing settings.");

        GameSettingsAudioAuthoring.EnsureAssets();
        GameSettingsPanelAuthoring.BuildPrefab();
        foreach (string path in new[] { SettingsHost.LoginScene, SettingsHost.PoolScene, SettingsHost.BathhouseScene })
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Install(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save shared settings in " + path);
        }
    }

    public static void Install(Scene scene)
    {
        Scene active = SceneManager.GetActiveScene();
        if (active != scene)
            throw new InvalidOperationException("Activate the target scene before installing shared settings.");

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
        var prefab = asset ? asset.GetComponent<SettingsPanel>() : null;
        if (!prefab)
        {
            GameSettingsAudioAuthoring.EnsureAssets();
            prefab = GameSettingsPanelAuthoring.BuildPrefab();
        }

        var existing = SettingsHost.FindInScene<SettingsHost>(scene);
        if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);

        var login = SettingsHost.FindInScene<MainMenuController>(scene);
        var pool = SettingsHost.FindInScene<PoolWaterCycle>(scene);
        bool bathhouse = !login && !pool;
        Volume bathhouseVolume = bathhouse
            ? scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Volume>(true))
                .Single(volume => volume.gameObject.name == "Bathhouse soft bloom")
            : null;

        var rootObject = new GameObject("Shared Game Settings");
        var host = rootObject.AddComponent<SettingsHost>();
        var panel = ((GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, scene)).GetComponent<SettingsPanel>();
        panel.transform.SetParent(rootObject.transform, false);
        panel.gameObject.SetActive(false);

        var entryCanvas = CreateCanvas(rootObject.transform, "Settings Entry", 45);
        Button entry = CreateEntry(entryCanvas.transform, login != null);
        var transition = CreateCanvas(rootObject.transform, "Settings Transition", 1000);
        var fade = transition.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        var black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(transition.transform, false);
        black.color = Color.black;
        black.rectTransform.anchorMin = Vector2.zero;
        black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = black.rectTransform.offsetMax = Vector2.zero;
        transition.gameObject.SetActive(false);

        InputSystemUIInputModule input = login
            ? SettingsHost.FindInScene<InputSystemUIInputModule>(scene)
            : CreateGameplayEvents(rootObject.transform, entry);
        if (!input)
            throw new InvalidOperationException("The login scene is missing its Input System UI module.");

        host.Configure(panel, entry, fade, input, login, pool,
            SettingsHost.FindInScene<BathhouseEntrance>(scene), !login);
        if (bathhouseVolume) rootObject.AddComponent<SceneBrightness>().Configure(bathhouseVolume);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static Canvas CreateCanvas(Transform parent, string name, int order)
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        child.transform.SetParent(parent, false);
        var canvas = child.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = child.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return canvas;
    }

    private static Button CreateEntry(Transform parent, bool login)
    {
        var obj = new GameObject("Settings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        var image = obj.GetComponent<Image>();
        image.color = Color.white;
        var button = obj.GetComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color32(28, 34, 40, 245);
        colors.highlightedColor = new Color32(62, 76, 82, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(47, 53, 58, 255);
        button.colors = colors;
        var outline = obj.GetComponent<Outline>();
        outline.effectColor = new Color32(144, 156, 164, 230);
        outline.effectDistance = new Vector2(1f, 1f);

        Graphic contents;
        float padding = 0f;
        if (login)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-244f, 30f);
            rect.sizeDelta = new Vector2(126f, 44f);
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(rect, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 19;
            label.color = new Color32(226, 230, 234, 255);
            label.alignment = TextAnchor.MiddleCenter;
            label.text = "Settings";
            contents = label;
        }
        else
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(48f, 48f);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BathhouseGearPath);
            if (!sprite)
                throw new InvalidOperationException("The gameplay settings gear sprite is missing at " + BathhouseGearPath);
            var icon = new GameObject("Gear", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = true;
            contents = icon;
            padding = 8f;
            contents.transform.SetParent(rect, false);
        }
        contents.raycastTarget = false;
        contents.rectTransform.anchorMin = Vector2.zero;
        contents.rectTransform.anchorMax = Vector2.one;
        contents.rectTransform.offsetMin = Vector2.one * padding;
        contents.rectTransform.offsetMax = -Vector2.one * padding;
        return button;
    }

    private static InputSystemUIInputModule CreateGameplayEvents(Transform root, Button entry)
    {
        var events = new GameObject("Gameplay EventSystem");
        events.transform.SetParent(root, false);
        events.SetActive(false);
        events.AddComponent<EventSystem>().firstSelectedGameObject = entry.gameObject;
        var module = events.AddComponent<InputSystemUIInputModule>();
        var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
        var references = AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>()
            .Where(reference => (reference.hideFlags & HideFlags.HideInHierarchy) == 0 &&
                reference.action?.actionMap.name == "UI")
            .ToDictionary(reference => reference.action.name);
        module.actionsAsset = input;
        module.point = references["Point"];
        module.leftClick = references["Click"];
        module.rightClick = references["RightClick"];
        module.middleClick = references["MiddleClick"];
        module.scrollWheel = references["ScrollWheel"];
        module.move = references["Navigate"];
        module.submit = references["Submit"];
        module.cancel = references["Cancel"];
        module.trackedDevicePosition = references["TrackedDevicePosition"];
        module.trackedDeviceOrientation = references["TrackedDeviceOrientation"];
        return module;
    }
}
