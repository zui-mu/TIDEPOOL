using System;
using System.Linq;
using TidePool.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

internal static class SpiralBathhouseLetterAuthoring
{
    private const string RootName = "Bathhouse Entrance Letter";
    private const string Text = "Please let me cry.";

    internal static PoolLetterPickup Install(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var player = roots.Select(root => root.GetComponent<PlayerMovement>()).Single(movement => movement);
        var geometry = roots.Single(root => root.name == "Spiral Bathhouse Geometry").transform;
        var floor = geometry.Find("Shaft Floor").GetComponent<MeshCollider>();
        Physics.SyncTransforms();
        Vector3 from = floor.bounds.center;
        from.y = floor.bounds.max.y + .5f;
        if (!floor.Raycast(new Ray(from, Vector3.down), out RaycastHit tile, 1f))
            throw new InvalidOperationException("The center of the bathhouse floor must support the letter.");

        var existing = roots.SingleOrDefault(root => root.name == RootName);
        if (existing && !existing.GetComponent<PoolLetterPickup>())
            throw new InvalidOperationException($"The name {RootName} belongs to another object.");
        var rootObject = existing ? existing : new GameObject(RootName);
        if (!existing) SceneManager.MoveGameObjectToScene(rootObject, scene);
        rootObject.transform.SetPositionAndRotation(tile.point + Vector3.up * .018f, Quaternion.identity);
        var letter = rootObject.GetComponent<PoolLetterPickup>();
        if (!letter) letter = rootObject.AddComponent<PoolLetterPickup>();
        if (!letter.envelopeVisual || !letter.revealLight)
            CopyAppearance(letter);
        letter.ConfigureStandalone(player, letter.envelopeVisual, letter.revealLight, Text);
        EditorSceneManager.MarkSceneDirty(scene);
        return letter;
    }

    private static void CopyAppearance(PoolLetterPickup letter)
    {
        Scene source = SceneManager.GetSceneByPath(SettingsHost.PoolScene);
        bool openedHere = !source.isLoaded;
        if (openedHere)
            source = EditorSceneManager.OpenScene(SettingsHost.PoolScene, OpenSceneMode.Additive);
        try
        {
            var original = source.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PoolLetterPickup>(true))
                .Single();
            if (!original.envelopeVisual || !original.revealLight)
                throw new InvalidOperationException("The first pool's envelope and letter glint are required.");
            if (!letter.envelopeVisual)
            {
                letter.envelopeVisual = Object.Instantiate(original.envelopeVisual, letter.transform, false);
                letter.envelopeVisual.name = original.envelopeVisual.name;
                letter.pickupDistance = original.pickupDistance;
            }
            if (!letter.revealLight)
            {
                letter.revealLight = Object.Instantiate(original.revealLight, letter.transform, false);
                letter.revealLight.name = original.revealLight.name;
            }
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(source, true);
        }
    }
}
