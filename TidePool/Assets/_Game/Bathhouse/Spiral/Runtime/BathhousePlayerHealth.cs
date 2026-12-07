using TidePool.Settings;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TidePool.Bathhouse
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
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
            remainingExposure = firstDamageDelay;
            DrawHealth();
            eyes = reaction.transform.parent.GetComponentsInChildren<SpiralEyeWaterReaction>()
                .Select(target => target.Gaze).Where(eye => eye).ToArray();
        }

        private void OnDisable()
        {
            if (eyes == null) return;
            foreach (var eye in eyes)
                if (eye) eye.SetWetFloorWatch(false);
        }

        private void LateUpdate()
        {
            bool interrupted = SettingsHost.BlocksGameplayInput || (letter && letter.IsReading) ||
                (finaleLetter && finaleLetter.IsReading);
            if (healthLabel.transform.parent.gameObject.activeSelf == interrupted)
                healthLabel.transform.parent.gameObject.SetActive(!interrupted);

            bool wet = !interrupted && CurrentHealth > 0 && showers.IsPlayerUnderWater;
            bool watched = false;
            foreach (var eye in eyes)
            {
                eye.SetWetFloorWatch(wet);
                watched |= wet && eye.IsWatchingPlayer;
            }
            if (eyes.Length == 0)
                watched = wet && mainEye && mainEye.IsWatchingPlayer;
            if (Time.timeScale == 0f || !watched)
            {
                remainingExposure = firstDamageDelay;
                return;
            }

            remainingExposure -= Time.deltaTime;
            if (remainingExposure > 0f) return;
            remainingExposure = damageInterval;
            CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
            DrawHealth();
            if (CurrentHealth == 0)
                SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
        }

        private void DrawHealth()
        {
            healthLabel.text = $"HP  {CurrentHealth} / {MaxHealth}";
            fill.anchorMax = new Vector2((float)CurrentHealth / MaxHealth, 1f);
        }
    }
}
