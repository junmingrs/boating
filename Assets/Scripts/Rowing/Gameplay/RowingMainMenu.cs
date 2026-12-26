using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rowing.Gameplay
{
    public sealed class RowingMainMenu : MonoBehaviour
    {
        [SerializeField] private RowingCourseDefinition[] courses;
        private int selectedCourse;

        private void OnGUI()
        {
            float x = Screen.width * 0.5f - 180f;
            float y = Screen.height * 0.5f - 195f;
            GUI.Box(new Rect(x - 20f, y - 38f, 400f, 425f), "COOPERATIVE ROWING");
            GUI.Label(new Rect(x, y, 360f, 30f), "Choose a course, then choose how to row.");
            if (courses != null)
            {
                for (int i = 0; i < courses.Length; i++)
                {
                    var course = courses[i];
                    if (course == null) continue;
                    bool available = course.IsAvailable;
                    GUI.enabled = available;
                    string label = course.Difficulty + " — " + course.DisplayName +
                        (available ? (i == selectedCourse ? "  ✓" : "") : "  (not built)");
                    if (GUI.Button(new Rect(x, y + 37f + 43f * i, 360f, 38f), label))
                        SelectCourse(i);
                }
            }
            bool ready = courses != null && selectedCourse < courses.Length &&
                courses[selectedCourse] != null && courses[selectedCourse].IsAvailable;
            GUI.enabled = ready;
            if (GUI.Button(new Rect(x, y + 225f, 360f, 45f), "Solo — row both oars"))
                StartGame(false);
            if (GUI.Button(new Rect(x, y + 278f, 360f, 45f), "Co-op — share the oars"))
                StartGame(true);
            GUI.enabled = true;
            GUI.Label(new Rect(x, y + 342f, 360f, 28f), "Solo or co-op: both modes use the same boat.");
        }

        public bool SelectCourse(int index)
        {
            if (courses == null || index < 0 || index >= courses.Length ||
                courses[index] == null || !courses[index].IsAvailable)
                return false;
            selectedCourse = index;
            return true;
        }

        public void StartGame(bool cooperative)
        {
            if (!SelectCourse(selectedCourse))
                return;
            RowingGameSelection.Cooperative = cooperative;
            RowingGameSelection.Course = courses[selectedCourse];
            SceneManager.LoadScene(courses[selectedCourse].SceneName);
        }
    }
}
