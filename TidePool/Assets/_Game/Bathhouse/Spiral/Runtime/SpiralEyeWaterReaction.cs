using UnityEngine;

namespace TidePool.Bathhouse
{
    [DisallowMultipleComponent]
    public sealed class SpiralEyeWaterReaction : MonoBehaviour
    {
        [SerializeField] private Collider hitCollider;
        [SerializeField] private Transform tear;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip impactSound;
        [SerializeField, Min(.1f)] private float fallSeconds = .58f;
        [SerializeField, Min(.1f)] private float fallDistance = 1.8f;
        [SerializeField, Min(.05f)] private float returnSeconds = .2f;

        private Vector3 restPosition, restScale;
        private float elapsed;
        private bool reacting;
        public Collider HitCollider => hitCollider;

        private void Awake()
        {
            if (!tear) return;
            restPosition = tear.localPosition;
            restScale = tear.localScale;
        }

        public void React()
        {
            if (!isActiveAndEnabled) return;
            if (source && impactSound) source.PlayOneShot(impactSound, .75f);
            if (!tear) return;
            Restore();
            elapsed = 0;
            reacting = true;
        }

        private void Update()
        {
            if (!reacting || !tear) return;
            elapsed += Time.deltaTime;
            if (elapsed < fallSeconds)
            {
                float t = elapsed / fallSeconds;
                tear.localPosition = restPosition;
                tear.position += Vector3.down * (fallDistance * t * t);
                tear.localScale = restScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, t)));
            }
            else if (elapsed < fallSeconds + returnSeconds)
            {
                tear.localPosition = restPosition;
                tear.localScale = restScale * Mathf.SmoothStep(0f, 1f, (elapsed - fallSeconds) / returnSeconds);
            }
            else Restore();
        }

        private void Restore()
        {
            reacting = false;
            if (!tear) return;
            tear.localPosition = restPosition;
            tear.localScale = restScale;
        }

        private void OnDisable() => Restore();
    }
}
