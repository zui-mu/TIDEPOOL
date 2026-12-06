using System;
using System.Linq;
using TidePool.GiantHand.AutoGrasp;
using TidePool.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace TidePool.GiantHand.Editor
{
    public static class GiantHandGrabFeedbackAuthoring
    {
        internal const string ImpactPath = "Assets/_Game/Audio/GiantHand/GiantHand_GripImpact.ogg";

        public static void ApplyBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the batch Editor to install grab feedback.");
            var scene = EditorSceneManager.OpenScene(SettingsHost.PoolScene);
            var nodes = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            var grasp = nodes.Select(node => node.GetComponent<GraspController>()).Single(component => component);
            var pool = nodes.Select(node => node.GetComponent<PoolWaterCycle>()).Single(component => component);
            var view = nodes.Select(node => node.GetComponent<CameraFollow>()).Single(component => component);
            var impact = AssetDatabase.LoadAssetAtPath<AudioClip>(ImpactPath);
            var mixer = Resources.Load<AudioMixer>(GameSettingsRuntime.MixerResource);
            var effects = mixer ? mixer.FindMatchingGroups("Master/Effects").SingleOrDefault() : null;
            if (!impact || !effects) throw new InvalidOperationException("The impact clip and Effects mixer are required.");

            const string nodeName = "GiantHand Grab Feedback";
            var existing = grasp.transform.Find(nodeName);
            var host = existing ? existing.gameObject : new GameObject(nodeName);
            host.transform.SetParent(grasp.transform, false);
            if (!host.TryGetComponent(out GiantHandGrabFeedback feedback))
                feedback = host.AddComponent<GiantHandGrabFeedback>();
            if (!host.TryGetComponent(out AudioSource audio))
                audio = host.AddComponent<AudioSource>();
            audio.outputAudioMixerGroup = effects;
            audio.playOnAwake = false;
            audio.spatialBlend = .72f;
            audio.minDistance = 2.3f;
            audio.maxDistance = 24f;
            audio.volume = .80f;
            EditorUtility.SetDirty(audio);

            using (var bindings = new SerializedObject(feedback))
            {
                bindings.FindProperty("pool").objectReferenceValue = pool;
                bindings.FindProperty("view").objectReferenceValue = view;
                bindings.FindProperty("source").objectReferenceValue = audio;
                bindings.FindProperty("impact").objectReferenceValue = impact;
                bindings.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var config = new SerializedObject(grasp))
            {
                config.FindProperty("feedback").objectReferenceValue = feedback;
                config.FindProperty("sampleInterval").floatValue = 1.5f;
                config.FindProperty("reachTime").floatValue = 1f;
                config.FindProperty("wrapTime").floatValue = 1.4f;
                config.FindProperty("liftTime").floatValue = .375f;
                config.FindProperty("holdTime").floatValue = .5f;
                config.FindProperty("lowerTime").floatValue = .6f;
                config.FindProperty("openTime").floatValue = 1.2f;
                config.FindProperty("returnTime").floatValue = .9f;
                config.FindProperty("restTime").floatValue = .375f;
                config.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the pool scene.");
        }
    }
}
