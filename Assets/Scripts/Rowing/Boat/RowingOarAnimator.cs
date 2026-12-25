using Rowing.Input;
using UnityEngine;

namespace Rowing.Boat
{
    public sealed class RowingOarAnimator : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour inputSource;
        [SerializeField] private Transform leftPivot;
        [SerializeField] private Transform rightPivot;
        [SerializeField, Range(0f, 65f)] private float sweepDegrees = 35f;
        [SerializeField, Min(0.1f)] private float response = 9f;

        private IRowingInput input;

        private void Awake()
        {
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
        }

        private void LateUpdate()
        {
            if (input == null) return;
            var sample = input.Sample;
            Animate(leftPivot, sample.Left, -1f);
            Animate(rightPivot, sample.Right, 1f);
        }

        private void Animate(Transform pivot, float stroke, float side)
        {
            if (pivot == null) return;
            // A drive sweeps backward, then the blade returns while input recovers.
            Quaternion target = Quaternion.Euler(0f, side * stroke * sweepDegrees, 0f);
            pivot.localRotation = Quaternion.Slerp(
                pivot.localRotation, target, 1f - Mathf.Exp(-response * Time.deltaTime));
        }
    }
}
