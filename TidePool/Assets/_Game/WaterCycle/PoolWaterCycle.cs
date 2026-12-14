using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

//泳池水位状态机，控制排水、拾信后涨水与关卡重置
// This scene owns its water sequence. The imported asset continues to simulate waves.
public sealed class PoolWaterCycle : MonoBehaviour
{
    //定义初始水位、排水中、已排空、涨水中和已淹没五种状态
    public enum Phase { Pool, Draining, Empty, Filling, Flooded }
    [Header("References")]
    public Transform player;
    public Transform waterFrame;
    public Transform dryRegion;
    public PoolLetterPickup letter;
    public CeilingSeepage seepage;
    [Min(0.1f)] public float interactionDistance = 2.5f;
    [Header("Water heights (world metres)")]
    public float poolHeight = -0.3f;
    public float emptyHeight = -3.35f;
    public float overflowHeight = 0.05f;
    public float pressureHeight = 2.5f;
    public float floodedHeight = 18.5f;
    [Header("Duration (seconds)")]
    [Min(1)] public float drainSeconds = 8;
    [Min(1)] public float refillSeconds = 16;
    [Min(1)] public float platformFloodSeconds = 18;
    [Min(1)] public float hallFloodSeconds = 26;
    [Header("Prototype controls")]
    public bool allowResetKey = true;
    public bool showHints = true;
    [Header("Hooks for the later letter / weather sequence")]
    public UnityEvent onDrainStarted = new UnityEvent();
    public UnityEvent onPoolEmpty = new UnityEvent();
    public UnityEvent onFloodStarted = new UnityEvent();
    public UnityEvent onHallFlooded = new UnityEvent();
    public Phase CurrentPhase { get; private set; }
    public float Elapsed { get; private set; }
    public float WaterHeight => waterFrame ? waterFrame.position.y : poolHeight;
    public bool IsPresentingOpening { get; private set; }
    public float OpeningIntensity { get; private set; }
    Vector3 spawnPosition;
    Quaternion spawnRotation;
    GUIStyle hintStyle;

    //记录玩家出生位置和朝向，直接进入关卡时初始化水位
    void Start()
    {
        if (player) { spawnPosition = player.position; spawnRotation = player.rotation; }
        if (!IsPresentingOpening) ResetSequence(false);
    }
    //处理 E 键排水和 R 键重置，并按帧推进当前水位阶段
    void Update()
    {
        if (IsPresentingOpening || TidePool.Settings.SettingsHost.BlocksGameplayInput) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (allowResetKey && keyboard.rKey.wasPressedThisFrame &&
                (!player || !player.TryGetComponent(out PlayerMovement movement) || !movement.IsMovementLocked))
                ResetSequence(true);
            if (keyboard.eKey.wasPressedThisFrame && PlayerInRange()) TryInteract();
        }
        Advance(Time.deltaTime);
    }
    //判断玩家是否进入排水开关的交互范围
    public bool PlayerInRange() => player && Vector3.Distance(player.position, transform.position) <= interactionDistance;
    //仅在初始水位阶段启动排水，并触发排水开始事件
    public bool TryInteract()
    {
        if (IsPresentingOpening || !waterFrame) return false;
        if (CurrentPhase == Phase.Pool)
        {
            CurrentPhase = Phase.Draining; Elapsed = 0; onDrainStarted.Invoke(); return true;
        }
        return false; // Repeated E / Space cannot toggle the solver or interrupt a transition.
    }
    //供拾信时调用，泳池排空后才允许启动涨水
    public bool BeginFloodFromLetter()
    {
        if (IsPresentingOpening || !waterFrame || CurrentPhase != Phase.Empty) return false;
        CurrentPhase = Phase.Filling; Elapsed = 0; onFloodStarted.Invoke(); return true;
    }
    //按经过时间推进水位，并在阶段结束时触发对应事件
    public void Advance(float seconds)
    {
        if (IsPresentingOpening || !waterFrame || seconds <= 0) return;
        //将水位从初始高度降到排空高度
        if (CurrentPhase == Phase.Draining)
        {
            Elapsed = Mathf.Min(Elapsed + seconds, drainSeconds);
            SetHeight(Blend(poolHeight, emptyHeight, Elapsed / drainSeconds));
            if (Elapsed >= drainSeconds) { CurrentPhase = Phase.Empty; onPoolEmpty.Invoke(); }
        }
        //分三段抬高水位，依次达到溢流、平台和大厅淹没高度
        else if (CurrentPhase == Phase.Filling)
        {
            float total = refillSeconds + platformFloodSeconds + hallFloodSeconds;
            Elapsed = Mathf.Min(Elapsed + seconds, total);
            if (Elapsed < refillSeconds) SetHeight(Blend(emptyHeight, overflowHeight, Elapsed / refillSeconds));
            else if (Elapsed < refillSeconds + platformFloodSeconds)
                SetHeight(Blend(overflowHeight, pressureHeight, (Elapsed - refillSeconds) / platformFloodSeconds));
            else SetHeight(Blend(pressureHeight, floodedHeight, (Elapsed - refillSeconds - platformFloodSeconds) / hallFloodSeconds));
            if (Elapsed >= total) { CurrentPhase = Phase.Flooded; onHallFlooded.Invoke(); }
        }
    }
    //对进度做平滑处理，让水位在每个阶段的起止处缓和变化
    static float Blend(float a, float b, float t) => Mathf.Lerp(a, b, Mathf.SmoothStep(0, 1, Mathf.Clamp01(t)));
    //沿竖直方向更新水面位置
    void SetHeight(float height)
    {
        Vector3 p = waterFrame.position; p.y = height; waterFrame.position = p;
    }
    //重置玩法状态，再进入由演出控制水位的开场模式
    public void BeginOpening(float height, float intensity)
    {
        ResetSequence(false);
        IsPresentingOpening = true;
        UpdateOpening(height, intensity);
    }
    //更新开场指定的水位和渗水强度
    public void UpdateOpening(float height, float intensity)
    {
        if (!IsPresentingOpening || !waterFrame) return;
        OpeningIntensity = Mathf.Clamp01(intensity);
        SetHeight(height);
    }
    //结束开场，恢复常规水位流程并将玩家送回出生点
    public void CompleteOpening()
    {
        if (!IsPresentingOpening) return;
        IsPresentingOpening = false;
        OpeningIntensity = 0f;
        ResetSequence(true);
    }
    //复位水位、信件和渗水，按需重置玩家位置与移动状态
    public void ResetSequence(bool resetPlayer)
    {
        CurrentPhase = Phase.Pool; Elapsed = 0;
        if (letter) letter.ResetLetter();
        if (seepage) seepage.ResetSeepage();
        if (waterFrame) SetHeight(poolHeight);
        if (resetPlayer && player)
        {
            var movement = player.GetComponent<PlayerMovement>();
            CharacterController cc = player.GetComponent<CharacterController>();
            bool wasEnabled = cc && cc.enabled;
            if (cc) cc.enabled = false;
            player.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (cc) cc.enabled = wasEnabled;
            if (movement) movement.ResetMotion();
        }
    }
    //根据当前水位阶段显示交互和流程提示
    void OnGUI()
    {
        if (IsPresentingOpening || !showHints || (letter && letter.IsReading)) return;
        if (hintStyle == null) hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        string text = "";
        if (CurrentPhase == Phase.Pool && PlayerInRange()) text = "E  -  Drain the pool";
        else if (CurrentPhase == Phase.Draining) text = "The water is receding...";
        else if (CurrentPhase == Phase.Empty) text = "Something is lying on the pool floor.";
        else if (CurrentPhase == Phase.Filling && WaterHeight > 0.15f) text = "The water keeps rising.";
        if (allowResetKey) text += (text.Length > 0 ? "\n" : "") + "R  -  Reset water demo";
        GUI.Box(new Rect(Screen.width * .5f - 220, Screen.height - 100, 440, 78), GUIContent.none);
        GUI.Label(new Rect(Screen.width * .5f - 215, Screen.height - 98, 430, 74), text, hintStyle);
    }
}