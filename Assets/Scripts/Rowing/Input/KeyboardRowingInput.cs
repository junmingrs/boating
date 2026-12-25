using UnityEngine;
using UnityEngine.InputSystem;

namespace Rowing.Input
{
    public sealed class KeyboardRowingInput : MonoBehaviour, IRowingInput
    {
        [Header("Temporary keyboard bindings")]
        [SerializeField] private Key leftForward = Key.Q;
        [SerializeField] private Key leftReverse = Key.A;
        [SerializeField] private Key rightForward = Key.E;
        [SerializeField] private Key rightReverse = Key.D;
        [SerializeField, Min(0.05f)] private float driveSeconds = 0.55f;
        [SerializeField, Min(0.05f)] private float recoverySeconds = 0.25f;
        [SerializeField, Min(0.1f)] private float response = 8f;

        private float leftPhase;
        private float rightPhase;
        private float leftValue;
        private float rightValue;
        private int lastLeftDirection;
        private int lastRightDirection;

        public RowingInputSample Sample => new RowingInputSample(leftValue, rightValue);

        private void Update()
        {
            var keyboard = Keyboard.current;
            int left = keyboard == null ? 0 : (keyboard[leftForward].isPressed ? 1 : 0) - (keyboard[leftReverse].isPressed ? 1 : 0);
            int right = keyboard == null ? 0 : (keyboard[rightForward].isPressed ? 1 : 0) - (keyboard[rightReverse].isPressed ? 1 : 0);
            leftValue = Step(left, ref lastLeftDirection, ref leftPhase, leftValue);
            rightValue = Step(right, ref lastRightDirection, ref rightPhase, rightValue);
        }

        private float Step(int direction, ref int previous, ref float phase, float current)
        {
            if (direction != previous)
                phase = 0f;
            previous = direction;

            float target = 0f;
            if (direction != 0)
            {
                float cycle = driveSeconds + recoverySeconds;
                target = phase < driveSeconds ? direction : 0f;
                phase = (phase + Time.deltaTime) % cycle;
            }
            return Mathf.MoveTowards(current, target, response * Time.deltaTime);
        }
    }
}
