using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class SpiralBathhousePupils
{
    private const string OriginalFolder = "Assets/_Game/WallEye/";
    private const int TextureSize = 2048;
    // UV0 wraps each horizontal row around the globe. These are PNG rows counted from the top.
    private const int IrisStart = 1288;
    private const int IrisOuterFade = 1336;
    private const int IrisInnerFade = 1880;
    private const int PupilBlendStart = 1928;
    private const int PupilBlendEnd = 1933;
    private const int PupilCenter = 1995;
    private const int PupilPaddingEnd = 2005;

    internal static Transform Apply(Transform chandelier, string folder, bool refreshMaps = false)
    {
        var globe = AssetDatabase.LoadAssetAtPath<Mesh>(OriginalFolder + "Meshes/PR_WallEye_Globe.asset");
        var original = AssetDatabase.LoadAssetAtPath<Material>(OriginalFolder + "IrisAndCornea.mat");
        if (!globe || !original)
            throw new InvalidOperationException("Missing the original WallEye globe or material.");

        var eyes = chandelier.GetComponentsInChildren<MeshFilter>()
            .Where(filter => filter.sharedMesh == globe)
            .OrderByDescending(filter => filter.transform.localScale.x)
            .ToArray();
        if (eyes.Length == 0)
            throw new InvalidOperationException("There are no WallEye globes on the chandelier.");

        Color32 accentCenter = new Color32(70, 15, 26, 255);
        Color32 accentEdge = new Color32(132, 27, 48, 255);
        Color32 darkCenter = new Color32(45, 11, 21, 255);
        Color32 darkEdge = new Color32(86, 18, 34, 255);

        Material accent = CreateMaterial(folder, "Chandelier Pupil Pomegranate", original, accentCenter, accentEdge, refreshMaps);
        Material dark = CreateMaterial(folder, "Chandelier Pupil Dark Red", original, darkCenter, darkEdge, refreshMaps);
        for (int index = 0; index < eyes.Length; index++)
            eyes[index].GetComponent<MeshRenderer>().sharedMaterial = index == 0 ? accent : dark;

        return eyes[0].transform;
    }

    private static Material CreateMaterial(string folder, string name, Material original, Color32 center, Color32 edge,
        bool refreshMap)
    {
        var texture = EyeMap($"{folder}/{name}.png", center, edge, refreshMap);
        string path = $"{folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(original) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        material.CopyPropertiesFromMaterial(original);
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
        material.SetTexture("_EmissionMap", texture);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D EyeMap(string path, Color32 center, Color32 edge, bool refresh)
    {
        var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (imported && !refresh)
            return imported;

        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            string sourcePath = OriginalFolder + "WallEye_BaseColor.png";
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(sourcePath)) ||
                source.width != TextureSize || source.height != TextureSize)
                throw new InvalidOperationException("The original WallEye texture no longer matches its pupil UV layout.");

            Color32[] pixels = source.GetPixels32();
            int centerRow = (TextureSize - 1 - PupilCenter) * TextureSize;
            Color32 anchor = pixels[centerRow + TextureSize / 2];
            if (anchor.r > 10 || anchor.g > 10 || anchor.b > 10)
                throw new InvalidOperationException("The original WallEye pupil does not match the color mask.");

            TintIris(pixels);
            for (int row = PupilBlendStart; row <= PupilPaddingEnd; row++)
            {
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PupilBlendStart - 1, PupilBlendEnd, row));
                float radial = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PupilCenter, PupilBlendEnd, row));
                Color32 red = Color32.Lerp(center, edge, radial);
                int offset = (TextureSize - 1 - row) * TextureSize;
                for (int x = 0; x < TextureSize; x++)
                {
                    int index = offset + x;
                    Color32 previous = pixels[index];
                    if (previous.r == 0 && previous.g == 0 && previous.b == 0)
                        continue;

                    red.a = previous.a;
                    pixels[index] = Color32.Lerp(previous, red, blend);
                }
            }
            source.SetPixels32(pixels);
            source.Apply(false);
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(source));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(source);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        if (imported)
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = true;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.wrapModeU = TextureWrapMode.Repeat;
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.wrapModeW = TextureWrapMode.Repeat;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void TintIris(Color32[] pixels)
    {
        // UV0 V measures distance from the front pole. The iris occupies whole rows.
        for (int row = IrisStart + 1; row < PupilBlendStart - 1; row++)
        {
            float outer = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(IrisStart, IrisOuterFade, row));
            float inner = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(IrisInnerFade, PupilBlendStart - 1, row));
            float blend = outer * inner;
            int offset = (TextureSize - 1 - row) * TextureSize;
            for (int x = 0; x < TextureSize; x++)
            {
                Color32 color = pixels[offset + x];
                float luminance = (.2126f * color.r + .7152f * color.g + .0722f * color.b) / 255f;
                Color32 rose = new Color(.16f + .94f * luminance, .06f + .79f * luminance,
                    .10f + .87f * luminance, color.a / 255f);
                pixels[offset + x] = Color32.Lerp(color, rose, blend);
            }
        }
    }
}
