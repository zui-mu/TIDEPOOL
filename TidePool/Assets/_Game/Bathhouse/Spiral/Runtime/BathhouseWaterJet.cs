using UnityEngine;

namespace TidePool.Bathhouse
{
    [DisallowMultipleComponent]
    public sealed class BathhouseWaterJet : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private SpiralEyeWaterReaction target;
        [SerializeField] private LineRenderer stream;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip waterSound;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(.1f)] private float range = 12f;
        [SerializeField, Min(.01f)] private float duration = .30f;
        [SerializeField, Min(0)] private float handOffset = .085f;
        [SerializeField, Min(.001f)] private float width = .065f;

        private readonly RaycastHit[] hits = new RaycastHit[24];
        private readonly Collider[] handContacts = new Collider[8];
        private Transform hand;
        private float streamTime;
        private Vector3 streamStart, streamEnd;

        public int ShotsFired { get; private set; }
        public int TargetHits { get; private set; }
        public int TargetCount { get; private set; }
        public Collider LastImpact { get; private set; }
        public Vector3 LastEndpoint => streamEnd;
        public bool IsWaterVisible => stream && stream.enabled;
        internal Transform TearTemplate => target ? target.Tear : null;

        private void Awake()
        {
            if (animator && animator.isHuman) hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (stream) stream.enabled = false;
            if (target) TargetCount = target.transform.parent.GetComponentsInChildren<SpiralEyeWaterReaction>().Length;
        }

        public Vector3 PreviewEndpoint(Ray sight)
        {
            return Trace(sight, out _, out var end, out _) ? end : sight.GetPoint(range);
        }

        public void Fire(Ray sight)
        {
            if (!isActiveAndEnabled || !stream || !Trace(sight, out streamStart, out streamEnd, out var impact))
                return;
            LastImpact = impact;
            ShotsFired++;

            if (source && waterSound)
            {
                source.transform.position = streamStart;
                source.PlayOneShot(waterSound, .72f);
            }
            if (impact && impact.TryGetComponent<SpiralEyeWaterReaction>(out var reaction) &&
                reaction.HitCollider == impact && reaction.React())
                TargetHits++;
            streamTime = 0f;
            stream.enabled = true;
            Draw();
        }

        private bool Trace(Ray sight, out Vector3 start, out Vector3 endpoint, out Collider collider)
        {
            start = endpoint = default;
            collider = null;
            if (!hand) return false;
            Vector3 aim = FirstHit(sight, range, out var picked) ? picked.point : sight.GetPoint(range);
            Vector3 direction = aim - hand.position;
            float distance = direction.magnitude;
            if (distance < .001f) return false;

            direction /= distance;
            var fromHand = new Ray(hand.position, direction);
            // Cover the short stretch from the palm too, so a near wall cannot be skipped.
            float limit = Mathf.Min(range, distance + (picked.collider ? .012f : 0f));
            var touching = FindHandObstruction(hand.position);
            float end = 0f;
            collider = touching;
            if (!touching)
            {
                bool blocked = FirstHit(fromHand, limit, out var impact);
                end = blocked ? impact.distance : Mathf.Min(distance, range);
                collider = impact.collider;
            }
            start = fromHand.GetPoint(Mathf.Min(handOffset, end));
            endpoint = fromHand.GetPoint(end);
            return true;
        }

        private Collider FindHandObstruction(Vector3 origin)
        {
            // Raycasts omit colliders containing their origin. Check contact at the palm.
            int count = Physics.OverlapSphereNonAlloc(origin, .01f, handContacts, hitLayers, QueryTriggerInteraction.Ignore);
            var contacts = handContacts;
            if (count == handContacts.Length)
            {
                contacts = Physics.OverlapSphere(origin, .01f, hitLayers, QueryTriggerInteraction.Ignore);
                count = contacts.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var item = contacts[i];
                if (!item.transform.IsChildOf(transform)) return item;
            }
            return null;
        }

        private bool FirstHit(Ray ray, float distance, out RaycastHit closest)
        {
            closest = default;
            int count = Physics.RaycastNonAlloc(ray, hits, distance, hitLayers, QueryTriggerInteraction.Collide);
            var results = hits;
            if (count == hits.Length)
            {
                results = Physics.RaycastAll(ray, distance, hitLayers, QueryTriggerInteraction.Collide);
                count = results.Length;
            }
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = results[i];
                var item = hit.collider;
                if (!item || item.transform.IsChildOf(transform)) continue;
                if (item.isTrigger &&
                    (!item.TryGetComponent<SpiralEyeWaterReaction>(out var reaction) || reaction.HitCollider != item)) continue;
                if (hit.distance >= nearest) continue;
                nearest = hit.distance;
                closest = hit;
            }
            return closest.collider;
        }

        private void Update()
        {
            if (!stream || !stream.enabled) return;
            streamTime += Time.deltaTime;
            if (streamTime < duration) Draw();
            else stream.enabled = false;
        }

        private void Draw()
        {
            float t = streamTime / duration;
            float front = Mathf.Clamp01(.15f + t * 5f);
            float tail = Mathf.Clamp01((t - .57f) / .43f);
            stream.widthMultiplier = width * (1f - tail * .84f);
            stream.SetPosition(0, Vector3.Lerp(streamStart, streamEnd, tail));
            stream.SetPosition(1, Vector3.Lerp(streamStart, streamEnd, front));
        }

        private void OnDisable()
        {
            if (stream) stream.enabled = false;
            if (source) source.Stop();
        }
    }
}
