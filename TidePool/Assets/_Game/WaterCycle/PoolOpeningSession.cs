using System.Collections;
using TidePool.GiantHand;
using TidePool.GiantHand.AutoGrasp;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidePool.MainMenu
{
    public sealed class PoolOpeningSession : MonoBehaviour
    {
        internal const float InitialIntensity = .35f;
        private PlayerMovement player;
        private CameraFollow follow;
        private DryRegionCameraGuard dryGuard;
        private bool followWasEnabled, dryWasEnabled;
        private GiantHandOpeningPose hand;
        private Pose gameplayPose;
        private bool ownsOpening;

        public Camera View { get; private set; }
        public PoolWaterCycle Water { get; private set; }
        public bool Playing { get; private set; }
        internal Pose FramedWrist => hand.HeldWrist;

        internal static PoolOpeningSession Open(Scene pool, float height)
        {
            var water = Find<PoolWaterCycle>(pool);
            var follow = Find<CameraFollow>(pool);
            var palm = Find<GiantHandPalmControl>(pool);
            var arm = Find<GiantHandCircularArmDriver>(pool);
            var hand = Find<HandGripController>(pool);
            var grasp = Find<GraspController>(pool);
            var rest = FindRest(pool);
            var player = water && water.player ? water.player.GetComponent<PlayerMovement>() : null;
            if (!water || !water.waterFrame || !follow || !follow.TryGetComponent(out Camera camera) ||
                !player || !palm || !arm || !hand || !grasp || !rest || hand.fingers == null || hand.fingers.Length != 5 ||
                System.Array.Exists(hand.fingers, finger => !finger || !finger.wrist || !finger.joint1 || !finger.joint2 || !finger.joint3))
                return null;
            var session = water.gameObject.AddComponent<PoolOpeningSession>();
            if (!player.TryLockMovement(session))
            {
                Destroy(session);
                return null;
            }
            session.player = player;
            session.Water = water;
            session.View = camera;
            session.follow = follow;
            session.followWasEnabled = follow.enabled;
            session.gameplayPose = follow.PrepareOpeningTarget();
            session.dryGuard = camera.GetComponent<DryRegionCameraGuard>();
            session.dryWasEnabled = session.dryGuard && session.dryGuard.enabled;
            follow.enabled = false;
            if (session.dryGuard) session.dryGuard.enabled = false;
            water.BeginOpening(height, InitialIntensity);

            Vector3 heroPosition = rest.position + new Vector3(1.35f, -.3f, -.75f);
            Quaternion heroRotation = Quaternion.Euler(-30f, 0f, 0f) *
                Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(10f, 0f, -8f) * rest.rotation;
            session.hand = new GiantHandOpeningPose(palm, arm, grasp, hand, rest, new Pose(heroPosition, heroRotation));
            session.ownsOpening = true;
            return session;
        }

        internal void MoveHand(float release, float retract) => hand.Update(release, retract);

        internal void MoveCamera(Pose start, float progress)
        {
            View.transform.SetPositionAndRotation(Vector3.Lerp(start.position, gameplayPose.position, progress),
                Quaternion.Slerp(start.rotation, gameplayPose.rotation, progress));
        }

        internal void HandOff(Scene menu) => StartCoroutine(Finish(menu));

        private IEnumerator Finish(Scene menu)
        {
            if (menu.isLoaded) yield return SceneManager.UnloadSceneAsync(menu);
            yield return null;
            Water.CompleteOpening();
            gameplayPose = follow.PrepareOpeningTarget();
            View.transform.SetPositionAndRotation(gameplayPose.position, gameplayPose.rotation);
            hand.Restore();
            hand = null;
            follow.enabled = followWasEnabled;
            if (dryGuard) dryGuard.enabled = dryWasEnabled;
            player.ReleaseMovementLock(this);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Playing = true;
            ownsOpening = false;
        }

        private void OnDestroy()
        {
            if (!ownsOpening) return;
            if (player) player.ReleaseMovementLock(this);
        }

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out T first)) return first;
                else if (root.GetComponentInChildren<T>(true) is T child) return child;
            return null;
        }

        private static Transform FindRest(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                    if (item.name == "RestWristTarget") return item;
            return null;
        }
    }
}
