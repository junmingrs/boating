using Rowing.Input;
using UnityEngine;

namespace Rowing.Boat
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RowingBoatController : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour inputSource;
        [Header("Oar force points (local space)")]
        [SerializeField] private Vector3 leftOarPoint = new Vector3(-0.85f, 0f, -0.2f);
        [SerializeField] private Vector3 rightOarPoint = new Vector3(0.85f, 0f, -0.2f);
        [Header("Handling")]
        [SerializeField, Min(0f)] private float thrust = 85f;
        [SerializeField, Range(0f, 1f)] private float reverseMultiplier = 0.7f;
        [SerializeField, Min(0f)] private float forwardDrag = 7f;
        [SerializeField, Min(0f)] private float lateralDrag = 35f;
        [SerializeField, Min(0f)] private float angularDamping = 16f;
        [SerializeField, Min(0.1f)] private float maxHorizontalSpeed = 9f;

        private Rigidbody body;
        private IRowingInput input;
        public float Speed => body == null ? 0f : Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            input = inputSource as IRowingInput;
            if (input == null)
            {
                foreach (var component in GetComponents<MonoBehaviour>())
                {
                    if (component is IRowingInput source)
                    {
                        input = source;
                        break;
                    }
                }
            }
            if (input == null)
            {
                Debug.LogError("Rowing boat needs a component implementing IRowingInput.", this);
                enabled = false;
                return;
            }
            body.constraints |= RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = new Vector3(0f, -0.3f, 0f);
        }

        private void FixedUpdate()
        {
            if (input == null) return;
            var sample = input.Sample;
            ApplyOar(sample.Left, leftOarPoint);
            ApplyOar(sample.Right, rightOarPoint);

            Vector3 velocity = body.linearVelocity;
            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            body.AddForce(transform.TransformDirection(new Vector3(
                -localVelocity.x * lateralDrag, 0f, -localVelocity.z * forwardDrag)));
            body.AddTorque(Vector3.up * (-body.angularVelocity.y * angularDamping));

            Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (horizontal.magnitude > maxHorizontalSpeed)
                body.AddForce(-horizontal.normalized * (horizontal.magnitude - maxHorizontalSpeed) * lateralDrag);
        }

        private void ApplyOar(float intensity, Vector3 point)
        {
            float scale = intensity < 0f ? reverseMultiplier : 1f;
            body.AddForceAtPosition(transform.forward * (intensity * scale * thrust),
                transform.TransformPoint(point), ForceMode.Force);
        }
    }
}
