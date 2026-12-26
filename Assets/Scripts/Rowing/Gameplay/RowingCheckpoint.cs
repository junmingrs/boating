using Rowing.Boat;
using UnityEngine;

namespace Rowing.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class RowingCheckpoint : MonoBehaviour
    {
        [SerializeField] private RowingSandboxSession session;
        [SerializeField] private int order;
        public int Order => order;

        private void OnTriggerEnter(Collider other)
        {
            var boat = other.GetComponentInParent<RowingBoatController>();
            if (boat == null || other != boat.GetComponent<BoxCollider>()) return;
            var body = boat.GetComponent<Rigidbody>();
            if (body != null && Vector3.Dot(body.linearVelocity, transform.forward) > 0.1f)
                session.PassCheckpoint(this);
        }
    }
}
