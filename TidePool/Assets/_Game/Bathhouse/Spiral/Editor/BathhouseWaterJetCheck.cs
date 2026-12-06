using System;
using System.Collections;
using System.IO;
using System.Linq;
using TidePool.Bathhouse;
using TidePool.Settings;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class BathhouseWaterJetCheck
{
    private const string Marker = "TidePool.BathhouseWaterJetCheck";
    private const string Output = "Logs/BathhouseWaterJet/Recording";
    private static IEnumerator sequence;
    private static double deadline;
    private static int lastFrame;
    private static Camera camera;
    private static RenderTexture target;
    private static Texture2D image;
    private static int captureFrame;
    private static bool recording;
    private static KeyboardState? keyboardInput;
    private static MouseState? mouseInput;

    static BathhouseWaterJetCheck() => EditorApplication.playModeStateChanged += PlayModeChanged;

    public static void RunBatch()
    {
        try
        {
            Require(Application.isBatchMode, "Use the batch editor for the scripted Play check.");
            var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath);
            var player = scene.GetRootGameObjects().Single(root => root.GetComponent<PlayerMovement>());
            Require(player.GetComponent<BathhouseAimController>(), "Missing BathhouseAimController on the saved player.");
            var capsule = player.GetComponent<CharacterController>();
            Vector3 start = StairPoint(49.8f);
            start.y += capsule.height * .5f - capsule.center.y + .04f;
            player.transform.position = start;
            Vector3 direction = Vector3.ProjectOnPlane(StairPoint(51.5f) - start, Vector3.up).normalized;
            Camera.main.transform.SetPositionAndRotation(start - direction * 3f, Quaternion.LookRotation(direction));
            SessionState.SetInt(Marker, 1);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    public static void BuildWindowsBatch()
    {
        Require(Application.isBatchMode, "Use the batch editor to build the Windows verification player.");
        const string directory = "Logs/BathhouseWaterJet/Windows";
        Directory.CreateDirectory(directory);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = directory + "/TidePool.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        Require(report.summary.result == BuildResult.Succeeded, $"Windows build {report.summary.result}.");
        Debug.Log($"BATHHOUSE WATER JET WINDOWS BUILD {report.summary.totalSize} bytes: {report.summary.outputPath}");
    }

    private static void PlayModeChanged(PlayModeStateChange change)
    {
        int result = SessionState.GetInt(Marker, 0);
        if (result == 0) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            sequence = Exercise();
            deadline = EditorApplication.timeSinceStartup + 100;
            lastFrame = -1;
            EditorApplication.update += Tick;
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(Marker);
            EditorApplication.Exit(result == 2 ? 0 : 1);
        }
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "The water jet Play check timed out.");
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (recording) Capture();
            if (sequence.MoveNext()) return;
            Debug.Log("BATHHOUSE WATER JET PLAY PASS");
            SessionState.SetInt(Marker, 2);
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            SessionState.SetInt(Marker, 3);
        }
        EditorApplication.update -= Tick;
        (sequence as IDisposable)?.Dispose();
        EndRecording();
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Exercise()
    {
        var settings = InputSystem.settings;
        var previousBackground = settings.backgroundBehavior;
        var previousEditor = settings.editorInputBehaviorInPlayMode;
        var previousUpdateMode = settings.updateMode;
        var previousKeyboard = Keyboard.current;
        var previousMouse = Mouse.current;
        var keyboard = InputSystem.AddDevice<Keyboard>("BathhouseWaterJetCheckKeyboard");
        var mouse = InputSystem.AddDevice<Mouse>("BathhouseWaterJetCheckMouse");
        float previousCapture = Time.captureDeltaTime;
        var playerLoop = PlayerLoop.GetCurrentPlayerLoop();
        bool sawKeyboard = false;
        void PumpInput()
        {
            InputSystem.Update();
            if (keyboardInput is { } keys) InputState.Change(keyboard, keys, InputUpdateType.Manual);
            if (mouseInput is { } pointer) InputState.Change(mouse, pointer, InputUpdateType.Manual);
            sawKeyboard |= keyboard.f8Key.isPressed;
            keyboardInput = null;
            mouseInput = null;
        }
        try
        {
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            InstallInputPump(PumpInput);
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            Time.captureDeltaTime = 1f / 30f;
            var player = Object.FindAnyObjectByType<PlayerMovement>();
            var aim = player.GetComponent<BathhouseAimController>();
            var jet = player.GetComponent<BathhouseWaterJet>();
            var settingsHost = SettingsHost.FindInScene<SettingsHost>(player.gameObject.scene);
            Require(settingsHost, "The real bathhouse scene owns the shared settings panel.");
            var reaction = Object.FindAnyObjectByType<SpiralEyeWaterReaction>();
            using var serialized = new SerializedObject(reaction);
            var tear = (Transform)serialized.FindProperty("tear").objectReferenceValue;
            float hangingY = tear.position.y;
            camera = Camera.main;
            float originalFov = camera.fieldOfView;
            var originalCursor = Cursor.lockState;
            bool originalCursorVisibility = Cursor.visible;
            double inputDeadline = EditorApplication.timeSinceStartup + 5;
            while (!sawKeyboard && EditorApplication.timeSinceStartup < inputDeadline)
            {
                Press(Key.F8);
                yield return null;
            }
            Require(sawKeyboard, "The Play loop must process the synthetic keyboard before gameplay updates.");
            Press();
            for (int i = 0; i < 8; i++) yield return null;
            Require(player.IsGrounded, "The player starts on the existing stair collision.");
            Require(UsesEffectsMixer(jet) && UsesEffectsMixer(reaction),
                "The recorded water and impact sources both use the shared Effects mixer group.");

            Vector3 approachHeading = camera.transform.forward;
            Press(Key.Q);
            yield return null;
            Press();
            for (int i = 0; i < 14; i++) yield return null;
            Require(aim.IsReady && Vector3.Angle(camera.transform.forward, approachHeading) < 12f,
                "A planted player outside stair 52 can aim along the current view.");
            using var aimBinding = new SerializedObject(aim);
            var reticle = (GameObject)aimBinding.FindProperty("reticle").objectReferenceValue;
            var exitNotice = reticle.GetComponentsInChildren<Text>(true).SingleOrDefault(label => label.text == "Esc to exit aim");
            Require(exitNotice && exitNotice.isActiveAndEnabled && !exitNotice.raycastTarget &&
                exitNotice.rectTransform.anchorMin.y == 0f, "Aim shows small, non-interactive Escape guidance below the reticle.");
            using var jetBinding = new SerializedObject(jet);
            var waterLine = (LineRenderer)jetBinding.FindProperty("stream").objectReferenceValue;
            Material water = waterLine.sharedMaterial;
            Require(water.renderQueue == (int)UnityEngine.Rendering.RenderQueue.Transparent && water.HasProperty("_WaterColor"),
                "The short water stream uses the transparent rendering pass.");
            Color tint = water.GetColor("_WaterColor");
            Require(tint.a > .25f && tint.a < .85f && tint.r > .85f && tint.g > .85f && tint.b > .85f &&
                Mathf.Abs(tint.r - tint.b) < .12f, "The water stream is sufficiently visible and nearly white.");
            Press(Key.Escape);
            yield return null;
            Press();
            yield return null;
            Require(!exitNotice.gameObject.activeInHierarchy, "The Escape hint hides when aiming ends.");
            if (Environment.GetCommandLineArgs().Contains("-bathhouse-record")) BeginRecording();
            Vector3 approach = player.transform.position;
            Press(Key.W);
            for (int i = 0; i < 40 && HorizontalDistance(player.transform.position, StairPoint(51.5f)) > .16f; i++)
                yield return null;
            Press();
            for (int i = 0; i < 12; i++) yield return null;
            Require(HorizontalDistance(approach, player.transform.position) > .6f,
                $"W approaches stair 52: start={approach:F3}, end={player.transform.position:F3}.");
            Vector3 planted = player.transform.position;
            uint launch = player.JumpLaunchSequence;
            Press(Key.Q);
            yield return null;
            Press();
            for (int i = 0; i < 14; i++) yield return null;
            Require(aim.IsAiming && aim.IsReady,
                $"A grounded player settles into aim: position={player.transform.position:F3}, grounded={player.IsGrounded}.");
            Require(Mathf.Abs(camera.fieldOfView - 43) < .5f && !player.IsMovementLocked, "The shoulder camera zooms without a carry lock.");
            var follow = camera.GetComponent<CameraFollow>();
            Require(!Physics.OverlapSphere(camera.transform.position, follow.CollisionRadius * .9f)
                .Any(follow.IsCameraObstacle), "The shoulder camera has clearance from the wall.");

            Press(Key.W, Key.A, Key.LeftShift, Key.Space);
            for (int i = 0; i < 7; i++) yield return null;
            Press();
            Require(HorizontalDistance(planted, player.transform.position) < .025f && launch == player.JumpLaunchSequence,
                "Movement, sprint and jump input are suppressed while collision stays active.");

            for (int click = 0; click < 4; click++)
            {
                Click(true);
                yield return null;
                Click(false);
                yield return null;
            }
            float lowestTear = hangingY;
            bool capturedStream = false;
            for (int i = 0; i < 42; i++)
            {
                lowestTear = Mathf.Min(lowestTear, tear.position.y);
                if (!capturedStream && waterLine.enabled &&
                    Vector3.Distance(waterLine.GetPosition(0), waterLine.GetPosition(1)) > .6f)
                {
                    string directory = "Logs/SpiralBathhouse/EntryLetter";
                    Directory.CreateDirectory(directory);
                    Canvas.ForceUpdateCanvases();
                    var viewPosition = camera.transform.position;
                    SpiralBathhouseAuthoring.Capture(camera, Path.Combine(directory, "aim-water.png"),
                        viewPosition, viewPosition + camera.transform.forward, camera.fieldOfView);
                    capturedStream = true;
                }
                yield return null;
            }
            Require(jet.ShotsFired == 1 && jet.TargetHits == 1,
                $"Rapid clicks create one main-eye hit. Shots={jet.ShotsFired}, hits={jet.TargetHits}, impact={jet.LastImpact?.name}.");
            Require(hangingY - lowestTear > .6f, "The intended tear drops independently of the globe.");
            Require(capturedStream, "An actual frame contains the aimed water stream.");
            Press(Key.Escape);
            yield return null;
            Press();
            for (int i = 0; i < 9; i++) yield return null;
            Require(!aim.IsAiming && !settingsHost.IsOpen, "The first Esc must close aim and leave settings closed.");
            Require(Mathf.Abs(camera.fieldOfView - originalFov) < .1f &&
                HorizontalDistance(planted, player.transform.position) < .025f, "Esc exits in place and restores the roam lens.");
            Press(Key.Escape);
            yield return null;
            Require(settingsHost.IsOpen && Time.timeScale == 0f, "A second Esc opens and pauses the shared settings panel.");
            Press();
            yield return null;
            Press(Key.Escape);
            yield return null;
            Require(!settingsHost.IsOpen && Time.timeScale > 0f, "Esc closes settings and resumes normal movement.");
            Press();
            yield return null;
            Press(Key.W);
            for (int i = 0; i < 14; i++) yield return null;
            Press();
            Require(HorizontalDistance(planted, player.transform.position) > .35f, "The player continues upstairs.");
            EndRecording();
            Debug.Log("BATHHOUSE WATER JET: walk, aim, movement suppression, one animated hit, Esc and roam verified.");

            var capsule = player.GetComponent<CharacterController>();
            capsule.enabled = false;
            player.transform.position = planted;
            capsule.enabled = true;
            player.ResetMotion();
            for (int i = 0; i < 14; i++) yield return null;
            Press(Key.Q);
            yield return null;
            Press();
            for (int i = 0; i < 14; i++) yield return null;
            Require(aim.IsReady, "Q re-enters aim after walking.");
            Vector3 beforeTurn = camera.transform.forward;
            Click(false, new Vector2(14, 8));
            yield return null;
            Require(Vector3.Angle(beforeTurn, camera.transform.forward) > .5f, "Mouse motion changes the shoulder view.");
            Click(false, new Vector2(-14, -8));
            yield return null;
            Require(Vector3.Angle(beforeTurn, camera.transform.forward) < .2f, "Opposite mouse motion restores the sight line.");

            CheckRayPaths(player, jet, reaction);
            int afterRayChecks = jet.ShotsFired;
            var ui = BlockCenterWithUi();
            yield return null;
            Click(true);
            yield return null;
            Require(aim.IsReady && jet.ShotsFired == afterRayChecks, "An input-blocking overlay consumes the click.");
            Click(false);
            Object.Destroy(ui);
            yield return null;

            Click(true);
            yield return null;
            Require(aim.IsAiming && !aim.IsReady && jet.ShotsFired == afterRayChecks, "A new shot waits for its emission frame.");
            Press(Key.Q);
            for (int i = 0; i < 15; i++) yield return null;
            Require(!aim.IsAiming && !player.IsMovementInputSuppressed && jet.ShotsFired == afterRayChecks,
                "Q cancels a pre-emission shot without carrying the click forward.");
            Click(false);
            Press();
            for (int i = 0; i < 7; i++) yield return null;
            Click(true);
            Press(Key.Q);
            yield return null;
            Press();
            for (int i = 0; i < 14; i++) yield return null;
            Require(aim.IsReady && jet.ShotsFired == afterRayChecks, "Held click does not fire when a fresh aim settles.");
            Click(false);
            yield return null;
            Require(settingsHost.TryOpen() && !aim.IsAiming && !player.IsMovementInputSuppressed &&
                Time.timeScale == 0 && Cursor.visible, "Opening settings while aimed releases the aim before taking the cursor.");
            Click(true);
            Press(Key.Q);
            yield return null;
            Require(!aim.IsAiming && jet.ShotsFired == afterRayChecks, "An open settings panel blocks Q and left click.");
            Press();
            Click(false);
            yield return null;
            Press(Key.Escape, Key.Q);
            Click(true);
            yield return null;
            Require(!settingsHost.IsOpen && !aim.IsAiming && Time.timeScale > 0 && jet.ShotsFired == afterRayChecks,
                $"Closing settings restores roaming and consumes aim and fire input. " +
                $"Settings={settingsHost.IsOpen}, aim={aim.IsAiming}, timeScale={Time.timeScale}, shots={jet.ShotsFired}/{afterRayChecks}.");
            Require(Cursor.lockState == originalCursor && Cursor.visible == originalCursorVisibility,
                $"Closing settings restores the roam cursor. Lock={Cursor.lockState}/{originalCursor}, " +
                $"visible={Cursor.visible}/{originalCursorVisibility}.");
            Press();
            Click(false);
            for (int i = 0; i < 10; i++) yield return null;
            Press(Key.Q);
            yield return null;
            Press();
            for (int i = 0; i < 12; i++) yield return null;
            Require(aim.IsReady, "The player can re-enter aim after resuming gameplay.");
            foreach (var dependency in new Behaviour[] { jet, follow, player })
            {
                dependency.enabled = false;
                if (dependency == jet)
                {
                    jet.Fire(camera.ViewportPointToRay(new Vector3(.5f, .5f)));
                    yield return null;
                }
                dependency.enabled = true;
                yield return null;
                Require(!aim.IsAiming && !player.IsMovementInputSuppressed && jet.ShotsFired == afterRayChecks,
                    $"Disabling {dependency.GetType().Name} releases aim and cannot add a shot.");
                for (int i = 0; i < 10; i++) yield return null;
                Press(Key.Q);
                yield return null;
                Press();
                for (int i = 0; i < 12; i++) yield return null;
                Require(aim.IsReady, $"Aim can restart after {dependency.GetType().Name} is restored.");
            }
            Require(aim.IsReady, "The scene is reloaded with aim still active.");
            Click(true);
            yield return null;
            Time.captureDeltaTime = .33f;
            yield return null;
            Time.captureDeltaTime = 1f / 30f;
            using (var configuration = new SerializedObject(aim))
            {
                var clip = (AnimationClip)configuration.FindProperty("shooting").objectReferenceValue;
                float emissionTime = configuration.FindProperty("emissionFrame").intValue / (clip.frameRate * clip.length);
                var animator = player.GetComponent<GirlPlayerAnimation>().animator;
                Require(jet.ShotsFired == afterRayChecks + 1 &&
                    Mathf.Abs(animator.GetFloat(BathhouseAimController.ClipTimeParameter) - emissionTime) < .001f,
                    "A slow frame still uses the authored emission pose exactly once.");
            }
            Debug.Log("BATHHOUSE WATER JET: mouse adjustment, wall, stair, empty ray, hand occlusion, UI, pause and early cancellation verified.");

            SceneManager.LoadScene(Path.GetFileNameWithoutExtension(SpiralBathhouseAuthoring.ScenePath));
            for (int i = 0; i < 10; i++) yield return null;
            var reloaded = Object.FindAnyObjectByType<PlayerMovement>();
            Require(reloaded && reloaded != player && !reloaded.GetComponent<BathhouseAimController>().IsAiming,
                "Reloaded scene starts with a new, idle aim controller.");
            Require(Cursor.lockState == originalCursor, "Reload does not retain the aim cursor lock.");
            Click(false);
            var wholeStair = CheckShootingAlongStair(reloaded);
            while (wholeStair.MoveNext()) yield return wholeStair.Current;
        }
        finally
        {
            PlayerLoop.SetPlayerLoop(playerLoop);
            keyboardInput = null;
            mouseInput = null;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            settings.backgroundBehavior = previousBackground;
            settings.editorInputBehaviorInPlayMode = previousEditor;
            settings.updateMode = previousUpdateMode;
            Time.captureDeltaTime = previousCapture;
            Time.timeScale = 1;
        }
    }

    private static IEnumerator CheckShootingAlongStair(PlayerMovement player)
    {
        var body = player.GetComponent<CharacterController>();
        var aim = player.GetComponent<BathhouseAimController>();
        var jet = player.GetComponent<BathhouseWaterJet>();
        float top = SpiralBathhouseGeometry.TopY;
        foreach (Vector3 boundary in new[] { new Vector3(0f, 0f, -5.8f),
            SpiralBathhouseGeometry.Polar(6.15f, SpiralBathhouseGeometry.StepAngle(SpiralBathhouseGeometry.StepCount) + .22f, top) })
        {
            PlaceFeet(body, boundary);
            for (int i = 0; i < 13; i++) yield return null;
            Press(Key.Q);
            yield return null;
            Require(player.IsGrounded && !aim.IsAiming, $"A grounded player off the ramp cannot aim at {boundary:F2}.");
            Press();
            yield return null;
        }

        foreach (float tread in new[] { 1.5f, 26.5f, 85.5f, 137.5f })
        {
            PlaceFeet(body, StairPoint(tread));
            for (int i = 0; i < 13; i++) yield return null;
            Press(Key.Q);
            yield return null;
            Press();
            for (int i = 0; i < 14; i++) yield return null;
            Require(player.IsGrounded && aim.IsReady, $"The player can get ready to fire at tread {tread}.");
            int before = jet.ShotsFired;
            Click(true);
            yield return null;
            Click(false);
            for (int i = 0; i < 30; i++) yield return null;
            Require(jet.ShotsFired == before + 1, $"Left click emits once at tread {tread}.");
            Press(Key.Q);
            yield return null;
            Require(!aim.IsAiming, $"Aim releases at tread {tread}.");
            Press();
            yield return null;
        }
        Debug.Log("BATHHOUSE TREAD SHOOTING PASS: low, middle and upper steps, dry floor and top platform boundaries.");
    }

    private static void PlaceFeet(CharacterController body, Vector3 ground)
    {
        float footOffset = body.height * .5f - body.center.y;
        body.enabled = false;
        body.transform.position = ground + Vector3.up * (footOffset + .04f);
        body.enabled = true;
        Physics.SyncTransforms();
        body.Move(Vector3.down * .10f);
    }

    private static bool UsesEffectsMixer(Component component)
    {
        using var binding = new SerializedObject(component);
        var source = binding.FindProperty("source").objectReferenceValue as AudioSource;
        return source && source.outputAudioMixerGroup && source.outputAudioMixerGroup.name == "Effects";
    }

    private static void CheckRayPaths(PlayerMovement player, BathhouseWaterJet jet, SpiralEyeWaterReaction reaction)
    {
        Transform hand = player.GetComponent<GirlPlayerAnimation>().animator.GetBoneTransform(HumanBodyBones.RightHand);
        Ray sight = camera.ViewportPointToRay(new Vector3(.5f, .5f));
        Require(reaction.HitCollider.Raycast(sight, out var picked, 12f), "The camera sees the target past the shoulder.");
        var obstacle = new GameObject("Hand ray regression blocker").AddComponent<BoxCollider>();
        obstacle.transform.position = Vector3.Lerp(hand.position, picked.point, .4f);
        obstacle.size = Vector3.one * .14f;
        Physics.SyncTransforms();
        Require(!obstacle.Raycast(sight, out _, 12f), "The blocker leaves the player's center ray clear.");
        jet.Fire(sight);
        Require(jet.LastImpact == obstacle && jet.TargetHits == 1, "An obstacle in front of the hand intercepts a picked eye.");
        obstacle.transform.position = hand.position;
        Physics.SyncTransforms();
        jet.Fire(sight);
        Require(jet.LastImpact == obstacle && jet.TargetHits == 1, "A wall enclosing the palm blocks water at the origin.");
        Object.DestroyImmediate(obstacle.gameObject);

        Vector3 outward = Vector3.ProjectOnPlane(player.transform.position, Vector3.up).normalized;
        jet.Fire(new Ray(camera.transform.position, outward));
        Require(jet.LastImpact && jet.LastImpact.name == "Shaft Wall", $"The saved shaft wall clips the stream. Impact={jet.LastImpact?.name}.");
        Vector3 downFrom = player.transform.position - outward * .1f + Vector3.up;
        jet.Fire(new Ray(downFrom, Vector3.down));
        Require(jet.LastImpact && jet.LastImpact.name == "Spiral Stair Walk Surface",
            $"The saved stair collision clips the water. Impact={jet.LastImpact?.name}.");
        Vector3 clear = new Vector3(0f, camera.transform.position.y + 7f, 0f);
        jet.Fire(new Ray(camera.transform.position, (clear - camera.transform.position).normalized));
        Require(!jet.LastImpact && jet.TargetHits == 1, $"An empty sight line does not react. Impact={jet.LastImpact?.name}.");
        Object.DestroyImmediate(reaction.HitCollider);
        jet.Fire(new Ray(camera.transform.position, (clear - camera.transform.position).normalized));
        Require(!jet.LastImpact && jet.TargetHits == 1, "An empty sight line stays a miss after the target collider is destroyed.");
    }

    private static GameObject BlockCenterWithUi()
    {
        var root = new GameObject("Water jet UI regression overlay", typeof(Canvas), typeof(GraphicRaycaster));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        if (!EventSystem.current) new GameObject("Water jet UI regression events", typeof(EventSystem)).transform.SetParent(root.transform);
        var area = new GameObject("Consumes center click", typeof(RectTransform), typeof(Image));
        area.transform.SetParent(root.transform, false);
        var rect = (RectTransform)area.transform;
        rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.anchorMax = Vector2.one;
        Canvas.ForceUpdateCanvases();
        return root;
    }

    private static void InstallInputPump(PlayerLoopSystem.UpdateFunction run)
    {
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        var group = loop.subSystemList.Single(system => system.type == typeof(UnityEngine.PlayerLoop.Update));
        var index = Array.FindIndex(group.subSystemList, system => system.type == typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate));
        var children = group.subSystemList.ToList();
        children.Insert(index, new PlayerLoopSystem { type = typeof(BathhouseWaterJetCheck), updateDelegate = run });
        group.subSystemList = children.ToArray();
        loop.subSystemList[Array.FindIndex(loop.subSystemList, system => system.type == group.type)] = group;
        PlayerLoop.SetPlayerLoop(loop);
    }

    internal static Vector3 StairPoint(float stair)
    {
        const float radius = 6.15f;
        float angle = SpiralBathhouseGeometry.StepAngle(0) + stair * Mathf.PI * 2 / SpiralBathhouseGeometry.StepsPerTurn;
        return SpiralBathhouseGeometry.Polar(radius, angle, stair * SpiralBathhouseGeometry.Rise);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;
    private static void Press(params Key[] keys) => keyboardInput = new KeyboardState(keys);
    private static void Click(bool down, Vector2 delta = default) =>
        mouseInput = new MouseState { buttons = down ? (ushort)1 : (ushort)0, delta = delta };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void BeginRecording()
    {
        Directory.CreateDirectory(Output);
        target = new RenderTexture(960, 540, 24);
        image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        recording = true;
        captureFrame = 0;
    }

    private static void Capture()
    {
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes($"{Output}/{captureFrame++:0000}.jpg", image.EncodeToJPG(90));
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
        }
    }

    private static void EndRecording()
    {
        if (!recording) return;
        recording = false;
        target.Release();
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(image);
        Debug.Log($"BATHHOUSE WATER JET CAPTURE {captureFrame} frames at 30 fps.");
    }
}
