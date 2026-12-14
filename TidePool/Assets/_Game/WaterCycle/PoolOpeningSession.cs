using System.Collections;
using TidePool.GiantHand;
using TidePool.GiantHand.AutoGrasp;
using UnityEngine;
using UnityEngine.SceneManagement;

//在第一关场景中控制开场演出，并在结束后交还玩法控制权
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

        //查找泳池、玩家、相机和巨手组件，检查五指骨骼绑定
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
            //创建开场控制组件，先申请玩家移动锁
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
            //记录玩法镜头目标和相机组件状态，再临时关闭跟随与干区限制
            session.gameplayPose = follow.PrepareOpeningTarget();
            session.dryGuard = camera.GetComponent<DryRegionCameraGuard>();
            session.dryWasEnabled = session.dryGuard && session.dryGuard.enabled;
            follow.enabled = false;
            if (session.dryGuard) session.dryGuard.enabled = false;
            //设置演出开始时的水位和渗水强度
            water.BeginOpening(height, InitialIntensity);

            //以巨手的静止腕部目标为基准，计算开场展示姿势
            Vector3 heroPosition = rest.position + new Vector3(1.35f, -.3f, -.75f);
            Quaternion heroRotation = Quaternion.Euler(-30f, 0f, 0f) *
                Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(10f, 0f, -8f) * rest.rotation;
            session.hand = new GiantHandOpeningPose(palm, arm, grasp, hand, rest, new Pose(heroPosition, heroRotation));
            session.ownsOpening = true;
            return session;
        }

        //按进度驱动巨手松开和收回
        internal void MoveHand(float release, float retract) => hand.Update(release, retract);

        //插值相机位置和旋转，从开场镜头过渡到玩法镜头
        internal void MoveCamera(Pose start, float progress)
        {
            View.transform.SetPositionAndRotation(Vector3.Lerp(start.position, gameplayPose.position, progress),
                Quaternion.Slerp(start.rotation, gameplayPose.rotation, progress));
        }

        //启动开场结束后的控制权交接
        internal void HandOff(Scene menu) => StartCoroutine(Finish(menu));

        private IEnumerator Finish(Scene menu)
        {
            //等待主菜单卸载后结束泳池演出
            if (menu.isLoaded) yield return SceneManager.UnloadSceneAsync(menu);
            yield return null;
            Water.CompleteOpening();
            //按演出结束后的场景状态重新计算安全的玩法镜头
            gameplayPose = follow.PrepareOpeningTarget();
            View.transform.SetPositionAndRotation(gameplayPose.position, gameplayPose.rotation);
            //恢复巨手控制、相机跟随和玩家移动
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

        //开场提前销毁时释放本组件持有的移动锁
        private void OnDestroy()
        {
            if (!ownsOpening) return;
            if (player) player.ReleaseMovementLock(this);
        }

        //在指定场景的根物体和子物体中查找组件
        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out T first)) return first;
                else if (root.GetComponentInChildren<T>(true) is T child) return child;
            return null;
        }

        //按名称查找巨手的静止腕部目标
        private static Transform FindRest(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                    if (item.name == "RestWristTarget") return item;
            return null;
        }
    }
}