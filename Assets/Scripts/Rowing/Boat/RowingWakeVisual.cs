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
        private MaterialPropertyBlock properties;
        private Vector3 lastPosition;
        private float strength;

        private void Awake()
        {
            boat = GetComponent<RowingBoatController>();
            properties = new MaterialPropertyBlock();
            lastPosition = transform.position;
            if (leftWake != null) leftWake.Clear();
            if (rightWake != null) rightWake.Clear();
            SetStrength(leftWake, 0f);
            SetStrength(rightWake, 0f);
        }

        private void LateUpdate()
        {
            if (Vector3.Distance(transform.position, lastPosition) > 4f)
            {
                if (leftWake != null) leftWake.Clear();
                if (rightWake != null) rightWake.Clear();
            }
            lastPosition = transform.position;
            float speed = boat != null && boat.enabled ? boat.Speed : 0f;
            bool moving = speed > wakeSpeed;
            float target = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(wakeSpeed, 7f, speed));
            strength = Mathf.MoveTowards(strength, target, Time.deltaTime * 2.5f);
            if (leftWake != null) leftWake.emitting = moving;
            if (rightWake != null) rightWake.emitting = moving;
            SetStrength(leftWake, strength);
            SetStrength(rightWake, strength);
        }

        private void SetStrength(TrailRenderer trail, float value)
        {
            if (trail == null) return;
            if (properties == null) properties = new MaterialPropertyBlock();
            trail.GetPropertyBlock(properties);
            properties.SetFloat("_WakeStrength", value);
            properties.SetFloat("_SoftEdges", 1f);
            trail.SetPropertyBlock(properties);
        }
    }
}
