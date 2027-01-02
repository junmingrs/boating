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
        [SerializeField, Min(0f)] private float fastWaterDrag = 2.4f;
        [SerializeField, Min(0f)] private float idleForwardDrag = 45f;
        [SerializeField, Min(0f)] private float lateralDrag = 35f;
        [SerializeField, Min(0f)] private float angularDamping = 16f;
        [SerializeField, Min(0f)] private float idleAngularDamping = 14f;
        [SerializeField, Min(0f)] private float pairedStrokeDamping = 110f;
        [SerializeField, Min(0f)] private float maxImpactYawRate = 0.8f;
        [SerializeField, Min(0.1f)] private float comfortableYawRate = 1f;
        [SerializeField, Min(0f)] private float excessYawDrag = 650f;
        [SerializeField, Min(0.1f)] private float maxHorizontalSpeed = 9f;
        [SerializeField, Min(0f)] private float speedLimitDrag = 400f;

        private Rigidbody body;
        private IRowingInput input;
        private float timeSinceStroke;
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

            float engagement = Mathf.Max(Mathf.Abs(sample.Left), Mathf.Abs(sample.Right));
            timeSinceStroke = engagement > .05f ? 0f : timeSinceStroke + Time.fixedDeltaTime;
            // The short recovery between held strokes is not a release.
            float coastDrag = timeSinceStroke > .25f ? idleForwardDrag : 0f;
            Vector3 velocity = body.linearVelocity;
            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            body.AddForce(transform.TransformDirection(new Vector3(
                -localVelocity.x * lateralDrag, 0f,
                -localVelocity.z * (forwardDrag + coastDrag +
                    Mathf.Abs(localVelocity.z) * fastWaterDrag))));
            // Let an active stroke swing the hull, but let the water settle
            // residual spin when both rowers release their oars.
            body.AddTorque(Vector3.up * (-body.angularVelocity.y *
                (angularDamping + idleAngularDamping * (1f - engagement))));
            // Matching forward strokes straighten residual yaw without snapping
            // the hull to a heading or moving it toward a course centerline.
            float matchedForward = Mathf.Max(0f, Mathf.Min(sample.Left, sample.Right) -
                Mathf.Abs(sample.Left - sample.Right));
            body.AddTorque(Vector3.up *
                (-body.angularVelocity.y * pairedStrokeDamping * matchedForward));
            float yaw = body.angularVelocity.y;
            if (Mathf.Abs(yaw) > comfortableYawRate)
                body.AddTorque(Vector3.up * (-Mathf.Sign(yaw) *
                    (Mathf.Abs(yaw) - comfortableYawRate) * excessYawDrag));

            Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (horizontal.magnitude > maxHorizontalSpeed)
                body.AddForce(-horizontal.normalized * (horizontal.magnitude - maxHorizontalSpeed) * speedLimitDrag);
        }

        private void ApplyOar(float intensity, Vector3 point)
        {
            float scale = intensity < 0f ? reverseMultiplier : 1f;
            body.AddForceAtPosition(transform.forward * (intensity * scale * thrust),
                transform.TransformPoint(point), ForceMode.Force);
        }

        private void OnCollisionEnter(Collision collision)
        {
            LimitImpactSpin();
        }

        private void OnCollisionStay(Collision collision)
        {
            LimitImpactSpin();
        }

        private void LimitImpactSpin()
        {
            // Banks can push the bow sideways, but must not wind the hull up
            // into an uncontrollable spin while it is in contact with a wall.
            var yaw = body.angularVelocity;
            yaw.y = Mathf.Clamp(yaw.y, -maxImpactYawRate, maxImpactYawRate);
            body.angularVelocity = yaw;
        }
    }
}
