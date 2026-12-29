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
            const float width = 400f;
            const float height = 465f;
            float scale = Mathf.Min(Screen.height * .8f / height, Screen.width * .9f / width);
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - width * scale) * .5f,
                    (Screen.height - height * scale) * .5f, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            try
            {
                const float x = 20f;
                const float y = 38f;
                GUI.Box(new Rect(0f, 0f, width, height), "COOPERATIVE ROWING");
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
                if (GUI.Button(new Rect(x, y + 376f, 360f, 36f), "Exit game"))
                    Application.Quit();
            }
            finally
            {
                GUI.enabled = true;
                GUI.matrix = previousMatrix;
            }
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
