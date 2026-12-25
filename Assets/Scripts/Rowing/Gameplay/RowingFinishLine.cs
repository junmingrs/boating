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
            if (boat == null) return;
            var body = boat.GetComponent<Rigidbody>();
            if (body != null && Vector3.Dot(body.linearVelocity, transform.forward) > 0.1f)
                session.Finish();
        }
    }
}
