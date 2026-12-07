using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidePool.Bathhouse
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BathhouseFinaleCameraTrigger : MonoBehaviour
    {
        private Collider cameraProbe;
        private Action cameraInside;

        internal static BathhouseFinaleCameraTrigger Install(Scene scene, Transform view, Bounds platform, Action cameraInside)
        {
            var area = new GameObject("Finale camera trigger", typeof(BoxCollider), typeof(BathhouseFinaleCameraTrigger));
            SceneManager.MoveGameObjectToScene(area, scene);
            area.transform.position = new Vector3(platform.center.x, platform.max.y + .75f, platform.center.z);
            var box = area.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(platform.size.x + 8.5f, 8f, platform.size.z + 8.5f);

            var probe = new GameObject("Finale roaming camera probe", typeof(Rigidbody), typeof(SphereCollider));
            probe.transform.SetParent(view, false);
            var body = probe.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var sphere = probe.GetComponent<SphereCollider>();
            sphere.radius = .10f;
            sphere.isTrigger = true;

            var trigger = area.GetComponent<BathhouseFinaleCameraTrigger>();
            trigger.cameraProbe = sphere;
            trigger.cameraInside = cameraInside;
            return trigger;
        }

        private void OnTriggerEnter(Collider other) => CheckCamera(other);

        // Closing the letter while the camera is already inside does not require a second entry.
        private void OnTriggerStay(Collider other) => CheckCamera(other);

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
