using UnityEngine;

namespace RealisticWater
{
    /// <summary>Optional: floats a Rigidbody on the waves by pushing up at several points under it.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FloatingBody : MonoBehaviour
    {
        [SerializeField, Tooltip("Local points that push. Empty uses the four lower corners of the collider.")] private Vector3[] points = new Vector3[0];
        [SerializeField, Min(.01f), Tooltip("Metres a point sinks before it pushes with full strength")] private float depth = .5f;
        [SerializeField, Min(1.01f), Tooltip("Push when fully under, compared with the weight. 2 floats half submerged.")] private float buoyancy = 2f;
        [SerializeField, Min(0f)] private float waterDrag = 2.5f;

        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (points.Length > 0) return;
            Bounds box = TryGetComponent(out BoxCollider shape) ? new Bounds(shape.center, shape.size) : new Bounds(Vector3.zero, Vector3.one);
            points = new[]
            {
                new Vector3(box.min.x, box.min.y, box.min.z), new Vector3(box.max.x, box.min.y, box.min.z),
                new Vector3(box.min.x, box.min.y, box.max.z), new Vector3(box.max.x, box.min.y, box.max.z)
            };
        }

        private void FixedUpdate()
        {
            WaterPhysics water = WaterPhysics.Active;
            if (water == null) return;
            float share = body.mass / points.Length;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 at = transform.TransformPoint(points[i]);
                water.GetWaveHeightAndNormal(at, out float height, out Vector3 normal);
                float under = Mathf.Clamp01((height - at.y) / depth);
                if (under <= 0f) continue;
                Vector3 push = normal * (-Physics.gravity.y * buoyancy * under) - body.GetPointVelocity(at) * (waterDrag * under);
                body.AddForceAtPosition(push * share, at);
            }
        }
    }
}
