using Rowing.Boat;
using UnityEngine;

namespace Rowing.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class RowingFinishLine : MonoBehaviour
    {
        [SerializeField] private RowingSandboxSession session;

        private void OnTriggerEnter(Collider other)
        {
            var boat = other.GetComponentInParent<RowingBoatController>();
            // Compound oar colliders must not cross the finish on behalf of the hull.
            if (boat == null || other != boat.GetComponent<BoxCollider>()) return;
            var body = boat.GetComponent<Rigidbody>();
            if (body != null && Vector3.Dot(body.linearVelocity, transform.forward) > 0.1f)
                session.Finish();
        }
    }
}
