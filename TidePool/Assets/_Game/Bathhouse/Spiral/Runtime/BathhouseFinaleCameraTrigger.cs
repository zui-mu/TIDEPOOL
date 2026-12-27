using System;
using UnityEngine;
using UnityEngine.SceneManagement;

//摄像机区域触发器脚本
namespace TidePool.Bathhouse
{
    //强制要求挂了这个脚本的物体必须自带一个盒状碰撞器（BoxCollider）
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BathhouseFinaleCameraTrigger : MonoBehaviour
    {
        private Collider cameraProbe;
        //存下外部传进来的回调函数（也就是 BathhouseFinale.OnCameraInPromptArea），相机一进门就调它
        private Action cameraInside;

        //架设感应盒与相机探针
        internal static BathhouseFinaleCameraTrigger Install(Scene scene, Transform view, Bounds platform, Action cameraInside)
        {
            //在平台上方搭建隐形感应大盒子
            var area = new GameObject("Finale camera trigger", typeof(BoxCollider), typeof(BathhouseFinaleCameraTrigger));
            //场景
            SceneManager.MoveGameObjectToScene(area, scene);
            //位置
            area.transform.position = new Vector3(platform.center.x, platform.max.y + .75f, platform.center.z);
            //设为“触发器”
            var box = area.GetComponent<BoxCollider>();
            box.isTrigger = true;
            //把盒子的长宽在平台原有尺寸基础上各外扩 8.5
            box.size = new Vector3(platform.size.x + 8.5f, 8f, platform.size.z + 8.5f);

            //再建一个名为“漫游相机探针”的小物体，挂上刚体和球形碰撞器。
            var probe = new GameObject("Finale roaming camera probe", typeof(Rigidbody), typeof(SphereCollider));
            //把探针设为摄像机 view 的子物体；第二个参数 false 表示不保留世界坐标，让它直接归零贴在摄像机的正中心，跟着镜头一起移动。
            probe.transform.SetParent(view, false);
            //两个碰撞器相撞时，至少有一方必须带 Rigidbody 才会触发事件
            var body = probe.GetComponent<Rigidbody>();
            //把刚体设为运动学模式并关掉重力（不掉下去也不受物理推力）
            body.isKinematic = true;
            body.useGravity = false;
            //把球形探针半径设为 0.10 米（10 厘米的小感应球），同样设为触发器，不会撞到场景里的任何物体。
            var sphere = probe.GetComponent<SphereCollider>();
            sphere.radius = .10f;
            sphere.isTrigger = true;

            //取出大盒子上的本脚本组件。
            var trigger = area.GetComponent<BathhouseFinaleCameraTrigger>();
            //记下刚才做的相机探针球，后面只响应它。
            trigger.cameraProbe = sphere;
            //把外部回调存起来。
            trigger.cameraInside = cameraInside;
            //把装配好的触发器返回给调用方保存。
            return trigger;
        }

        //当有物体刚进入大盒子时，立刻调用 CheckCamera 检查是不是相机探针。
        private void OnTriggerEnter(Collider other) => CheckCamera(other);

        // Closing the letter while the camera is already inside does not require a second entry.
        private void OnTriggerStay(Collider other) => CheckCamera(other);

        //当物体停留在大盒子内部期间，每个物理帧都继续调用 CheckCamera。
        private void CheckCamera(Collider other)
        {
            if (other == cameraProbe) cameraInside?.Invoke();
        }

        private void OnDestroy()
        {
            if (cameraProbe) Destroy(cameraProbe.gameObject);
        }
    }
}
