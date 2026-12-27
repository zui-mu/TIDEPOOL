using UnityEngine;

//悬眼被水击中的反应与循环落泪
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

        //记录原泪滴的初始位置和大小
        private void Awake()
        {
            if (!tear) return;
            restPosition = tear.localPosition;
            restScale = tear.localScale;
        }

        //首次命中时让眼球转身，并播放命中音效
        public bool React()
        {
            if (!isActiveAndEnabled || IsPacified) return false;
            IsPacified = true;
            if (gaze) gaze.TurnAway();
            if (source && impactSound) source.PlayOneShot(impactSound, .75f);

            //复制第二颗泪滴，用于交替下落
            if (tear)
            {
                secondTear = Instantiate(tear, tear.parent);
                secondTear.name = "Second falling tear";
                secondTear.gameObject.SetActive(true);
            }
            elapsed = 0;
            return true;
        }

        //命中后持续循环，两颗泪滴错开半个周期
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

        //计算单颗泪滴在当前阶段的位置和大小
        private void PoseDrop(Transform drop, Vector3 position, Vector3 scale, float phase)
        {
            drop.localPosition = position;
            if (phase < fallSeconds)
            {
                //泪滴向下加速，并在下落末段缩小至消失
                float t = phase / fallSeconds;
                drop.position += Vector3.down * (fallDistance * t * t);
                drop.localScale = scale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, t)));
            }
            else
            {
                //泪滴在起点从零逐渐恢复到原大小
                drop.localScale = scale * Mathf.SmoothStep(0f, 1f, (phase - fallSeconds) / returnSeconds);
            }
        }

        //禁用时隐藏第二颗泪滴，复位原泪滴
        private void OnDisable()
        {
            if (secondTear) secondTear.gameObject.SetActive(false);
            if (!tear) return;
            tear.localPosition = restPosition;
            tear.localScale = restScale;
        }

        //重新启用时显示已创建的第二颗泪滴
        private void OnEnable()
        {
            if (secondTear) secondTear.gameObject.SetActive(true);
        }

        //销毁组件时清理运行时复制的泪滴
        private void OnDestroy()
        {
            if (secondTear) Destroy(secondTear.gameObject);
        }
    }
}