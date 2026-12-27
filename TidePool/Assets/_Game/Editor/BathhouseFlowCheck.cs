using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

//澡堂流程自动验证
[InitializeOnLoad]
public static class BathhouseFlowCheck
{
    const string State = "TidePool.BathhouseCheck";
    static IEnumerator sequence;
    static int lastFrame;
    static double deadline;
    static Keyboard keyboard;
    static bool passed;

    static BathhouseFlowCheck() => EditorApplication.playModeStateChanged += OnPlayMode;

    //从第一关开始，验证门洞和换场流程
    public static void RunBatch() => Start(false);
    //直接进入澡堂，单独验证第二关初始状态
    public static void RunDirectBatch() => Start(true);

    //打开对应场景，记录测试模式并进入 Play
    static void Start(bool direct)
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch editor.");
        EditorSceneManager.OpenScene(direct ? SpiralBathhouseAuthoring.ScenePath : GirlPlayerIntegration.ScenePath);
        SessionState.SetInt(State, direct ? 2 : 1);
        EditorApplication.EnterPlaymode();
    }

    //进入 Play 后启动测试，回到编辑模式后按结果退出
    static void OnPlayMode(PlayModeStateChange mode)
    {
        int state = SessionState.GetInt(State, 0);
        if (state == 0) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            sequence = Run(state == 2);
            lastFrame = -1;
            deadline = EditorApplication.timeSinceStartup + 300;
            EditorApplication.update += Tick;
        }
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(State);
            EditorApplication.Exit(state == 3 ? 0 : 1);
        }
    }

    //逐帧推进测试，处理超时并记录结果
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Bathhouse flow timed out.");
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (sequence.MoveNext()) return;
            passed = true;
        }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.update -= Tick;
        (sequence as IDisposable)?.Dispose();
        SessionState.SetInt(State, passed ? 3 : 4);
        if (passed) Debug.Log("Bathhouse flow passed");
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator Run(bool direct)
    {
        var previousKeyboard = Keyboard.current;
        var input = InputSystem.settings;
        var oldBackground = input.backgroundBehavior;
        var oldEditorInput = input.editorInputBehaviorInPlayMode;
        float oldDelta = Time.captureDeltaTime;
        try
        {
            //添加测试键盘，固定帧步长，并让输入不依赖窗口焦点
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("BathhouseTestKeyboard");
            keyboard.MakeCurrent();
            Time.captureDeltaTime = 1f / 60f;
            for (int i = 0; i < 8; i++) yield return null;
            if (!direct)
            {
                var cycle = Object.FindAnyObjectByType<PoolWaterCycle>();
                var controller = cycle.player.GetComponent<CharacterController>();
                //检查门洞外的旧干区已停用
                var guard = Camera.main.GetComponent<DryRegionCameraGuard>();
                Require(guard && guard.dryRegion && !guard.dryRegion.isActiveAndEnabled,
                    "The old dry square outside the passage is disabled in the actual scene.");
                //依次测试初始、排空、涨满和涨水途中四种门洞状态
                // Walk through the actual trigger in each invalid state, then during the open window.
                foreach (var expected in new[] { PoolWaterCycle.Phase.Pool, PoolWaterCycle.Phase.Empty, PoolWaterCycle.Phase.Flooded, PoolWaterCycle.Phase.Filling })
                {
                    if (expected == PoolWaterCycle.Phase.Empty)
                        Drain(cycle);
                    if (expected == PoolWaterCycle.Phase.Flooded || expected == PoolWaterCycle.Phase.Filling)
                    {
                        if (expected == PoolWaterCycle.Phase.Filling)
                        {
                            cycle.ResetSequence(true);
                            Drain(cycle);
                        }
                        //拾信触发涨水，需要涨满时直接推进水位
                        Teleport(controller, cycle.letter.transform.position + Vector3.up * .8f);
                        Require(cycle.letter.TryPickUp(), "letter pickup starts the flood");
                        cycle.letter.CloseLetter();
                        if (expected == PoolWaterCycle.Phase.Flooded)
                            cycle.Advance(cycle.refillSeconds + cycle.platformFloodSeconds + cycle.hallFloodSeconds);
                    }
                    Require(cycle.CurrentPhase == expected, "starting gate state " + expected);
                    if (expected == PoolWaterCycle.Phase.Filling)
                    {
                        //涨水时沿南侧楼梯和东侧平台走到门洞
                        // Walk the real capsule out of the sunken pool via its southern steps and the east deck.
                        var waypoints = new[] { new Vector2(8f, .30f), new Vector2(12.5f, .30f),
                            new Vector2(12.5f, 44.5f), new Vector2(7.2f, 51.5f), new Vector2(7.2f, 59.1f) };
                        float speed = controller.GetComponent<PlayerMovement>().RunSpeed;
                        Time.captureDeltaTime = 1f / 30f;
                        foreach (Vector2 point in waypoints)
                        {
                            int steps = 0;
                            while (true)
                            {
                                var pos = controller.transform.position;
                                var delta = new Vector3(point.x - pos.x, 0, point.y - pos.z);
                                if (delta.magnitude < .12f) break;
                                if (++steps > 550) throw new InvalidOperationException("Blocked on escape route at " + pos + " toward " + point);
                                controller.Move(Vector3.ClampMagnitude(delta, speed * Time.deltaTime) + Vector3.down * .10f);
                                yield return null;
                            }
                        }
                        Require(controller.transform.position.y > .65f && cycle.CurrentPhase == expected,
                            "capsule climbs from the letter to the passage before the flood is full");
                        Time.captureDeltaTime = 1f / 60f;
                    }
                    else Teleport(controller, new Vector3(7.2f, 1.02f, 59.1f));
                    for (int i = 0; i < 6; i++) yield return null;
                    //向前通过挡板，再向右靠近换场触发区
                    for (int i = 0; i < 65 && controller.transform.position.z < 61.9f; i++)
                    {
                        controller.Move(.065f * Vector3.forward);
                        yield return null;
                    }
                    Require(controller.transform.position.z > 61.6f, "player fits past the screen");
                    for (int i = 0; i < 42 && controller && controller.transform.position.x < 8.9f; i++)
                    {
                        controller.Move(.065f * Vector3.right);
                        yield return null;
                    }
                    for (int i = 0; i < 10; i++) yield return null;
                    //确认角色到达门洞后，其他三个阶段都留在第一关
                    if (expected != PoolWaterCycle.Phase.Filling)
                    {
                        Require(SceneManager.GetActiveScene().path == GirlPlayerIntegration.ScenePath && controller.transform.position.x > 8.65f,
                            "gate remains closed on arrival during " + expected);
                    }
                }
                //等涨水阶段换场完成，确认第一关已卸载
                while (SceneManager.GetActiveScene().path != SpiralBathhouseAuthoring.ScenePath) yield return null;
                Require(!cycle, "first level unloaded");
            }

            for (int i = 0; i < 12; i++) yield return null;
            Require(SceneManager.GetActiveScene().path == SpiralBathhouseAuthoring.ScenePath, "active bathhouse");
            //检查澡堂的脚本、楼梯、管线、角色和跟随相机
            var objects = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            Require(objects.All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                "no missing scripts in the spiral bathhouse");
            var geometry = objects.Single(t => t.name == "Spiral Bathhouse Geometry");
            var showers = objects.Single(t => t.name == "Showers Along the Spiral");
            Require(geometry.Find("Spiral Stair Treads") && showers.Find("Shower supply piping") &&
                !showers.Find("Water that never reaches a tread"), "spiral treads and dry showers survive the transition");
            var character = Object.FindObjectsByType<PlayerMovement>().Single();
            var view = Camera.main;
            var girl = character.GetComponent<GirlPlayerAnimation>();
            Require(view && view.GetComponent<CameraFollow>() && girl && girl.animator && girl.animator.isHuman,
                "playable girl and follow camera");
            Require(!Object.FindAnyObjectByType<PoolWaterCycle>() && !GameObject.Find("GiantHand_Controls"),
                "pool water and GiantHand are unloaded");
            //用测试键盘按住 W，验证角色能从出生点走上地砖
            float startZ = character.transform.position.z;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            for (int i = 0; i < 120; i++) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            for (int i = 0; i < 4; i++) yield return null;
            Require(character.transform.position.z > startZ + 2f && character.IsGrounded,
                "keyboard walks from the spiral spawn onto the tiled floor");
            //检查第三人称相机的位置是否与障碍物重叠
            var follow = view.GetComponent<CameraFollow>();
            Require(!Physics.OverlapSphere(view.transform.position, follow.CollisionRadius * .95f)
                .Any(follow.IsCameraObstacle), "third-person camera stays clear in the spiral bathhouse");
        }
        //移除测试键盘，恢复原有输入和帧步长设置
        finally
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            Time.captureDeltaTime = oldDelta;
            input.editorInputBehaviorInPlayMode = oldEditorInput;
            input.backgroundBehavior = oldBackground;
        }
    }

    //打开排水开关，并推进到排水结束
    static void Drain(PoolWaterCycle cycle)
    {
        Require(cycle.TryInteract(), "drain switch");
        cycle.Advance(cycle.drainSeconds);
    }

    //设置测试起点，并同步物理位置
    static void Teleport(CharacterController controller, Vector3 p)
    {
        controller.enabled = false;
        controller.transform.position = p;
        controller.enabled = true;
        Physics.SyncTransforms();
    }

    //断言失败时抛出异常，通过时记录检查项
    static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Bathhouse check failed: " + label);
        Debug.Log("Bathhouse check: " + label);
    }
}