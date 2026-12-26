using UnityEngine;

namespace Rowing.Gameplay
{
    public enum RowingDifficulty
    {
        Training,
        Easy,
        Medium,
        Hard,
    }

    [CreateAssetMenu(fileName = "RowingCourse", menuName = "Rowing/Course Definition")]
    public sealed class RowingCourseDefinition : ScriptableObject
    {
        [SerializeField] private string courseId;
        [SerializeField] private string displayName;
        [SerializeField] private RowingDifficulty difficulty;
        [SerializeField] private string sceneName;

        public string CourseId => courseId;
        public string DisplayName => displayName;
        public RowingDifficulty Difficulty => difficulty;
        public string SceneName => sceneName;
        public bool IsAvailable
        {
            get
            {
                if (string.IsNullOrEmpty(sceneName)) return false;
#if UNITY_EDITOR
                foreach (var scene in UnityEditor.EditorBuildSettings.scenes)
                    if (scene.enabled && scene.path.EndsWith("/" + sceneName + ".unity",
                            System.StringComparison.Ordinal))
                        return true;
                return false;
#else
                return Application.CanStreamedLevelBeLoaded(sceneName);
#endif
            }
        }
    }
}
