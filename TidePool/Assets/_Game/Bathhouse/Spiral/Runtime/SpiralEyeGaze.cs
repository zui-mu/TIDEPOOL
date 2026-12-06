using UnityEngine;

namespace TidePool.Bathhouse
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(Animator))]
    public sealed class SpiralEyeGaze : MonoBehaviour
    {
        private static readonly int Watching = Animator.StringToHash("Watching");
        private const float RestYaw = 32f;
        private const float TrackingSpeed = 260f;
        private const float HeadOffset = .15f;
        private const float ExitGrace = .25f;
        private const float MinimumWatchTime = .85f;

        [SerializeField] private Transform globe;
        [SerializeField] private CharacterController player;
        [SerializeField, Range(0f, 1f)] private float gazeWeight;
        [SerializeField] private Transform stairSpace;
        [SerializeField] private Vector2 sectorAngles;
        [SerializeField] private Vector2 treadHeights;
        [SerializeField, Range(75f, 179f)] private float maximumYaw = 150f;
        [SerializeField, Range(35f, 85f)] private float maximumPitch = 58f;

        private Animator animator;
        private Quaternion authoredRotation;
        private Quaternion restRotation;
        private Quaternion trackingRotation;
        private bool initialized;
        private bool inside;
        private bool watching;
        private float minimumWatchEnd;
        private float returnAt;

        public void Configure(Transform eyeGlobe, CharacterController playerBody, Transform stairs,
            Vector2 angleBounds, Vector2 heightBounds)
        {
            globe = eyeGlobe;
            player = playerBody;
            stairSpace = stairs;
            sectorAngles = angleBounds;
            treadHeights = heightBounds;
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (!globe || !globe.parent || !player || !animator.runtimeAnimatorController)
            {
                enabled = false;
                return;
            }

            authoredRotation = globe.localRotation;
            restRotation = authoredRotation * Quaternion.Euler(0f, RestYaw, 0f);
            trackingRotation = restRotation;
            globe.localRotation = restRotation;
            initialized = true;
        }

        private void OnTriggerEnter(Collider other) => CheckPlayer(other);

        private void OnTriggerStay(Collider other) => CheckPlayer(other);

        private void CheckPlayer(Collider other)
        {
            if (!isActiveAndEnabled || other != player || !IsOnTreads()) return;
            inside = true;
            if (watching) return;

            if (gazeWeight <= .001f)
                trackingRotation = GetTargetRotation();
            minimumWatchEnd = Time.time + MinimumWatchTime;
            watching = true;
            animator.SetBool(Watching, true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (isActiveAndEnabled && other == player)
                Leave();
        }

        private void Leave()
        {
            if (!inside) return;
            inside = false;
            returnAt = Mathf.Max(minimumWatchEnd, Time.time + ExitGrace);
        }

        private void LateUpdate()
        {
            if (!globe) return;
            if (inside && (!player || !player.enabled || !IsOnTreads()))
                Leave();
            if (watching && ((!inside && Time.time >= returnAt) || !player || !player.enabled))
            {
                watching = false;
                inside = false;
                animator.SetBool(Watching, false);
            }

            if (watching)
                trackingRotation = Quaternion.RotateTowards(trackingRotation, GetTargetRotation(),
                    TrackingSpeed * Time.deltaTime);

            // The controller blends only the weight. The globe has a single rotation writer.
            globe.localRotation = Quaternion.Slerp(restRotation, trackingRotation, gazeWeight);
        }

        private bool IsOnTreads()
        {
            if (!stairSpace) return true;
            Bounds capsule = player.bounds;
            Vector3 foot = capsule.center - Vector3.up * capsule.extents.y;
            Vector3 local = stairSpace.InverseTransformPoint(foot);
            if (local.y < treadHeights.x - .55f || local.y > treadHeights.y + .70f)
                return false;
            float angle = Mathf.Atan2(local.x, -local.z) * Mathf.Rad2Deg;
            float center = (sectorAngles.x + sectorAngles.y) * .5f;
            return Mathf.Abs(Mathf.DeltaAngle(center, angle)) <= (sectorAngles.y - sectorAngles.x) * .5f;
        }

        private Quaternion GetTargetRotation()
        {
            Bounds capsule = player.bounds;
            Vector3 head = capsule.center + Vector3.up * Mathf.Max(0f, capsule.extents.y - HeadOffset);
            Vector3 direction = globe.parent.InverseTransformDirection(head - globe.position);
            direction = Quaternion.Inverse(authoredRotation) * direction;
            if (direction.sqrMagnitude < .0001f) return trackingRotation;

            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float horizontal = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
            float pitch = -Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg;
            return authoredRotation * Quaternion.Euler(
                Mathf.Clamp(pitch, -maximumPitch, maximumPitch),
                Mathf.Clamp(yaw, -maximumYaw, maximumYaw), 0f);
        }

        private void OnDisable()
        {
            if (!initialized) return;
            inside = watching = false;
            gazeWeight = 0f;
            if (animator && animator.isInitialized)
            {
                animator.SetBool(Watching, false);
                animator.Play("Base Layer.Rest", 0, 0f);
            }
            if (globe) globe.localRotation = restRotation;
        }
    }
}
