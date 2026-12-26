using UnityEngine;

namespace Rowing.Boat
{
    // Cosmetic trails only; no wake forces, particles or additional colliders.
    [RequireComponent(typeof(RowingBoatController))]
    public sealed class RowingWakeVisual : MonoBehaviour
    {
        [SerializeField] private TrailRenderer leftWake;
        [SerializeField] private TrailRenderer rightWake;
        [SerializeField, Min(0f)] private float wakeSpeed = 1.2f;
        private RowingBoatController boat;

        private void Awake()
        {
            boat = GetComponent<RowingBoatController>();
            if (leftWake != null) leftWake.Clear();
            if (rightWake != null) rightWake.Clear();
        }

        private void LateUpdate()
        {
            bool moving = boat != null && boat.enabled && boat.Speed > wakeSpeed;
            if (leftWake != null) leftWake.emitting = moving;
            if (rightWake != null) rightWake.emitting = moving;
        }
    }
}
