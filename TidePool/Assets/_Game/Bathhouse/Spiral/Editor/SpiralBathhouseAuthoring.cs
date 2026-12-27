using System;
using System.IO;
using System.Linq;
using AbstractOcclusion.WebGpuWater;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class SpiralBathhouseAuthoring
{
    public const string ScenePath = "Assets/_Game/Scenes/Bathhouse_Spiral_03.unity";
    private const string Bathhouse = "Assets/_Game/Bathhouse";
    private const string AssetsFolder = Bathhouse + "/Spiral";
    private const string Generated = AssetsFolder + "/Generated";
    private const int FirstClearGroundShower = 11;

    public static void BuildBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Run spiral bathhouse authoring in a batch editor.");

        var source = EditorSceneManager.OpenScene(GirlPlayerIntegration.ScenePath, OpenSceneMode.Single);
        var player = source.GetRootGameObjects().Single(root => root.GetComponent<PlayerMovement>());
        var view = source.GetRootGameObjects().Single(root => root.GetComponent<CameraFollow>());
        RemovePoolBindings(player, view);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        SceneManager.MoveGameObjectToScene(player, scene);
        SceneManager.MoveGameObjectToScene(view, scene);
        EditorSceneManager.CloseScene(source, true);

        float radius = SpiralBathhouseGeometry.Radius;
        var controller = player.GetComponent<CharacterController>();
        float standingHeight = controller.height * .5f - controller.center.y;
        player.transform.SetPositionAndRotation(new Vector3(0f, standingHeight + .025f, -radius + .7f), Quaternion.identity);
        SetCamera(player.transform, view);

        EnsureFolder(Bathhouse, "Spiral");
        EnsureFolder(AssetsFolder, "Generated");
        string generated = Generated;
        Material wall = Tile(generated, "Shaft Glaze", "#B98599", "#8C687E", .21f, .48f);
        Material floor = Tile(generated, "Floor Mosaic", "#966F86", "#665367", .145f, .76f);
        Material step = Tile(generated, "Stair Ceramic", "#CE9CB1", "#926E85", .22f, .47f);
        var geometry = new GameObject("Spiral Bathhouse Geometry").transform;
        SpiralBathhouseGeometry.Build(geometry, wall, floor, step, generated);
        AddEntry(geometry, floor, wall);
        InstallFixtures(geometry, AddShowers(), wall, step);
        BathhouseWaterJetAuthoring.Apply(scene);
        SpiralBathhouseLetterAuthoring.Install(scene);
        GameSettingsAuthoring.Install(scene);
        SpiralBathhouseSteamAuthoring.Apply(scene);
        BathhouseChallengeAuthoring.Apply(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("SPIRAL BATHHOUSE SAVED " + ScenePath);
    }

    public static void ApplyFixturesBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Apply spiral bathhouse fixtures in a batch editor.");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        var showers = roots.Single(root => root.name == "Showers Along the Spiral").transform;
        var wall = geometry.Find("Shaft Wall").GetComponent<MeshRenderer>().sharedMaterial;
        var stair = geometry.Find("Spiral Stair Treads").GetComponent<MeshRenderer>().sharedMaterial;

        Destroy(geometry.Find("Open Sky Roof Landing"));
        Destroy(geometry.Find("Roof Tile Rim"));
        foreach (var root in roots)
        {
            if (root.name == "Open-air lighting" || root.name == "Clouds beyond the oculus" ||
                root.name == "Eye Tear Chandelier" || root.name == "Indoor ambient light" ||
                root.name == "Bathhouse soft bloom")
                Destroy(root.transform);
        }
        Destroy(geometry.Find("Closed tiled ceiling"));
        Destroy(geometry.Find("Ceiling wall collar"));
        Destroy(geometry.Find("Indoor stair landing"));

        InstallFixtures(geometry, showers, wall, stair);
        BathhouseWaterJetAuthoring.Apply(scene);
        SpiralBathhouseLetterAuthoring.Install(scene);
        GameSettingsAuthoring.Install(scene);
        SpiralBathhouseSteamAuthoring.Apply(scene);
        BathhouseChallengeAuthoring.Apply(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("SPIRAL BATHHOUSE FIXTURES SAVED " + ScenePath);
    }

    public static void ApplyWalkResponsesBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Install the spiral bathhouse walk responses in a batch editor.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        SpiralEyeGazeAuthoring.Install(scene);
        SpiralBathhouseSteamAuthoring.Apply(scene);
        BathhouseChallengeAuthoring.Apply(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("SPIRAL BATHHOUSE WALK RESPONSES SAVED");
    }

    public static void ApplyTreadShootingBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Install tread shooting and pipe connections in a batch editor.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var showers = scene.GetRootGameObjects().Single(root => root.name == "Showers Along the Spiral").transform;
        FitDryShowers(showers);
        BathhouseWaterJetAuthoring.Apply(scene);
        BathhouseChallengeAuthoring.Apply(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();
        string output = "Logs/Editor/SpiralBathhouse/TreadShooting";
        Directory.CreateDirectory(output);
        var station = showers.Cast<Transform>().Where(band => band.name.StartsWith("Ascent turn ", StringComparison.Ordinal))
            .SelectMany(band => band.Cast<Transform>())
            .OrderBy(item => Mathf.Abs(item.position.y - 50 * SpiralBathhouseGeometry.Rise)).First();
        Vector3 view = station.position + station.forward * 2.65f + station.right * .62f + Vector3.up * 1.56f;
        Capture(Camera.main, output + "/pipe-joins.png", view, station.position + Vector3.up * 1.47f, 69f);
        Debug.Log("SPIRAL BATHHOUSE TREAD SHOOTING SAVED");
    }

    public static void ApplyEntryLetterAndAimPresentationBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Install the entrance letter and aim presentation in a batch editor.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var letter = SpiralBathhouseLetterAuthoring.Install(scene);
        BathhouseWaterJetAuthoring.ApplyPresentation(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();
        string output = "Logs/Editor/SpiralBathhouse/EntryLetter";
        Directory.CreateDirectory(output);
        Vector3 center = letter.transform.position;
        Capture(Camera.main, output + "/entrance-letter.png",
            center + new Vector3(.59f, .64f, -1.13f), center, 53f);
        Debug.Log("SPIRAL BATHHOUSE ENTRANCE LETTER AND AIM PRESENTATION SAVED");
    }

    public static void ApplyDryShowersBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Apply spiral bathhouse showers in a batch editor.");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var showers = roots.Single(root => root.name == "Showers Along the Spiral").transform;
        FitDryShowers(showers);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();

        var camera = Camera.main;
        camera.enabled = false;
        string output = "Logs/Editor/SpiralBathhouse/DryShowers";
        Directory.CreateDirectory(output);
        Capture(camera, output + "/first-turn.png", new Vector3(.10f, 1.60f, -5.45f),
            new Vector3(3.0f, 1.28f, -.20f), 80f);

        float angle = SpiralBathhouseGeometry.StepAngle(46);
        Vector3 stairs = SpiralBathhouseGeometry.Polar(6f, angle, 46f * SpiralBathhouseGeometry.Rise + 1.6f);
        Vector3 nextEye = SpiralBathhouseGeometry.Polar(3.85f, SpiralBathhouseGeometry.StepAngle(52), 9.52f);
        Capture(camera, output + "/stairs.png", stairs,
            Vector3.Lerp(nextEye, new Vector3(0f, 4.6f, 0f), .22f), 85f);
        SpiralBathhousePathCheck.Run();
    }

    public static void ApplyPupilColorsBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Apply chandelier pupil colors in a batch editor.");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var chandelier = scene.GetRootGameObjects().Single(root => root.name == "Eye Tear Chandelier");
        var mainEye = SpiralBathhousePupils.Apply(chandelier.transform, Generated, refreshMaps: true);
        SpiralBathhouseChandelier.ApplyStrandFinish(chandelier.transform, Generated);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save " + ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("SPIRAL CHANDELIER FINISH SAVED " + ScenePath);

        var camera = Camera.main;
        camera.enabled = false;
        string output = "Logs/Editor/SpiralBathhouse/PinkIris";
        Directory.CreateDirectory(output);
        float approach = SpiralBathhouseGeometry.StepAngle(52) - .62f;
        Vector3 viewpoint = SpiralBathhouseGeometry.Polar(5.9f, approach, mainEye.position.y - .28f);
        Capture(camera, output + "/pupil.png", viewpoint, mainEye.position, 67f);
        float lower = SpiralBathhouseGeometry.StepAngle(46);
        Vector3 stairs = SpiralBathhouseGeometry.Polar(6f, lower, 46f * SpiralBathhouseGeometry.Rise + 1.6f);
        Capture(camera, output + "/stairs.png", stairs,
            Vector3.Lerp(mainEye.position, new Vector3(0f, 4.6f, 0f), .24f), 87f);
        SpiralBathhousePathCheck.Run();
    }


    public static void ApplyFixturesAndVerifyBatch()
    {
        ApplyFixturesBatch();
        SpiralBathhousePathCheck.RunAndPreview();
    }

    private static void InstallFixtures(Transform geometry, Transform showers, Material wall, Material stair)
    {
        var finish = Tile(Generated, "Ceiling Glaze", "#9C7488", "#755F70", .25f, .36f);
        SpiralBathhouseGeometry.CloseTop(geometry, wall, stair, finish, Generated);

        FitDryShowers(showers);
        SpiralBathhouseChandelier.Build(new GameObject("Eye Tear Chandelier").transform, Generated);
        SpiralEyeGazeAuthoring.Install(geometry.gameObject.scene);
        SetLighting();
    }

    private static void FitDryShowers(Transform showers)
    {
        var ground = showers.Find("Ground level showers");
        int before = ground.childCount;
        // These original slots lie below the low treads and have insufficient fixture clearance.
        for (int number = 2; number < FirstClearGroundShower; number++)
            Destroy(ground.Find($"Shower {number:00}"));

        Destroy(showers.Find("Water that never reaches a tread"));
        Destroy(showers.Find("Shower supply piping"));
        var pipes = new GameObject("Shower supply piping").transform;
        pipes.SetParent(showers, false);
        SpiralBathhousePlumbing.Build(pipes, ground, showers, Generated);
        Debug.Log($"SPIRAL SHOWERS UPDATED: removed {before - ground.childCount} blocked stations, rebuilt supply piping and cleared suspended water.");
    }

    private static void Destroy(Transform target)
    {
        if (target)
            UnityEngine.Object.DestroyImmediate(target.gameObject);
    }

    private static void RemovePoolBindings(GameObject player, GameObject view)
    {
        UnityEngine.Object.DestroyImmediate(view.GetComponent<DryRegionCameraGuard>());
        UnityEngine.Object.DestroyImmediate(player.GetComponent<WaterInteractable>());
        using var sounds = new SerializedObject(player.GetComponent<PlayerSfx>());
        sounds.FindProperty("water").objectReferenceValue = null;
        sounds.FindProperty("dryAirPocket").objectReferenceValue = null;
        sounds.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetCamera(Transform player, GameObject view)
    {
        var follow = new SerializedObject(view.GetComponent<CameraFollow>());
        follow.FindProperty("target").objectReferenceValue = player;
        follow.FindProperty("distance").floatValue = 3.15f;
        follow.FindProperty("minPitch").floatValue = -64f;
        follow.FindProperty("maxPitch").floatValue = 74f;
        follow.FindProperty("enableScrollZoom").boolValue = true;
        follow.FindProperty("minZoomDistance").floatValue = 1.65f;
        follow.FindProperty("maxZoomDistance").floatValue = 4.2f;
        follow.ApplyModifiedPropertiesWithoutUndo();
        view.transform.SetPositionAndRotation(player.position + new Vector3(0f, .35f, -2.7f), Quaternion.Euler(-9f, 0f, 0f));
        var camera = view.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = ColorValue("#DDE9FF");
        camera.fieldOfView = 73f;
        camera.farClipPlane = 110f;

        var movement = new SerializedObject(player.GetComponent<PlayerMovement>());
        movement.FindProperty("cameraTransform").objectReferenceValue = view.transform;
        movement.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddEntry(Transform parent, Material floor, Material wall)
    {
        float radius = SpiralBathhouseGeometry.Radius;
        Block(parent, "Entry floor", new Vector3(0f, -.156f, -radius - 1.6f), new Vector3(2.8f, .30f, 4.1f), floor);
        Block(parent, "Entry west wall", new Vector3(-1.40f, 1.55f, -radius - 1.6f), new Vector3(.18f, 3.1f, 4.1f), wall);
        Block(parent, "Entry east wall", new Vector3(1.40f, 1.55f, -radius - 1.6f), new Vector3(.18f, 3.1f, 4.1f), wall);
        Block(parent, "Entry ceiling", new Vector3(0f, 3.22f, -radius - 1.6f), new Vector3(2.98f, .22f, 4.1f), floor);
        Block(parent, "Entry blind turn", new Vector3(0f, 1.55f, -radius - 3.65f), new Vector3(2.98f, 3.1f, .18f), wall);
    }

    private static void Block(Transform parent, string name, Vector3 center, Vector3 dimensions, Material finish)
    {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent);
        block.transform.SetLocalPositionAndRotation(center, Quaternion.identity);
        block.transform.localScale = dimensions;
        block.GetComponent<Renderer>().sharedMaterial = finish;
    }

    private static Transform AddShowers()
    {
        var station = AssetDatabase.LoadAssetAtPath<GameObject>(Bathhouse + "/Prefabs/ShowerStation.prefab");
        if (!station)
            throw new InvalidOperationException("Missing existing ShowerStation prefab.");
        var showers = new GameObject("Showers Along the Spiral").transform;
        var dryRing = new GameObject("Ground level showers").transform;
        dryRing.SetParent(showers);
        for (int groundNumber = FirstClearGroundShower; groundNumber <= 19; groundNumber++)
        {
            float angle = (groundNumber + 1) * Mathf.PI * 2f / 22f;
            PlaceShower(station, dryRing, angle, 0f, groundNumber);
        }

        int number = 0;
        Transform band = null;
        for (int step = 4; step < SpiralBathhouseGeometry.StepCount - 18; step += 2)
        {
            if (band == null || (step - 4) % SpiralBathhouseGeometry.StepsPerTurn == 0)
            {
                band = new GameObject("Ascent turn " + (step / SpiralBathhouseGeometry.StepsPerTurn + 1)).transform;
                band.SetParent(showers);
            }

            float angle = SpiralBathhouseGeometry.StepAngle(step) + .035f;
            float height = step * SpiralBathhouseGeometry.Rise + .05f;
            // The shaft opening has no backing tiles below the lintel.
            if (height < 3.25f && Mathf.Abs(Mathf.DeltaAngle(0f, angle * Mathf.Rad2Deg)) < 12f)
                continue;
            // Ground and ascent fixtures share the wall only after head clearance is available.
            if (height < 2.8f)
                continue;
            PlaceShower(station, band, angle, height, ++number);
        }

        return showers;
    }

    private static void PlaceShower(GameObject station, Transform parent, float angle, float height, int index)
    {
        var shower = (GameObject)PrefabUtility.InstantiatePrefab(station, parent);
        shower.name = $"Shower {index:00}";
        Vector3 location = SpiralBathhouseGeometry.Polar(SpiralBathhouseGeometry.Radius - .018f, angle, height);
        Vector3 inward = new Vector3(-location.x, 0f, -location.z);
        shower.transform.SetPositionAndRotation(location, Quaternion.LookRotation(inward));
        PrefabUtility.RecordPrefabInstancePropertyModifications(shower.transform);
    }

    private static void SetLighting()
    {
        RenderSettings.sun = null;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ColorValue("#A79AA7");
        RenderSettings.ambientEquatorColor = ColorValue("#755969");
        RenderSettings.ambientGroundColor = ColorValue("#4F394E");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = ColorValue("#514455");
        RenderSettings.fogDensity = .014f;
        RenderSettings.reflectionIntensity = .4f;

        var entry = new GameObject("Indoor ambient light").AddComponent<Light>();
        entry.transform.position = new Vector3(0f, 2.25f, -7.55f);
        entry.type = LightType.Point;
        entry.color = ColorValue("#FFE4D2");
        entry.intensity = 2.2f;
        entry.range = 5.25f;

        string profilePath = Generated + "/Bathhouse Tear Bloom.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }
        if (!profile.TryGet<Bloom>(out var bloom))
        {
            bloom = profile.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.threshold.Override(1.15f);
        bloom.intensity.Override(.30f);
        bloom.scatter.Override(.69f);
        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(profile);

        var volume = new GameObject("Bathhouse soft bloom").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    private static Material Tile(string folder, string name, string color, string grout, float size, float smoothness)
    {
        var material = MaterialAsset(folder, name, "TidePool/Bathhouse/Spiral Tile");
        material.SetColor("_BaseColor", ColorValue(color));
        material.SetColor("_JointColor", ColorValue(grout));
        material.SetFloat("_TileSize", size);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material MaterialAsset(string folder, string name, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (!shader)
            throw new InvalidOperationException("Missing shader " + shaderName);
        string path = $"{folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material)
        {
            material.shader = shader;
            return material;
        }

        material = new Material(shader) { name = name };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Color ColorValue(string hex)
    {
        if (!ColorUtility.TryParseHtmlString(hex, out Color color))
            throw new ArgumentException("Invalid color " + hex);
        return color;
    }

    private static void EnsureFolder(string parent, string folder)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{folder}") &&
            string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, folder)))
        {
            throw new IOException($"Could not create {parent}/{folder}");
        }
    }

    public static void BuildAndPreviewBatch()
    {
        BuildBatch();
        PreviewBatch();
    }

    public static void PreviewBatch()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var camera = Camera.main;
        camera.enabled = false;
        string output = "Logs/Editor/SpiralBathhouse/Fixtures";
        Directory.CreateDirectory(output);
        float radius = SpiralBathhouseGeometry.Radius;
        Capture(camera, output + "/entry.png", new Vector3(-.77f, 1.6f, -radius + .95f),
            new Vector3(.2f, 8.95f, 1.12f), 87f);

        float angle = SpiralBathhouseGeometry.StepAngle(46);
        Vector3 steps = SpiralBathhouseGeometry.Polar(6.0f, angle, 46f * SpiralBathhouseGeometry.Rise + 1.6f);
        Vector3 nextEye = SpiralBathhouseGeometry.Polar(3.85f, SpiralBathhouseGeometry.StepAngle(52), 9.52f);
        Capture(camera, output + "/stairs.png", steps, Vector3.Lerp(nextEye, new Vector3(0f, 4.6f, 0f), .22f), 85f);

        float upper = SpiralBathhouseGeometry.StepAngle(112);
        var viewpoint = SpiralBathhouseGeometry.Polar(5.95f, upper, 112f * SpiralBathhouseGeometry.Rise + 1.55f);
        Capture(camera, output + "/ceiling.png", viewpoint, new Vector3(0f, 22.1f, 0f), 85f);
    }

    internal static void Capture(Camera camera, string path, Vector3 position, Vector3 focus, float fov)
    {
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        camera.fieldOfView = fov;
        var target = RenderTexture.GetTemporary(1440, 900, 24, RenderTextureFormat.ARGB32);
        var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Debug.Log("SPIRAL BATHHOUSE RENDER " + path);
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
