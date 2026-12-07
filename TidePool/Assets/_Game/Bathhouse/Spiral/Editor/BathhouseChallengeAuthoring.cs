using System;
using System.Linq;
using TidePool.Bathhouse;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BathhouseChallengeAuthoring
{
    public static void ApplyBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Install the bathhouse challenge in a batch editor.");
        Scene scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath);
        Apply(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the bathhouse challenge.");
        AssetDatabase.SaveAssets();
        Debug.Log("BATHHOUSE CHALLENGE SAVED " + scene.path);
    }

    internal static void Apply(Scene scene)
    {
        BathhouseWaterJetAuthoring.InstallTargets(scene);
        var roots = scene.GetRootGameObjects();
        var steam = roots.Select(root => root.GetComponent<SpiralBathhouseSteam>()).Single(component => component);
        var gaze = roots.Single(root => root.name == "Stair Eye Gaze").GetComponent<SpiralEyeGaze>();
        var reaction = roots.Single(root => root.name == "Stair 52 Water Jet").transform
            .Find("Main eye water target").GetComponent<SpiralEyeWaterReaction>();
        var letter = roots.Single(root => root.name == "Bathhouse Entrance Letter").GetComponent<PoolLetterPickup>();
        var lastLetter = ApplyFinale(scene);

        const string name = "Bathhouse Health HUD";
        var root = roots.SingleOrDefault(item => item.name == name);
        if (!root)
        {
            root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(BathhousePlayerHealth));
            if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
        }
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        root.GetComponent<Canvas>().sortingOrder = 5;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var panel = Graphic<Image>(root.transform, "Health panel");
        panel.color = new Color(.08f, .045f, .069f, .92f);
        panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = Vector2.up;
        panel.rectTransform.anchoredPosition = new Vector2(24f, -24f);
        panel.rectTransform.sizeDelta = new Vector2(172f, 48f);

        var label = Graphic<Text>(panel.transform, "Value");
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 17;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = new Color(.99f, .91f, .91f);
        label.text = "HP  100 / 100";
        Stretch(label.rectTransform, new Vector2(11f, 17f), new Vector2(-11f, -4f));

        var track = Graphic<Image>(panel.transform, "Track");
        track.color = new Color(.28f, .14f, .21f);
        Stretch(track.rectTransform, new Vector2(11f, 10f), new Vector2(-11f, -32f));
        var fill = Graphic<Image>(track.transform, "Fill");
        fill.color = new Color(1f, .55f, .69f);
        Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);

        root.GetComponent<BathhousePlayerHealth>().Configure(steam, gaze, reaction, letter, lastLetter, label, fill.rectTransform);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static PoolLetterPickup ApplyFinale(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var player = roots.Select(root => root.GetComponent<PlayerMovement>()).Single(item => item);
        var camera = roots.Select(root => root.GetComponent<CameraFollow>()).Single(item => item);
        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        var platform = geometry.Find("Indoor stair landing");
        var tile = platform.GetComponent<MeshRenderer>().sharedMaterial;
        SpiralBathhouseGeometry.ExtendLanding(geometry, tile, "Assets/_Game/Bathhouse/Spiral/Generated");
        var letter = SpiralBathhouseLetterAuthoring.InstallFinale(scene, player, platform);

        const string name = "Bathhouse Finale HUD";
        var root = roots.SingleOrDefault(item => item.name == name);
        if (!root)
            root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(BathhouseFinale));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        root.GetComponent<Canvas>().sortingOrder = 12;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var counter = Graphic<Text>(root.transform, "Eyes hit and remaining");
        var counterRect = counter.rectTransform;
        counterRect.anchorMin = counterRect.anchorMax = counterRect.pivot = Vector2.up;
        counterRect.anchoredPosition = new Vector2(26f, -81f);
        counterRect.sizeDelta = new Vector2(350f, 32f);
        counter.fontSize = 19;
        counter.fontStyle = FontStyle.Bold;
        counter.alignment = TextAnchor.MiddleLeft;
        counter.color = new Color(1f, .93f, .95f);
        var shadow = counter.TryGetComponent<Shadow>(out var effect) ? effect : counter.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(.10f, .045f, .082f, .95f);
        counter.gameObject.SetActive(false);

        var end = Graphic<Image>(root.transform, "Ending");
        end.color = new Color(.06f, .027f, .048f, .98f);
        Stretch(end.rectTransform, Vector2.zero, Vector2.zero);
        var title = Graphic<Text>(end.transform, "End title");
        title.text = "THE END";
        title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        title.fontSize = 46;
        title.color = new Color(.97f, .88f, .92f);
        title.alignment = TextAnchor.MiddleCenter;
        Stretch(title.rectTransform, Vector2.zero, Vector2.zero);
        end.gameObject.SetActive(false);
        root.GetComponent<BathhouseFinale>().Configure(letter, player, camera, platform.GetComponent<MeshCollider>(),
            geometry.Find("Shaft Floor").GetComponent<MeshCollider>(), SpiralBathhouseGeometry.InnerStairRadius, counter, end.gameObject);
        return letter;
    }

    private static T Graphic<T>(Transform parent, string name) where T : Graphic
    {
        var child = parent.Find(name);
        if (!child)
        {
            child = new GameObject(name, typeof(RectTransform), typeof(T)).transform;
            child.SetParent(parent, false);
        }
        var graphic = child.GetComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }
}
