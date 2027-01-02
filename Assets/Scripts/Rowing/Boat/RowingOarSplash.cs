using Rowing.Input;
using UnityEngine;

namespace Rowing.Boat
{
    // Two independent cosmetic emitters; neither participates in boat physics.
    [RequireComponent(typeof(RowingBoatController))]
    public sealed class RowingOarSplash : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour inputSource;
        [SerializeField] private Transform leftBlade;
        [SerializeField] private Transform rightBlade;
        [SerializeField] private ParticleSystem leftSplash;
        [SerializeField] private ParticleSystem rightSplash;
        [SerializeField] private float waterHeight = -0.025f;
        [SerializeField, Min(0f)] private float particlesPerSecond = 13f;

        private IRowingInput input;
        private RowingBoatController boat;
        private float leftRemainder;
        private float rightRemainder;

        private void Awake()
        {
            boat = GetComponent<RowingBoatController>();
            input = inputSource as IRowingInput;
            if (input != null) return;
            foreach (var component in GetComponents<MonoBehaviour>())
                if (component is IRowingInput source)
                {
                    input = source;
                    break;
                }
        }

        private void LateUpdate()
        {
            if (input == null || boat == null || !boat.enabled) return;
            var sample = input.Sample;
            EmitAtBlade(leftBlade, leftSplash, sample.Left, ref leftRemainder);
            EmitAtBlade(rightBlade, rightSplash, sample.Right, ref rightRemainder);
        }

        private void EmitAtBlade(Transform blade, ParticleSystem splash, float stroke, ref float remainder)
        {
            if (blade == null || splash == null) return;
            var p = blade.position;
            // A folded blade is inside the boat; only outboard strokes splash.
            if (Mathf.Abs(transform.InverseTransformPoint(p).x) < 1.03f) return;
            if (p.y > waterHeight + .2f) return;
            splash.transform.position = new Vector3(p.x, waterHeight, p.z);
            // No spray during recovery or idle; a held drive creates small
            // repeated splashes in time with the existing stroke cycle.
            float engagement = Mathf.Abs(stroke);
            if (engagement <= .25f) return;
            remainder += Mathf.InverseLerp(.25f, 1f, engagement) * particlesPerSecond * Time.deltaTime;
            int count = Mathf.Min(4, Mathf.FloorToInt(remainder));
            if (count < 1) return;
            remainder -= count;
            splash.Emit(count);
        }
    }
}
