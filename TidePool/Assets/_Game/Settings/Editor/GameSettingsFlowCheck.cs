using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TidePool.MainMenu;
using TidePool.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class GameSettingsFlowCheck
{
    private const string State = "TidePool.GameSettingsFlowCheck";
    private const string HostName = "TidePool.Settings.SettingsHost";
    private const string Menu = "Assets/_Game/Scenes/MainMenu.unity";
    private const string Pool = "Assets/_Game/Scenes/PoolHall_ArmLab_01.unity";
    private const string Bathhouse = "Assets/_Game/Scenes/Bathhouse_Spiral_03.unity";

    private static IEnumerator sequence;
    private static int lastFrame;
    private static double deadline;

    static GameSettingsFlowCheck() => EditorApplication.playModeStateChanged += OnPlayMode;

    public static void RunBatch()
    {
        try
        {
            Require(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode,
                "Start the check in a separate batch editor.");
            Require(SceneUtility.GetBuildIndexByScenePath(Menu) == 0 &&
                SceneUtility.GetBuildIndexByScenePath(Pool) == 1 &&
                SceneUtility.GetBuildIndexByScenePath(Bathhouse) == 2, "The three build scenes are in their expected order.");
            EditorSceneManager.OpenScene(Menu);
            SessionState.SetInt(State, 1);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void OnPlayMode(PlayModeStateChange mode)
    {
        int state = SessionState.GetInt(State, 0);
        if (state == 0) return;

        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            sequence = Exercise();
            lastFrame = -1;
            deadline = EditorApplication.timeSinceStartup + 180;
            EditorApplication.update += Tick;
        }
        else if (mode == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Tick;
            (sequence as IDisposable)?.Dispose();
            sequence = null;
        }
        else if (mode == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(State);
            EditorApplication.Exit(state == 2 ? 0 : 1);
        }
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Timed out checking settings in the current scene: " + SceneManager.GetActiveScene().path);
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (sequence.MoveNext()) return;

            SessionState.SetInt(State, 2);
            Debug.Log("Game settings flow passed");
        }
        catch (Exception error)
        {
            Debug.LogException(error is TargetInvocationException invocation && invocation.InnerException != null
                ? invocation.InnerException : error);
        }

        EditorApplication.update -= Tick;
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Exercise()
    {
        var input = InputSystem.settings;
        var background = input.backgroundBehavior;
        var editorInput = input.editorInputBehaviorInPlayMode;
        var previousKeyboard = Keyboard.current;
        var previousMouse = Mouse.current;
        float originalScale = Time.timeScale;
        float originalCaptureDelta = Time.captureDeltaTime;
        bool originalAudioPause = AudioListener.pause;
        Keyboard keyboard = null;
        Mouse mouse = null;
        try
        {
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("SettingsRegressionKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("SettingsRegressionMouse");
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            Time.captureDeltaTime = 1f / 60f;

            // This lookup gives an actionable failure even before the settings runtime is implemented.
            Host(SceneManager.GetSceneByPath(Menu));
            foreach (object frame in ExerciseLogin()) yield return frame;
            var runtime = GameSettingsRuntime.Instance;
            AudioSource soundtrack = SessionMusic(runtime);
            var optionalTrack = Resources.Load<AudioClip>(GameSettingsRuntime.LocalMusicResource);
            Require(soundtrack && soundtrack.clip && soundtrack.loop && soundtrack.isPlaying && soundtrack.ignoreListenerPause &&
                soundtrack.outputAudioMixerGroup.name == "Music" && (!optionalTrack || soundtrack.clip == optionalTrack),
                "The login scene starts the looping session track on the Music bus.");
            foreach (object frame in ExerciseOpeningHandoff()) yield return frame;

            foreach (string path in new[] { Pool, Bathhouse })
            {
                var load = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
                Require(load != null, "The direct level load was queued.");
                while (!load.isDone) yield return null;
                yield return null;
                Scene gameplay = SceneManager.GetActiveScene();
                Require(gameplay.path == path && !SceneManager.GetSceneByPath(Menu).isLoaded,
                    "A direct level load does not depend on a login scene.");
                Require(GameSettingsRuntime.Instance == runtime && SessionMusic(runtime) == soundtrack && soundtrack.isPlaying,
                    "Gameplay uses the same playing soundtrack source started at login.");
                var host = Host(gameplay);
                LevelInput();
                foreach (object frame in ExerciseGameplayGear(host)) yield return frame;
                var cycle = FindIn<PoolWaterCycle>(gameplay);
                if (path == Pool)
                {
                    Require(cycle && cycle.player && cycle.letter, "The deep pool provides its water and letter references.");
                    foreach (object frame in ReadAndCloseLetter(cycle, host, keyboard)) yield return frame;
                }
                else
                {
                    foreach (object frame in ReadBathhouseLetter(gameplay, host, keyboard)) yield return frame;
                }

                foreach (object frame in ExercisePause(gameplay, host, cycle, keyboard, mouse)) yield return frame;

                Require(Invoke<bool>(host, "TryOpen"), "The panel can reopen before returning to login.");
                Button returnButton = ModalButton(host, "Return to Login");
                returnButton.onClick.Invoke();
                ModalButton(host, "Dialog Cancel").onClick.Invoke();
                yield return null;
                Require(IsOpen(host) && Time.timeScale == 0f &&
                    SceneManager.GetActiveScene().path == path,
                    "Cancelling the return keeps settings open and leaves the current level paused.");
                Require(soundtrack.isPlaying, "The Music source keeps playing while gameplay is paused.");
                int menuLoads = 0;
                void CountMenu(Scene loaded, LoadSceneMode _) { if (loaded.path == Menu) menuLoads++; }
                SceneManager.sceneLoaded += CountMenu;
                try
                {
                    returnButton.onClick.Invoke();
                    ModalButton(host, "Dialog Confirm").onClick.Invoke();
                    Invoke(host, "ReturnToLogin");
                    foreach (object frame in ExerciseLogin()) yield return frame;
                    Require(menuLoads == 1 && !host && SceneManager.sceneCount == 2,
                        "A repeated return request loads exactly one new menu plus its additive pool.");
                    Require(SessionMusic(GameSettingsRuntime.Instance) == soundtrack && soundtrack.isPlaying,
                        "Returning to login preserves the original soundtrack source.");
                }
                finally
                {
                    SceneManager.sceneLoaded -= CountMenu;
                }

                Debug.Log("Game settings flow checked " + path);
            }
            Debug.Log($"SESSION MUSIC PASS: {soundtrack.clip.name}, looping Music source survives both levels and return to login.");
        }
        finally
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            Time.captureDeltaTime = originalCaptureDelta;
            Time.timeScale = originalScale;
            AudioListener.pause = originalAudioPause;
            input.editorInputBehaviorInPlayMode = editorInput;
            input.backgroundBehavior = background;
        }
    }

    private static AudioSource SessionMusic(GameSettingsRuntime runtime) =>
        runtime.transform.Find("Session soundtrack").GetComponent<AudioSource>();

    private static IEnumerable ExerciseLogin()
    {
        Scene menu;
        MainMenuIntro intro;
        while (!(menu = SceneManager.GetSceneByPath(Menu)).isLoaded || !(intro = FindIn<MainMenuIntro>(menu)) || !intro.IsReady)
            yield return null;

        Scene pool = SceneManager.GetSceneByPath(Pool);
        var session = FindIn<PoolOpeningSession>(pool);
        Require(pool.isLoaded && session && !session.Playing && session.Water.IsPresentingOpening,
            "The menu owns the real pool before login.");
        LevelInput();
        Require(!Invoke<bool>(Host(pool), "TryOpen"), "The additive pool cannot take over the login input.");

        var username = menu.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<InputField>())
            .SingleOrDefault(field => field.name == "Username");
        Require(username && username.IsInteractable(), "The login form is available without connecting to MySQL.");
        const string typedName = "settings-regression";
        username.SetTextWithoutNotify(typedName);
        EventSystem events = EventSystem.current;
        events.SetSelectedGameObject(username.gameObject);

        float normalScale = Time.timeScale;
        bool audioWasPaused = AudioListener.pause;
        var host = Host(menu);
        Require(Invoke<bool>(host, "TryOpen") && IsOpen(host), "Login settings can open.");
        yield return null;
        Require(Time.timeScale == normalScale && normalScale > 0 && AudioListener.pause == audioWasPaused &&
            session.Water.IsPresentingOpening, "Login settings leave the opening presentation running.");
        Require(events.currentSelectedGameObject != username.gameObject, "The modal owns keyboard focus.");
        Invoke(host, "Close");
        yield return null;
        Require(!IsOpen(host) && username.text == typedName && events.currentSelectedGameObject == username.gameObject,
            "Closing settings restores the in-progress login form and focus.");
        username.SetTextWithoutNotify(string.Empty);
        LevelInput();
    }

    private static IEnumerable ExerciseOpeningHandoff()
    {
        Scene menu = SceneManager.GetSceneByPath(Menu);
        Scene pool = SceneManager.GetSceneByPath(Pool);
        var intro = FindIn<MainMenuIntro>(menu);
        var session = FindIn<PoolOpeningSession>(pool);
        var poolHost = Host(pool);
        var begin = typeof(MainMenuIntro).GetMethod("TryBegin", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(begin != null && (bool)begin.Invoke(intro, null),
            "The real menu-to-pool opening can start independently of account storage.");

        while (!session.Playing)
        {
            Require(!Invoke<bool>(poolHost, "TryOpen"), "Settings wait for the opening handoff.");
            yield return null;
        }

        yield return null;
        Require(!SceneManager.GetSceneByPath(Menu).isLoaded, "The opening unloaded its menu scene.");
        LevelInput();
        Require(Invoke<bool>(poolHost, "TryOpen") && Time.timeScale == 0f,
            "Settings take over the same pool after the player gains control.");
        Invoke(poolHost, "Close");
        yield return null;
        Debug.Log("Game settings checked the real opening handoff");
    }

    private static IEnumerable ReadAndCloseLetter(PoolWaterCycle cycle, Component host, Keyboard keyboard)
    {
        Require(cycle.TryInteract(), "The drain switch starts the water sequence.");
        cycle.Advance(cycle.drainSeconds);
        var controller = cycle.player.GetComponent<CharacterController>();
        controller.enabled = false;
        controller.transform.position = cycle.letter.transform.position + Vector3.up * .8f;
        controller.enabled = true;
        Physics.SyncTransforms();
        Require(cycle.letter.TryPickUp() && cycle.letter.IsReading && cycle.CurrentPhase == PoolWaterCycle.Phase.Filling,
            "The letter starts filling and is open for reading.");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Require(!cycle.letter.IsReading && !IsOpen(host), "The first Escape closes only the letter.");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Require(IsOpen(host), "The next Escape opens settings.");
        Invoke(host, "Close");
        yield return null;
    }

    private static IEnumerable ExerciseGameplayGear(Component host)
    {
        var entryCanvas = host.transform.Find("Settings Entry");
        var entry = entryCanvas.Find("Settings").GetComponent<Button>();
        var gear = entry.transform.Find("Gear").GetComponent<Image>();
        Require(gear && gear.isActiveAndEnabled && gear.sprite && gear.sprite.name == "BathhouseSettingsGear" &&
            !gear.raycastTarget, "The upper-right gameplay button displays the illustrated gear without blocking input.");
        Canvas.ForceUpdateCanvases();
        Require(gear.canvasRenderer.GetColor().a > 0f && !gear.canvasRenderer.cull && gear.rectTransform.rect.width > 0f,
            "The gameplay settings gear has visible canvas geometry.");

        var center = RectTransformUtility.WorldToScreenPoint(null, gear.rectTransform.TransformPoint(gear.rectTransform.rect.center));
        var pointer = new PointerEventData(EventSystem.current) { position = center, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Require(hits.Count > 0 && hits[0].gameObject == entry.gameObject, "The gear center hits the settings button.");
        ExecuteEvents.Execute(entry.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Require(IsOpen(host) && Time.timeScale == 0f, "Clicking the gear opens settings and pauses the bathhouse.");
        Invoke(host, "Close");
        yield return null;
        Debug.Log($"GAMEPLAY SETTINGS GEAR PASS: {host.gameObject.scene.name}, sprite, canvas and click-through.");
    }

    private static IEnumerable ReadBathhouseLetter(Scene scene, Component host, Keyboard keyboard)
    {
        var letter = scene.GetRootGameObjects().Single(root => root.name == "Bathhouse Entrance Letter")
            .GetComponent<PoolLetterPickup>();
        Require(letter && !letter.cycle && letter.envelopeVisual && letter.envelopeVisual.activeInHierarchy &&
            letter.letterText == "Please let me cry." && letter.IsRevealed,
            "The bathhouse has a visible, independent entrance letter with the approved line.");
        using var reader = new SerializedObject(letter);
        Require(reader.FindProperty("shortItalicNote").boolValue &&
            new Vector2(letter.transform.position.x, letter.transform.position.z).magnitude < .10f &&
            letter.transform.position.y < .08f,
            "The short letter uses the first pool's layout and sits at the center of the dry floor.");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Require(!letter.PickedUp, "The entrance letter cannot be picked up from across the floor.");

        var movement = FindIn<PlayerMovement>(scene);
        var body = movement.GetComponent<CharacterController>();
        var follow = Camera.main.GetComponent<CameraFollow>();
        Vector3 spawn = body.transform.position;
        body.enabled = false;
        body.transform.position = letter.transform.position + new Vector3(0f, body.height * .5f - body.center.y + .02f, -.8f);
        body.enabled = true;
        Physics.SyncTransforms();
        float timeBefore = Time.timeScale;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Require(letter.IsReading && letter.PickedUp && !letter.envelopeVisual.activeSelf &&
            !movement.enabled && !follow.enabled && Time.timeScale == timeBefore && !Invoke<bool>(host, "TryOpen"),
            "Picking up the bathhouse letter opens its page, owns movement and view, and keeps the scene running.");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Require(!letter.IsReading && !IsOpen(host) && movement.enabled && follow.enabled,
            "The first Escape closes the bathhouse letter and restores movement and camera.");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Require(IsOpen(host), "The next Escape opens bathhouse settings.");
        Invoke(host, "Close");
        yield return null;
        body.enabled = false;
        body.transform.position = spawn;
        body.enabled = true;
        Physics.SyncTransforms();
        Debug.Log("BATHHOUSE ENTRANCE LETTER PASS: independent pickup, approved text, and Escape priority.");
    }

    private static IEnumerable ExercisePause(Scene gameplay, Component host, PoolWaterCycle cycle, Keyboard keyboard, Mouse mouse)
    {
        float normalScale = Time.timeScale;
        bool audioWasPaused = AudioListener.pause;
        bool cursorWasVisible = Cursor.visible;
        CursorLockMode cursorLock = Cursor.lockState;
        var camera = Camera.main;
        var movement = FindIn<PlayerMovement>(gameplay);
        Require(camera && movement, "The level has a playable character and camera.");
        Require(Invoke<bool>(host, "TryOpen") && IsOpen(host) && Time.timeScale == 0f &&
            BlockingInput(host) && Cursor.visible, "The level panel pauses time and owns the cursor.");
        yield return null;

        Vector3 position = movement.transform.position;
        Pose cameraPose = new Pose(camera.transform.position, camera.transform.rotation);
        float waterHeight = cycle ? cycle.WaterHeight : 0f;
        float phaseTime = cycle ? cycle.Elapsed : 0f;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.E, Key.R, Key.L));
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(180f, 90f), scroll = new Vector2(0f, 120f) }
            .WithButton(MouseButton.Right).WithButton(MouseButton.Left));
        for (int frame = 0; frame < 5; frame++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return null;

        Require(Vector3.Distance(movement.transform.position, position) < .001f &&
            Vector3.Distance(camera.transform.position, cameraPose.position) < .001f &&
            Quaternion.Angle(camera.transform.rotation, cameraPose.rotation) < .01f,
            "Movement, camera rotation and camera zoom cannot leak through the settings overlay.");
        if (cycle)
            Require(cycle.CurrentPhase == PoolWaterCycle.Phase.Filling &&
                Mathf.Approximately(cycle.WaterHeight, waterHeight) && Mathf.Approximately(cycle.Elapsed, phaseTime),
                "Water level, clock and phase remain unchanged despite gameplay keys.");
        LevelInput();

        Invoke(host, "Close");
        Require(!IsOpen(host) && BlockingInput(host) && Time.timeScale == normalScale &&
            AudioListener.pause == audioWasPaused && Cursor.visible == cursorWasVisible && Cursor.lockState == cursorLock,
            "Resuming restores the pause snapshot and still consumes input from the closing frame.");
        yield return null;
        Require(!BlockingInput(host), "The next frame releases gameplay input.");
        for (int frame = 0; frame < 5; frame++) yield return null;
        if (cycle) Require(cycle.Elapsed > phaseTime, "Water resumes from the paused phase.");
    }

    private static T FindIn<T>(Scene scene) where T : Component => scene.isLoaded
        ? scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).FirstOrDefault(item => item)
        : null;

    private static Button ModalButton(Component host, string name) =>
        host.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

    private static Component Host(Scene scene)
    {
        var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
            .SingleOrDefault(item => item && item.GetType().FullName == HostName);
        Require(host, "The shared SettingsHost must be installed exactly once in " + scene.path);
        return host;
    }

    private static void LevelInput()
    {
        int systems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude)
            .Count(system => system.isActiveAndEnabled);
        Require(systems == 1 && EventSystem.current && EventSystem.current.isActiveAndEnabled,
            "Only the current UI input system is active.");
    }

    private static bool IsOpen(Component host) => Flag(host, "IsOpen", BindingFlags.Instance);
    private static bool BlockingInput(Component host) => Flag(host, "BlocksGameplayInput", BindingFlags.Static);

    private static bool Flag(Component host, string name, BindingFlags kind)
    {
        var member = host.GetType().GetProperty(name, BindingFlags.Public | kind);
        Require(member != null, "The host exposes " + name);
        return (bool)member.GetValue(kind == BindingFlags.Static ? null : host);
    }

    private static T Invoke<T>(Component host, string method) => (T)Invoke(host, method);

    private static object Invoke(Component host, string method)
    {
        var member = host.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        Require(member != null, "The host exposes " + method);
        return member.Invoke(host, null);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Game settings flow failed: " + message);
    }
}
