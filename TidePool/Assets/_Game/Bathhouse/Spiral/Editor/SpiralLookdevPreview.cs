using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SpiralLookdevPreview
{
    internal const string SampleName = "Spiral Lookdev Sample";
    internal const string MainEye = "WallEye pendant 05";
    internal const int FirstStep = 46;
    internal const int LastStep = 56;
    internal const int EyeStep = 52;

    public static void RunBefore() => CapturePair("before", false);
    public static void RunAfter() => CapturePair("after", true);

    private static void CapturePair(string phase, bool installed)
    {
        if (EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save the active scene before rendering the comparison.");

        var scene = EditorSceneManager.OpenScene(SpiralBathhouseAuthoring.ScenePath, OpenSceneMode.Single);
        if (scene.GetRootGameObjects().Any(root => root.name == SampleName) != installed)
            throw new InvalidOperationException("The loaded scene does not match the requested comparison phase.");

        Camera camera = Camera.main;
        Transform eye = scene.GetRootGameObjects().Single(root => root.name == "Eye Tear Chandelier")
            .transform.Find(MainEye);
        if (!camera || !eye)
            throw new InvalidOperationException("The sample needs the existing third-person camera and main eye.");

        string output = Environment.GetEnvironmentVariable("TIDEPOOL_SPIRAL_LOOKDEV_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            output = "Logs/SpiralBathhouse/Lookdev";
        Directory.CreateDirectory(output);
        camera.enabled = false;

        float lower = SpiralBathhouseGeometry.StepAngle(FirstStep);
        Vector3 stairs = SpiralBathhouseGeometry.Polar(6f, lower, FirstStep * SpiralBathhouseGeometry.Rise + 1.6f);
        Vector3 focus = Vector3.Lerp(eye.position, new Vector3(0f, 4.6f, 0f), .24f);
        SaveView(camera, stairs, focus, 87f, Path.Combine(output, phase + "-stairs.png"));

        float approach = SpiralBathhouseGeometry.StepAngle(EyeStep) - .62f;
        Vector3 viewpoint = SpiralBathhouseGeometry.Polar(5.9f, approach, eye.position.y - .28f);
        SaveView(camera, viewpoint, eye.position, 67f, Path.Combine(output, phase + "-eye.png"));
    }

    private static void SaveView(Camera camera, Vector3 position, Vector3 focus, float fieldOfView, string path)
    {
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        camera.fieldOfView = fieldOfView;
        var target = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            Debug.Log("SPIRAL LOOKDEV VIEW " + path);
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
