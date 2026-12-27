using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

public static class BathhouseShootingPreview
{
    private const string Source = "Assets/_Game/Characters/GirlV06/Editor/MixamoSources/Shooting.fbx";
    private const string Output = "Logs/Editor/BathhouseWaterJet/Animation";
    private const string ClipPath = "Assets/_Game/Bathhouse/Spiral/Generated/Bathhouse Shooting.anim";

    internal static AnimationClip LoadClip() => AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);

    public static void RunBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use a batch editor for the source import and pose capture.");
        string original = Path.GetFullPath("../sources/mixamo/Shooting.fbx");
        if (!File.Exists(Source))
            File.Copy(original, Source);
        if (!File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(Source)))
            throw new InvalidOperationException("The Unity import copy differs from the original Shooting.fbx.");

        AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(Source);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importCameras = importer.importLights = false;
        importer.importAnimation = true;
        var take = importer.defaultClipAnimations.Single(c => c.takeName == "mixamo.com" && c.lastFrame > c.firstFrame);
        take.name = "Bathhouse Shooting";
        take.loopTime = false;
        take.lockRootRotation = take.lockRootPositionXZ = take.lockRootHeightY = true;
        take.keepOriginalOrientation = true;
        importer.clipAnimations = new[] { take };
        importer.SaveAndReimport();
        var sourceClip = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<AnimationClip>()
            .Single(clip => clip.name == take.name && clip.isHumanMotion);
        if (Mathf.Abs(sourceClip.length - 1.17f) > .06f)
            throw new InvalidOperationException($"Unexpected Shooting duration: {sourceClip.length:F3}s.");

        var clipAsset = LoadClip();
        if (clipAsset)
            EditorUtility.CopySerialized(sourceClip, clipAsset);
        else
            AssetDatabase.CreateAsset(Object.Instantiate(sourceClip), ClipPath);
        AssetDatabase.SaveAssets();
        Capture(sourceClip);
    }

    private static void Capture(AnimationClip clip)
    {
        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath);
        var girl = scene.GetRootGameObjects().Select(root => root.GetComponent<GirlPlayerAnimation>()).Single(a => a);
        var controller = girl.GetComponent<CharacterController>();
        float angle = SpiralBathhouseGeometry.StepAngle(51) + .08f;
        float height = SpiralBathhouseGeometry.Rise * 52f + controller.height * .5f - controller.center.y + .025f;
        girl.transform.position = SpiralBathhouseGeometry.Polar(6.05f, angle, height);
        var eye = scene.GetRootGameObjects().Single(root => root.name == "Eye Tear Chandelier").transform.Find("WallEye pendant 05");
        var direction = Vector3.ProjectOnPlane(eye.position - girl.transform.position, Vector3.up).normalized;
        girl.visualRoot.rotation = Quaternion.LookRotation(direction);
        girl.animator.applyRootMotion = false;

        Directory.CreateDirectory(Output);
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(720, 480, 24);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        var graph = PlayableGraph.Create("Shooting preview");
        try
        {
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "GirlV06", girl.animator);
            var playback = AnimationClipPlayable.Create(graph, clip);
            playback.SetApplyFootIK(false);
            playback.SetSpeed(0);
            output.SetSourcePlayable(playback);
            graph.Play();
            camera.targetTexture = target;
            camera.aspect = (float)target.width / target.height;
            Vector3 right = girl.visualRoot.right;
            Vector3 body = girl.transform.position;
            Vector3 footLevel = body + Vector3.up * (controller.center.y - .5f * controller.height);
            Vector3 focus = footLevel + Vector3.up * .95f;
            var leftFoot = girl.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rightFoot = girl.animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var hand = girl.animator.GetBoneTransform(HumanBodyBones.RightHand);
            using var samples = new StreamWriter(Output + "/pose-samples.txt");
            int count = Mathf.RoundToInt(clip.length * clip.frameRate);
            samples.WriteLine($"take=mixamo.com duration={clip.length:F3} fps={clip.frameRate:F3} frames={count}");
            for (int frame = 0; frame <= count; frame++)
            {
                playback.SetTime(Math.Min(clip.length - .0001f, frame / clip.frameRate));
                graph.Evaluate(0);
                samples.WriteLine($"{frame:00} left={girl.visualRoot.InverseTransformPoint(leftFoot.position):F3} " +
                    $"right={girl.visualRoot.InverseTransformPoint(rightFoot.position):F3} hand={girl.visualRoot.InverseTransformPoint(hand.position):F3}");
                if (frame % 3 != 0 && frame != count) continue;
                Save(camera, target, image, $"{frame:00}-front", focus + direction * 2.4f, focus, 48);
                Save(camera, target, image, $"{frame:00}-side", focus - right * 1.9f + direction * .75f, focus, 54);
                Save(camera, target, image, $"{frame:00}-shoulder",
                    footLevel + Vector3.up * 1.40f - direction * .76f + right * .68f, eye.position, 43);
            }
            Debug.Log($"BATHHOUSE SHOOTING PREVIEW {count} frames, {clip.length:F3}s, {Output}");
        }
        finally
        {
            graph.Destroy();
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
        }
    }

    private static void Save(Camera camera, RenderTexture target, Texture2D image, string name,
        Vector3 position, Vector3 focus, float fov)
    {
        camera.fieldOfView = fov;
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        camera.Render();
        RenderTexture.active = target;
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        image.Apply();
        File.WriteAllBytes($"{Output}/{name}.png", image.EncodeToPNG());
    }
}
