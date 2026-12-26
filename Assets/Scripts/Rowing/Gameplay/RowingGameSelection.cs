namespace Rowing.Gameplay
{
    // Temporary session selection; course and persistence data can be added later.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class RowingGameSelection
    {
        public static bool Cooperative { get; set; }
        public static RowingCourseDefinition Course { get; set; }
    }

    public readonly struct RowingRunResult
    {
        public readonly float Seconds;
        public readonly int Collisions;
        public readonly bool Cooperative;
        public readonly string CourseId;
        public readonly RowingDifficulty Difficulty;

        public RowingRunResult(float seconds, int collisions, bool cooperative,
            string courseId, RowingDifficulty difficulty)
        {
            Seconds = seconds;
            Collisions = collisions;
            Cooperative = cooperative;
            CourseId = courseId;
            Difficulty = difficulty;
        }
    }
}
