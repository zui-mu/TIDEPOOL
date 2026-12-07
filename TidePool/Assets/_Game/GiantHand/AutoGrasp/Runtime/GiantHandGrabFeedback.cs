using TidePool.Settings;
using UnityEngine;

namespace TidePool.GiantHand.AutoGrasp
{
    [DisallowMultipleComponent]
    public sealed class GiantHandGrabFeedback : MonoBehaviour
    {
        public const int MaxHealth = 100;
        public const int GrabDamage = 25;
        public const float RespawnProtection = 2f;
        private const float FlashSeconds = .25f;

        [SerializeField] private PoolWaterCycle pool;
        [SerializeField] private CameraFollow view;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip impact;

        private float flashUntil;
        private float protectedUntil;
        private bool grabActive;
        private GUIStyle healthLabel;

        public int CurrentHealth { get; private set; } = MaxHealth;
        public bool CanBeGrabbed => isActiveAndEnabled && pool && !pool.IsPresentingOpening &&
            !SettingsHost.BlocksGameplayInput && CurrentHealth > 0 && Time.time >= protectedUntil;

        internal void OnGrabConfirmed(Vector3 impactPosition)
        {
            if (grabActive || !CanBeGrabbed) return;
            grabActive = true;
            CurrentHealth = Mathf.Max(0, CurrentHealth - GrabDamage);
            flashUntil = Time.time + FlashSeconds;
            if (view) view.PlayGrabImpact();
            if (source && impact)
            {
                source.transform.position = impactPosition;
                source.PlayOneShot(impact);
            }
        }

        internal void OnGrabReleased()
        {
            if (!grabActive) return;
            grabActive = false;
            if (CurrentHealth != 0 || !pool || !pool.isActiveAndEnabled || !pool.gameObject.scene.isLoaded) return;
            pool.ResetSequence(true);
            CurrentHealth = MaxHealth;
            protectedUntil = Time.time + RespawnProtection;
            flashUntil = 0f;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !pool || pool.IsPresentingOpening ||
                SettingsHost.BlocksGameplayInput || (pool.letter && pool.letter.IsReading)) return;

            float scale = Mathf.Clamp(Screen.height / 720f, .7f, 2f);
            float margin = 18f * scale;
            float width = 130f * scale;
            float flash = Mathf.Clamp01((flashUntil - Time.time) / FlashSeconds);
            Color oldColor = GUI.color;
            GUI.color = new Color(.045f, .063f, .07f, .9f);
            GUI.DrawTexture(new Rect(margin, margin, width + 16f * scale, 38f * scale), Texture2D.whiteTexture);
            GUI.color = new Color(.87f, .88f, .82f, 1f);
            healthLabel ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            healthLabel.fontSize = Mathf.RoundToInt(14f * scale);
            GUI.Label(new Rect(margin + 8f * scale, margin + 2f * scale, width, 23f * scale),
                $"HP  {CurrentHealth} / {MaxHealth}", healthLabel);
            GUI.color = new Color(.65f, .31f, .30f, 1f);
            if (CurrentHealth > 0)
                GUI.DrawTexture(new Rect(margin + 8f * scale, margin + 27f * scale,
                    width * CurrentHealth / MaxHealth, 4f * scale), Texture2D.whiteTexture);

            if (flash > 0f)
            {
                float edge = 12f * scale;
                GUI.color = new Color(.72f, .12f, .16f, .7f * flash);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, edge), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, Screen.height - edge, Screen.width, edge), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, edge, edge, Screen.height - 2f * edge), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Screen.width - edge, edge, edge, Screen.height - 2f * edge),
                    Texture2D.whiteTexture);
            }
            GUI.color = oldColor;
        }
    }
}
