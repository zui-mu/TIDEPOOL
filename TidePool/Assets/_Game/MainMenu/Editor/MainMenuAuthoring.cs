using System;
using System.Linq;
using TidePool.MainMenu;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuAuthoring
{
    public const string ScenePath = "Assets/_Game/Scenes/MainMenu.unity";
    private const string PoolPath = "Assets/_Game/Scenes/PoolHall_ArmLab_01.unity";
    private const string SpiralPath = "Assets/_Game/Scenes/Bathhouse_Spiral_03.unity";
    private const string BackdropPath = "Assets/_Game/MainMenu/Art/PoolMenuBackdrop.png";
    private const string InputPath = "Assets/InputSystem_Actions.inputactions";

    private static readonly Color Ink = new Color32(6, 13, 19, 255);
    private static readonly Color Steel = new Color32(105, 132, 145, 255);
    private static readonly Color Frost = new Color32(218, 231, 237, 255);
    private static readonly Color Mist = new Color32(159, 186, 195, 255);
    private static readonly Color Accent = new Color32(141, 210, 217, 255);

    [MenuItem("Tools/TidePool/Build Main Menu")]
    private static void BuildFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            BuildBatch();
    }

    public static void BuildBatch()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
        {
            throw new InvalidOperationException("Save any open scenes and leave Play Mode before building the main menu.");
        }

        var levelPaths = new[] { PoolPath, SpiralPath };
        foreach (string path in levelPaths)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path) ||
                !EditorBuildSettings.scenes.Any(entry => entry.enabled && entry.path == path))
            {
                throw new InvalidOperationException("Missing enabled mainline scene " + path);
            }
        }

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
        if (!font || !input)
            throw new InvalidOperationException("The menu needs its built-in font and project input asset.");
        var ui = input.FindActionMap("UI", true);
        var references = AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>()
            .Where(reference => (reference.hideFlags & HideFlags.HideInHierarchy) == 0 && reference.action?.actionMap == ui)
            .ToDictionary(reference => reference.action.name);
        string[] actions =
        {
            "Point", "Click", "RightClick", "MiddleClick", "ScrollWheel", "Navigate",
            "Submit", "Cancel", "TrackedDevicePosition", "TrackedDeviceOrientation"
        };
        if (actions.Any(name => !references.ContainsKey(name)))
            throw new InvalidOperationException("The project input asset is missing a UI action reference.");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Ink;
        camera.cullingMask = 0;
        camera.transform.position = new Vector3(0, 0, -10);

        var canvasObject = new GameObject("Main Menu Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var canvas = canvasObject.GetComponent<RectTransform>();

        BuildBackdrop(canvas);
        var frame = NewRect(canvas, "Menu Layout");
        frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
        frame.sizeDelta = scaler.referenceResolution;

        AddImage(frame, "Title Rule", 93, 640, 58, 2, Accent);
        AddText(frame, font, "Game Title", "TIDEPOOL", 86, 657, 830, 140, 110, Frost, weight: FontStyle.Bold);

        AddImage(frame, "Console Shadow", 995, 140, 522, 638, new Color32(0, 0, 0, 106));
        var steel = AddImage(frame, "Steel Console", 987, 130, 522, 638, Steel);
        var panel = AddImage(steel, "Console Interior", 2, 2, 518, 634, new Color32(12, 23, 30, 249));
        AddImage(panel, "Console Top Edge", 0, 0, 518, 2, new Color32(176, 207, 215, 255));
        AddImage(panel, "Console Header Rule", 28, 91, 462, 1, new Color32(76, 105, 118, 255));
        AddText(panel, font, "Console Heading", "Account", 28, 22, 461, 51, 40, Frost, weight: FontStyle.Bold);
        var accountLabel = AddText(panel, font, "Account Label", "Sign in to play.", 28, 98, 461, 28, 18, Mist);

        var username = AddInput(panel, font, "Username", "Username", 137, 32);
        var password = AddInput(panel, font, "Password", "Password", 217, 128, isPassword: true);
        var nickname = AddInput(panel, font, "Nickname", "Display name", 297, 48);

        var formPanel = AddRect(panel, "Sign-In Actions", 28, 385, 462, 47);
        var login = AddButton(formPanel, font, "Login", "Log in", 0, 0, 221, 47, prominent: true);
        var register = AddButton(formPanel, font, "Register", "Create account", 233, 0, 229, 47);

        var accountPanel = AddRect(panel, "Signed-In Actions", 28, 385, 462, 47);
        var saveNickname = AddButton(accountPanel, font, "SaveNickname", "Save name", 0, 0, 146, 47);
        var deleteAccount = AddButton(accountPanel, font, "DeleteAccount", "Delete account", 158, 0, 146, 47);
        var logout = AddButton(accountPanel, font, "Logout", "Sign out", 316, 0, 146, 47);
        accountPanel.gameObject.SetActive(false);

        var status = AddText(panel, font, "Status", "", 28, 451, 462, 67, 17, Accent);
        AddImage(panel, "Footer Divider", 28, 526, 462, 1, new Color32(76, 105, 118, 255));
        var play = AddButton(panel, font, "Play", "Play", 28, 547, 318, 60, prominent: true);
        play.interactable = false;
        var exit = AddButton(panel, font, "Exit", "Exit", 360, 547, 130, 60);

        var controller = canvasObject.AddComponent<MainMenuController>();
        controller.Configure(username, password, nickname, status, accountLabel, formPanel.gameObject, accountPanel.gameObject,
            login, register, play, saveNickname, deleteAccount, logout);
        UnityEventTools.AddPersistentListener(exit.onClick, controller.Exit);

        var events = new GameObject("EventSystem");
        events.SetActive(false);
        events.AddComponent<EventSystem>().firstSelectedGameObject = username.gameObject;
        var module = events.AddComponent<InputSystemUIInputModule>();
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
        events.SetActive(true);

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save " + ScenePath);

        var enabledScenes = new[] { ScenePath, PoolPath, SpiralPath }
            .Select(path => new EditorBuildSettingsScene(path, true));
        var otherScenes = EditorBuildSettings.scenes.Where(entry =>
            entry.path != ScenePath && !levelPaths.Contains(entry.path));
        EditorBuildSettings.scenes = enabledScenes.Concat(otherScenes).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("MAIN MENU SAVED " + ScenePath);
    }

    private static void BuildBackdrop(RectTransform canvas)
    {
        var raw = Stretch(canvas, "Pool Backdrop").gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(BackdropPath);
        raw.texture = texture;
        raw.color = texture ? Color.white : new Color32(17, 47, 59, 255);
        if (texture)
        {
            var aspect = raw.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = (float)texture.width / texture.height;
        }
        else
        {
            AddBackdropBand(canvas, "Near Shadow", .00f, .17f, new Color32(9, 27, 39, 255));
            AddBackdropBand(canvas, "Water Horizon", .17f, .20f, new Color32(36, 85, 96, 255));
            AddBackdropBand(canvas, "Room Shadow", .84f, 1f, new Color32(12, 30, 42, 255));
        }
        var shade = Stretch(canvas, "Backdrop Shade").gameObject.AddComponent<Image>();
        shade.color = new Color32(4, 12, 19, 100);
        shade.raycastTarget = false;
    }

    private static void AddBackdropBand(RectTransform parent, string name, float bottom, float top, Color color)
    {
        var rect = Stretch(parent, name);
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static InputField AddInput(RectTransform panel, Font font, string name, string label, float y,
        int limit, bool isPassword = false)
    {
        AddText(panel, font, name + " Label", label, 28, y, 460, 22, 17, Mist);
        var border = AddImage(panel, name, 28, y + 24, 462, 47, new Color32(75, 100, 111, 255));
        border.GetComponent<Image>().raycastTarget = true;
        var surface = AddImage(border, "Field Surface", 1, 1, 460, 45, new Color32(15, 31, 41, 255));
        var viewport = AddRect(surface, "Text Viewport", 12, 0, 436, 45);
        viewport.gameObject.AddComponent<RectMask2D>();
        var placeholder = AddText(viewport, font, "Placeholder", isPassword ? "Enter password" : label,
            0, 0, 436, 45, 19, new Color32(126, 151, 161, 255));
        var value = AddText(viewport, font, "Text", "", 0, 0, 436, 45, 20, Frost);
        value.horizontalOverflow = HorizontalWrapMode.Overflow;

        var field = border.gameObject.AddComponent<InputField>();
        field.targetGraphic = surface.GetComponent<Image>();
        field.textComponent = value;
        field.placeholder = placeholder;
        field.characterLimit = limit;
        field.contentType = isPassword ? InputField.ContentType.Password : InputField.ContentType.Standard;
        field.lineType = InputField.LineType.SingleLine;
        field.customCaretColor = true;
        field.caretColor = Accent;
        field.selectionColor = new Color32(56, 103, 124, 255);
        field.colors = new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color32(230, 252, 255, 255),
            pressedColor = new Color32(189, 226, 232, 255),
            selectedColor = new Color32(229, 250, 255, 255),
            disabledColor = new Color32(137, 144, 149, 255),
            colorMultiplier = 1f,
            fadeDuration = .12f
        };
        return field;
    }

    private static Button AddButton(RectTransform parent, Font font, string name, string label, float x, float y,
        float width, float height, bool prominent = false)
    {
        var rect = AddImage(parent, name, x, y, width, height,
            prominent ? new Color32(135, 169, 181, 255) : new Color32(60, 81, 94, 255));
        var image = rect.GetComponent<Image>();
        image.raycastTarget = true;
        AddImage(rect, "Steel Highlight", 1, 1, width - 2, 1, new Color32(233, 253, 255, 125));
        AddImage(rect, "Lower Edge", 1, height - 2, width - 2, 1, new Color32(7, 18, 27, 145));
        AddText(rect, font, "Label", label, 4, 0, width - 8, height, 19, prominent ? Ink : Frost,
            TextAnchor.MiddleCenter, prominent ? FontStyle.Bold : FontStyle.Normal);

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color32(249, 252, 255, 255),
            pressedColor = new Color32(146, 191, 206, 255),
            selectedColor = new Color32(208, 255, 255, 255),
            disabledColor = new Color32(121, 129, 139, 255),
            colorMultiplier = 1f,
            fadeDuration = .10f
        };
        return button;
    }

    private static Text AddText(RectTransform parent, Font font, string name, string content, float x, float y,
        float width, float height, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft,
        FontStyle weight = FontStyle.Normal)
    {
        var text = AddRect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.fontStyle = weight;
        text.supportRichText = false;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform AddImage(RectTransform parent, string name, float x, float y, float width,
        float height, Color color)
    {
        var rect = AddRect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform AddRect(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = NewRect(parent, name);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform Stretch(RectTransform parent, string name)
    {
        var rect = NewRect(parent, name);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform NewRect(RectTransform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}
