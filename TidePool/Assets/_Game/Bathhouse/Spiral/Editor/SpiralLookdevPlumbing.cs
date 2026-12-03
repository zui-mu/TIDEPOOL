using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class SpiralLookdevPlumbing
{
    private const string SourceFolder = "Assets/_Game/Bathhouse/Spiral/Generated";
    private const string HotName = "Spiral Hot Water Supply";
    private const string ColdName = "Spiral Cold Water Supply";
    private const float ShaftRadius = SpiralBathhouseGeometry.Radius;
    private const float StartOfSample = -.20f;
    private const float EndOfSample = .28f;
    private const float HotHeight = .58f;
    private const float ColdHeight = .76f;
    private const float SpiralSlope = SpiralBathhouseGeometry.Rise * SpiralBathhouseGeometry.StepsPerTurn /
        (2f * Mathf.PI);
    private const int SampleStep = 52;

    internal static void Build(Transform parent, string folder)
    {
        Transform stationGroup = FixtureGroup(parent);
        float expectedHeight = SampleStep * SpiralBathhouseGeometry.Rise + .05f;
        Transform station = stationGroup.Find("Ascent turn 2").Cast<Transform>()
            .Single(candidate => Mathf.Abs(candidate.position.y - expectedHeight) < .015f);
        float stationAngle = Mathf.Atan2(station.position.x, -station.position.z);
        Transform piping = stationGroup.Find("Shower supply piping");
        if (!piping)
            throw new InvalidOperationException("The spiral lookdev sample needs the existing shower mains.");

        Material nickel = Finish(folder, "Sample satin nickel", new Color(.32f, .30f, .28f),
            metallic: .73f, smoothness: .70f);
        Material hotBand = Finish(folder, "Sample hot color ring", new Color(.45f, .20f, .17f),
            metallic: .16f, smoothness: .64f);
        Material coldBand = Finish(folder, "Sample cold color ring", new Color(.21f, .37f, .49f),
            metallic: .16f, smoothness: .64f);

        var hardware = new SpiralBathhousePlumbing.TubeMesh(parent);
        var hotMarkers = new SpiralBathhousePlumbing.TubeMesh(parent);
        var coldMarkers = new SpiralBathhousePlumbing.TubeMesh(parent);

        float treadHeight = station.position.y;
        AddWallFeed(.13f, HotHeight, .69f, hotMarkers);
        AddWallFeed(.21f, ColdHeight, .77f, coldMarkers);
        AddTakeoffSleeves(HotHeight);
        AddTakeoffSleeves(ColdHeight);
        hardware.Save(folder, "Sample nickel risers elbows and flanges", nickel);
        hotMarkers.Save(folder, "Sample hot riser marker", hotBand);
        coldMarkers.Save(folder, "Sample cold riser marker", coldBand);

        ApplyLocalFinish(piping.Find(HotName), HotName, "Spiral Warm Pipe", station, stationAngle, folder, nickel);
        ApplyLocalFinish(piping.Find(ColdName), ColdName, "Spiral Cool Pipe", station, stationAngle, folder, nickel);
        MatchValve(station, nickel);

        void AddWallFeed(float angleOffset, float mainHeight, float rise, SpiralBathhousePlumbing.TubeMesh marker)
        {
            float angle = stationAngle + angleOffset;
            float joinHeight = treadHeight + mainHeight + angleOffset * SpiralSlope;
            float upperHeight = joinHeight + rise;
            float spine = ShaftRadius - .115f;
            float mouth = ShaftRadius - .035f;
            float mainRadius = ShaftRadius - SpiralBathhousePlumbing.MainWallGap;
            const float upperBend = .08f;
            const float quarterArcHandle = .55228475f;
            float lowerBend = mainRadius - spine;

            Vector3 At(float radius, float height) => SpiralBathhouseGeometry.Polar(radius, angle, height);
            var path = new List<Vector3> { At(ShaftRadius + .025f, upperHeight), At(mouth, upperHeight) };
            SpiralBathhousePlumbing.AddCurve(path,
                At(mouth - upperBend * quarterArcHandle, upperHeight),
                At(spine, upperHeight - upperBend * (1f - quarterArcHandle)),
                At(spine, upperHeight - upperBend));
            path.Add(At(spine, joinHeight + lowerBend));
            SpiralBathhousePlumbing.AddCurve(path,
                At(spine, joinHeight + lowerBend * (1f - quarterArcHandle)),
                At(mainRadius - lowerBend * quarterArcHandle, joinHeight),
                At(mainRadius, joinHeight));
            hardware.AddTube(path, .016f);

            // Wall plate, bolt heads, pipe union and one stand-off clip.
            hardware.AddTube(new[] { At(ShaftRadius + .004f, upperHeight), At(ShaftRadius - .019f, upperHeight) }, .042f);
            Vector3 wallNormal = -Vector3.ProjectOnPlane(At(1f, 0f), Vector3.up);
            Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal);
            Vector3 face = At(ShaftRadius - .019f, upperHeight);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int vertical in new[] { -1, 1 })
                {
                    Vector3 bolt = face + tangent * (.025f * side) + Vector3.up * (.025f * vertical);
                    hardware.AddTube(new[] { bolt - wallNormal * .002f, bolt + wallNormal * .006f }, .005f);
                }
            }
            float union = upperHeight - .20f;
            hardware.AddTube(new[] { At(spine, union - .016f), At(spine, union + .016f) }, .021f);
            marker.AddTube(new[] { At(spine, union - .0045f), At(spine, union + .0045f) }, .022f);

            float clip = joinHeight + .30f;
            hardware.AddTube(new[] { At(ShaftRadius + .003f, clip), At(spine, clip) }, .009f);
            hardware.AddTube(new[] { At(spine, clip - .009f), At(spine, clip + .009f) }, .020f);
            Sleeve(angleOffset, mainHeight, .005f, .027f);
        }

        void AddTakeoffSleeves(float height)
        {
            Sleeve(StartOfSample, height, .003f, .0215f);
            Sleeve(EndOfSample, height, .003f, .0215f);
        }

        void Sleeve(float offset, float height, float halfLength, float radius)
        {
            Vector3 OnMain(float delta) => SpiralBathhouseGeometry.Polar(
                ShaftRadius - SpiralBathhousePlumbing.MainWallGap, stationAngle + delta,
                treadHeight + height + delta * SpiralSlope);
            hardware.AddTube(new[] { OnMain(offset - halfLength), OnMain(offset + halfLength) }, radius);
        }
    }

    private static Transform FixtureGroup(Transform parent)
    {
        return parent.gameObject.scene.GetRootGameObjects()
            .Single(root => root.name == "Showers Along the Spiral").transform;
    }

    private static void ApplyLocalFinish(Transform pipe, string meshName, string materialName,
        Transform station, float stationAngle, string folder, Material nickel)
    {
        if (!pipe || !pipe.TryGetComponent(out MeshFilter filter) || !pipe.TryGetComponent(out MeshRenderer renderer))
            throw new InvalidOperationException($"The existing main {meshName} was not found.");

        var originalMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{SourceFolder}/{meshName}.asset");
        var originalMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{SourceFolder}/{materialName}.mat");
        if (!originalMesh || !originalMaterial || originalMesh.subMeshCount != 1)
            throw new InvalidOperationException($"The generated source for {meshName} needs one original submesh.");

        string assetPath = $"{folder}/{meshName} - local finish.asset";
        Mesh result = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (filter.sharedMesh != originalMesh && filter.sharedMesh != result)
            throw new InvalidOperationException($"Unexpected source geometry on {meshName}; keep the existing mesh reference.");

        var baseIndices = new List<int>();
        var sampleIndices = new List<int>();
        Vector3[] vertices = originalMesh.vertices;
        int[] indices = originalMesh.GetTriangles(0);
        var sampleVertices = new bool[vertices.Length];
        for (int index = 0; index < vertices.Length; index++)
        {
            Vector3 point = pipe.TransformPoint(vertices[index]);
            float angle = Mathf.Atan2(point.x, -point.z);
            float offset = Mathf.DeltaAngle(stationAngle * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float localHeight = point.y - station.position.y;
            sampleVertices[index] = offset >= StartOfSample && offset <= EndOfSample &&
                localHeight >= .30f && localHeight <= 1.19f;
        }

        for (int index = 0; index < indices.Length; index += 3)
        {
            int a = indices[index];
            int b = indices[index + 1];
            int c = indices[index + 2];
            int inside = (sampleVertices[a] ? 1 : 0) + (sampleVertices[b] ? 1 : 0) + (sampleVertices[c] ? 1 : 0);
            List<int> destination = inside >= 2 ? sampleIndices : baseIndices;
            destination.Add(a);
            destination.Add(b);
            destination.Add(c);
        }

        if (sampleIndices.Count == 0 || baseIndices.Count == 0)
            throw new InvalidOperationException($"The finish region must cover a local part of {meshName}.");

        var rebuilt = UnityEngine.Object.Instantiate(originalMesh);
        rebuilt.name = meshName + " - local finish";
        rebuilt.subMeshCount = 2;
        rebuilt.SetTriangles(baseIndices, 0, false);
        rebuilt.SetTriangles(sampleIndices, 1, false);
        if (result)
        {
            EditorUtility.CopySerialized(rebuilt, result);
            EditorUtility.SetDirty(result);
            UnityEngine.Object.DestroyImmediate(rebuilt);
        }
        else
        {
            result = rebuilt;
            AssetDatabase.CreateAsset(result, assetPath);
        }

        filter.sharedMesh = result;
        renderer.sharedMaterials = new[] { originalMaterial, nickel };
    }

    private static void MatchValve(Transform station, Material nickel)
    {
        MeshRenderer hardware = station.Find("Hardware").GetComponent<MeshRenderer>();
        Material[] materials = hardware.sharedMaterials;
        for (int index = 0; index < materials.Length; index++)
        {
            Material material = materials[index];
            if (material && (material.name == "Steel" || material.name == "DarkMetal"))
                materials[index] = nickel;
        }
        hardware.sharedMaterials = materials;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hardware);
    }

    private static Material Finish(string folder, string name, Color color, float metallic, float smoothness)
    {
        string path = $"{folder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("URP Lit is required for the plumbing sample.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }
}
