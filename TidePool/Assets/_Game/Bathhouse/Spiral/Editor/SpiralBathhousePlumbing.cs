using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class SpiralBathhousePlumbing
{
    private const string MaterialsFolder = "Assets/_Game/Bathhouse/Materials";
    private const float Turn = 2f * Mathf.PI;
    private const float MainRadius = .016f;
    private const float MainWallGap = .050f;
    private const float EndMargin = .11f;
    private const int TubeSides = 10;

    internal static void Build(Transform parent, Transform groundBand, Transform ascent, string meshAssetFolder)
    {
        var groundStations = new List<Transform>();
        foreach (Transform station in groundBand)
            groundStations.Add(station);

        var ascentStations = new List<Transform>();
        foreach (Transform band in ascent)
        {
            if (!band.name.StartsWith("Ascent turn ", StringComparison.Ordinal))
                continue;
            foreach (Transform station in band)
                ascentStations.Add(station);
        }

        var hot = new TubeMesh(parent);
        var cold = new TubeMesh(parent);
        var fittings = new TubeMesh(parent);
        AddBand(groundStations, 0f, hot, cold, fittings);
        AddBand(ascentStations, SpiralBathhouseGeometry.Rise * SpiralBathhouseGeometry.StepsPerTurn / Turn,
            hot, cold, fittings);

        var steel = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/DarkMetal.mat");
        if (!steel)
            throw new InvalidOperationException("Missing Bathhouse DarkMetal material for supply fittings.");
        hot.Save(meshAssetFolder, "Spiral Hot Water Supply", PipeMaterial(meshAssetFolder, "Spiral Warm Pipe", new Color(.55f, .34f, .28f)));
        cold.Save(meshAssetFolder, "Spiral Cold Water Supply", PipeMaterial(meshAssetFolder, "Spiral Cool Pipe", new Color(.28f, .41f, .49f)));
        fittings.Save(meshAssetFolder, "Spiral Water Supply Fittings", steel);
    }

    private static void AddBand(List<Transform> stations, float risePerRadian,
        TubeMesh hot, TubeMesh cold, TubeMesh fittings)
    {
        if (stations.Count == 0)
            return;

        var angles = new List<float> { AngleOf(stations[0].position) };
        for (int index = 1; index < stations.Count; index++)
            angles.Add(AngleNear(stations[index].position, angles[index - 1]));

        float first = angles[0];
        float last = angles[angles.Count - 1];
        float height = stations[0].position.y;
        AddSupply(stations, angles, first, last, height + .58f, risePerRadian, "RedCap", true, hot, fittings);
        AddSupply(stations, angles, first, last, height + .76f, risePerRadian, "BlueCap", false, cold, fittings);
        foreach (Transform station in stations)
            AddMeterReturn(station, fittings);
    }

    private static void AddSupply(List<Transform> stations, List<float> angles, float first, float last,
        float startHeight, float slope, string valveMarker, bool bypassUpperMain, TubeMesh pipes, TubeMesh fittings)
    {
        Vector3 OnMain(float angle) => SpiralBathhouseGeometry.Polar(SpiralBathhouseGeometry.Radius - MainWallGap,
            angle, startHeight + (angle - first) * slope);

        float start = first - EndMargin;
        float end = last + EndMargin;
        int segments = Mathf.CeilToInt((end - start) / .035f);
        var centers = new List<Vector3>(segments + 1);
        for (int index = 0; index <= segments; index++)
            centers.Add(OnMain(Mathf.Lerp(start, end, (float)index / segments)));
        pipes.AddTube(centers, MainRadius);

        AddCollar(start + .005f, .007f, .023f);
        AddCollar(end - .005f, .007f, .023f);
        for (int index = 0; index < stations.Count; index++)
        {
            Transform station = stations[index];
            // The imported model can mirror Blender's X axis. The cap identifies the actual valve port.
            Vector3 marker = HardwareMarker(station, valveMarker).center;
            Vector3 inlet = station.TransformPoint(new Vector3(marker.x, marker.y, .035f));
            float tap = AngleNear(inlet, angles[index]);
            Vector3 branchStart = OnMain(tap);
            var branch = new List<Vector3> { branchStart };
            if (bypassUpperMain)
            {
                // The lower feed steps out far enough to rise past the upper main, then returns to its inlet.
                Vector3 bypass = station.TransformPoint(new Vector3(marker.x, marker.y - .17f, .105f));
                AddCurve(branch, branchStart + Vector3.up * .055f, bypass - Vector3.up * .065f, bypass);
                AddCurve(branch, bypass + Vector3.up * .070f, inlet - Vector3.up * .045f, inlet);
            }
            else
            {
                AddCurve(branch, branchStart + Vector3.up * .065f + station.forward * .027f,
                    inlet - Vector3.up * .055f + station.forward * .021f, inlet);
            }
            pipes.AddTube(branch, .0105f);
            Vector3 joinAxis = (inlet - branch[^2]).normalized;
            fittings.AddTube(new[] { inlet - joinAxis * .025f, inlet + joinAxis * .004f }, .016f);
            AddCollar(tap, .0045f, .023f);

            if (index == stations.Count - 1)
                continue;
            float mount = (angles[index] + angles[index + 1]) * .5f;
            Vector3 pipe = OnMain(mount);
            Vector3 backing = SpiralBathhouseGeometry.Polar(SpiralBathhouseGeometry.Radius + .003f, mount, pipe.y);
            fittings.AddTube(new[] { backing, pipe }, .012f);
            AddCollar(mount, .003f, .020f);
        }

        void AddCollar(float angle, float halfWidth, float radius)
        {
            fittings.AddTube(new[] { OnMain(angle - halfWidth), OnMain(angle + halfWidth) }, radius);
        }
    }

    private static void AddMeterReturn(Transform station, TubeMesh fittings)
    {
        Bounds cap = HardwareMarker(station, "MeterCase");
        Vector3 start = station.TransformPoint(new Vector3(cap.center.x, cap.max.y - .012f, cap.center.z));
        Vector3 end = station.TransformPoint(new Vector3(cap.center.x, cap.max.y + .035f, -.035f));
        var bend = new List<Vector3> { start };
        AddCurve(bend, start + Vector3.up * .038f, end + station.forward * .042f, end);
        fittings.AddTube(bend, .008f);
        Vector3 flange = station.TransformPoint(new Vector3(cap.center.x, cap.max.y + .035f, -.014f));
        fittings.AddTube(new[] { flange + station.forward * .010f, flange - station.forward * .010f }, .018f);
    }

    internal static Bounds HardwareMarker(Transform station, string name)
    {
        var hardware = station.Find("Hardware");
        var mesh = hardware.GetComponent<MeshFilter>().sharedMesh;
        var materials = hardware.GetComponent<MeshRenderer>().sharedMaterials;
        int submesh = Array.FindIndex(materials, material => material && material.name == name);
        if (submesh < 0)
            throw new InvalidOperationException($"{station.name} has no hardware material marker {name}.");
        var vertices = mesh.vertices;
        var points = mesh.GetIndices(submesh).Select(index =>
            station.InverseTransformPoint(hardware.TransformPoint(vertices[index]))).ToArray();
        if (name == "MeterCase")
        {
            float end = points.Max(point => point.y);
            points = points.Where(point => point.y > end - .012f).ToArray();
        }
        var bounds = new Bounds(points[0], Vector3.zero);
        foreach (var point in points) bounds.Encapsulate(point);
        return bounds;
    }

    private static float AngleOf(Vector3 point) => Mathf.Atan2(point.x, -point.z);

    private static float AngleNear(Vector3 point, float reference)
    {
        return reference + Mathf.DeltaAngle(reference * Mathf.Rad2Deg, AngleOf(point) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
    }

    private static void AddCurve(List<Vector3> path, Vector3 firstHandle, Vector3 secondHandle, Vector3 end)
    {
        Vector3 start = path[path.Count - 1];
        const int segments = 8;
        for (int index = 1; index <= segments; index++)
        {
            float t = (float)index / segments;
            Vector3 first = Vector3.Lerp(start, firstHandle, t);
            Vector3 second = Vector3.Lerp(firstHandle, secondHandle, t);
            Vector3 third = Vector3.Lerp(secondHandle, end, t);
            path.Add(Vector3.Lerp(Vector3.Lerp(first, second, t), Vector3.Lerp(second, third, t), t));
        }
    }

    private static Material PipeMaterial(string folder, string name, Color color)
    {
        string path = $"{folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("Missing URP Lit shader for spiral supply pipes.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", .42f);
        material.SetFloat("_Smoothness", .56f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private sealed class TubeMesh
    {
        private readonly Transform parent;
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector3> normals = new();
        private readonly List<Vector2> uv = new();
        private readonly List<int> triangles = new();

        internal TubeMesh(Transform parent) => this.parent = parent;

        internal void AddTube(IReadOnlyList<Vector3> path, float radius)
        {
            int start = vertices.Count;
            float distance = 0f;
            Vector3 forward = (path[1] - path[0]).normalized;
            Vector3 reference = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > .9f ? Vector3.right : Vector3.up;
            Vector3 across = Vector3.Cross(forward, reference).normalized;
            Vector3 startDirection = forward;
            for (int ring = 0; ring < path.Count; ring++)
            {
                Vector3 nextDirection = (path[Mathf.Min(ring + 1, path.Count - 1)] - path[Mathf.Max(ring - 1, 0)]).normalized;
                across = Quaternion.FromToRotation(forward, nextDirection) * across;
                forward = nextDirection;
                Vector3 around = Vector3.Cross(forward, across);
                if (ring > 0)
                    distance += Vector3.Distance(path[ring - 1], path[ring]);

                for (int side = 0; side <= TubeSides; side++)
                {
                    float angle = side * Turn / TubeSides;
                    Vector3 normal = Mathf.Cos(angle) * across + Mathf.Sin(angle) * around;
                    AddVertex(path[ring] + normal * radius, normal, new Vector2((float)side / TubeSides, distance));
                }
                if (ring == 0)
                    continue;

                int current = start + ring * (TubeSides + 1);
                int previous = current - TubeSides - 1;
                for (int side = 0; side < TubeSides; side++)
                {
                    AddTriangle(previous + side, previous + side + 1, current + side);
                    AddTriangle(previous + side + 1, current + side + 1, current + side);
                }
            }

            AddCap(path[0], -startDirection, start, false);
            AddCap(path[path.Count - 1], forward, start + (path.Count - 1) * (TubeSides + 1), true);
        }

        private void AddCap(Vector3 center, Vector3 normal, int ring, bool end)
        {
            int cap = vertices.Count;
            AddVertex(center, normal, new Vector2(.5f, .5f));
            for (int side = 0; side < TubeSides; side++)
            {
                float angle = side * Turn / TubeSides;
                vertices.Add(vertices[ring + side]);
                normals.Add(parent.InverseTransformDirection(normal));
                uv.Add(new Vector2(.5f + .5f * Mathf.Cos(angle), .5f + .5f * Mathf.Sin(angle)));
            }
            for (int side = 0; side < TubeSides; side++)
            {
                int current = cap + 1 + side;
                int next = cap + 1 + (side + 1) % TubeSides;
                if (end)
                    AddTriangle(cap, current, next);
                else
                    AddTriangle(cap, next, current);
            }
        }

        private void AddVertex(Vector3 vertex, Vector3 normal, Vector2 texture)
        {
            vertices.Add(parent.InverseTransformPoint(vertex));
            normals.Add(parent.InverseTransformDirection(normal));
            uv.Add(texture);
        }

        private void AddTriangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        internal void Save(string folder, string name, Material material)
        {
            string path = $"{folder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = !mesh;
            if (create)
                mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (create)
                AssetDatabase.CreateAsset(mesh, path);
            else
                EditorUtility.SetDirty(mesh);

            var pipe = new GameObject(name);
            pipe.transform.SetParent(parent, false);
            pipe.AddComponent<MeshFilter>().sharedMesh = mesh;
            pipe.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
