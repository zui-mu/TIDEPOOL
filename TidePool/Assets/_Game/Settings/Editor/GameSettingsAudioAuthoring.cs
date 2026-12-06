using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace TidePool.Settings.Editor
{
    public static class GameSettingsAudioAuthoring
    {
        private const string ResourceRoot = "Assets/_Game/Settings/Resources";
        private const string MixerDirectory = ResourceRoot + "/TidePoolSettings";
        private const string MixerPath = MixerDirectory + "/GameAudio.mixer";
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static;

        public static void EnsureAssets()
        {
            EnsureDirectory("Assets/_Game/Settings", "Resources");
            EnsureDirectory(ResourceRoot, "TidePoolSettings");

            // Unity has no public editor API for building the hierarchy of an AudioMixer.
            // Reflect the editor API used by Unity's mixer window and keep the saved asset
            // usable through UnityEngine.Audio alone in the player.
            Type controller = typeof(EditorWindow).Assembly.GetType("UnityEditor.Audio.AudioMixerController", true);
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (!mixer)
                mixer = (AudioMixer)Call(controller, null, "CreateMixerControllerAtPath", MixerPath);

            var master = (AudioMixerGroup)controller.GetProperty("masterGroup", Members).GetValue(mixer);
            AudioMixerGroup music = FindOrCreate(controller, mixer, master, "Music");
            AudioMixerGroup effects = FindOrCreate(controller, mixer, master, "Effects");

            var parameterProperty = controller.GetProperty("exposedParameters", Members);
            Type parameterType = parameterProperty.PropertyType.GetElementType();
            Array parameters = (Array)parameterProperty.GetValue(mixer) ?? Array.CreateInstance(parameterType, 0);
            if (!HasParameter(parameters, GameSettingsRuntime.MasterParameter) ||
                !HasParameter(parameters, GameSettingsRuntime.MusicParameter) ||
                !HasParameter(parameters, GameSettingsRuntime.EffectsParameter))
            {
                var updated = Array.CreateInstance(parameterType, parameters.Length + 3);
                Array.Copy(parameters, updated, parameters.Length);
                int count = parameters.Length;
                AddParameter(updated, ref count, master, GameSettingsRuntime.MasterParameter);
                AddParameter(updated, ref count, music, GameSettingsRuntime.MusicParameter);
                AddParameter(updated, ref count, effects, GameSettingsRuntime.EffectsParameter);
                var exact = Array.CreateInstance(parameterType, count);
                Array.Copy(updated, exact, count);
                parameterProperty.SetValue(mixer, exact);
                EditorUtility.SetDirty(mixer);
            }

            EnsureGroupView(controller, mixer, master, music, effects);
            AssetDatabase.SaveAssetIfDirty(mixer);
        }

        private static AudioMixerGroup FindOrCreate(Type controller, AudioMixer mixer, AudioMixerGroup master, string name)
        {
            foreach (AudioMixerGroup group in mixer.FindMatchingGroups("Master/" + name))
            {
                if (group.name == name)
                    return group;
            }
            AudioMixerGroup created = null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(MixerPath))
            {
                if (asset is AudioMixerGroup candidate && candidate.name == name)
                {
                    created = candidate;
                    break;
                }
            }
            if (!created)
                created = (AudioMixerGroup)Call(controller, mixer, "CreateNewGroup", name, false);
            Call(controller, mixer, "AddChildToParent", created, master);
            EditorUtility.SetDirty(master);
            EditorUtility.SetDirty(mixer);
            return created;
        }

        private static void EnsureGroupView(Type controller, AudioMixer mixer, params AudioMixerGroup[] groups)
        {
            // A mixer created in batch mode can have no active view. Seed its saved
            // view directly so authoring does not depend on the mixer window being open.
            var viewsProperty = controller.GetProperty("views", Members);
            var views = (Array)viewsProperty.GetValue(mixer);
            Type viewType = viewsProperty.PropertyType.GetElementType();
            object firstView;
            if (views == null || views.Length == 0)
            {
                views = Array.CreateInstance(viewType, 1);
                firstView = Activator.CreateInstance(viewType);
                viewType.GetField("name", Members).SetValue(firstView, "View");
            }
            else
                firstView = views.GetValue(0);

            var groupIdsField = viewType.GetField("guids", Members);
            var previous = (Array)groupIdsField.GetValue(firstView);
            var groupIds = Array.CreateInstance(groupIdsField.FieldType.GetElementType(), groups.Length);
            bool changed = previous == null || previous.Length != groups.Length;
            for (int i = 0; i < groups.Length; i++)
            {
                object id = groups[i].GetType().GetProperty("groupID", Members).GetValue(groups[i]);
                groupIds.SetValue(id, i);
                if (!changed && !id.Equals(previous.GetValue(i)))
                    changed = true;
            }
            if (!changed)
                return;

            groupIdsField.SetValue(firstView, groupIds);
            views.SetValue(firstView, 0);
            viewsProperty.SetValue(mixer, views);
            EditorUtility.SetDirty(mixer);
        }

        private static bool HasParameter(Array parameters, string name)
        {
            foreach (object parameter in parameters)
            {
                if (parameter != null && name == (string)parameter.GetType().GetField("name", Members).GetValue(parameter))
                    return true;
            }
            return false;
        }

        private static void AddParameter(Array parameters, ref int count, AudioMixerGroup group, string name)
        {
            if (HasParameter(parameters, name))
                return;
            Type parameterType = parameters.GetType().GetElementType();
            object definition = Activator.CreateInstance(parameterType);
            parameterType.GetField("name", Members).SetValue(definition, name);
            parameterType.GetField("guid", Members).SetValue(definition, Call(group.GetType(), group, "GetGUIDForVolume"));
            parameters.SetValue(definition, count++);
        }

        private static object Call(Type type, object instance, string method, params object[] arguments)
        {
            return type.GetMethod(method, Members).Invoke(instance, arguments);
        }

        private static void EnsureDirectory(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
