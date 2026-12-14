using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AbstractOcclusion.WebGpuWater;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Keep the existing preview menu, batch entry points and output locations.
//泳池大厅验证快照与运行截图
public static class PoolHallExpansionEditor
{
    //快照和截图的输出目录
    static string OutputRoot => TidePoolDevelopmentPaths.Folder("unity_hall_expansion");

    //检查场景里是否有生成快照所需的对象
    [MenuItem("Tools/TidePool/Write Validation Snapshot", true)]
    static bool CanWriteSnapshot()
    {
        return GameObject.Find("Frame (WaterVolume)") && GameObject.Find("PoolWetnessController") &&
               GameObject.Find("WaterControlSwitch") && GameObject.Find("Player");
    }

    //采集水体、湿润状态、玩家和开关的位置
    [MenuItem("Tools/TidePool/Write Validation Snapshot")]
    public static void WriteSnapshot()
    {
        if (!CanWriteSnapshot()) throw new InvalidOperationException("Open the playable pool hall to inspect its water.");
        var volume = GameObject.Find("Frame (WaterVolume)").GetComponent<WaterVolume>();
        var wetness = GameObject.Find("PoolWetnessController").GetComponent<PoolWetnessController>();
        var scene = SceneManager.GetActiveScene();
        using var water = new SerializedObject(volume);
        using var wet = new SerializedObject(wetness);
        var snapshot = new Snapshot
        {
            scene = scene.path,
            isPlaying = EditorApplication.isPlaying,
            waterPosition = volume.transform.position,
            waterExtent = water.FindProperty("volumeExtent").vector3Value,
            playerPosition = GameObject.Find("Player").transform.position,
            consolePosition = GameObject.Find("WaterControlSwitch").transform.position,
            currentWetness = wet.FindProperty("currentWetness").floatValue,
            //通过反射读取水体模拟的暂停状态
            waterPaused = (bool)typeof(WaterVolume).GetField("_paused", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(volume),
            wetRendererCount = wet.FindProperty("deckRenderers").arraySize,
            time = DateTime.Now.ToString("s"),
            //统计场景中丢失的脚本组件，包括未激活的物体
            missingScripts = scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true)
                .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)))
        };
        //将检查结果写入 JSON 快照
        File.WriteAllText(Path.Combine(OutputRoot, "validation-latest.json"), JsonUtility.ToJson(snapshot, true));
        Debug.Log("Hall validation snapshot written: " + snapshot.scene);
    }

    //截图菜单只在 Play 模式下可用
    [MenuItem("Tools/TidePool/Capture Game Preview", true)]
    static bool CanCapturePreview() => EditorApplication.isPlaying;

    //保存运行画面，场景对象齐全时同时写入验证快照
    [MenuItem("Tools/TidePool/Capture Game Preview")]
    public static void CapturePreview()
    {
        if (!CanCapturePreview()) throw new InvalidOperationException("Capture in Play mode.");
        if (CanWriteSnapshot()) WriteSnapshot();
        ScreenCapture.CaptureScreenshot(Path.Combine(OutputRoot, "poolhall-preview.png"));
    }

    //定义 JSON 快照记录的字段
    [Serializable]
    class Snapshot
    {
        public string scene, time;
        public bool isPlaying, waterPaused;
        public Vector3 waterPosition, waterExtent, playerPosition, consolePosition;
        public float currentWetness;
        public int wetRendererCount, missingScripts;
    }
}