using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class SpiralBathhouseSteamCheck
{
    private const string Marker = "TidePool.SpiralBathhouseSteamCheck";
    private static IEnumerator exercise;
    private static double deadline;
    private static int lastFrame;

    static SpiralBathhouseSteamCheck()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    public static void RunBatch()
    {
        try
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Run the check in a batch editor.");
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
            deadline = EditorApplication.timeSinceStartup + 65;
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
            Require(EditorApplication.timeSinceStartup < deadline, "Steam Play Mode timed out.");
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (exercise.MoveNext()) return;
            Debug.Log("SPIRAL BATHHOUSE STEAM PLAY PASS");
            SessionState.SetInt(Marker, 2);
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
        GameObject atmosphere = GameObject.Find("Spiral Bathhouse Steam");
        Require(atmosphere, "Saved scene has no height-driven spiral bathhouse steam.");
        var player = GameObject.Find("Player");
        Require(player && player.GetComponent<CharacterController>(), "Missing saved bathhouse player.");
        var body = player.GetComponent<CharacterController>();
        player.GetComponent<PlayerMovement>().enabled = false;
        body.enabled = false;
        foreach (Renderer renderer in player.GetComponentsInChildren<Renderer>())
            renderer.forceRenderingOff = true;
        yield return null;
        Require(RenderSettings.fog && RenderSettings.fogMode == FogMode.ExponentialSquared,
            "The scene needs exponential squared fog.");
        Require(atmosphere.GetComponentsInChildren<ParticleSystem>().Length >= 5,
            "The uneven steam and individual showers must be active in Play Mode.");
        Require(!atmosphere.GetComponentInChildren<Collider>(), "Decorative steam must not add collision.");
        float low = RenderSettings.fogDensity;
        string previews = "Logs/SpiralBathhouse/Steam/Previews";
        Directory.CreateDirectory(previews);
        var camera = Camera.main;
        Require(camera, "Missing the saved Main Camera.");
        Capture(camera, previews, "01-entry", new Vector3(-.7f, 1.62f, -6.15f), new Vector3(.4f, 6.8f, .9f));

        player.transform.position = StairPoint(51);
        yield return null;
        yield return null;
        float middle = RenderSettings.fogDensity;
        var eye = GameObject.Find("Eye Tear Chandelier").transform.Find("WallEye pendant 05");
        Require(eye, "Missing the main eye in the steam scene.");
        Capture(camera, previews, "02-main-eye", StairPoint(46) + Vector3.up * 1.48f,
            Vector3.Lerp(eye.position, StairPoint(56) + Vector3.up, .27f));
        player.transform.position = StairPoint(52);
        yield return null;
        yield return null;
        Require(Mathf.Abs(RenderSettings.fogDensity - middle) < .002f, "Adjacent treads produce a density jump.");

        player.transform.position = StairPoint(120);
        yield return null;
        yield return null;
        float high = RenderSettings.fogDensity;
        Capture(camera, previews, "03-upper-walk", StairPoint(120) + Vector3.up * 1.49f,
            SpiralBathhouseGeometry.Polar(4.1f, SpiralBathhouseGeometry.StepAngle(126), 20.1f));
        Require(low + .012f < middle && middle + .018f < high && high < .14f,
            $"Expected progressively denser but readable fog, got {low:F4}, {middle:F4}, {high:F4}.");
        player.transform.position = StairPoint(51);
        yield return null;
        yield return null;
        Require(Mathf.Approximately(RenderSettings.fogDensity, middle), "Descending must return to the same local density.");

        var scene = SceneManager.GetActiveScene();
        var other = SceneManager.CreateScene("Steam scope check");
        SceneManager.SetActiveScene(other);
        RenderSettings.fogDensity = .027f;
        yield return null;
        Require(Mathf.Approximately(RenderSettings.fogDensity, .027f), "Bathhouse modified the other scene's fog.");
        SceneManager.SetActiveScene(scene);
        yield return null;
        atmosphere.SetActive(false);
        Require(Mathf.Approximately(RenderSettings.fogDensity, .014f), "Disabling steam did not restore authored fog.");
        atmosphere.SetActive(true);
        Require(Mathf.Approximately(RenderSettings.fogDensity, middle), "Re-enabling steam did not restore the height response.");
        SceneManager.SetActiveScene(other);
        AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
        while (!unload.isDone) yield return null;
        Require(Mathf.Approximately(RenderSettings.fogDensity, .027f), "Unloading the bathhouse changed the next scene's fog.");
        Debug.Log($"Steam density at entry / 51 / 120: {low:F4}, {middle:F4}, {high:F4}.");
    }

    private static Vector3 StairPoint(int step)
    {
        return SpiralBathhouseGeometry.Polar(6.15f, SpiralBathhouseGeometry.StepAngle(step + 1),
            step * SpiralBathhouseGeometry.Rise + .12f);
    }

    private static void Capture(Camera camera, string directory, string image, Vector3 position, Vector3 focus)
    {
        Vector3 originalPosition = camera.transform.position;
        Quaternion originalRotation = camera.transform.rotation;
        float originalFov = camera.fieldOfView;
        try
        {
            SpiralBathhouseAuthoring.Capture(camera, Path.Combine(directory, image + ".png"), position, focus, 82f);
        }
        finally
        {
            camera.transform.SetPositionAndRotation(originalPosition, originalRotation);
            camera.fieldOfView = originalFov;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
