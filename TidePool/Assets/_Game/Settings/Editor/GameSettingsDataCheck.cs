using UnityEditor;
using UnityEngine;

namespace TidePool.Settings.Editor
{
    public static class GameSettingsDataCheck
    {
        [MenuItem("Tools/TidePool/Settings/Check Settings Data")]
        public static void Run()
        {
            GameSettingsDataTests.Check();
            Debug.Log("GameSettingsDataCheck PASS");
        }
    }
}
