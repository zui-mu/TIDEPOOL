using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class SpiralBathhouseChandelier
{
    private const string WallEye = "Assets/_Game/WallEye/";
    private const float GlobeDiameter = .876f;
    internal const float PendantHeightAboveTread = 1.44f;

    internal static void Build(Transform chandelier, string folder)
    {
        var globe = AssetDatabase.LoadAssetAtPath<Mesh>(WallEye + "Meshes/PR_WallEye_Globe.asset");
        var iris = AssetDatabase.LoadAssetAtPath<Material>(WallEye + "IrisAndCornea.mat");
        if (!globe || !iris)
            throw new InvalidOperationException("Missing the original WallEye globe or material.");

        Material mount = Finish(folder, "Chandelier dark steel", new Color(.10f, .095f, .10f), .68f, .38f);
        Material wire = StrandMaterial(folder);
        Material pearl = GlowMaterial(folder, "Chandelier pearl", new Color(4.2f, 3.3f, 2.6f, 1f));
        Mesh drop = TearMesh(folder);

        float ceiling = SpiralBathhouseGeometry.CeilingY;
        Cylinder(chandelier, "Ceiling mount", new Vector3(0f, ceiling - .047f, 0f),
            .094f, 8.45f, mount);
        float anchor = ceiling - .094f;
        Transform wires = Group(chandelier, "Hanging strands");
        Transform pearls = Group(chandelier, "Pearl tear lights");

        var pendants = new (int step, float radius, float diameter)[]
        {
            (10, 3.80f, .73f), (25, 3.88f, .93f), (33, 2.10f, .57f),
            (41, 1.15f, .71f), (52, 3.85f, 1.16f), (62, 2.46f, .65f),
            (73, 3.86f, .96f), (82, 2.14f, .67f), (95, 3.87f, .86f),
            (102, 1.42f, .58f), (112, 3.84f, 1.02f), (119, 2.42f, .67f),
            (131, 3.90f, .73f)
        };
        for (int index = 0; index < pendants.Length; index++)
        {
            var pendant = pendants[index];
            float angle = SpiralBathhouseGeometry.StepAngle(pendant.step);
            float height = pendant.step * SpiralBathhouseGeometry.Rise + PendantHeightAboveTread;
            Vector3 center = SpiralBathhouseGeometry.Polar(pendant.radius, angle, height);
            Vector3 approach = SpiralBathhouseGeometry.Polar(5.9f, angle - .65f, height - .06f);
            var eye = Piece(chandelier, $"WallEye pendant {index + 1:00}", globe, iris, center);
            eye.rotation = Quaternion.LookRotation(approach - center);
            eye.localScale = Vector3.one * (pendant.diameter / GlobeDiameter);
            AddStrand(wires, center, anchor, height + pendant.diameter * .48f, wire);
            AddTear(pearls, drop, pearl, center + Vector3.down * (pendant.diameter * .51f + .04f),
                .105f + pendant.diameter * .035f);
        }

        SpiralBathhousePupils.Apply(chandelier, folder);

        // Single drops and short groups give the wires an irregular cadence.
        for (int index = 0; index < 18; index++)
        {
            float angle = index * 2.399963f;
            // Reroute these two accents beside the globes on the other turns.
            if (index == 9)
                angle -= .16f;
            if (index == 16)
                angle += .30f;
            float radius = index % 3 == 0 ? 4.16f : 1.25f + index % 7 * .38f;
            float end = 2f + (index * 17 % 27) * .59f;
            Vector3 at = SpiralBathhouseGeometry.Polar(radius, angle, end);
            AddStrand(wires, at, anchor, end, wire);
            AddTear(pearls, drop, pearl, at, .07f + index % 3 * .014f);
            if (index % 3 == 0)
            {
                AddTear(pearls, drop, pearl, at + Vector3.up * 1.05f, .059f);
                AddTear(pearls, drop, pearl, at + Vector3.up * 2.38f, .065f);
            }
        }

        Transform lighting = Group(chandelier, "Light from tear groups");
        AddLight(lighting, new Vector3(-.8f, 3.0f, -2.42f), new Color(1f, .79f, .68f), 8.5f, 11.8f);
        AddLight(lighting, new Vector3(2.26f, 8.85f, -1.50f), new Color(1f, .83f, .74f), 11.8f, 13f);
        AddLight(lighting, new Vector3(-1.15f, 13.84f, 2.56f), new Color(.81f, .88f, 1f), 11.5f, 13f);
        AddLight(lighting, new Vector3(1.32f, 18.6f, -1.60f), new Color(1f, .78f, .68f), 12.5f, 13f);
        AddLight(lighting, new Vector3(-2.25f, 22.08f, 1.40f), new Color(.81f, .87f, 1f), 10.5f, 13f);
    }

    internal static void ApplyStrandFinish(Transform chandelier, string folder)
    {
        var strands = chandelier.Find("Hanging strands");
        if (!strands)
            throw new InvalidOperationException("Missing the chandelier suspension strands.");
        var white = StrandMaterial(folder);
        foreach (var strand in strands.GetComponentsInChildren<MeshRenderer>())
            strand.sharedMaterial = white;
    }

    private static Material StrandMaterial(string folder)
    {
        return GlowMaterial(folder, "Chandelier soft white strands", new Color(.76f, .80f, .86f, 1f));
    }

    private static Material GlowMaterial(string folder, string name, Color glow)
    {
        var shader = Shader.Find("TidePool/Bathhouse/Tear Light");
        if (!shader)
            throw new InvalidOperationException("Missing the bathhouse tear light shader.");
        string path = $"{folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_GlowColor", glow);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Transform Group(Transform parent, string name)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static Transform Piece(Transform parent, string name, Mesh mesh, Material material, Vector3 position)
    {
        var piece = Group(parent, name);
        piece.localPosition = position;
        piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return piece;
    }

    private static void Cylinder(Transform parent, string name, Vector3 position, float length, float diameter,
        Material material)
    {
        var piece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        piece.name = name;
        UnityEngine.Object.DestroyImmediate(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = new Vector3(diameter, length * .5f, diameter);
        var renderer = piece.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void AddStrand(Transform parent, Vector3 position, float top, float bottom, Material material)
    {
        var middle = new Vector3(position.x, (top + bottom) * .5f, position.z);
        Cylinder(parent, "Fine suspension wire", middle, top - bottom, .008f, material);
    }

    private static void AddTear(Transform parent, Mesh mesh, Material material, Vector3 tip, float height)
    {
        var tear = Piece(parent, "Luminous drop", mesh, material, tip);
        tear.localScale = new Vector3(height * .50f, height, height * .50f);
    }

    private static void AddLight(Transform parent, Vector3 position, Color color, float intensity, float range)
    {
        var transform = Group(parent, "Tear group glow");
        transform.localPosition = position;
        var light = transform.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    private static Material Finish(string folder, string name, Color color, float metallic, float smoothness)
    {
        string path = $"{folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("The URP Lit shader is required for the chandelier.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Mesh TearMesh(string folder)
    {
        const int sides = 16;
        float[] radii = { .007f, .12f, .23f, .38f, .49f, .50f, .37f, .18f, .007f };
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        for (int ring = 0; ring < radii.Length; ring++)
        {
            float y = -ring / (float)(radii.Length - 1);
            for (int side = 0; side < sides; side++)
            {
                float angle = 2f * Mathf.PI * side / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radii[ring], y, Mathf.Sin(angle) * radii[ring]));
                if (ring == 0)
                    continue;

                int current = ring * sides + side;
                int next = ring * sides + (side + 1) % sides;
                int upper = current - sides;
                int upperNext = next - sides;
                indices.AddRange(new[] { upper, upperNext, current, current, upperNext, next });
            }
        }

        string path = folder + "/Chandelier Tear.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = !mesh;
        if (create)
            mesh = new Mesh { name = "Chandelier Tear" };
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (create)
            AssetDatabase.CreateAsset(mesh, path);
        else
            EditorUtility.SetDirty(mesh);
        return mesh;
    }
}
