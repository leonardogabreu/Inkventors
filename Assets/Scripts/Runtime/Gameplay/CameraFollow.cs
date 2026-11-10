using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>Smoothly follows the target on the side-view plane, keeping a fixed offset.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 2.5f, -14f);
        public float smoothTime = 0.25f;

        Vector3 velocity;

        void LateUpdate()
        {
            if (target == null) return;
            transform.position = Vector3.SmoothDamp(transform.position, target.position + offset, ref velocity, smoothTime);
        }
    }
}
