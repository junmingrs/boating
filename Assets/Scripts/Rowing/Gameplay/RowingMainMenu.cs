using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rowing.Gameplay
{
    public sealed class RowingMainMenu : MonoBehaviour
    {
        private void OnGUI()
        {
            float x = Screen.width * 0.5f - 180f;
            float y = Screen.height * 0.5f - 125f;
            GUI.Box(new Rect(x - 20f, y - 38f, 400f, 255f), "ROWING SANDBOX");
            GUI.Label(new Rect(x, y, 360f, 32f), "One boat. Two independent oars.");
            if (GUI.Button(new Rect(x, y + 45f, 360f, 45f), "Solo — row both oars"))
                StartGame(false);
            if (GUI.Button(new Rect(x, y + 100f, 360f, 45f), "Co-op — share the oars"))
                StartGame(true);
            GUI.Label(new Rect(x, y + 160f, 360f, 27f), "Handcrafted courses are in development.");
        }

        public void StartGame(bool cooperative)
        {
            RowingGameSelection.Cooperative = cooperative;
            SceneManager.LoadScene("RowingSandbox");
        }
    }
}
