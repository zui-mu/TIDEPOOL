using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SpiralBathhouseSteamAuthoring
{
    private const string Generated = "Assets/_Game/Bathhouse/Spiral/Generated";
    private static readonly string[] DampProperties = { "_DampA", "_DampB", "_DampC", "_DampD" };

    public static void ApplyBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Install steam from a batch editor.");
        Scene scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath);
        Apply(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the bathhouse steam.");
        AssetDatabase.SaveAssets();
        Debug.Log("SPIRAL BATHHOUSE STEAM SAVED");
    }

    internal static void Apply(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        var showers = roots.Single(root => root.name == "Showers Along the Spiral").transform;
        var player = roots.Single(root => root.GetComponent<PlayerMovement>()).GetComponent<CharacterController>();
        var walkSurface = geometry.Find("Spiral Stair Walk Surface").GetComponent<Collider>();
        var wall = geometry.Find("Shaft Wall").GetComponent<Renderer>().sharedMaterial;
        var stairs = geometry.Find("Spiral Stair Treads").GetComponent<Renderer>().sharedMaterial;
        var steam = Material("Bathhouse Steam", 1f, .75f);
        var water = Material("Bathhouse Shower Droplets", 0f, .055f);

        var stations = showers.Cast<Transform>()
            .Where(band => band.name.StartsWith("Ascent turn ", StringComparison.Ordinal))
            .SelectMany(band => band.Cast<Transform>()).ToArray();
        int[] dampSteps = { 34, 50, 58, 102 };
        float[] dampStrength = { .78f, .92f, .46f, .86f };
        var usable = new Dictionary<Transform, SpiralBathhouseSteam.Shower>();
        wall.SetFloat("_Smoothness", .30f);
        stairs.SetFloat("_Smoothness", .31f);
        Physics.SyncTransforms();
        for (int i = 0; i < stations.Length; i++)
        {
            Transform station = stations[i];
            Vector3 nozzle = ShowerNozzle(station);
            if (!walkSurface.Raycast(new Ray(nozzle, Vector3.down), out RaycastHit tread, 2.75f))
                continue;
            usable.Add(station, new SpiralBathhouseSteam.Shower
            {
                nozzle = nozzle,
                landing = tread.point,
                rate = 78f + i * 17 % 40,
            });
        }
        if (usable.Count == 0) throw new InvalidOperationException("No shower lands on the stair walk surface.");
        Debug.Log($"SPIRAL WALKING SHOWERS INSTALLED {usable.Count} of {stations.Length} stair fixtures");
        var dampLandings = new Vector3[dampSteps.Length];
        for (int i = 0; i < dampSteps.Length; i++)
        {
            float expectedY = dampSteps[i] * SpiralBathhouseGeometry.Rise + .05f;
            Transform station = usable.Keys.OrderBy(item => Mathf.Abs(item.position.y - expectedY)).First();
            Vector3 damp = station.position + Vector3.up * (.65f + .09f * i) + station.right * (i % 2 == 0 ? .16f : -.21f);
            wall.SetVector(DampProperties[i], new Vector4(damp.x, damp.y, damp.z, dampStrength[i]));
            dampLandings[i] = usable[station].landing;
        }
        EditorUtility.SetDirty(wall);
        EditorUtility.SetDirty(stairs);

        var pockets = new[]
        {
            Pocket(new Vector3(-1.4f, 1.1f, .3f), new Vector3(5.4f, 1.2f, 4.1f), 2.5f, 4.6f, 2.2f, .18f),
            Pocket(new Vector3(2.3f, 3.6f, -1.55f), new Vector3(2.1f, .6f, 2.9f), 1.9f, 3.7f, 1.5f, .16f),
            Pocket(dampLandings[1] + Vector3.up * .52f,
                new Vector3(.9f, .5f, 1.35f), 1.15f, 2.45f, 1.65f, .15f),
            Pocket(new Vector3(-2.2f, 10.8f, 1.2f), new Vector3(4.1f, 1.45f, 3.3f), 2.4f, 4.35f, 2.5f, .21f),
            Pocket(new Vector3(2.1f, 15.7f, 2.0f), new Vector3(4.5f, 1.4f, 3.7f), 2.9f, 5.1f, 2.7f, .22f),
            Pocket(dampLandings[3] + Vector3.up * .66f, new Vector3(1.45f, .75f, 1.4f), 1.6f, 3.1f, 1.9f, .17f),
            Pocket(new Vector3(-.7f, 19.7f, -1.8f), new Vector3(5.1f, 1.25f, 3.8f), 3f, 5.1f, 3.0f, .25f),
        };

        GameObject rootObject = roots.SingleOrDefault(root => root.name == "Spiral Bathhouse Steam");
        if (!rootObject)
        {
            rootObject = new GameObject("Spiral Bathhouse Steam");
            SceneManager.MoveGameObjectToScene(rootObject, scene);
        }
        var controller = rootObject.GetComponent<SpiralBathhouseSteam>();
        if (!controller) controller = rootObject.AddComponent<SpiralBathhouseSteam>();
        controller.Configure(player, SpiralBathhouseGeometry.TopY, steam, water, pockets,
            stations.Where(usable.ContainsKey).Select(station => usable[station]).ToArray());
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static SpiralBathhouseSteam.Pocket Pocket(Vector3 position, Vector3 spread,
        float sizeMin, float sizeMax, float rate, float opacity)
    {
        return new SpiralBathhouseSteam.Pocket
        {
            position = position, spread = spread, size = new Vector2(sizeMin, sizeMax),
            rate = rate, opacity = opacity,
        };
    }

    private static Vector3 ShowerNozzle(Transform station)
    {
        var hardware = station.Find("Hardware");
        var mesh = hardware.GetComponent<MeshFilter>().sharedMesh;
        // The taller wall riser stays flush against the wall. The shower arm projects into the shaft.
        Vector3[] upper = mesh.vertices.Select(point => station.InverseTransformPoint(hardware.TransformPoint(point)))
            .Where(point => point.y > 1.6f).ToArray();
        float inwardLimit = upper.Max(point => point.z);
        Vector3[] head = upper.Where(point => point.z > inwardLimit - .095f).ToArray();
        return station.TransformPoint(new Vector3(0f, head.Min(point => point.y) - .012f, inwardLimit - .060f));
    }

    private static Material Material(string name, float steamAmount, float softDistance)
    {
        string path = $"{Generated}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("TidePool/Bathhouse/Spiral Atmosphere");
            if (!shader) throw new InvalidOperationException("Missing the spiral bathhouse atmosphere shader.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetFloat("_Steam", steamAmount);
        material.SetFloat("_SoftDistance", softDistance);
        EditorUtility.SetDirty(material);
        return material;
    }
}
