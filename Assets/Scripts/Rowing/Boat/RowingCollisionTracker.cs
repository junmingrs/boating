using UnityEngine;

namespace Rowing.Boat
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RowingCollisionTracker : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float minimumImpactSpeed = 0.8f;
        [SerializeField, Min(0f)] private float impactCooldown = 0.8f;

        private float lastImpactTime = float.NegativeInfinity;
        private Rigidbody body;
        public int Count { get; private set; }
        public int HullCollisions { get; private set; }
        public int LeftOarCollisions { get; private set; }
        public int RightOarCollisions { get; private set; }
        public string LastImpactColliderName { get; private set; }
        public string LastOtherColliderName { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < minimumImpactSpeed ||
                Time.time - lastImpactTime < impactCooldown)
                return;

            lastImpactTime = Time.time;
            Count++;
            Collider ownCollider = null;
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                ownCollider = contact.thisCollider.attachedRigidbody == body
                    ? contact.thisCollider : contact.otherCollider;
                var otherCollider = ownCollider == contact.thisCollider
                    ? contact.otherCollider : contact.thisCollider;
                LastOtherColliderName = otherCollider != null ? otherCollider.name : "unknown";
            }
            LastImpactColliderName = ownCollider != null ? ownCollider.name : "unknown";
            var oar = ownCollider != null ? ownCollider.GetComponentInParent<RowingOarCollisionPart>() : null;
            if (oar == null) HullCollisions++;
            else if (oar.LeftOar) LeftOarCollisions++;
            else RightOarCollisions++;
        }
    }
}
