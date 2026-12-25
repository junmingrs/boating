namespace Rowing.Gameplay
{
    // Temporary session selection; course and persistence data can be added later.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class RowingGameSelection
    {
        public static bool Cooperative { get; set; }
    }

    public readonly struct RowingRunResult
    {
        public readonly float Seconds;
        public readonly int Collisions;
        public readonly bool Cooperative;

        public RowingRunResult(float seconds, int collisions, bool cooperative)
        {
            Seconds = seconds;
            Collisions = collisions;
            Cooperative = cooperative;
        }
    }
}
