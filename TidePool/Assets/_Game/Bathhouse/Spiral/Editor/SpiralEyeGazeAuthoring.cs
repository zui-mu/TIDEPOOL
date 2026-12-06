using System;
using System.IO;
using System.Linq;
using TidePool.Bathhouse;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SpiralEyeGazeAuthoring
{
    private const string TriggerName = "Stair Eye Gaze";
    private const string Watching = "Watching";
    private const string ControllerPath = "Assets/_Game/Bathhouse/Spiral/Generated/Spiral Eye Gaze.controller";

    public static void ApplyBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Apply spiral eye gaze in a batch editor.");

        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath, OpenSceneMode.Single);
        Install(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save " + scene.path);
        Debug.Log("SPIRAL EYE GAZE SAVED " + scene.path);
    }

    internal static void Install(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var chandelier = roots.Single(root => root.name == "Eye Tear Chandelier").transform;
        var globe = chandelier.Find("WallEye pendant 05");
        var player = roots.Single(root => root.GetComponent<PlayerMovement>()).GetComponent<CharacterController>();
        if (!globe || !player)
            throw new InvalidOperationException("The spiral eye gaze requires pendant 05 and the player's CharacterController.");

        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        var walkSurface = geometry.Find("Spiral Stair Walk Surface");
        var volume = StairVolume(walkSurface);

        var root = roots.SingleOrDefault(item => item.name == TriggerName);
        if (root && !root.GetComponent<SpiralEyeGaze>())
            throw new InvalidOperationException("A different scene object is already named " + TriggerName + ".");

        var controller = GetController();
        if (!root)
        {
            root = new GameObject(TriggerName);
            if (root.scene != scene)
                SceneManager.MoveGameObjectToScene(root, scene);
        }

        root.transform.SetPositionAndRotation(volume.position, volume.rotation);
        root.transform.localScale = Vector3.one;
        var trigger = GetOrAdd<BoxCollider>(root);
        trigger.center = Vector3.zero;
        trigger.size = volume.size;
        trigger.isTrigger = true;
        trigger.enabled = true;

        var body = GetOrAdd<Rigidbody>(root);
        body.useGravity = false;
        body.isKinematic = true;
        body.detectCollisions = true;

        var animator = GetOrAdd<Animator>(root);
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.updateMode = AnimatorUpdateMode.Normal;
        animator.applyRootMotion = false;

        var gaze = GetOrAdd<SpiralEyeGaze>(root);
        gaze.Configure(globe, player);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static (Vector3 position, Quaternion rotation, Vector3 size) StairVolume(Transform walkSurface)
    {
        var collider = walkSurface ? walkSurface.GetComponent<MeshCollider>() : null;
        if (!collider || !collider.sharedMesh)
            throw new InvalidOperationException("Missing the spiral stair walk surface mesh.");

        // The geometry is zero-based. Treads 47–49 span boundaries 46–49.
        const int firstBoundary = 46;
        const int lastBoundary = 49;
        const float tolerance = .001f;
        const float lowPadding = .05f;
        const float highPadding = 1.75f;
        const float startY = firstBoundary * SpiralBathhouseGeometry.Rise;
        const float endY = lastBoundary * SpiralBathhouseGeometry.Rise;
        float heading = (SpiralBathhouseGeometry.StepAngle(firstBoundary) +
            SpiralBathhouseGeometry.StepAngle(lastBoundary)) * .5f;
        var tangent = SpiralBathhouseGeometry.Polar(1f, heading + Mathf.PI * .5f, 0f);
        var rotation = Quaternion.LookRotation(walkSurface.TransformDirection(tangent), walkSurface.up);
        var inverseRotation = Quaternion.Inverse(rotation);
        var origin = walkSurface.position;

        // A rectangular box must cover the narrowest inner edge and the wider outer arc.
        var corners = collider.sharedMesh.vertices
            .Where(vertex => vertex.y >= startY - tolerance && vertex.y <= endY + tolerance)
            .Select(vertex => inverseRotation * (walkSurface.TransformPoint(vertex) - origin))
            .ToArray();
        if (corners.Length == 0)
            throw new InvalidOperationException("The walk surface is missing the vertices for treads 47–49.");

        var bounds = new Bounds(corners[0], Vector3.zero);
        foreach (var corner in corners)
            bounds.Encapsulate(corner);
        bounds.SetMinMax(bounds.min - Vector3.up * lowPadding, bounds.max + Vector3.up * highPadding);

        return (origin + rotation * bounds.center, rotation, bounds.size);
    }

    private static AnimatorController GetController()
    {
        var existing = AssetDatabase.LoadMainAssetAtPath(ControllerPath);
        if (existing is AnimatorController reusable &&
            reusable.parameters.Length == 1 &&
            reusable.parameters[0].name == Watching &&
            reusable.parameters[0].type == AnimatorControllerParameterType.Bool &&
            reusable.animationClips.Length == 2 &&
            reusable.animationClips.All(IsEmbeddedGazeClip))
        {
            return reusable;
        }

        if (existing || File.Exists(ControllerPath))
            throw new InvalidOperationException("An unexpected asset already exists at " + ControllerPath + ".");

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter(Watching, AnimatorControllerParameterType.Bool);
        var states = controller.layers[0].stateMachine;
        var rest = states.AddState("Rest", new Vector3(250f, 65f, 0f));
        var watch = states.AddState("Watch", new Vector3(500f, 65f, 0f));
        rest.motion = AddClip(controller, rest.name, 0f);
        watch.motion = AddClip(controller, watch.name, 1f);
        rest.writeDefaultValues = false;
        watch.writeDefaultValues = false;

        states.defaultState = rest;
        AddTransition(rest, watch, AnimatorConditionMode.If, .35f);
        AddTransition(watch, rest, AnimatorConditionMode.IfNot, .6f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
        return controller;
    }

    private static bool IsEmbeddedGazeClip(AnimationClip clip)
    {
        var bindings = AnimationUtility.GetCurveBindings(clip);
        return AssetDatabase.GetAssetPath(clip) == ControllerPath &&
            bindings.Length == 1 && bindings[0].path == string.Empty &&
            bindings[0].type == typeof(SpiralEyeGaze) && bindings[0].propertyName == "gazeWeight" &&
            AnimationUtility.GetObjectReferenceCurveBindings(clip).Length == 0;
    }

    private static AnimationClip AddClip(AnimatorController controller, string name, float weight)
    {
        var clip = new AnimationClip { name = name };
        var binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(SpiralEyeGaze), "gazeWeight");
        AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f, weight));
        AssetDatabase.AddObjectToAsset(clip, controller);
        return clip;
    }

    private static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode condition, float seconds)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = seconds;
        transition.interruptionSource = TransitionInterruptionSource.Destination;
        transition.orderedInterruption = false;
        transition.AddCondition(condition, 0f, Watching);
    }

    private static T GetOrAdd<T>(GameObject root) where T : Component
    {
        return root.TryGetComponent<T>(out var component) ? component : root.AddComponent<T>();
    }
}
