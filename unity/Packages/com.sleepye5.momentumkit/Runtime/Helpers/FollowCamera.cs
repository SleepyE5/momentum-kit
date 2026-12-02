using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>Keeps a camera at an offset from its target.</summary>
    [AddComponentMenu("Momentum Kit/Follow Camera")]
    public sealed class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 0f, -10f);
        [Tooltip("Higher catches up faster. Zero follows exactly.")]
        [Min(0f)] public float smoothing = 6f;
        public bool lookAtTarget;
        public Vector3 lookOffset;

        void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            Vector3 wanted = target.position + offset;
            float blend = smoothing > 0f ? 1f - Mathf.Exp(-smoothing * Time.deltaTime) : 1f;
            transform.position = Vector3.Lerp(transform.position, wanted, blend);

            if (lookAtTarget)
            {
                transform.LookAt(target.position + lookOffset);
            }
        }

        /// <summary>Jumps straight to the target.</summary>
        public void Snap()
        {
            transform.position = target.position + offset;
        }
    }
}
