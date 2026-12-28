using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TidePool.Core;
using TidePool.MainMenu;
using TidePool.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class OfflineMenuCheck
{
    const string Marker = "TidePool.OfflineMenuCheck";
    static IEnumerator flow;
    static double deadline;
    static int lastFrame;

    static OfflineMenuCheck() => EditorApplication.playModeStateChanged += StateChanged;

    public static void RunBatch()
    {
        try
        {
            Require(Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-tidePoolOffline"),
                "Run in a batch editor with -tidePoolOffline.");
            EditorSceneManager.OpenScene(GameScenes.Login);
            SessionState.SetInt(Marker, 1);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    static void StateChanged(PlayModeStateChange state)
    {
        int result = SessionState.GetInt(Marker, 0);
        if (result == 0) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            flow = Exercise();
            lastFrame = -1;
            deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(Marker);
            EditorApplication.Exit(result == 2 ? 0 : 1);
        }
    }

    static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Offline menu regression timed out.");
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (flow.MoveNext()) return;
            SessionState.SetInt(Marker, 2);
            Debug.Log("OFFLINE MENU PASS");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            SessionState.SetInt(Marker, 3);
        }
        EditorApplication.update -= Tick;
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator Exercise()
    {
        while (!Ready()) yield return null;
        yield return null;
        var menu = SceneManager.GetSceneByPath(GameScenes.Login);
        var console = menu.GetRootGameObjects().Single(root => root.name == "Opening steel console");
        var session = Object.FindAnyObjectByType<PoolOpeningSession>();
        Require(console.activeInHierarchy && session && !session.Playing, "Expected console and preloaded pool.");
        CheckMenu(menu);
        var host = Find<SettingsHost>(menu).Single();
        Click(Control(menu, "Settings"));
        yield return null;
        Require(host.IsOpen && !session.Playing, "Menu settings must open before play.");
        Click(Control(menu, "Resume"));
        yield return null;
        Require(!host.IsOpen, "Settings did not close.");
        Vector3 openingPosition = session.View.transform.position;
        Click(Control(menu, "Play"));
        bool sawClearFrame = false;
        while (!session.Playing)
        {
            bool moving = (session.View.transform.position - openingPosition).sqrMagnitude > 1e-6f;
            if (console && !console.activeInHierarchy && !moving) sawClearFrame = true;
            if (moving) Require(!console || !console.activeInHierarchy, "The console was visible during camera travel.");
            yield return null;
        }
        Require(sawClearFrame, "The console must disappear while the camera is still in its opening pose.");
        yield return null;
        var pool = SceneManager.GetActiveScene();
        Require(pool.path == GameScenes.Pool && !menu.isLoaded && session.gameObject.scene == pool &&
            !session.Water.IsPresentingOpening && !session.Water.player.GetComponent<PlayerMovement>().IsMovementLocked &&
            session.View.GetComponent<CameraFollow>().enabled, "Play must hand control to the real pool.");
        Click(Control(pool, "Settings"));
        yield return null;
        var back = Control(pool, "Return to Login");
        Require(back.GetComponentsInChildren<Text>().Any(label => label.text == "Back to menu"),
            "Offline settings must show Back to menu.");
        Click(back);
        yield return null;
        Click(Control(pool, "Dialog Confirm"));
        while (!Ready()) yield return null;
        yield return null;
        Require(!session && Time.timeScale > 0f, "Return must unload the previous pool and resume time.");
        menu = SceneManager.GetSceneByPath(GameScenes.Login);
        CheckMenu(menu);
        var replay = Object.FindAnyObjectByType<PoolOpeningSession>();
        Require(replay && !replay.Playing, "Returning must prepare a fresh opening.");
        Click(Control(menu, "Play"));
        while (!replay.Playing) yield return null;
        Require(!menu.isLoaded && !replay.Water.letter.PickedUp &&
            replay.Water.CurrentPhase == PoolWaterCycle.Phase.Pool &&
            !replay.Water.player.GetComponent<PlayerMovement>().IsMovementLocked,
            "Starting again must restore the pool, letter and movement.");
    }

    static bool Ready() => Object.FindAnyObjectByType<MainMenuIntro>() is { IsReady: true };

    static IEnumerable<T> Find<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>())
            .Where(item => item.gameObject.activeInHierarchy);

    static void CheckMenu(Scene menu)
    {
        Require(!Find<InputField>(menu).Any(), "Offline menu must hide account input fields.");
        Require(Find<Button>(menu).Count() == 3, "Expected only Play, Settings and Exit.");
        foreach (string name in new[] { "Play", "Settings", "Exit" }) Pointer(Control(menu, name));
    }

    static Button Control(Scene scene, string name)
    {
        var button = Find<Button>(scene).SingleOrDefault(item => item.name == name);
        Require(button && button.isActiveAndEnabled && button.IsInteractable(), "Missing or disabled button: " + name);
        return button;
    }

    static PointerEventData Pointer(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
            "Button is not reachable by pointer: " + button.name);
        return pointer;
    }

    static void Click(Button button) =>
        ExecuteEvents.Execute(button.gameObject, Pointer(button), ExecuteEvents.pointerClickHandler);

    static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }
}
