using UnityEngine;

namespace AeroForge
{
    public sealed class ChaseCamera : MonoBehaviour
    {
        public Transform Target;
        public Vector3 LocalOffset = new Vector3(0f, 4.5f, -11f);
        public float FollowSmoothness = 5f;
        public float LookHeight = 0.4f;

        private void LateUpdate()
        {
            if (Target == null) return;
            Vector3 desiredPosition = Target.TransformPoint(LocalOffset);
            transform.position = Vector3.Lerp(transform.position, desiredPosition,
                1f - Mathf.Exp(-FollowSmoothness * Time.deltaTime));
            Vector3 lookPoint = Target.position + Target.up * LookHeight + Target.forward * 2f;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(lookPoint - transform.position, Vector3.up),
                1f - Mathf.Exp(-FollowSmoothness * Time.deltaTime));
        }
    }
}