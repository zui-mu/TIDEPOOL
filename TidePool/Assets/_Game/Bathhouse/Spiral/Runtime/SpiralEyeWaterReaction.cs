using UnityEngine;

namespace TidePool.Bathhouse
{
    [DisallowMultipleComponent]
    public sealed class SpiralEyeWaterReaction : MonoBehaviour
    {
        [SerializeField] private Collider hitCollider;
        [SerializeField] private Transform tear;
        [SerializeField] private SpiralEyeGaze gaze;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip impactSound;
        [SerializeField, Min(.1f)] private float fallSeconds = .58f;
        [SerializeField, Min(.1f)] private float fallDistance = 1.8f;
        [SerializeField, Min(.05f)] private float returnSeconds = .2f;

        private Vector3 restPosition, restScale;
        private Transform secondTear;
        private float elapsed;
        public bool IsPacified { get; private set; }
        public Collider HitCollider => hitCollider;
        internal Transform Tear => tear;
        internal SpiralEyeGaze Gaze => gaze;

        private void Awake()
        {
            if (!tear) return;
            restPosition = tear.localPosition;
            restScale = tear.localScale;
        }
        public bool React()
        {
            if (!isActiveAndEnabled || IsPacified) return false;
            IsPacified = true;
            if (gaze) gaze.TurnAway();
            if (source && impactSound) source.PlayOneShot(impactSound, .75f);
            if (tear)
            {
                secondTear = Instantiate(tear, tear.parent);
                secondTear.name = "Second falling tear";
                secondTear.gameObject.SetActive(true);
            }
            elapsed = 0;
            return true;
        }

        private void Update()
        {
            if (!IsPacified || !tear) return;
            float cycle = fallSeconds + returnSeconds;
            elapsed = Mathf.Repeat(elapsed + Time.deltaTime, cycle);
            PoseDrop(tear, restPosition, restScale, elapsed);
            if (secondTear)
                PoseDrop(secondTear, restPosition + Vector3.right * .057f, restScale * .76f,
                    Mathf.Repeat(elapsed + cycle * .5f, cycle));
        }

        private void PoseDrop(Transform drop, Vector3 position, Vector3 scale, float phase)
        {
            drop.localPosition = position;
            if (phase < fallSeconds)
            {
                float t = phase / fallSeconds;
                drop.position += Vector3.down * (fallDistance * t * t);
                drop.localScale = scale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, t)));
            }
            else
            {
                drop.localScale = scale * Mathf.SmoothStep(0f, 1f, (phase - fallSeconds) / returnSeconds);
            }
        }

        private void OnDisable()
        {
            if (secondTear) secondTear.gameObject.SetActive(false);
            if (!tear) return;
            tear.localPosition = restPosition;
            tear.localScale = restScale;
        }

        private void OnEnable()
        {
            if (secondTear) secondTear.gameObject.SetActive(true);
        }

        private void OnDestroy()
        {
            if (secondTear) Destroy(secondTear.gameObject);
        }
    }
}
