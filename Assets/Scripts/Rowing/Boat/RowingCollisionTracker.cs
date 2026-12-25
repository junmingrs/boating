using UnityEngine;

namespace Rowing.Boat
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RowingCollisionTracker : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float minimumImpactSpeed = 0.8f;
        [SerializeField, Min(0f)] private float impactCooldown = 0.8f;

        private float lastImpactTime = float.NegativeInfinity;
        public int Count { get; private set; }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < minimumImpactSpeed ||
                Time.time - lastImpactTime < impactCooldown)
                return;

            lastImpactTime = Time.time;
            Count++;
        }
    }
}
