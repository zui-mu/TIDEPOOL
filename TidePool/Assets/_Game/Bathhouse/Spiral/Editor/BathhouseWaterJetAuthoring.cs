using System;
using System.Linq;
using TidePool.Bathhouse;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BathhouseWaterJetAuthoring
{
    private const string Generated = "Assets/_Game/Bathhouse/Spiral/Generated/";
    private const string Locomotion = "Assets/_Game/Characters/GirlV06/Animations/GirlV06_Locomotion.controller";
    private const string ControllerPath = Generated + "Bathhouse Girl Locomotion.controller";
    private const string Group = "Stair 52 Water Jet";
    private const string Sfx = "Assets/_Game/Audio/Player/";

    public static void ApplyBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use a batch editor to install into the saved bathhouse.");
        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath);
        Apply(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the bathhouse water jet bindings.");
        AssetDatabase.SaveAssets();
        Debug.Log("BATHHOUSE WATER JET SAVED " + scene.path);
    }

    internal static void Apply(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var girl = roots.Select(root => root.GetComponent<GirlPlayerAnimation>()).Single(component => component);
        var camera = roots.Select(root => root.GetComponent<CameraFollow>()).Single(component => component);
        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        var treads = geometry.Find("Spiral Stair Walk Surface").GetComponent<MeshCollider>();
        var chandelier = roots.Single(root => root.name == "Eye Tear Chandelier").transform;
        var eye = chandelier.Find("WallEye pendant 05");
        if (!eye) throw new InvalidOperationException("Missing the main eye next to stair 52.");
        var clip = BathhouseShootingPreview.LoadClip();
        if (!clip || !clip.isHumanMotion)
            throw new InvalidOperationException("Import the Humanoid Shooting source using BathhouseShootingPreview.RunBatch first.");
        var controller = Controller(clip);
        girl.animator.runtimeAnimatorController = controller;
        girl.animator.applyRootMotion = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(girl.animator);

        var existing = roots.SingleOrDefault(root => root.name == Group);
        var group = existing ? existing.transform : new GameObject(Group).transform;
        if (!existing) SceneManager.MoveGameObjectToScene(group.gameObject, scene);

        var area = Child(group, "Aim area");
        if (!area.TryGetComponent<BoxCollider>(out var box))
        {
            const float stair = 51.5f;
            float angle = SpiralBathhouseGeometry.StepAngle(51) + Mathf.PI / SpiralBathhouseGeometry.StepsPerTurn;
            float elevation = stair * SpiralBathhouseGeometry.Rise;
            area.SetPositionAndRotation(SpiralBathhouseGeometry.Polar(6.12f, angle, elevation + .14f),
                Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle))));
            box = area.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.10f, .48f, .94f);
        }

        var target = Child(group, "Main eye water target");
        var playerAudio = girl.GetComponent<AudioSource>();
        InstallTargets(scene);
        var reaction = target.GetComponent<SpiralEyeWaterReaction>();

        var waterEffects = Child(group, "Short water jet");
        var line = Ensure<LineRenderer>(waterEffects.gameObject);
        line.sharedMaterial = WaterMaterial();
        line.enabled = false;
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.numCapVertices = 5;
        line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, .52f);
        var jet = Ensure<BathhouseWaterJet>(girl.gameObject);
        Bind(jet, ("animator", girl.animator), ("target", reaction), ("stream", line),
            ("source", Sound(waterEffects.gameObject, playerAudio)), ("waterSound", Clip("Splash_01")));

        var hud = Child(group, "Aim HUD", true);
        var canvas = Ensure<Canvas>(hud.gameObject);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera.GetComponent<Camera>();
        canvas.planeDistance = .65f;
        canvas.sortingOrder = 4;
        var scaler = Ensure<CanvasScaler>(hud.gameObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        var hint = Child(hud, "Station hint", true);
        Place(hint, new Vector2(180, 34), new Vector2(0, -202));
        var label = Ensure<Text>(hint.gameObject);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 22;
        label.text = "Q  Aim";
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        var reticle = Child(hud, "Center reticle", true);
        ConfigureReticle((RectTransform)reticle);
        hint.gameObject.SetActive(false);
        reticle.gameObject.SetActive(false);

        var aim = Ensure<BathhouseAimController>(girl.gameObject);
        Bind(aim, ("movement", girl.GetComponent<PlayerMovement>()), ("capsule", girl.GetComponent<CharacterController>()),
            ("girl", girl), ("cameraFollow", camera), ("jet", jet), ("sightTarget", target), ("aimArea", box),
            ("stairSurface", treads), ("hint", hint.gameObject), ("reticle", reticle.gameObject), ("shooting", clip));
        EditorSceneManager.MarkSceneDirty(scene);
    }

    internal static void InstallTargets(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var group = roots.Single(root => root.name == Group).transform;
        var chandelier = roots.Single(root => root.name == "Eye Tear Chandelier").transform;
        var tears = chandelier.Find("Pearl tear lights").Cast<Transform>().ToArray();
        var player = roots.Single(root => root.GetComponent<GirlPlayerAnimation>());
        var wanted = new System.Collections.Generic.HashSet<Transform>();
        foreach (var gaze in roots.Select(root => root.GetComponent<SpiralEyeGaze>()).Where(gaze => gaze))
        {
            Transform eye = gaze.Globe;
            bool main = eye.name == "WallEye pendant 05";
            var target = Child(group, main ? "Main eye water target" : eye.name + " water target");
            wanted.Add(target);
            var bounds = eye.GetComponent<MeshRenderer>().bounds;
            target.position = bounds.center;
            var ball = Ensure<SphereCollider>(target.gameObject);
            ball.isTrigger = true;
            ball.radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
            var tear = tears.Where(item => item.position.y < eye.position.y &&
                Vector3.ProjectOnPlane(item.position - eye.position, Vector3.up).sqrMagnitude < .0025f)
                .OrderByDescending(item => item.position.y).FirstOrDefault();
            if (!tear)
                throw new InvalidOperationException("Missing the pendant's luminous drop: " + eye.name);
            var reaction = Ensure<SpiralEyeWaterReaction>(target.gameObject);
            Bind(reaction, ("hitCollider", ball), ("tear", tear), ("source", Sound(target.gameObject, player.GetComponent<AudioSource>())),
                ("impactSound", Clip("Landing_02")), ("gaze", gaze));
        }
        foreach (var item in group.GetComponentsInChildren<SpiralEyeWaterReaction>())
        {
            if (!wanted.Contains(item.transform))
                UnityEngine.Object.DestroyImmediate(item.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    internal static void ApplyPresentation(Scene scene)
    {
        var group = scene.GetRootGameObjects().Single(root => root.name == Group).transform;
        var reticle = (RectTransform)group.Find("Aim HUD/Center reticle");
        var line = group.Find("Short water jet").GetComponent<LineRenderer>();
        ConfigureReticle(reticle);
        line.sharedMaterial = WaterMaterial();
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void ConfigureReticle(RectTransform reticle)
    {
        reticle.anchorMin = Vector2.zero;
        reticle.anchorMax = Vector2.one;
        reticle.offsetMin = reticle.offsetMax = Vector2.zero;
        DrawMark(reticle, "Horizontal", new Vector2(12, 2));
        DrawMark(reticle, "Vertical", new Vector2(2, 12));
        var exitNotice = (RectTransform)Child(reticle, "Aim exit hint", true);
        exitNotice.anchorMin = exitNotice.anchorMax = new Vector2(.5f, 0);
        exitNotice.sizeDelta = new Vector2(220f, 24f);
        exitNotice.anchoredPosition = new Vector2(0, 72f);
        var exitLabel = Ensure<Text>(exitNotice.gameObject);
        exitLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        exitLabel.fontSize = 17;
        exitLabel.text = "Esc to exit aim";
        exitLabel.alignment = TextAnchor.MiddleCenter;
        exitLabel.color = new Color(.94f, .96f, .98f, .84f);
        exitLabel.raycastTarget = false;
        var shadow = Ensure<Shadow>(exitNotice.gameObject);
        shadow.effectColor = new Color(.10f, .07f, .09f, .72f);
        shadow.effectDistance = new Vector2(0, -1);
    }

    private static AnimatorController Controller(AnimationClip clip)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (!controller)
        {
            if (!AssetDatabase.CopyAsset(Locomotion, ControllerPath))
                throw new InvalidOperationException("Could not make the bathhouse variant of the locomotion controller.");
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        }
        int index = Array.FindIndex(controller.layers, layer => layer.name == BathhouseAimController.AimLayer);
        if (index < 0)
        {
            controller.AddLayer(BathhouseAimController.AimLayer);
            controller.AddParameter(BathhouseAimController.ClipTimeParameter, AnimatorControllerParameterType.Float);
            var layers = controller.layers;
            var layer = layers[^1];
            var mask = new AvatarMask { name = "Bathhouse upper body" };
            for (int part = 0; part < (int)AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)part, false);
            foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm,
                AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                mask.SetHumanoidBodyPartActive(part, true);
            AssetDatabase.AddObjectToAsset(mask, controller);
            layer.avatarMask = mask;
            layer.defaultWeight = 0;
            var pose = layer.stateMachine.AddState("Shooting");
            pose.timeParameter = BathhouseAimController.ClipTimeParameter;
            pose.timeParameterActive = true;
            pose.writeDefaultValues = false;
            layer.stateMachine.defaultState = pose;
            controller.layers = layers;
            index = layers.Length - 1;
        }
        var shooting = controller.layers[index].stateMachine.defaultState;
        shooting.motion = clip;
        EditorUtility.SetDirty(shooting);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AudioClip Clip(string name) =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + name + ".wav") ??
        throw new InvalidOperationException("Missing existing player sound " + name);

    private static AudioSource Sound(GameObject target, AudioSource playerAudio)
    {
        var audio = Ensure<AudioSource>(target);
        audio.playOnAwake = false;
        audio.spatialBlend = .8f;
        audio.minDistance = 1.7f;
        audio.maxDistance = 17f;
        if (playerAudio) audio.outputAudioMixerGroup = playerAudio.outputAudioMixerGroup;
        return audio;
    }

    private static Material WaterMaterial()
    {
        string path = Generated + "Short water stream.mat";
        var shader = Shader.Find("TidePool/Bathhouse/Water Jet");
        if (!shader) throw new InvalidOperationException("The bathhouse water jet shader is missing.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader) { name = "Short water stream" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_WaterColor", new Color(.96f, .98f, 1f, .56f));
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Place(Transform item, Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)item;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static void DrawMark(Transform reticle, string name, Vector2 size)
    {
        var line = Child(reticle, name, true);
        Place(line, size, Vector2.zero);
        var image = Ensure<Image>(line.gameObject);
        image.color = new Color(.91f, .98f, 1, .93f);
        image.raycastTarget = false;
    }

    private static Transform Child(Transform parent, string name, bool rect = false)
    {
        var child = parent.Find(name);
        if (child) return child;
        child = (rect ? new GameObject(name, typeof(RectTransform)) : new GameObject(name)).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static T Ensure<T>(GameObject owner) where T : Component =>
        owner.TryGetComponent<T>(out var existing) ? existing : owner.AddComponent<T>();

    private static void Bind(Component component, params (string property, UnityEngine.Object value)[] bindings)
    {
        using var serialized = new SerializedObject(component);
        foreach (var (property, value) in bindings)
            serialized.FindProperty(property).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
