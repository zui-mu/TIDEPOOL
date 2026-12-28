using System;
using System.IO;
using System.Linq;
using TidePool.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class OfflineWindowsBuild
{
    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("TIDEPOOL_OFFLINE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output) || !Path.IsPathFullyQualified(output))
            throw new BuildFailedException("Set TIDEPOOL_OFFLINE_OUTPUT to a new absolute directory.");
        output = Path.GetFullPath(output);
        if (Directory.Exists(output) || File.Exists(output))
            throw new BuildFailedException($"Offline build destination already exists: {output}");

        string[] scenes = { GameScenes.Login, GameScenes.Pool, GameScenes.Bathhouse };
        var enabled = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path);
        if (!enabled.SequenceEqual(scenes))
            throw new BuildFailedException("Expected the main menu, pool and bathhouse in build order.");

        // Unity packs Resources even when the offline player never calls Resources.Load.
        if (AssetDatabase.GetAllAssetPaths().Any(path =>
            path.IndexOf("/Resources/TidePoolSettings/LocalSoundtrack/", StringComparison.OrdinalIgnoreCase) >= 0))
            throw new BuildFailedException("Use a checkout without local soundtrack assets.");

        Directory.CreateDirectory(output);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(output, "TidePool.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CompressWithLz4HC,
            extraScriptingDefines = new[] { "TIDEPOOL_OFFLINE" }
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Offline Windows build {report.summary.result}.");

        foreach (string file in new[] { "TidePool.exe", "UnityPlayer.dll", "TidePool_Data/boot.config" })
        {
            var info = new FileInfo(Path.Combine(output, file));
            if (!info.Exists || info.Length == 0)
                throw new BuildFailedException($"Missing or empty player file: {info.FullName}");
        }
        Debug.Log($"TidePool offline Windows build succeeded: {report.summary.outputPath}");
    }
}
