namespace Rowing.Input
{
    // Positive drives forward; negative drives backward. Each oar is independent.
    public readonly struct RowingInputSample
    {
        public readonly float Left;
        public readonly float Right;

        public RowingInputSample(float left, float right)
        {
            Left = UnityEngine.Mathf.Clamp(left, -1f, 1f);
            Right = UnityEngine.Mathf.Clamp(right, -1f, 1f);
        }
    }

    public interface IRowingInput
    {
        RowingInputSample Sample { get; }
    }
}
