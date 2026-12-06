using System;
using System.Collections;
using System.IO;
using System.Linq;
using TidePool.Bathhouse;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class SpiralEyeGazeCheck
{
    private const string Marker = "TidePool.SpiralEyeGazeCheck";
    private const string CaptureOption = "-gazeCaptureOutput";
    private const string WatchParameter = "Watching";
    private const int StepInTrigger = 48;
    private const float WalkRadius = 6.15f;
    private const float RadialSidestep = .60f;

    private static IEnumerator exercise;
    private static double deadline;
    private static int lastFrame;

    static SpiralEyeGazeCheck()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    public static void RunBatch()
    {
        try
        {
            Require(Application.isBatchMode, "Run the check in a batch editor.");
            EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath);
            SessionState.SetInt(Marker, 1);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        int result = SessionState.GetInt(Marker, 0);
        if (result == 0) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            exercise = Exercise();
            deadline = EditorApplication.timeSinceStartup + 90;
            lastFrame = -1;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(Marker);
            EditorApplication.Exit(result == 2 ? 0 : 1);
        }
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Timed out in Play Mode.");
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (exercise.MoveNext()) return;
            SessionState.SetInt(Marker, 2);
            Debug.Log("SPIRAL EYE GAZE PASS");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            SessionState.SetInt(Marker, 3);
        }

        EditorApplication.update -= Tick;
        (exercise as IDisposable)?.Dispose();
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Exercise()
    {
        Require(SceneManager.GetActiveScene().path == SpiralBathhouseAuthoring.ScenePath,
            "The saved spiral bathhouse must be active in Play Mode.");
        var trigger = GameObject.Find("Stair Eye Gaze");
        Require(trigger, "The saved scene has no active Stair Eye Gaze trigger.");
        var box = trigger.GetComponent<BoxCollider>();
        var animator = trigger.GetComponent<Animator>();
        Require(box && box.enabled && box.isTrigger && animator && animator.isActiveAndEnabled &&
            animator.runtimeAnimatorController, "The stair trigger needs an enabled 3D trigger and Animator Controller.");
        Require(Array.Exists(animator.parameters, parameter =>
                parameter.name == WatchParameter && parameter.type == AnimatorControllerParameterType.Bool),
            "The Animator must expose the Watching Boolean.");

        var player = GameObject.Find("Player");
        Require(player, "The saved player is missing.");
        var movement = player.GetComponent<PlayerMovement>();
        var body = player.GetComponent<CharacterController>();
        Require(movement && body && body.enabled, "The original player and CharacterController must be active.");
        var chandelier = GameObject.Find("Eye Tear Chandelier");
        Require(chandelier, "The saved chandelier is missing.");
        var globe = chandelier.transform.Find("WallEye pendant 05");
        var neighbour = chandelier.transform.Find("WallEye pendant 04");
        Require(globe && neighbour, "The original chandelier globes must be present.");
        var nearTreads = new[] { 1, 2, 5, 7, 9, 11, 13 };
        var gazes = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<SpiralEyeGaze>()).ToArray();
        var boundEyes = gazes.Select(gaze => new SerializedObject(gaze)
            .FindProperty("globe").objectReferenceValue as Transform).ToArray();
        Require(boundEyes.All(eye => eye) &&
            boundEyes.Select(eye => eye.name).OrderBy(name => name).SequenceEqual(
                nearTreads.Select(number => $"WallEye pendant {number:00}")),
            $"Expected independent gaze for the seven near-stair eyes. Found {gazes.Length} gaze components.");
        var camera = Camera.main;
        Require(camera && camera.GetComponent<CameraFollow>(), "The saved third-person camera is missing.");

        // Keep the original movement and animation components active while giving this check deterministic capsule input.
        Require(movement.TryLockMovement(trigger), "Could not take control of the player's motion during the regression.");
        float fixedStart = Time.fixedTime;
        while (Time.fixedTime < fixedStart + .08f) yield return null;
        Quaternion rest = globe.localRotation;
        Quaternion neighbourRest = neighbour.localRotation;
        CheckIdle(animator, globe, rest, "the original spawn");

        int stepsPerTurn = SpiralBathhouseGeometry.StepsPerTurn;
        foreach (int adjacentStep in new[] { StepInTrigger - stepsPerTurn, StepInTrigger + stepsPerTurn })
        {
            PlaceOnStair(body, adjacentStep);
            fixedStart = Time.fixedTime;
            while (Time.fixedTime < fixedStart + .40f) yield return null;
            CheckStanding(body, adjacentStep, WalkRadius);
            CheckIdle(animator, globe, rest, $"the same horizontal point at stair {adjacentStep}");
        }

        const int approachStep = 44;
        PlaceOnStair(body, approachStep);
        fixedStart = Time.fixedTime;
        while (Time.fixedTime < fixedStart + .25f) yield return null;
        CheckStanding(body, approachStep, WalkRadius);
        CheckIdle(animator, globe, rest, "the approach outside the trigger");

        string captureFolder = GetCaptureFolder();
        const int samplesPerStep = 8;
        const float beforeCaptureStep = 45.25f;
        float firstTurn = -1f;
        Vector3 viewPosition = StairPoint(42.10f, 6.30f) + Vector3.up * 1.52f;
        Vector3 viewTarget = Vector3.Lerp(StairPoint(StepInTrigger, WalkRadius) + Vector3.up * 1.12f,
            globe.position, .68f);
        var viewRotation = Quaternion.LookRotation(viewTarget - viewPosition);
        for (int sample = 1; sample <= (StepInTrigger - approachStep) * samplesPerStep; sample++)
        {
            float step = approachStep + sample / (float)samplesPerStep;
            MoveOnStair(body, step, WalkRadius);
            fixedStart = Time.fixedTime;
            while (Time.fixedTime <= fixedStart) yield return null;
            if (firstTurn < 0f && animator.GetBool(WatchParameter))
                firstTurn = Quaternion.Angle(rest, globe.localRotation);
            if (captureFolder != null && sample == (beforeCaptureStep - approachStep) * samplesPerStep)
            {
                CheckIdle(animator, globe, rest, "the visible approach before the gaze");
                Capture(camera, Path.Combine(captureFolder, "01-before.png"), viewPosition, viewRotation);
            }
        }

        CheckStanding(body, StepInTrigger, WalkRadius);
        Require(animator.GetBool(WatchParameter) && firstTurn >= 0f,
            "Walking the saved CharacterController into the stair trigger must switch on Watching.");
        float turnStarted = Time.time;
        while (Time.time < turnStarted + .55f) yield return null;
        float gazeAngle = Quaternion.Angle(rest, globe.localRotation);
        float aimError = AimError(globe, body);
        Require(gazeAngle > 12f && firstTurn < gazeAngle * .60f,
            $"The globe must turn over time instead of snapping. First {firstTurn:F1}°, held {gazeAngle:F1}°.");
        Require(aimError < 6f, $"The turned globe must face near the player's head. Error {aimError:F1}°.");
        Vector3 viewport = camera.WorldToViewportPoint(globe.position);
        Require(viewport.z > 0f && viewport.x > .02f && viewport.x < .98f && viewport.y > .02f && viewport.y < .98f,
            $"The largest pendant must appear in the unmodified third-person camera at stair {StepInTrigger}. Viewport {viewport}.");
        if (captureFolder != null)
        {
            Capture(camera, Path.Combine(captureFolder, "02-watching.png"), viewPosition, viewRotation);
            Capture(camera, Path.Combine(captureFolder, "03-default-camera.png"),
                camera.transform.position, camera.transform.rotation);
        }

        Quaternion beforeSidestep = globe.localRotation;
        for (int sample = 1; sample <= 6; sample++)
        {
            MoveOnStair(body, StepInTrigger, WalkRadius - sample * RadialSidestep / 6f);
            fixedStart = Time.fixedTime;
            while (Time.fixedTime <= fixedStart) yield return null;
        }
        float followStarted = Time.time;
        while (Time.time < followStarted + .30f) yield return null;
        CheckStanding(body, StepInTrigger, WalkRadius - RadialSidestep);
        float sidestepAngle = Quaternion.Angle(beforeSidestep, globe.localRotation);
        float sidestepAimError = AimError(globe, body);
        Require(animator.GetBool(WatchParameter) && sidestepAngle > 3f && sidestepAimError < 6f,
            $"The globe must follow the player while they sidestep. Turn {sidestepAngle:F1}°, error {sidestepAimError:F1}°.");
        Require(Quaternion.Angle(neighbourRest, neighbour.localRotation) < .5f,
            "The adjacent chandelier globe must keep its original orientation.");

        for (int sample = 1; sample <= 6; sample++)
        {
            MoveOnStair(body, StepInTrigger, WalkRadius - RadialSidestep * (1f - sample / 6f));
            fixedStart = Time.fixedTime;
            while (Time.fixedTime <= fixedStart) yield return null;
        }

        const int watchFromOtherSide = 54;
        for (int sample = 1; sample <= (watchFromOtherSide - StepInTrigger) * samplesPerStep; sample++)
        {
            MoveOnStair(body, StepInTrigger + sample / (float)samplesPerStep, WalkRadius);
            fixedStart = Time.fixedTime;
            while (Time.fixedTime <= fixedStart) yield return null;
        }
        float sideDeadline = Time.time + .65f;
        while (Time.time < sideDeadline) yield return null;
        float sweep = Quaternion.Angle(beforeSidestep, globe.localRotation);
        Require(animator.GetBool(WatchParameter) && sweep > 95f && AimError(globe, body) < 8f,
            $"The eye must follow across its old yaw limit. Sweep {sweep:F1}°, error {AimError(globe, body):F1}°.");
        if (captureFolder != null)
        {
            Vector3 farView = StairPoint(watchFromOtherSide + .35f, WalkRadius + .32f) + Vector3.up * 1.45f;
            Capture(camera, Path.Combine(captureFolder, "04-wide-turn.png"), farView,
                Quaternion.LookRotation(globe.position - farView));
        }

        const int exitStep = 59;
        for (int sample = 1; sample <= (exitStep - watchFromOtherSide) * samplesPerStep; sample++)
        {
            MoveOnStair(body, watchFromOtherSide + sample / (float)samplesPerStep, WalkRadius);
            fixedStart = Time.fixedTime;
            while (Time.fixedTime <= fixedStart) yield return null;
        }

        CheckStanding(body, exitStep, WalkRadius);
        Require(Quaternion.Angle(rest, globe.localRotation) > 5f,
            "Leaving the trigger must preserve a visible gaze or a partial return.");
        float returnDeadline = Time.time + 1.5f;
        while (Time.time < returnDeadline &&
            (animator.GetBool(WatchParameter) || Quaternion.Angle(rest, globe.localRotation) > 1f))
            yield return null;

        CheckIdle(animator, globe, rest, "the exit stairs after the grace and return");
        for (int i = 0; i < gazes.Length; i++)
        {
            if (boundEyes[i] == globe) continue;
            var otherAnimator = gazes[i].GetComponent<Animator>();
            int otherStep = Mathf.RoundToInt((boundEyes[i].position.y - 1.44f) / SpiralBathhouseGeometry.Rise);
            PlaceOnStair(body, otherStep);
            float eyeDeadline = Time.time + .62f;
            while (Time.time < eyeDeadline) yield return null;
            Require(otherAnimator.GetBool(WatchParameter) && AimError(boundEyes[i], body) < 9f,
                $"{boundEyes[i].name} must turn to the head from its nearby tread. Error {AimError(boundEyes[i], body):F1}°.");
        }
        Require(Quaternion.Angle(neighbourRest, neighbour.localRotation) < .5f,
            "The distant chandelier globe must stay at its original rotation through the walk.");
        Debug.Log($"SPIRAL EYE GAZE: first {firstTurn:F1}°, held {gazeAngle:F1}°, " +
            $"head aim error {aimError:F1}°, sidestep turn {sidestepAngle:F1}°, wide sweep {sweep:F1}°, verified {gazes.Length} eyes.");
    }

    private static Vector3 StairPoint(float step, float radius)
    {
        int tread = Mathf.FloorToInt(step);
        float angle = Mathf.Lerp(SpiralBathhouseGeometry.StepAngle(tread),
            SpiralBathhouseGeometry.StepAngle(tread + 1), step - tread);
        return SpiralBathhouseGeometry.Polar(radius, angle, step * SpiralBathhouseGeometry.Rise);
    }

    private static void PlaceOnStair(CharacterController body, int step)
    {
        float footOffset = body.height * .5f - body.center.y;
        Vector3 start = StairPoint(step, WalkRadius);
        Vector3 forward = StairPoint(step + .1f, WalkRadius) - start;
        forward.y = 0f;
        body.enabled = false;
        body.transform.SetPositionAndRotation(start + Vector3.up * (footOffset + .055f),
            Quaternion.LookRotation(forward));
        body.enabled = true;
        Physics.SyncTransforms();
        body.Move(Vector3.down * .12f);
    }

    private static void MoveOnStair(CharacterController body, float step, float radius)
    {
        Vector3 delta = StairPoint(step, radius) - body.transform.position;
        delta.y = -.045f;
        body.Move(delta);
    }

    private static void CheckStanding(CharacterController body, int step, float radius)
    {
        Vector3 position = body.transform.position;
        Vector3 destination = StairPoint(step, radius);
        float footOffset = body.height * .5f - body.center.y;
        float planarError = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(destination.x, destination.z));
        Require(planarError < .15f && Mathf.Abs(position.y - footOffset - destination.y) < .18f,
            $"The saved CharacterController must reach stair {step} at radius {radius:F2} m. Actual {position}.");
    }

    private static float AimError(Transform globe, CharacterController body)
    {
        Bounds capsule = body.bounds;
        Vector3 target = capsule.center + Vector3.up * Mathf.Max(0f, capsule.extents.y - .15f);
        return Vector3.Angle(globe.forward, target - globe.position);
    }

    private static void CheckIdle(Animator animator, Transform globe, Quaternion rest, string sample)
    {
        float error = Quaternion.Angle(rest, globe.localRotation);
        Require(!animator.GetBool(WatchParameter) && error < 1.1f,
            $"The globe must keep its idle orientation at {sample}. Angle difference {error:F1}°.");
    }

    private static string GetCaptureFolder()
    {
        string[] args = Environment.GetCommandLineArgs();
        int option = Array.IndexOf(args, CaptureOption);
        if (option < 0) return null;

        Require(option + 1 < args.Length && !args[option + 1].StartsWith("-", StringComparison.Ordinal),
            "Specify a directory after " + CaptureOption);
        string folder = Path.GetFullPath(args[option + 1]);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void Capture(Camera camera, string path, Vector3 position, Quaternion rotation)
    {
        Vector3 previousPosition = camera.transform.position;
        Quaternion previousRotation = camera.transform.rotation;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1440, 900, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            Debug.Log("SPIRAL EYE GAZE RENDER " + path);
        }
        finally
        {
            camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Spiral eye gaze: " + message);
    }
}
