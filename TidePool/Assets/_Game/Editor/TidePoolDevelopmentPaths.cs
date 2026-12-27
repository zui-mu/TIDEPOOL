using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Local editor output stays outside both imported assets and versioned evidence.
[InitializeOnLoad]
public static class TidePoolDevelopmentPaths
{
    public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Editor"));

    public static string Folder(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) ||
            name.IndexOfAny(new[] {'/', '\\'}) >= 0 || name == "." || name == "..")
            throw new ArgumentException("Expected one development folder name", nameof(name));
        string path = Path.Combine(Root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    static TidePoolDevelopmentPaths()
    {
        EditorApplication.delayCall += WriteHealth;
    }

    static void WriteHealth()
    {
        Scene scene = SceneManager.GetActiveScene();
        var roots = scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : Array.Empty<GameObject>();
        int missing = roots.Sum(root => root.GetComponentsInChildren<Transform>(true)
            .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
        string[] lines = {
            "Imported=" + DateTime.Now.ToString("s"),
            "Project=" + Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
            "EditorOutput=" + Root,
            "Scene=" + scene.path,
            "Playing=" + EditorApplication.isPlaying,
            "SceneDirty=" + scene.isDirty,
            "MissingScripts=" + missing,
            "Note=Editor domain loaded."
        };
        File.WriteAllLines(Path.Combine(Folder("Diagnostics"), "unity-health.txt"), lines);
    }
}
