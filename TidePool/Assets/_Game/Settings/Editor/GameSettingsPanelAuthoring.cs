using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TidePool.Settings
{
    public static class GameSettingsPanelAuthoring
    {
        public const string PrefabPath = "Assets/_Game/Settings/Prefabs/SettingsPanel.prefab";
        private const string SteelPath = "Assets/_Game/Settings/Prefabs/BrushedSteel.asset";
        private static readonly Color Ink = new Color32(235, 241, 243, 255);
        private static readonly Color MutedInk = new Color32(172, 188, 194, 255);
        private static readonly Color Body = new Color32(24, 31, 35, 255);
        private static readonly Color Recess = new Color32(13, 19, 22, 255);
        private static readonly Color Rim = new Color32(101, 113, 119, 255);
        private static readonly Color Silver = new Color32(185, 198, 201, 255);

        public static SettingsPanel BuildPrefab()
        {
            EnsureAssetFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
            var steel = LoadOrMakeSteel();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var root = new GameObject("Settings Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(SettingsPanel));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600f, 900f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                var scrim = Block(root.transform, "Scrim", new Color32(6, 9, 11, 145));
                scrim.raycastTarget = true;
                var panel = Node(root.transform, "Steel Console");
                panel.anchorMin = panel.anchorMax = new Vector2(1f, 0.5f);
                panel.pivot = new Vector2(1f, 0.5f);
                panel.anchoredPosition = new Vector2(-28f, 0f);
                panel.sizeDelta = new Vector2(460f, 590f);

                StyleFrame(panel, steel);
                var group = Node(panel, "Settings Controls");
                Inset(group, 24f, 22f);
                var view = new SettingsPanel.Bindings
                {
                    panel = panel,
                    settingsGroup = group.gameObject.AddComponent<CanvasGroup>()
                };

                var title = Label(group, "Heading", "Settings", font, 29, Ink, TextAnchor.MiddleLeft);
                PlaceTop(title.rectTransform, 0f, 1f, 2f, 48f, right: 62f);
                view.close = Button(group, "Close Button", "×", font, steel, 24, out _);
                PlaceTop(view.close.transform as RectTransform, 1f, 1f, 3f, 44f, left: -44f);

                view.audioTab = Button(group, "Audio Tab", "Audio", font, steel, 17, out _);
                view.displayTab = Button(group, "Display Tab", "Display", font, steel, 17, out _);
                PlaceTop(view.audioTab.transform as RectTransform, 0f, 0.5f, 68f, 43f, right: 5f);
                PlaceTop(view.displayTab.transform as RectTransform, 0.5f, 1f, 68f, 43f, left: 5f);
                PlaceTop(Block(group, "Tab Divider", Rim).rectTransform, 0f, 1f, 123f, 1f);

                view.audioScroll = Page(group, "Audio Page", 294f, out var audio);
                view.displayScroll = Page(group, "Display Page", 286f, out var display);
                view.audioPage = view.audioScroll.gameObject;
                view.displayPage = view.displayScroll.gameObject;
                view.displayPage.SetActive(false);

                view.master = SliderRow(audio, "Master volume", 0f, 0f, 1f, font, steel, out view.masterValue);
                view.music = SliderRow(audio, "Music", 70f, 0f, 1f, font, steel, out view.musicValue);
                view.effects = SliderRow(audio, "Sound effects", 140f, 0f, 1f, font, steel, out view.effectsValue);
                var muteLabel = Label(audio, "Mute Label", "Mute", font, 17, Ink, TextAnchor.MiddleLeft);
                PlaceTop(muteLabel.rectTransform, 0f, 0.7f, 221f, 46f);
                view.mute = Button(audio, "Mute", "Off", font, steel, 16, out view.muteValue);
                PlaceTop(view.mute.transform as RectTransform, 0.7f, 1f, 221f, 46f);

                view.brightness = SliderRow(display, "Brightness", 0f, -0.75f, 0.75f, font, steel, out view.brightnessValue);
                var modeLabel = Label(display, "Window Mode Label", "Display mode", font, 17, Ink, TextAnchor.MiddleLeft);
                PlaceTop(modeLabel.rectTransform, 0f, 1f, 79f, 24f);
                view.windowed = Button(display, "Windowed", "Windowed", font, steel, 15, out _);
                view.fullscreen = Button(display, "Borderless", "Borderless", font, steel, 15, out _);
                PlaceTop(view.windowed.transform as RectTransform, 0f, 0.5f, 109f, 45f, right: 5f);
                PlaceTop(view.fullscreen.transform as RectTransform, 0.5f, 1f, 109f, 45f, left: 5f);

                var capLabel = Label(display, "FPS Label", "Frame rate limit", font, 17, Ink, TextAnchor.MiddleLeft);
                PlaceTop(capLabel.rectTransform, 0f, 1f, 176f, 24f);
                string[] frameRates = { "Default", "30", "60", "120" };
                view.frameRates = new Button[frameRates.Length];
                for (int index = 0; index < frameRates.Length; index++)
                {
                    view.frameRates[index] = Button(display, "FPS " + frameRates[index], frameRates[index], font, steel, 15, out _);
                    PlaceTop(view.frameRates[index].transform as RectTransform, index / 4f, (index + 1) / 4f, 206f, 45f,
                        left: index == 0 ? 0f : 4f, right: index == frameRates.Length - 1 ? 0f : 4f);
                }

                PlaceBottom(Block(group, "Footer Divider", Rim).rectTransform, 0f, 1f, 85f, 1f);
                view.error = Label(group, "Error", string.Empty, font, 13, new Color32(255, 210, 178, 255), TextAnchor.MiddleLeft);
                PlaceBottom(view.error.rectTransform, 0f, 1f, 52f, 29f);
                view.error.gameObject.SetActive(false);
                view.returnToLogin = Button(group, "Return to Login", "Back to login", font, steel, 16, out _);
                view.resume = Button(group, "Resume", "Resume", font, steel, 16, out view.resumeLabel, primary: true);
                PlaceBottom(view.returnToLogin.transform as RectTransform, 0f, 0.52f, 0f, 46f, right: 7f);
                PlaceBottom(view.resume.transform as RectTransform, 0.52f, 1f, 0f, 46f, left: 7f);

                AddDialog(panel, font, steel, ref view);
                var controller = root.GetComponent<SettingsPanel>();
                controller.ConfigureForPrefab(view);
                root.SetActive(false);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (!saved)
                    throw new InvalidOperationException("Unity could not save the settings panel prefab.");
                AssetDatabase.SaveAssets();
                return saved.GetComponent<SettingsPanel>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddDialog(RectTransform panel, Font font, Sprite steel, ref SettingsPanel.Bindings view)
        {
            var shade = Block(panel, "Dialog", new Color32(4, 7, 9, 218));
            shade.raycastTarget = true;
            view.dialog = shade.gameObject;
            var card = Node(shade.transform, "Dialog Card");
            card.anchorMin = new Vector2(0f, 0.5f);
            card.anchorMax = new Vector2(1f, 0.5f);
            card.offsetMin = new Vector2(17f, -113f);
            card.offsetMax = new Vector2(-17f, 113f);
            StyleFrame(card, steel);
            var content = Node(card, "Dialog Content");
            Inset(content, 22f, 18f);

            view.dialogTitle = Label(content, "Dialog Title", string.Empty, font, 22, Ink, TextAnchor.MiddleLeft);
            PlaceTop(view.dialogTitle.rectTransform, 0f, 1f, 4f, 44f);
            view.dialogMessage = Label(content, "Dialog Message", string.Empty, font, 16, MutedInk, TextAnchor.UpperLeft);
            PlaceTop(view.dialogMessage.rectTransform, 0f, 1f, 59f, 59f);
            view.dialogCancel = Button(content, "Dialog Cancel", "Cancel", font, steel, 16, out _);
            view.dialogConfirm = Button(content, "Dialog Confirm", "Keep", font, steel, 16,
                out view.dialogConfirmLabel, primary: true);
            PlaceBottom(view.dialogCancel.transform as RectTransform, 0f, 0.5f, 0f, 44f, right: 6f);
            PlaceBottom(view.dialogConfirm.transform as RectTransform, 0.5f, 1f, 0f, 44f, left: 6f);
            view.dialog.SetActive(false);
        }

        private static ScrollRect Page(Transform parent, string name, float height, out RectTransform content)
        {
            var rect = Node(parent, name);
            rect.offsetMin = new Vector2(0f, 97f);
            rect.offsetMax = new Vector2(0f, -138f);
            var viewport = Node(rect, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, height);

            var scroll = rect.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 32f;
            return scroll;
        }

        private static Slider SliderRow(Transform parent, string label, float y, float minimum, float maximum,
            Font font, Sprite steel, out Text value)
        {
            var row = Node(parent, label);
            PlaceTop(row, 0f, 1f, y, 66f);
            var title = Label(row, "Label", label, font, 17, Ink, TextAnchor.MiddleLeft);
            PlaceTop(title.rectTransform, 0f, 0.72f, 0f, 24f);
            value = Label(row, "Value", string.Empty, font, 16, MutedInk, TextAnchor.MiddleRight);
            PlaceTop(value.rectTransform, 0.72f, 1f, 0f, 24f);

            var sliderRect = Node(row, "Slider");
            PlaceTop(sliderRect, 0f, 1f, 24f, 37f);
            var hitArea = sliderRect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;

            var track = Block(sliderRect, "Track", Recess);
            PlaceTop(track.rectTransform, 0f, 1f, 14f, 9f, left: 9f, right: 9f);
            var fill = Block(track.transform, "Fill", Silver);
            var handles = Node(sliderRect, "Handle travel");
            Inset(handles, 9f, 0f);
            var handle = Block(handles, "Handle", Silver);
            handle.sprite = steel;
            handle.type = Image.Type.Sliced;
            handle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            handle.rectTransform.anchorMax = handle.rectTransform.anchorMin;
            handle.rectTransform.sizeDelta = new Vector2(16f, 20f);
            handle.rectTransform.anchoredPosition = Vector2.zero;

            var slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.colors = ButtonColors(Silver, Color.white, new Color32(129, 150, 155, 255));
            return slider;
        }

        private static void StyleFrame(RectTransform parent, Sprite steel)
        {
            var shadow = Block(parent, "Shadow", new Color32(1, 3, 4, 160));
            shadow.rectTransform.offsetMin = new Vector2(-4f, -7f);
            shadow.rectTransform.offsetMax = new Vector2(4f, 0f);
            var casing = Block(parent, "Brushed Steel", new Color32(150, 161, 166, 255));
            casing.sprite = steel;
            casing.type = Image.Type.Sliced;
            var seal = Block(parent, "Inset Seal", Recess);
            Inset(seal.rectTransform, 5f, 5f);
            var body = Block(parent, "Matte Surface", Body);
            Inset(body.rectTransform, 8f, 8f);
            PlaceTop(Block(parent, "Top Bevel", new Color32(217, 227, 230, 128)).rectTransform,
                0f, 1f, 0f, 1f, left: 10f, right: 10f);
        }

        private static Button Button(Transform parent, string name, string caption, Font font,
            Sprite steel, int size, out Text label, bool primary = false)
        {
            var rect = Node(parent, name);
            var surface = Block(rect, "Button Surface", Color.white);
            surface.raycastTarget = true;
            surface.sprite = steel;
            surface.type = Image.Type.Sliced;
            var rule = Block(surface.transform, "Top Edge", new Color32(244, 248, 249, 98));
            PlaceTop(rule.rectTransform, 0f, 1f, 1f, 1f, left: 4f, right: 4f);
            label = Label(rect, "Caption", caption, font, size, primary ? Recess : Ink, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            Inset(label.rectTransform, 6f, 0f);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.colors = primary
                ? ButtonColors(Silver, new Color32(225, 236, 237, 255), new Color32(145, 171, 177, 255))
                : ButtonColors(new Color32(77, 87, 93, 255), new Color32(109, 125, 132, 255),
                    new Color32(56, 70, 76, 255));
            return button;
        }

        private static ColorBlock ButtonColors(Color normal, Color highlight, Color pressed)
        {
            return new ColorBlock
            {
                colorMultiplier = 1f,
                normalColor = normal,
                highlightedColor = highlight,
                pressedColor = pressed,
                selectedColor = highlight,
                disabledColor = new Color32(53, 60, 64, 207),
                fadeDuration = 0.08f
            };
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Block(Transform parent, string name, Color color)
        {
            var image = Node(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(Transform parent, string name, string value, Font font, int size, Color color, TextAnchor align)
        {
            var label = Node(parent, name).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.text = value;
            label.alignment = align;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private static void PlaceTop(RectTransform rect, float x1, float x2, float y, float h,
            float left = 0f, float right = 0f)
        {
            rect.anchorMin = new Vector2(x1, 1f);
            rect.anchorMax = new Vector2(x2, 1f);
            rect.offsetMin = new Vector2(left, -y - h);
            rect.offsetMax = new Vector2(-right, -y);
        }

        private static void PlaceBottom(RectTransform rect, float x1, float x2, float y, float h,
            float left = 0f, float right = 0f)
        {
            rect.anchorMin = new Vector2(x1, 0f);
            rect.anchorMax = new Vector2(x2, 0f);
            rect.offsetMin = new Vector2(left, y);
            rect.offsetMax = new Vector2(-right, y + h);
        }

        private static void Inset(RectTransform rect, float horizontal, float vertical)
        {
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }

        private static Sprite LoadOrMakeSteel()
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(SteelPath))
            {
                if (asset is Sprite existing)
                    return existing;
            }

            const int width = 256;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Brushed steel",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float crossGrain = 0.015f * Mathf.Sin(y * 2.6f) + 0.012f * Mathf.Cos(y * 5.7f);
                for (int x = 0; x < width; x++)
                {
                    float brushing = crossGrain + 0.016f * Mathf.Sin(y * 2.9f + x * 0.04f);
                    float reflection = Mathf.Lerp(0.78f, 1f, y / (height - 1f));
                    byte level = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * (reflection + brushing)), 0, 255);
                    pixels[y * width + x] = new Color32(level, level, level, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f),
                100f, 0u, SpriteMeshType.FullRect, new Vector4(6f, 6f, 6f, 6f));
            sprite.name = "Brushed steel";
            AssetDatabase.CreateAsset(texture, SteelPath);
            AssetDatabase.AddObjectToAsset(sprite, texture);
            AssetDatabase.SaveAssets();
            return sprite;
        }

        private static void EnsureAssetFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
