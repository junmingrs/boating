using UnityEngine;

namespace Rowing.Environment
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RowingMovingLog : MonoBehaviour
    {
        [SerializeField] private Vector3 travel = new Vector3(4f, 0f, 0f);
        [SerializeField, Min(0.01f)] private float cyclesPerSecond = 0.12f;
        private Rigidbody body;
        private Vector3 origin;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            origin = body.position;
        }

        private void FixedUpdate()
        {
            float phase = (Mathf.Sin(Time.fixedTime * cyclesPerSecond * 2f * Mathf.PI) + 1f) * 0.5f;
            body.MovePosition(origin + travel * (phase - 0.5f));
        }
    }
}
