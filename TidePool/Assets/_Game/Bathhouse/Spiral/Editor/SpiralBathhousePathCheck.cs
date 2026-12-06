using System;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SpiralBathhousePathCheck
{
    public static void RunAndPreview()
    {
        SpiralBathhouseAuthoring.PreviewBatch();
        Run();
    }

    public static void BuildPreviewAndRun()
    {
        SpiralBathhouseAuthoring.BuildAndPreviewBatch();
        Run();
    }

    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var player = roots.Single(root => root.GetComponent<PlayerMovement>());
        var view = roots.Single(root => root.GetComponent<CameraFollow>());
        var body = player.GetComponent<CharacterController>();
        Require(body && body.enabled && view.GetComponent<Camera>(), "player and camera are wired");
        foreach (var root in roots)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                Require(UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    "no missing script on " + child.name);
        }

        const float radius = (SpiralBathhouseGeometry.InnerStairRadius + SpiralBathhouseGeometry.Radius) * .5f;
        const int subdivisions = 8;
        const int sampleCount = SpiralBathhouseGeometry.StepCount * subdivisions;
        float begin = SpiralBathhouseGeometry.StepAngle(0);
        float end = SpiralBathhouseGeometry.StepAngle(SpiralBathhouseGeometry.StepCount);
        float footOffset = body.height * .5f - body.center.y;
        Physics.SyncTransforms();

        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        Require(!geometry.Find("Stair and Roof Handrails") && !geometry.Find("Stair and Roof Guards"),
            "original handrails and edge guards are removed");
        var ceiling = geometry.Find("Closed tiled ceiling");
        Require(ceiling && ceiling.GetComponent<MeshCollider>(), "the open roof has been sealed with a collision ceiling");
        Require(!geometry.Find("Open Sky Roof Landing") && !geometry.Find("Roof Tile Rim"),
            "the outdoor terrace and its rim are absent");
        Require(!roots.Any(root => root.name == "Clouds beyond the oculus" || root.name == "Open-air lighting"),
            "the sky and exterior daylight are absent");
        var chandelier = roots.Single(root => root.name == "Eye Tear Chandelier").transform;
        var eyeMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(
            "Assets/_Game/WallEye/Meshes/PR_WallEye_Globe.asset");
        var eyes = chandelier.GetComponentsInChildren<MeshFilter>().Where(filter => filter.sharedMesh == eyeMesh).ToArray();
        Require(eyes.Length >= 9 && eyes.Max(eye => eye.transform.localScale.x) * .876f >= .90f,
            "large hanging globes use the existing WallEye mesh");
        var pearl = chandelier.Find("Pearl tear lights")?.GetComponentInChildren<MeshRenderer>();
        Require(pearl && pearl.sharedMaterial.shader.isSupported && pearl.sharedMaterial.HasProperty("_GlowColor") &&
            pearl.sharedMaterial.GetColor("_GlowColor").maxColorComponent > 1f &&
            chandelier.GetComponentsInChildren<Light>().Length >= 3,
            "tear drops and illumination are present");
        Require(chandelier.GetComponentsInChildren<Collider>().Length == 0, "the hanging fixture does not block the player");
        var showers = roots.Single(root => root.name == "Showers Along the Spiral").transform;
        var ground = showers.Find("Ground level showers").Cast<Transform>().Select(station => station.name);
        Require(ground.OrderBy(name => name).SequenceEqual(Enumerable.Range(11, 9).Select(number => $"Shower {number:00}")),
            "ground-level shower slots below low treads are empty");
        int ascent = showers.Cast<Transform>()
            .Where(band => band.name.StartsWith("Ascent turn ", StringComparison.Ordinal)).Sum(band => band.childCount);
        Require(ascent == 52, "all ascending shower stations remain");
        bool flowing = showers.Find("Water that never reaches a tread") ||
            showers.GetComponentsInChildren<ParticleSystem>(true).Length > 0 ||
            showers.GetComponentsInChildren<MeshRenderer>(true).Any(renderer =>
                renderer.sharedMaterials.Any(material => material && material.shader.name == "TidePool/Bathhouse/Suspended Water"));
        Require(!flowing, "there is no running water at any shower");
        Debug.Log($"SPIRAL DRY SHOWERS PASS: {ground.Count()} ground stations, {ascent} ascent stations and no running water.");
        var plumbing = showers.Find("Shower supply piping");
        Require(plumbing && plumbing.GetComponentsInChildren<MeshRenderer>().Length >= 2,
            "visible shower mains and fittings are saved");
        Require(plumbing.GetComponentsInChildren<Collider>().Length == 0,
            "the wall plumbing does not alter the path collision");
        CheckPipeConnections(showers, plumbing);
        Require(!roots.SelectMany(root => root.GetComponentsInChildren<Component>()).Any(component =>
            component && component.GetType().Name == "WaterVolume"), "the bottom of the shaft is dry");
        int edgeStep = 50;
        float edgeAngle = (SpiralBathhouseGeometry.StepAngle(edgeStep) + SpiralBathhouseGeometry.StepAngle(edgeStep + 1)) * .5f;
        var edge = SpiralBathhouseGeometry.Polar(5.9f, edgeAngle, edgeStep * SpiralBathhouseGeometry.Rise + .62f);
        var center = new Vector3(0f, edge.y, 0f);
        Require(!Physics.Linecast(edge, center, ~0, QueryTriggerInteraction.Ignore),
            "the inner stair edge opens onto the shaft without an invisible blocker");
        Require(Physics.Raycast(Vector3.up * .3f, Vector3.up, out var ceilingHit, 30f,
            ~0, QueryTriggerInteraction.Ignore) && ceilingHit.transform == ceiling,
            "the ceiling closes the central shaft");
        Debug.Log($"SPIRAL FIXTURES PASS: dry floor, sealed ceiling, {eyes.Length} eyes, tear lights and shower pipes.");
        for (int i = 0; i < SpiralBathhouseGeometry.StepCount; i++)
        {
            float angle = (SpiralBathhouseGeometry.StepAngle(i) + SpiralBathhouseGeometry.StepAngle(i+1)) * .5f;
            float elevation = (i + .5f) * SpiralBathhouseGeometry.Rise;
            var point = SpiralBathhouseGeometry.Polar(radius, angle, elevation);
            Require(Physics.Raycast(point + Vector3.up * .25f, Vector3.down, out var hit, .5f,
                ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - elevation) < .04f,
                "walkable surface at stair " + (i+1));
            Require(!Physics.Raycast(point + Vector3.up * .32f, Vector3.up, 1.55f,
                ~0, QueryTriggerInteraction.Ignore), "headroom at stair " + (i+1));
        }

        MoveLine(body, SpiralBathhouseGeometry.Polar(radius, begin - .14f, 0f), 45);
        MoveLine(body, SpiralBathhouseGeometry.Polar(radius, begin, 0f), 12);
        for (int i = 1; i <= sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            var point = SpiralBathhouseGeometry.Polar(radius, Mathf.Lerp(begin, end, t), SpiralBathhouseGeometry.TopY * t);
            Move(body, point);
            float heightError = Mathf.Abs(body.transform.position.y - footOffset - point.y);
            Require(heightError < .19f && PlanarDistance(body.transform.position, point) < .13f,
                $"capsule at stair sample {i}: height error {heightError:F3} m");
        }
        var top = SpiralBathhouseGeometry.Polar(radius, end + .22f, SpiralBathhouseGeometry.TopY);
        MoveLine(body, top, 20);
        float feet = body.transform.position.y - footOffset;
        Require(PlanarDistance(body.transform.position, top) < .12f && Mathf.Abs(feet - top.y) < .10f,
            $"capsule reached indoor landing at y={feet:F3} m");
        var outside = SpiralBathhouseGeometry.Polar(8.9f, end + .22f, top.y + .6f);
        Require(Physics.Linecast(top + Vector3.up * .6f, outside, ~0, QueryTriggerInteraction.Ignore),
            "the top landing ends inside the enclosing wall");
        Debug.Log($"SPIRAL PATH PASS: {SpiralBathhouseGeometry.StepCount} treads, {sampleCount} controller moves; indoor landing feet y={feet:F3} m.");
    }

    private static void CheckPipeConnections(Transform showers, Transform plumbing)
    {
        Vector3[] hot = PipeVertices("Spiral Hot Water Supply");
        Vector3[] cold = PipeVertices("Spiral Cold Water Supply");
        Vector3[] fittings = PipeVertices("Spiral Water Supply Fittings");
        var stations = showers.Cast<Transform>().Where(group => group != plumbing)
            .SelectMany(group => group.Cast<Transform>()).ToArray();
        foreach (var station in stations)
        {
            Bounds red = SpiralBathhousePlumbing.HardwareMarker(station, "RedCap");
            Bounds blue = SpiralBathhousePlumbing.HardwareMarker(station, "BlueCap");
            Bounds meter = SpiralBathhousePlumbing.HardwareMarker(station, "MeterCase");
            var hotPort = station.TransformPoint(new Vector3(red.center.x, red.center.y, .035f));
            var coldPort = station.TransformPoint(new Vector3(blue.center.x, blue.center.y, .035f));
            Require(Near(hot, hotPort) && Near(cold, coldPort),
                $"{station.parent.name}/{station.name}: fittings meet the imported red and blue valve stubs. " +
                $"Red local X={red.center.x:F3}, blue local X={blue.center.x:F3}.");
            var wallEntry = station.TransformPoint(new Vector3(meter.center.x, meter.max.y + .035f, -.035f));
            Require(Near(fittings, wallEntry),
                $"{station.parent.name}/{station.name}: the meter's upper conduit turns back into the wall.");
        }
        Debug.Log($"SPIRAL PIPE CONNECTIONS PASS: {stations.Length} hot and cold valve pairs and meter returns.");

        Vector3[] PipeVertices(string name)
        {
            var filter = plumbing.Find(name).GetComponent<MeshFilter>();
            return filter.sharedMesh.vertices.Select(filter.transform.TransformPoint).ToArray();
        }
        static bool Near(Vector3[] vertices, Vector3 point) =>
            vertices.Any(vertex => (vertex - point).sqrMagnitude < .0025f * .0025f);
    }


    private static void MoveLine(CharacterController body, Vector3 to, int parts)
    {
        Vector3 from = body.transform.position;
        for (int i = 1; i <= parts; i++)
            Move(body, Vector3.Lerp(from, to, i / (float)parts));
    }

    private static void Move(CharacterController body, Vector3 point)
    {
        Vector3 delta = point - body.transform.position;
        delta.y = -.045f;
        body.Move(delta);
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    private static void Require(bool passed, string reason)
    {
        if (!passed)
            throw new InvalidOperationException("Spiral bathhouse: " + reason);
    }
}
