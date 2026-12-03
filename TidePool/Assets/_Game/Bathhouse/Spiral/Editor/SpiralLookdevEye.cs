using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class SpiralLookdevEye
{
    private const string SourceMap = "Assets/_Game/Bathhouse/Spiral/Generated/Chandelier Pupil Pomegranate.png";
    private const string Globe = "Assets/_Game/WallEye/Meshes/PR_WallEye_Globe.asset";
    private const string SurfaceNormal = "Assets/_Game/WallEye/WallEye_Normal.png";
    private const int SourceSize = 2048;
    private const int MapSize = SourceSize / 2;

    internal static Material Build(string folder, MeshRenderer eye)
    {
        if (!eye || !eye.TryGetComponent(out MeshFilter globe) ||
            globe.sharedMesh != AssetDatabase.LoadAssetAtPath<Mesh>(Globe))
            throw new InvalidOperationException("The hero eye requires the original WallEye globe and UV layout.");

        var shader = Shader.Find("Universal Render Pipeline/Complex Lit");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(SurfaceNormal);
        if (!shader || !normal)
            throw new InvalidOperationException("The hero eye requires the URP Complex Lit shader and WallEye surface normal.");

        var albedo = BuildAlbedo(folder);
        string path = folder + "/Porcelain Hero Eye.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader) { name = "Porcelain Hero Eye" };
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = shader;
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", albedo);
        material.SetTexture("_BumpMap", normal);
        material.SetFloat("_BumpScale", .28f);
        material.SetFloat("_WorkflowMode", 1f);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", .61f);
        material.SetFloat("_ClearCoat", 1f);
        material.SetFloat("_ClearCoatMask", .86f);
        material.SetFloat("_ClearCoatSmoothness", .91f);
        material.SetColor("_EmissionColor", Color.black);
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_CLEARCOAT");
        material.DisableKeyword("_CLEARCOATMAP");
        material.DisableKeyword("_SPECULAR_SETUP");
        material.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D BuildAlbedo(string folder)
    {
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Texture2D result = null;
        try
        {
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(SourceMap)) ||
                source.width != SourceSize || source.height != SourceSize)
                throw new InvalidOperationException("The hero eye's base map no longer matches its UV bands.");

            var pixels = RefinishPixels(source.GetPixels32());
            result = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, true)
            {
                name = "Porcelain Hero Eye Albedo",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            result.SetPixels32(pixels);
            result.Apply(true);
            EditorUtility.CompressTexture(result, TextureFormat.DXT5, TextureCompressionQuality.Best);

            string path = folder + "/Porcelain Hero Eye Albedo.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(result, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(result, path);
            var created = result;
            result = null;
            return created;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(source);
            if (result)
                UnityEngine.Object.DestroyImmediate(result);
        }
    }

    private static Color32[] RefinishPixels(Color32[] source)
    {
        var pixels = new Color32[MapSize * MapSize];
        var fibers = new float[MapSize];
        for (int x = 0; x < MapSize; x++)
        {
            float angle = 2f * Mathf.PI * x / MapSize;
            fibers[x] = .48f * Mathf.Sin(117f * angle + .8f * Mathf.Sin(31f * angle)) +
                .34f * Mathf.Sin(183f * angle + Mathf.Sin(61f * angle)) +
                .18f * Mathf.Sin(277f * angle);
        }

        // Vertical UV bands run from the pupil at the bottom of the source PNG to the back of the eye.
        for (int y = 0; y < MapSize; y++)
        {
            int row = SourceSize - 1 - 2 * y;
            int from = 2 * y * SourceSize;
            int to = y * MapSize;
            float sclera = Ramp(135, 195, row) * (1f - Ramp(1240, 1290, row));
            float iris = Ramp(1305, 1370, row) * (1f - Ramp(1860, 1925, row));
            float radial = Mathf.InverseLerp(1310, 1925, row);
            int fiberOffset = Mathf.RoundToInt(8f * Mathf.Sin(3.8f * radial) + 3f * Mathf.Sin(16f * radial));
            for (int x = 0; x < MapSize; x++)
            {
                int pixel = from + 2 * x;
                Color color = Mean(source[pixel], source[pixel + 1],
                    source[pixel + SourceSize], source[pixel + SourceSize + 1]);

                if (sclera > 0f)
                {
                    float porcelain = .47f + .59f * color.grayscale;
                    // Reuse the painted capillaries and soften them by bringing the adjoining tissue up in value.
                    float blush = Mathf.Max(0f, color.r - color.g - .078f) * .39f;
                    Color enamel = new Color(porcelain + .035f, porcelain - .008f - blush,
                        porcelain - .032f - blush * .69f, color.a);
                    color = Color.Lerp(color, enamel, sclera);
                }
                else if (iris > 0f)
                {
                    int fiberIndex = (x + fiberOffset + MapSize) % MapSize;
                    float fibersStrength = fibers[fiberIndex] * .060f;
                    Color rose = new Color(color.r * .94f + .113f + fibersStrength,
                        color.g * .96f + .052f + fibersStrength * .61f,
                        color.b * .89f + .075f + fibersStrength * .71f, color.a);
                    color = Color.Lerp(color, rose, iris);
                }

                pixels[to + x] = color;
            }
        }
        return pixels;
    }

    private static float Ramp(float start, float end, float value)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
    }

    private static Color Mean(Color a, Color b, Color c, Color d)
    {
        return (a + b + c + d) * .25f;
    }
}
