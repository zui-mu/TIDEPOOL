using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class SpiralLookdevAuthoring
{
    private const string Folder = "Assets/_Game/Bathhouse/Spiral/Lookdev";
    private const string Original = "Assets/_Game/Bathhouse/Spiral/Generated";
    private const string ReflectionPath = Folder + "/Sample Reflection.exr";

    [MenuItem("Tools/TidePool/Apply Spiral Bathhouse Lookdev Sample")]
    private static void ApplyFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            ApplyBatch();
    }

    public static void ApplyBatch()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Save open scenes and leave Play Mode before applying the sample.");

        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var existing = roots.SingleOrDefault(item => item.name == SpiralLookdevPreview.SampleName);
        var geometry = roots.Single(item => item.name == "Spiral Bathhouse Geometry").transform;
        var chandelier = roots.Single(item => item.name == "Eye Tear Chandelier").transform;
        var eye = chandelier.Find(SpiralLookdevPreview.MainEye).GetComponent<MeshRenderer>();
        var wall = geometry.Find("Shaft Wall").GetComponent<MeshRenderer>();
        var stairs = geometry.Find("Spiral Stair Treads").GetComponent<MeshRenderer>();
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), Path.GetFileName(Folder));

        if (existing) Object.DestroyImmediate(existing);
        var sample = new GameObject(SpiralLookdevPreview.SampleName).transform;
        eye.sharedMaterial = SpiralLookdevEye.Build(Folder, eye);
        wall.sharedMaterial = OriginalMaterial("Shaft Glaze");
        stairs.sharedMaterial = OriginalMaterial("Stair Ceramic");
        ApplyStrand(chandelier, eye.transform.position);
        SpiralLookdevPlumbing.Build(sample, Folder);
        var key = AddLighting(sample, chandelier, eye.transform.position);

        var reflection = BakeReflection(sample, geometry, chandelier, eye.transform);
        wall.sharedMaterial = WetMaterial("Shaft Glaze", "Wet Shaft Glaze", new Vector4(-.18f, 2.50f, .11f, .26f));
        stairs.sharedMaterial = WetMaterial("Stair Ceramic", "Wet Stair Ceramic", new Vector4(-.19f, .24f, .11f, .055f));
        AssignReflection(wall.sharedMaterial, reflection, key.transform.position);
        AssignReflection(stairs.sharedMaterial, reflection, key.transform.position);

        RequireSample(scene);
        AssetDatabase.SaveAssetIfDirty(eye.sharedMaterial);
        AssetDatabase.SaveAssetIfDirty(wall.sharedMaterial);
        AssetDatabase.SaveAssetIfDirty(stairs.sharedMaterial);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("Could not save the spiral bathhouse sample.");
        Debug.Log("SPIRAL LOOKDEV SAMPLE SAVED");
    }

    public static void Check()
    {
        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath, OpenSceneMode.Single);
        RequireSample(scene);
        SpiralBathhousePathCheck.Run();
        Debug.Log("SPIRAL LOOKDEV SAMPLE CHECK PASSED");
    }

    private static void RequireSample(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var sample = roots.Single(item => item.name == SpiralLookdevPreview.SampleName);
        var probe = sample.GetComponentInChildren<ReflectionProbe>();
        if (!probe || !probe.customBakedTexture || sample.GetComponentsInChildren<Collider>(true).Length != 0)
            throw new InvalidOperationException("The sample needs its baked reflection and decorative-only geometry.");
        var hero = roots.Single(item => item.name == "Eye Tear Chandelier").transform.Find(SpiralLookdevPreview.MainEye);
        if (!hero || hero.GetComponent<MeshFilter>().sharedMesh != AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/_Game/WallEye/Meshes/PR_WallEye_Globe.asset") ||
            !AssetDatabase.GetAssetPath(hero.GetComponent<MeshRenderer>().sharedMaterial).StartsWith(Folder, StringComparison.Ordinal))
            throw new InvalidOperationException("The sample must apply to the original hero eye and globe mesh.");

        var geometry = roots.Single(item => item.name == "Spiral Bathhouse Geometry").transform;
        foreach (string name in new[] { "Shaft Wall", "Spiral Stair Treads" })
        {
            Material glaze = geometry.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
            if (!glaze.IsKeywordEnabled("_WET_SAMPLE_ON") || glaze.GetFloat("_WetSampleStrength") < .99f ||
                glaze.GetVector("_WetSampleSector").y <= 0f ||
                glaze.GetTexture("_WetSampleReflection") != probe.customBakedTexture)
                throw new InvalidOperationException($"Wet-look settings were not retained on {name}: " +
                    $"material {glaze.name}, keyword {glaze.IsKeywordEnabled("_WET_SAMPLE_ON")}, " +
                    $"strength {glaze.GetFloat("_WetSampleStrength")}, sector {glaze.GetVector("_WetSampleSector")}, " +
                    $"reflection matches {glaze.GetTexture("_WetSampleReflection") == probe.customBakedTexture}");
        }
    }

    private static Material WetMaterial(string source, string destination, Vector4 heights)
    {
        Material material = CopyMaterial(source, destination);
        float first = SpiralBathhouseGeometry.StepAngle(SpiralLookdevPreview.FirstStep);
        float end = SpiralBathhouseGeometry.StepAngle(SpiralLookdevPreview.LastStep + 1);
        material.SetFloat("_WetSampleEnabled", 1f);
        material.EnableKeyword("_WET_SAMPLE_ON");
        material.SetFloat("_WetSampleStrength", 1f);
        material.SetVector("_WetSampleSector", new Vector4(first, end - first,
            SpiralLookdevPreview.FirstStep * SpiralBathhouseGeometry.Rise,
            SpiralBathhouseGeometry.Rise * SpiralBathhouseGeometry.StepsPerTurn / (2f * Mathf.PI)));
        material.SetVector("_WetSampleHeight", heights);
        // These combined meshes retain their original ambient reflection outside the authored sector.
        material.DisableKeyword("_REFLECTION_PROBE_BLENDING");
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    private static void ApplyStrand(Transform chandelier, Vector3 eyePosition)
    {
        var strand = chandelier.Find("Hanging strands").GetComponentsInChildren<MeshRenderer>()
            .OrderBy(item => (new Vector2(item.transform.position.x, item.transform.position.z) -
                new Vector2(eyePosition.x, eyePosition.z)).sqrMagnitude).First();
        Material finish = CopyMaterial("Chandelier soft white strands", "Hero Eye Soft Strand");
        finish.SetColor("_GlowColor", new Color(.49f, .53f, .59f, 1f));
        strand.sharedMaterial = finish;
        EditorUtility.SetDirty(finish);
        AssetDatabase.SaveAssetIfDirty(finish);
    }

    private static Light AddLighting(Transform sample, Transform chandelier, Vector3 eyePosition)
    {
        Light nearby = chandelier.Find("Light from tear groups").GetComponentsInChildren<Light>()
            .OrderBy(item => (item.transform.position - eyePosition).sqrMagnitude).First();
        nearby.range = 9.5f;

        float angle = SpiralBathhouseGeometry.StepAngle(SpiralLookdevPreview.EyeStep);
        Vector3 position = SpiralBathhouseGeometry.Polar(4.65f, angle + .54f, eyePosition.y + .92f);
        Vector3 focus = SpiralBathhouseGeometry.Polar(6.60f, angle - .21f, eyePosition.y - .20f);
        var key = new GameObject("Warm grazing light").AddComponent<Light>();
        key.transform.SetParent(sample, false);
        key.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        key.type = LightType.Spot;
        key.color = new Color(1f, .86f, .80f, 1f);
        key.intensity = 18f;
        key.range = 8f;
        key.innerSpotAngle = 32f;
        key.spotAngle = 67f;
        key.shadows = LightShadows.None;
        return key;
    }

    private static ReflectionProbe BakeReflection(Transform sample, Transform geometry, Transform chandelier, Transform eye)
    {
        var probe = new GameObject("Baked sample reflection").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(sample, false);
        probe.transform.position = eye.position + Vector3.up * .35f;
        probe.mode = ReflectionProbeMode.Custom;
        probe.resolution = 128;
        probe.hdr = true;
        probe.boxProjection = true;
        probe.size = new Vector3(6f, 3.5f, 6f);
        probe.blendDistance = .7f;
        probe.intensity = .65f;
        probe.nearClipPlane = .08f;
        probe.farClipPlane = 22f;
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = new Color(.09f, .054f, .075f);

        var meshes = geometry.GetComponentsInChildren<MeshRenderer>()
            .Concat(sample.GetComponentsInChildren<MeshRenderer>())
            .Concat(chandelier.Find("Pearl tear lights").GetComponentsInChildren<MeshRenderer>())
            .Select(renderer => renderer.gameObject).Distinct().ToArray();
        var originalFlags = meshes.Select(GameObjectUtility.GetStaticEditorFlags).ToArray();
        try
        {
            for (int i = 0; i < meshes.Length; i++)
                GameObjectUtility.SetStaticEditorFlags(meshes[i], originalFlags[i] | StaticEditorFlags.ReflectionProbeStatic);
            if (!Lightmapping.BakeReflectionProbe(probe, ReflectionPath))
                throw new IOException("The sample reflection probe did not bake.");
        }
        finally
        {
            for (int i = 0; i < meshes.Length; i++)
                GameObjectUtility.SetStaticEditorFlags(meshes[i], originalFlags[i]);
        }

        AssetDatabase.ImportAsset(ReflectionPath, ImportAssetOptions.ForceSynchronousImport);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
        if (!probe.customBakedTexture)
            throw new InvalidOperationException("The baked sample reflection is not a cubemap.");
        return probe;
    }

    private static void AssignReflection(Material material, ReflectionProbe probe, Vector3 key)
    {
        material.SetTexture("_WetSampleReflection", probe.customBakedTexture);
        material.SetVector("_WetSampleReflectionHDR", probe.textureHDRDecodeValues);
        material.SetFloat("_WetSampleReflectionStrength", .72f);
        material.SetVector("_WetSampleKey", new Vector4(key.x, key.y, key.z, .94f));
        EditorUtility.SetDirty(material);
    }

    private static Material OriginalMaterial(string source)
    {
        var original = AssetDatabase.LoadAssetAtPath<Material>(Original + "/" + source + ".mat");
        if (!original) throw new InvalidOperationException("Missing spiral material " + source);
        return original;
    }

    private static Material CopyMaterial(string source, string destination)
    {
        var original = OriginalMaterial(source);
        string path = Folder + "/" + destination + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(original) { name = destination };
            AssetDatabase.CreateAsset(material, path);
        }
        material.CopyPropertiesFromMaterial(original);
        return material;
    }
}
