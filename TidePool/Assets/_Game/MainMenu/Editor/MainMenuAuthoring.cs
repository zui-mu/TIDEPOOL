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

//主菜单场景生成与交互绑定
public static class MainMenuAuthoring
{
    public const string ScenePath = "Assets/_Game/Scenes/MainMenu.unity";
    private const string PoolPath = "Assets/_Game/Scenes/PoolHall_ArmLab_01.unity";
    private const string SpiralPath = "Assets/_Game/Scenes/Bathhouse_Spiral_03.unity";
    private const string BackdropPath = "Assets/_Game/MainMenu/Art/PoolMenuBackdrop.png";
    private const string WordmarkPath = "Assets/_Game/MainMenu/Art/WetWordmark.png";
    private const string InputPath = "Assets/InputSystem_Actions.inputactions";

    private static readonly Color Ink = new Color32(6, 13, 19, 255);
    private static readonly Color Frost = new Color32(218, 231, 237, 255);
    private static readonly Color Mist = new Color32(159, 186, 195, 255);
    private static readonly Color Accent = new Color32(141, 210, 217, 255);

    //编辑器菜单入口，处理未保存的场景后再生成主菜单
    [MenuItem("Tools/TidePool/Build Main Menu")]
    private static void BuildFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            BuildBatch();
    }

    //批处理入口，检查依赖、搭建菜单并保存场景
    public static void BuildBatch()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
        {
            throw new InvalidOperationException("Save any open scenes and leave Play Mode before building the main menu.");
        }

        //确认泳池和澡堂场景都存在并已启用构建
        var levelPaths = new[] { PoolPath, SpiralPath };
        foreach (string path in levelPaths)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path) ||
                !EditorBuildSettings.scenes.Any(entry => entry.enabled && entry.path == path))
            {
                throw new InvalidOperationException("Missing enabled mainline scene " + path);
            }
        }

        //加载字体和输入资源，检查 UI 所需的动作引用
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

        //创建空场景，配置主相机和音频监听器
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Ink;
        camera.orthographic = true;
        camera.orthographicSize = 4.5f;
        camera.transform.position = new Vector3(0, 0, -15);
        camera.gameObject.AddComponent<MainMenuFraming>();

        //生成泳池背景和巨手控制台布景
        var background = new GameObject("Pool Backdrop Canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        background.renderMode = RenderMode.ScreenSpaceCamera;
        background.worldCamera = camera;
        background.planeDistance = 27f;
        background.sortingOrder = -10;
        BuildBackdrop((RectTransform)background.transform);
        MainMenuStageArt.Build();

        //创建菜单画布，以 1600×900 为布局基准适配窗口
        var canvasObject = new GameObject("Main Menu Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var canvas = canvasObject.GetComponent<RectTransform>();

        var frame = NewRect(canvas, "Menu Layout");
        frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
        frame.sizeDelta = scaler.referenceResolution;

        //加载左侧的 TIDEPOOL 标题贴图
        var wordmark = AddRect(frame, "TIDEPOOL wordmark", 70, 230, 686, 229).gameObject.AddComponent<RawImage>();
        wordmark.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(WordmarkPath);
        wordmark.raycastTarget = false;
        if (!wordmark.texture)
            throw new InvalidOperationException("The wet TIDEPOOL wordmark is missing.");

        //创建账号面板及用户名、密码和昵称输入框
        var panel = AddRect(frame, "Account controls", 1066, 355, 328, 378);
        var heading = AddText(panel, font, "Console Heading", "Log in", 0, 0, 328, 50, 40, Frost);
        var accountLabel = AddText(panel, font, "Account Label", "", 0, 48, 328, 24, 16, Mist);
        var username = AddInput(panel, font, "Username", "Username", 76, 32);
        var password = AddInput(panel, font, "Password", "Password", 134, 128, isPassword: true);
        var nickname = AddInput(panel, font, "Nickname", "Display name", 192, 48);

        //搭建登录页按钮，以及注册和账号管理入口
        var formPanel = AddRect(panel, "Sign-In Actions", 0, 206, 328, 102);
        var login = AddButton(formPanel, font, "Login", "Log in", 0, 0, 328, 52, prominent: true);
        var openRegistration = AddLink(formPanel, font, "OpenRegistration", "Create account", 0, 62, 156, 34);
        var openManagement = AddLink(formPanel, font, "OpenManagement", "Manage account", 163, 62, 165, 34);
        var returnFromManagement = AddLink(formPanel, font, "ReturnFromManagement", "Back to log in", 72, 62, 184, 34);

        //搭建注册页按钮
        var registrationPanel = AddRect(panel, "Registration Actions", 0, 245, 328, 93);
        var register = AddButton(registrationPanel, font, "Register", "Create account", 0, 0, 328, 46, prominent: true);
        var returnToLogin = AddLink(registrationPanel, font, "ReturnToLogin", "Back to log in", 72, 50, 184, 32);

        //搭建账号管理按钮，设置各页面的初始可见状态
        var accountPanel = AddRect(panel, "Signed-In Actions", 0, 244, 328, 93);
        var saveNickname = AddButton(accountPanel, font, "SaveNickname", "Save name", 0, 0, 103, 34);
        var deleteAccount = AddButton(accountPanel, font, "DeleteAccount", "Delete account", 109, 0, 111, 34);
        var logout = AddButton(accountPanel, font, "Logout", "Back", 226, 0, 102, 34);
        nickname.gameObject.SetActive(false);
        registrationPanel.gameObject.SetActive(false);
        accountPanel.gameObject.SetActive(false);
        returnFromManagement.gameObject.SetActive(false);
        //创建状态提示、退出按钮和开场重试按钮
        var status = AddText(panel, font, "Status", "", 0, 343, 328, 35, 15, Accent);
        var exit = AddLink(frame, font, "Exit", "Exit game", 1370, 828, 157, 42);
        var retry = AddButton(frame, font, "RetryPresentation", "Retry", 720, 760, 160, 44);
        retry.gameObject.SetActive(false);

        //绑定菜单控制器、巨手开场、表单控件和退出事件
        var controller = canvasObject.AddComponent<MainMenuController>();
        var intro = canvasObject.AddComponent<MainMenuIntro>();
        var console = scene.GetRootGameObjects().Single(root => root.name == "GiantHand Console");
        intro.Configure(controller, camera, background.gameObject, console, panel, wordmark);
        controller.Configure(username, password, nickname, status, accountLabel, formPanel.gameObject, accountPanel.gameObject,
            login, register, saveNickname, deleteAccount, logout);
        controller.ConfigurePages(heading, registrationPanel.gameObject, openRegistration, returnToLogin);
        controller.ConfigureIntro(intro, openManagement, returnFromManagement, retry);
        UnityEventTools.AddPersistentListener(exit.onClick, controller.Exit);

        //接入 Input System，给菜单绑定鼠标、键盘和导航输入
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

        //安装设置界面并保存主菜单场景
        GameSettingsAuthoring.Install(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save " + ScenePath);

        //将主菜单、泳池和澡堂按顺序排在构建列表最前面
        var enabledScenes = new[] { ScenePath, PoolPath, SpiralPath }
            .Select(path => new EditorBuildSettingsScene(path, true));
        var otherScenes = EditorBuildSettings.scenes.Where(entry =>
            entry.path != ScenePath && !levelPaths.Contains(entry.path));
        EditorBuildSettings.scenes = enabledScenes.Concat(otherScenes).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("MAIN MENU SAVED " + ScenePath);
    }

    //铺设背景图，图片缺失时用色带补出背景并叠加暗层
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
        shade.color = new Color32(4, 12, 19, 24);
        shade.raycastTarget = false;
    }

    //在指定高度区间添加一条横向背景色带
    private static void AddBackdropBand(RectTransform parent, string name, float bottom, float top, Color color)
    {
        var rect = Stretch(parent, name);
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    //创建单行输入框，设置占位文字、字符上限和密码掩码
    private static InputField AddInput(RectTransform panel, Font font, string name, string label, float y,
        int limit, bool isPassword = false)
    {
        var border = AddImage(panel, name, 0, y, 328, 43, new Color32(129, 168, 180, 190));
        border.GetComponent<Image>().raycastTarget = true;
        var surface = AddImage(border, "Field Surface", 2, 2, 324, 39, new Color32(10, 31, 40, 237));
        var viewport = AddRect(surface, "Text Viewport", 13, 0, 299, 41);
        viewport.gameObject.AddComponent<RectMask2D>();
        var placeholder = AddText(viewport, font, "Placeholder", label,
            0, 0, 299, 41, 19, new Color32(166, 187, 195, 255));
        var value = AddText(viewport, font, "Text", "", 0, 0, 299, 41, 20, Frost);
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

    //创建按钮及其高亮、按下和禁用样式
    private static Button AddButton(RectTransform parent, Font font, string name, string label, float x, float y,
        float width, float height, bool prominent = false)
    {
        var rect = AddImage(parent, name, x, y, width, height,
            prominent ? Color.white : new Color32(49, 72, 84, 255));
        var image = rect.GetComponent<Image>();
        if (prominent) image.sprite = MainMenuStageArt.BrushedButton();
        image.raycastTarget = true;
        AddImage(rect, "Steel Highlight", 1, 1, width - 2, 2, new Color32(234, 251, 255, 182));
        AddImage(rect, "Lower Edge", 1, height - 2, width - 2, 1, new Color32(7, 18, 27, 145));
        AddText(rect, font, "Label", label, 4, 0, width - 8, height, prominent ? 22 : 14, Frost,
            TextAnchor.MiddleCenter);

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

    //创建带下划线的文字按钮
    private static Button AddLink(RectTransform parent, Font font, string name, string label, float x, float y, float width, float height)
    {
        var text = AddText(parent, font, name, label, x, y, width, height, 17, Frost, TextAnchor.MiddleCenter);
        text.raycastTarget = true;
        var button = text.gameObject.AddComponent<Button>();
        button.targetGraphic = text;
        AddImage(text.rectTransform, "Underline", width * .2f, height - 5f, width * .6f, 1f, new Color32(162, 206, 215, 168));
        return button;
    }

    //创建文字控件并设置字体、字号和对齐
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

    //创建纯色图像控件，默认不拦截点击
    private static RectTransform AddImage(RectTransform parent, string name, float x, float y, float width,
        float height, Color color)
    {
        var rect = AddRect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    //从父容器左上角定位控件并设置宽高
    private static RectTransform AddRect(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = NewRect(parent, name);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    //让矩形铺满父容器
    private static RectTransform Stretch(RectTransform parent, string name)
    {
        var rect = NewRect(parent, name);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    //创建 UI 节点并挂到指定父容器下
    private static RectTransform NewRect(RectTransform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}