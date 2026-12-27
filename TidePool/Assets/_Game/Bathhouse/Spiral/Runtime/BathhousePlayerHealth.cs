using TidePool.Settings;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//浴场关卡玩家生命值与“淋浴被注视扣血”机制
namespace TidePool.Bathhouse
{
    //禁止在同一个物体上重复挂载多个血量脚本
    [DisallowMultipleComponent]
    //把执行顺序往后排（正数越大约晚执行），确保淋浴状态、眼球凝视状态和角色移动都先算完，最后再由这里统一结算是否该扣血。
    [DefaultExecutionOrder(100)]
    //不可被继承的血量组件类。
    public sealed class BathhousePlayerHealth : MonoBehaviour
    {
        public const int MaxHealth = 100;

        [SerializeField] private SpiralBathhouseSteam showers;
        [SerializeField] private SpiralEyeGaze mainEye;
        [SerializeField] private SpiralEyeWaterReaction reaction;
        [SerializeField] private PoolLetterPickup letter;
        [SerializeField] private PoolLetterPickup finaleLetter;
        [SerializeField] private Text healthLabel;
        [SerializeField] private RectTransform fill;
        [SerializeField, Range(1, MaxHealth)] private int damage = 10;
        [SerializeField, Min(.1f)] private float firstDamageDelay = .65f;
        [SerializeField, Min(.1f)] private float damageInterval = 1.25f;

        private float remainingExposure;
        private SpiralEyeGaze[] eyes;
        public int CurrentHealth { get; private set; } = MaxHealth;

        public void Configure(SpiralBathhouseSteam water, SpiralEyeGaze eye, SpiralEyeWaterReaction waterReaction,
            PoolLetterPickup entryLetter, PoolLetterPickup endingLetter, Text label, RectTransform healthFill)
        {
            showers = water;
            mainEye = eye;
            reaction = waterReaction;
            letter = entryLetter;
            finaleLetter = endingLetter;
            healthLabel = label;
            fill = healthFill;
        }

        private void Awake()
        {
            //把倒计时器先设为首次宽限时间
            remainingExposure = firstDamageDelay;
            //立刻刷新一次血条 UI，让开局画面显示满血状态。
            DrawHealth();
            eyes = reaction.transform.parent.GetComponentsInChildren<SpiralEyeWaterReaction>()
                .Select(target => target.Gaze).Where(eye => eye).ToArray();
        }

        //关闭脚本时撤销湿身凝视
        private void OnDisable()
        {
            if (eyes == null) return;
            foreach (var eye in eyes)
                if (eye) eye.SetWetFloorWatch(false);
        }

        //进一步保证本帧其他脚本的状态已经全部更新到位
        private void LateUpdate()
        {
            //只要打开了挡输入的设置菜单，或者正在读两封信中的任意一封，就视为“游戏被打断”
            bool interrupted = SettingsHost.BlocksGameplayInput || (letter && letter.IsReading) ||
                (finaleLetter && finaleLetter.IsReading);
            //被打断时隐藏血条，恢复游戏时重新显示
            if (healthLabel.transform.parent.gameObject.activeSelf == interrupted)
                healthLabel.transform.parent.gameObject.SetActive(!interrupted);

            //同时满足“没被打断”、“人还活着”、“正站在淋浴水流下”三个条件，才算处于淋湿危险态（wet）
            bool wet = !interrupted && CurrentHealth > 0 && showers.IsPlayerUnderWater;
            bool watched = false;
            //遍历所有眼球
            foreach (var eye in eyes)
            {
                //把玩家是不是淋湿了告诉每只眼球
                eye.SetWetFloorWatch(wet);
                //只要玩家淋湿且任意一只眼球正在盯着玩家，就把 watched 置为 true
                watched |= wet && eye.IsWatchingPlayer;
            }
            if (eyes.Length == 0)
                watched = wet && mainEye && mainEye.IsWatchingPlayer;
            if (Time.timeScale == 0f || !watched)
            {
                remainingExposure = firstDamageDelay;
                return;
            }

            //把倒计时重置回 0.65 秒并结束本帧
            remainingExposure -= Time.deltaTime;
            if (remainingExposure > 0f) return;
            remainingExposure = damageInterval;
            CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
            DrawHealth();
            if (CurrentHealth == 0)
                SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
        }

        //刷新血条 UI
        private void DrawHealth()
        {
            healthLabel.text = $"HP  {CurrentHealth} / {MaxHealth}";
            fill.anchorMax = new Vector2((float)CurrentHealth / MaxHealth, 1f);
        }
    }
}
