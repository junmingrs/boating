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
        private int pairedDirection;

        public RowingInputSample Sample => new RowingInputSample(leftValue, rightValue);

        private void Update()
        {
            var keyboard = Keyboard.current;
            bool reversePair = keyboard != null &&
                keyboard[leftReverse].isPressed && keyboard[rightReverse].isPressed;
            bool forwardPair = keyboard != null &&
                keyboard[leftForward].isPressed && keyboard[rightForward].isPressed &&
                !keyboard[leftReverse].isPressed && !keyboard[rightReverse].isPressed;
            int pairDirection = reversePair ? -1 : forwardPair ? 1 : 0;
            if (pairDirection != 0)
            {
                if (pairDirection != pairedDirection)
                {
                    leftPhase = 0f;
                    leftValue = rightValue = 0f;
                }
                leftValue = Step(pairDirection, ref lastLeftDirection, ref leftPhase, leftValue);
                rightPhase = leftPhase;
                lastRightDirection = pairDirection;
                rightValue = leftValue;
            }
            else
            {
                int left = keyboard == null ? 0 :
                    (keyboard[leftForward].isPressed ? 1 : 0) -
                    (keyboard[leftReverse].isPressed ? 1 : 0);
                int right = keyboard == null ? 0 :
                    (keyboard[rightForward].isPressed ? 1 : 0) -
                    (keyboard[rightReverse].isPressed ? 1 : 0);
                leftValue = Step(left, ref lastLeftDirection, ref leftPhase, leftValue);
                rightValue = Step(right, ref lastRightDirection, ref rightPhase, rightValue);
            }
            pairedDirection = pairDirection;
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
                // The blade catches immediately, then gets stronger mid-drive.
                // Only the recovery phase is unpowered.
                float driveProgress = phase / driveSeconds;
                target = phase < driveSeconds
                    ? direction * (0.55f + 0.45f * Mathf.Sin(Mathf.PI * driveProgress))
                    : 0f;
                phase = (phase + Time.deltaTime) % cycle;
            }
            return Mathf.MoveTowards(current, target, response * Time.deltaTime);
        }
    }
}
