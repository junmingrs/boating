using RealisticWater;
using UnityEngine;

namespace Rowing.Boat
{
    // Rock only the decorative hull. The Rigidbody, oar colliders and cameras
    // remain stable so wave motion never changes the course's clearances.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RowingBoatVisualRock : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField, Min(0f)] private float bobHeight = 0.045f;
        [SerializeField, Min(0f)] private float pitchDegrees = 1.4f;
        [SerializeField, Min(0f)] private float rollDegrees = 2f;
        [SerializeField, Min(0f)] private float motionResponse = 6f;

        private const float HalfLength = 1.5f, HalfWidth = .7f;
        private Rigidbody body;
        private Vector3 restPosition;
        private Quaternion restRotation;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (visualRoot == null)
            {
                enabled = false;
                return;
            }
            restPosition = visualRoot.localPosition;
            restRotation = visualRoot.localRotation;
        }

        private float Wave(float x, float z) => WaterPhysics.Active.GetWaveHeight(transform.TransformPoint(new Vector3(x, 0f, z)));

        private void LateUpdate()
        {
            if (visualRoot == null) return;
            Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
            float motion = Mathf.Clamp01(body.linearVelocity.magnitude / 6f);
            float time = Time.time;
            float bob = (0.55f + 0.45f * motion) * bobHeight *
                Mathf.Sin(time * 2.8f);
            float pitch = pitchDegrees * (0.5f + 0.5f * motion) *
                Mathf.Sin(time * 2.1f + 0.6f);
            float roll = rollDegrees * (0.45f + 0.55f * motion) *
                Mathf.Sin(time * 1.8f + 1f) -
                Mathf.Clamp(localVelocity.x * 0.5f + body.angularVelocity.y * 1.5f, -2f, 2f);
            float response = motionResponse;
            if (WaterPhysics.Active != null)
            {
                // Ride the waves that are drawn: heave from their average, pitch and roll from the slope along the hull.
                float bow = Wave(0f, HalfLength), stern = Wave(0f, -HalfLength), port = Wave(-HalfWidth, 0f), starboard = Wave(HalfWidth, 0f);
                float rest = WaterPhysics.Active.transform.position.y;
                bob = bob * .25f + (bow + stern + port + starboard) * .25f - rest;
                pitch = pitch * .35f - Mathf.Atan2(bow - stern, HalfLength * 2f) * Mathf.Rad2Deg;
                roll = roll * .5f + Mathf.Atan2(starboard - port, HalfWidth * 2f) * Mathf.Rad2Deg * .6f;
                response = motionResponse * 2f;
            }
            float blend = 1f - Mathf.Exp(-response * Time.deltaTime);
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition,
                restPosition + Vector3.up * bob, blend);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation,
                restRotation * Quaternion.Euler(pitch, 0f, roll), blend);
        }
    }
}
