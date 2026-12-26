using System.Collections.Generic;
using Rowing.Boat;
using UnityEngine;

namespace Rowing.Environment
{
    [RequireComponent(typeof(Collider))]
    public sealed class RowingCurrentZone : MonoBehaviour
    {
        [SerializeField] private Vector3 direction = Vector3.forward;
        [SerializeField, Min(0f)] private float force = 40f;
        private readonly HashSet<Rigidbody> boats = new HashSet<Rigidbody>();

        private void OnTriggerEnter(Collider other)
        {
            var boat = other.GetComponentInParent<RowingBoatController>();
            if (boat != null && other == boat.GetComponent<BoxCollider>())
                boats.Add(boat.GetComponent<Rigidbody>());
        }

        private void OnTriggerExit(Collider other)
        {
            var boat = other.GetComponentInParent<RowingBoatController>();
            if (boat != null && other == boat.GetComponent<BoxCollider>())
                boats.Remove(boat.GetComponent<Rigidbody>());
        }

        private void FixedUpdate()
        {
            foreach (var boat in boats)
                if (boat != null)
                    boat.AddForce(direction.normalized * force, ForceMode.Force);
        }

        private void OnDisable()
        {
            boats.Clear();
        }
    }
}
