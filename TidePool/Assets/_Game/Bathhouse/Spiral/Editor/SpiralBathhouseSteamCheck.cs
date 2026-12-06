using System;
using System.Collections;
using System.IO;
using System.Linq;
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
        foreach (Renderer renderer in player.GetComponentsInChildren<Renderer>())
            renderer.forceRenderingOff = true;
        yield return null;
        Require(RenderSettings.fog && RenderSettings.fogMode == FogMode.ExponentialSquared,
            "The scene needs exponential squared fog.");
        Require(atmosphere.GetComponentsInChildren<ParticleSystem>().Length >= 5,
            "The uneven steam and individual showers must be active in Play Mode.");
        Require(!atmosphere.GetComponentInChildren<Collider>(), "Decorative steam must not add collision.");
        var stream = atmosphere.GetComponentsInChildren<ParticleSystem>()
            .SingleOrDefault(system => system.name == "Walking shower stream");
        var splash = atmosphere.GetComponentsInChildren<ParticleSystem>()
            .SingleOrDefault(system => system.name == "Walking shower splash");
        Require(stream && splash && !stream.isEmitting && !splash.isEmitting,
            "The dry entrance must have idle shared shower effects.");
        float low = RenderSettings.fogDensity;
        string previews = "Logs/SpiralBathhouse/WalkResponses/Previews";
        Directory.CreateDirectory(previews);
        var camera = Camera.main;
        Require(camera, "Missing the saved Main Camera.");
        Capture(camera, previews, "01-entry", new Vector3(-.7f, 1.62f, -6.15f), new Vector3(.4f, 6.8f, .9f));

        PlaceOnStair(body, 50);
        yield return null;
        yield return null;
        RequireShowerNear(stream, body, "middle tread");
        var precedingNozzle = stream.transform.position;
        float showerDeadline = Time.time + .83f;
        while (Time.time < showerDeadline) yield return null;
        RequireShowerNear(stream, body, "held middle tread");
        Require(splash.isEmitting && stream.particleCount > 0, "Standing at a fixture must sustain falling water and splashes.");

        PlaceOnStair(body, 52);
        yield return null;
        yield return null;
        float middle = RenderSettings.fogDensity;
        RequireShowerNear(stream, body, "next shower");
        Require(Vector3.Distance(precedingNozzle, stream.transform.position) > 1f, "The adjacent shower must take over.");
        var airborne = new ParticleSystem.Particle[stream.main.maxParticles];
        int count = stream.GetParticles(airborne);
        Require(airborne.Take(count).Any(drop => Vector3.Distance(drop.position, precedingNozzle) < 1.3f),
            "The previous shower's airborne drops must finish falling at the original station.");
        Require(!splash.isEmitting, "The next splash must wait for the new shower's water to arrive.");
        showerDeadline = Time.time + .76f;
        while (Time.time < showerDeadline) yield return null;
        var eye = GameObject.Find("Eye Tear Chandelier").transform.Find("WallEye pendant 05");
        Require(eye, "Missing the main eye in the steam scene.");
        Capture(camera, previews, "02-main-eye", StairPoint(46) + Vector3.up * 1.48f,
            Vector3.Lerp(eye.position, StairPoint(56) + Vector3.up, .27f));
        PlaceOnStair(body, 53);
        yield return null;
        yield return null;
        Require(Mathf.Abs(RenderSettings.fogDensity - middle) < .002f, "Adjacent treads produce a density jump.");

        PlaceOnStair(body, 92);
        yield return null;
        yield return null;
        RequireShowerNear(stream, body, "similar angle on the next turn");
        Require(stream.transform.position.y > precedingNozzle.y + 5.8f, "A matching angle on another turn must get its own shower.");
        Debug.Log($"SHOWER FOLLOW PASS: from {precedingNozzle:F2} to {stream.transform.position:F2} on the next turn.");

        PlaceOnStair(body, 120);
        yield return null;
        yield return null;
        float high = RenderSettings.fogDensity;
        Capture(camera, previews, "03-upper-walk", StairPoint(120) + Vector3.up * 1.49f,
            SpiralBathhouseGeometry.Polar(4.1f, SpiralBathhouseGeometry.StepAngle(126), 20.1f));
        Require(low + .012f < middle && middle + .018f < high && high < .14f,
            $"Expected progressively denser but readable fog, got {low:F4}, {middle:F4}, {high:F4}.");
        PlaceOnStair(body, 136);
        yield return null;
        yield return null;
        Require(!stream.isEmitting, "Walking out of the fixture range must stop emissions.");
        PlaceOnStair(body, 52);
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
        Debug.Log($"Steam density at entry / 52 / 120: {low:F4}, {middle:F4}, {high:F4}.");
    }

    private static Vector3 StairPoint(int step)
    {
        return SpiralBathhouseGeometry.Polar(6.15f, SpiralBathhouseGeometry.StepAngle(step + 1),
            step * SpiralBathhouseGeometry.Rise + .12f);
    }

    private static void PlaceOnStair(CharacterController player, int step)
    {
        float footOffset = player.height * .5f - player.center.y;
        player.enabled = false;
        player.transform.position = StairPoint(step) + Vector3.up * footOffset;
        player.enabled = true;
        Physics.SyncTransforms();
    }

    private static void RequireShowerNear(ParticleSystem stream, CharacterController player, string sample)
    {
        Vector3 nozzle = stream.transform.position;
        Vector3 delta = nozzle - player.bounds.center;
        float horizontal = Vector2.Distance(new Vector2(nozzle.x, nozzle.z),
            new Vector2(player.bounds.center.x, player.bounds.center.z));
        Require(stream.isEmitting && horizontal < 2.5f && Mathf.Abs(delta.y) < 2.1f,
            $"Expected one shower beside the {sample}. Nozzle {nozzle:F2}, player {player.bounds.center:F2}.");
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
