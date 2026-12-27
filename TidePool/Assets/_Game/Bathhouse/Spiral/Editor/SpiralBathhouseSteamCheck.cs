using System;
using System.Collections;
using System.IO;
using System.Linq;
using TidePool.Bathhouse;
using TidePool.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
        Require(Sprays(atmosphere).Length == 0, "The dry entrance must start with every shower off.");
        float low = RenderSettings.fogDensity;
        string previews = "Logs/Editor/SpiralBathhouse/WalkResponses/Previews";
        Directory.CreateDirectory(previews);
        var camera = Camera.main;
        Require(camera, "Missing the saved Main Camera.");
        Capture(camera, previews, "01-entry", new Vector3(-.7f, 1.62f, -6.15f), new Vector3(.4f, 6.8f, .9f));

        PlaceOnStair(body, 50);
        yield return null;
        yield return null;
        Require(Sprays(atmosphere).Length == 0, "Stepping beside a shower must start a grace period.");
        float showerDelay = Time.time + .5f;
        while (Time.time < showerDelay) yield return null;
        Require(Sprays(atmosphere).Length == 0, "The shower must remain off while the player starts aiming.");
        showerDelay += .5f;
        while (Time.time < showerDelay) yield return null;
        var stream = Sprays(atmosphere).Single();
        RequireShowerNear(stream, body, "middle tread");
        var precedingNozzle = stream.transform.position;
        float showerDeadline = Time.time + .83f;
        while (Time.time < showerDeadline) yield return null;
        RequireShowerNear(stream, body, "held middle tread");
        Require(Splashes(atmosphere, "Tread splash").Single().isEmitting && stream.particleCount > 0,
            "Standing at a fixture must sustain falling water and splashes.");
        Require(!atmosphere.GetComponentInChildren<LineRenderer>() &&
            Splashes(atmosphere, "Runoff droplets").Length >= 2,
            "An open tread sheds multiple droplet streams without a suspended ribbon.");

        PlaceOnStair(body, 52);
        yield return null;
        yield return null;
        float middle = RenderSettings.fogDensity;
        Require(Sprays(atmosphere).Length == 1 && stream.isEmitting,
            "The first shower stays on while the adjacent shower waits for its own grace period.");
        PlaceFeet(body, Vector3.up * .05f);
        showerDeadline = Time.time + 1.0f;
        while (Time.time < showerDeadline) yield return null;
        var adjacent = Sprays(atmosphere).Single(item => item != stream);
        Require(stream.isEmitting && adjacent.isEmitting && Vector3.Distance(precedingNozzle, adjacent.transform.position) > 1f,
            "The newly visited shower starts even after the player leaves, while the first remains open.");
        PlaceOnStair(body, 52);
        RequireShowerNear(adjacent, body, "next shower");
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
        float delayEnd = Time.time + 1.0f;
        while (Time.time < delayEnd) yield return null;
        var highSpray = Sprays(atmosphere).Single(item => item.transform.position.y > precedingNozzle.y + 5.8f);
        RequireShowerNear(highSpray, body, "similar angle on the next turn");
        Require(highSpray.transform.position.y > precedingNozzle.y + 5.8f, "A matching angle on another turn must get its own shower.");
        var droplets = Splashes(atmosphere, "Runoff droplets").First(item => item.isEmitting);
        var splash = Splashes(atmosphere, "Floor splash").First(item => item.isEmitting);
        Vector3 edge = droplets.transform.position;
        Vector3 bottom = splash.transform.position;
        var block = new MaterialPropertyBlock();
        GameObject.Find("Spiral Stair Treads").GetComponent<Renderer>().GetPropertyBlock(block);
        Require(block.GetInt("_RunoffPathCount") >= 2 && droplets.particleCount > 0 && bottom.y < .1f &&
            bottom.y < edge.y - 5f, "Tread wetness, separated droplets and a floor splash are all active.");
        Debug.Log($"PERSISTENT SHOWERS PASS: {Sprays(atmosphere).Length} independent sprays, droplets from {edge:F2} to {bottom:F2}.");
        Capture(camera, previews, "04-runoff", new Vector3(-.4f, 3.1f, -.6f), Vector3.Lerp(edge, bottom, .43f));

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
        Require(stream.isEmitting && adjacent.isEmitting && highSpray.isEmitting,
            "Leaving the fixtures must keep all the opened showers running.");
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

        foreach (var frame in ExerciseChallenge()) yield return frame;
    }

    private static IEnumerable ExerciseChallenge()
    {
        AsyncOperation reload = SceneManager.LoadSceneAsync(SpiralBathhouseAuthoring.ScenePath);
        while (!reload.isDone) yield return null;
        yield return null;
        var health = UnityEngine.Object.FindFirstObjectByType<BathhousePlayerHealth>();
        var steam = UnityEngine.Object.FindFirstObjectByType<SpiralBathhouseSteam>();
        Require(Sprays(steam.gameObject).Length == 0, "Reload clears every previously activated shower and runoff.");
        var reaction = GameObject.Find("Main eye water target").GetComponent<SpiralEyeWaterReaction>();
        var gaze = GameObject.Find("Stair Eye Gaze").GetComponent<SpiralEyeGaze>();
        var eye = GameObject.Find("Eye Tear Chandelier").transform.Find("WallEye pendant 05");
        var body = GameObject.Find("Player").GetComponent<CharacterController>();
        var label = health ? health.GetComponentInChildren<Text>() : null;
        Require(label && label.text.Contains("100 / 100") && !reaction.IsPacified, "The second level starts with a full visible health bar and an active eye.");
        Vector3 entrance = body.transform.position;
        body.GetComponent<PlayerMovement>().enabled = false;

        var stations = new SerializedObject(steam).FindProperty("showers");
        var landings = Enumerable.Range(0, stations.arraySize).Select(index =>
            stations.GetArrayElementAtIndex(index).FindPropertyRelative("landing").vector3Value);
        Vector3 wet = landings.OrderBy(point => Vector3.Distance(point, StairPoint(52))).First() + Vector3.up * .05f;
        Vector3 outward = new Vector3(wet.x, 0f, wet.z).normalized;
        Debug.Log($"BATHHOUSE CHALLENGE SAMPLE: shower landing {wet:F2}, eye {eye.position:F2}.");
        PlaceFeet(body, wet - outward * .9f);
        foreach (var frame in Wait(.9f)) yield return frame;
        Require(gaze.IsWatchingPlayer && !steam.IsPlayerUnderWater && health.CurrentHealth == 100,
            $"A stare alone causes no damage, even while a nearby shower runs. Gaze={gaze.IsWatchingPlayer}, wet={steam.IsPlayerUnderWater}.");

        Vector3 head = wet + Vector3.up * (body.height - .15f);
        var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = Vector3.Lerp(eye.position, head, .55f);
        obstacle.transform.localScale = Vector3.one * .6f;
        PlaceFeet(body, wet);
        foreach (var frame in Wait(1.2f)) yield return frame;
        Require(steam.IsPlayerUnderWater && !gaze.IsWatchingPlayer && health.CurrentHealth == 100,
            $"Being wet while the eye's real line of sight is blocked causes no damage. Gaze={gaze.IsWatchingPlayer}, wet={steam.IsPlayerUnderWater}.");
        obstacle.SetActive(false);
        UnityEngine.Object.Destroy(obstacle);
        foreach (var frame in Wait(.3f)) yield return frame;
        Require(health.CurrentHealth == 100, "A short overlap gives the player time to leave or shoot.");
        foreach (var frame in Wait(.55f)) yield return frame;
        Require(gaze.IsWatchingPlayer && health.CurrentHealth == 90 && label.text.Contains("90 / 100"),
            $"Water and unobstructed gaze together deal one tick and update the health bar. HP={health.CurrentHealth}.");

        var settings = UnityEngine.Object.FindFirstObjectByType<SettingsHost>();
        Require(settings.TryOpen(), "The player can pause while exposed.");
        for (int i = 0; i < 8; i++) yield return null;
        Require(health.CurrentHealth == 90 && !label.gameObject.activeInHierarchy,
            "Settings pauses damage and hides the HUD.");
        settings.Close();
        yield return null;
        PlaceFeet(body, wet - outward * .9f);
        foreach (var frame in Wait(.3f)) yield return frame;
        Require(health.CurrentHealth == 90, "Moving out of the spray clears exposure.");
        PlaceFeet(body, wet);
        foreach (var frame in Wait(.3f)) yield return frame;
        Require(health.CurrentHealth == 90, "Re-entering water starts a new grace period.");

        var tear = (Transform)new SerializedObject(reaction).FindProperty("tear").objectReferenceValue;
        float restHeight = tear.position.y;
        Require(reaction.React() && !reaction.React(), "The first hit permanently pacifies the main eye until reset.");
        int falls = 0;
        bool below = false;
        float cryUntil = Time.time + 2f;
        while (Time.time < cryUntil)
        {
            bool falling = tear.position.y < restHeight - .4f;
            if (falling && !below) falls++;
            below = falling;
            yield return null;
        }
        Vector3 away = Vector3.ProjectOnPlane(eye.position - body.bounds.center, Vector3.up).normalized;
        Require(Vector3.Dot(away, eye.forward) > .9f && falls >= 2 && steam.IsPlayerUnderWater &&
            !gaze.IsWatchingPlayer && health.CurrentHealth == 90,
            "A pacified eye turns its back, repeatedly drops tears, and no longer hurts a wet player.");

        reload = SceneManager.LoadSceneAsync(SpiralBathhouseAuthoring.ScenePath);
        while (!reload.isDone) yield return null;
        yield return null;
        body = GameObject.Find("Player").GetComponent<CharacterController>();
        body.GetComponent<PlayerMovement>().enabled = false;
        health = UnityEngine.Object.FindFirstObjectByType<BathhousePlayerHealth>();
        reaction = GameObject.Find("Main eye water target").GetComponent<SpiralEyeWaterReaction>();
        Require(!reaction.IsPacified && health.CurrentHealth == 100, "Reload restores the main eye and player health.");
        PlaceFeet(body, wet);
        float deathDeadline = Time.time + 18f;
        while (health && Time.time < deathDeadline) yield return null;
        Require(!health, "Continuous overlapping exposure must eventually reload the level.");
        yield return null;
        var respawned = GameObject.Find("Player").GetComponent<CharacterController>();
        health = UnityEngine.Object.FindFirstObjectByType<BathhousePlayerHealth>();
        Require(health.CurrentHealth == 100 && Vector3.Distance(respawned.transform.position, entrance) < .3f,
            "Zero health returns the player to the bathhouse entrance at full health.");
        Debug.Log($"BATHHOUSE CHALLENGE PASS: isolated water and gaze, exposure, pause, turning away, {falls} tears, and entrance respawn.");

        var lowGaze = GameObject.Find("Stair Eye Gaze 01").GetComponent<SpiralEyeGaze>();
        var lowEye = GameObject.Find("WallEye pendant 01 water target").GetComponent<SpiralEyeWaterReaction>();
        steam = UnityEngine.Object.FindFirstObjectByType<SpiralBathhouseSteam>();
        respawned.GetComponent<PlayerMovement>().enabled = false;
        using var lowStations = new SerializedObject(steam);
        Vector3 firstLanding = lowStations.FindProperty("showers").GetArrayElementAtIndex(0)
            .FindPropertyRelative("landing").vector3Value;
        PlaceFeet(respawned, firstLanding + Vector3.up * .05f);
        foreach (var frame in Wait(3f)) yield return frame;
        var fall = Splashes(steam.gameObject, "Floor splash").FirstOrDefault();
        Require(fall, "The lower shower runoff reaches the floor.");
        Vector3 runoffFeet = fall.transform.position;
        PlaceFeet(respawned, runoffFeet);
        foreach (var frame in Wait(1.2f)) yield return frame;
        Vector3 toHead = respawned.bounds.center + Vector3.up * (respawned.bounds.extents.y - .15f) - lowGaze.Globe.position;
        Require(steam.IsPlayerUnderWater && lowGaze.IsWatchingPlayer && health.CurrentHealth < 100,
            $"Floor runoff and a non-main eye should damage the player. Feet={runoffFeet:F2}, eye={lowGaze.Globe.position:F2}, " +
            $"distance={toHead.magnitude:F2}, facing error={Vector3.Angle(lowGaze.Globe.forward, toHead):F1}, " +
            $"wet={steam.IsPlayerUnderWater}, watched={lowGaze.IsWatchingPlayer}, HP={health.CurrentHealth}.");
        int afterHit = health.CurrentHealth;
        Require(lowEye.React(), "A single hit disables the low eye.");
        foreach (var frame in Wait(1.5f)) yield return frame;
        Require(steam.IsPlayerUnderWater && !lowGaze.IsWatchingPlayer && health.CurrentHealth == afterHit,
            "The floor runoff remains wet without damage after the watching eye is pacified.");
        Debug.Log($"BATHHOUSE FLOOR RUNOFF DAMAGE PASS: floor overlap, low eye tracking, HP={afterHit}, pacification.");
    }

    private static IEnumerable Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) yield return null;
    }

    private static Vector3 StairPoint(int step)
    {
        return SpiralBathhouseGeometry.Polar(6.15f, SpiralBathhouseGeometry.StepAngle(step + 1),
            step * SpiralBathhouseGeometry.Rise + .12f);
    }

    private static void PlaceOnStair(CharacterController player, int step)
        => PlaceFeet(player, StairPoint(step));

    private static void PlaceFeet(CharacterController player, Vector3 feet)
    {
        float footOffset = player.height * .5f - player.center.y;
        player.enabled = false;
        player.transform.position = feet + Vector3.up * footOffset;
        player.enabled = true;
        Physics.SyncTransforms();
    }

    private static ParticleSystem[] Sprays(GameObject atmosphere) => Splashes(atmosphere, "Shower spray");

    private static ParticleSystem[] Splashes(GameObject atmosphere, string prefix) => atmosphere
        .GetComponentsInChildren<ParticleSystem>().Where(system => system.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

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
