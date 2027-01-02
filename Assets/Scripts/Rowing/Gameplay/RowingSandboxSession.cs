using Rowing.Boat;
using Rowing.Camera;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Rowing.Gameplay
{
    public sealed class RowingSandboxSession : MonoBehaviour
    {
        [SerializeField] private RowingBoatController boat;
        [SerializeField] private RowingSandboxCamera cameraModes;
        [SerializeField] private UnityEngine.Camera mapCamera;
        [SerializeField] private RowingCourseDefinition courseDefinition;
        [SerializeField] private RowingCheckpoint[] checkpoints;
        private RowingCollisionTracker collisions;
        private Vector3 startingPosition;
        private Quaternion startingRotation;
        private RenderTexture mapTexture;
        private float countdown = 3f;
        private float elapsed;
        private bool finished;
        private bool paused;
        private const string ControlsHiddenKey = "Rowing.ControlsHidden";
        private bool controlsHidden;
        private int nextCheckpoint;
        public RowingRunResult? Result { get; private set; }
        public int CheckpointsPassed => nextCheckpoint;
        public int CheckpointCount => checkpoints != null ? checkpoints.Length : 0;

        private void Awake()
        {
            controlsHidden = PlayerPrefs.GetInt(ControlsHiddenKey) == 1;
            if (courseDefinition != null)
                RowingGameSelection.Course = courseDefinition;
            if (boat != null)
            {
                startingPosition = boat.transform.position;
                startingRotation = boat.transform.rotation;
                collisions = boat.GetComponent<RowingCollisionTracker>();
            }
            if (mapCamera == null) return;
            mapTexture = new RenderTexture(256, 256, 16) { name = "Rowing Minimap" };
            mapCamera.targetTexture = mapTexture;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame && !finished)
                {
                    paused = !paused;
                    Time.timeScale = paused ? 0f : 1f;
                }
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    Retry();
                    return;
                }
                if (keyboard.hKey.wasPressedThisFrame) ToggleControls();
                if (keyboard.fKey.wasPressedThisFrame && !finished && boat != null)
                    RecoverBoat();
            }
            if (paused || finished) return;
            if (countdown > 0f)
            {
                countdown -= Time.deltaTime;
                if (countdown <= 0f) boat.enabled = true;
            }
            else elapsed += Time.deltaTime;

            if (mapCamera != null && boat != null)
            {
                var p = boat.transform.position;
                // Keep the map north-up while showing more of the channel ahead.
                mapCamera.transform.position = new Vector3(p.x, 65f, p.z + 8f);
            }
        }

        public void Finish()
        {
            if (finished || countdown > 0f || nextCheckpoint < CheckpointCount) return;
            finished = true;
            boat.enabled = false;
            // The disabled controller no longer applies water drag, so the body itself coasts to a stop.
            var body = boat.GetComponent<Rigidbody>();
            body.linearDamping = body.angularDamping = 1f;
            var course = RowingGameSelection.Course;
            Result = new RowingRunResult(elapsed, collisions != null ? collisions.Count : 0,
                cameraModes != null && cameraModes.Cooperative, course != null ? course.CourseId : "training",
                course != null ? course.Difficulty : RowingDifficulty.Training);
        }

        public void PassCheckpoint(RowingCheckpoint checkpoint)
        {
            if (finished || countdown > 0f || nextCheckpoint >= CheckpointCount ||
                checkpoints[nextCheckpoint] != checkpoint || checkpoint.Order != nextCheckpoint)
                return;
            nextCheckpoint++;
            // A recovery keeps run time and impact count, but never forces a player
            // who cleared several gates to repeat the entire course.
            startingPosition = checkpoint.transform.position + checkpoint.transform.forward * 4f;
            startingPosition.y = boat.transform.position.y;
            startingRotation = checkpoint.transform.rotation;
        }

        public void Retry()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("RowingMainMenu");
        }

        /// <summary>Shows or hides the list of keys. The choice is remembered for the next run.</summary>
        public void ToggleControls()
        {
            controlsHidden = !controlsHidden;
            PlayerPrefs.SetInt(ControlsHiddenKey, controlsHidden ? 1 : 0);
        }

        private void RecoverBoat()
        {
            var body = boat.GetComponent<Rigidbody>();
            body.position = startingPosition;
            body.rotation = startingRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            // Recovery does not reset elapsed time or collisions.
        }

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 18, normal = { textColor = Color.white } };
            var boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, normal = { textColor = Color.white } };
            if (mapTexture != null)
            {
                float mapSize = Mathf.Clamp(Screen.width * 0.115f, 170f, 256f);
                GUI.Box(new Rect(8f, 8f, mapSize + 16f, mapSize + 43f), "");
                GUI.DrawTexture(new Rect(16f, 16f, mapSize, mapSize), mapTexture);
                GUI.Label(new Rect(16f, mapSize + 20f, mapSize, 25f), "N ↑   MINIMAP", style);
            }
            string status = finished ? "FINISHED" : paused ? "PAUSED" :
                countdown > 0f ? Mathf.CeilToInt(countdown).ToString() :
                elapsed.ToString("F1") + " s";
            GUI.Box(new Rect(Screen.width - 165f, 8f, 157f, 35f), status, boxStyle);
            if (finished || paused)
            {
                const float width = 270f;
                const float height = 155f;
                float scale = Mathf.Min(Screen.height * .8f / height, Screen.width * .9f / width);
                var previousMatrix = GUI.matrix;
                GUI.matrix = Matrix4x4.TRS(
                    new Vector3((Screen.width - width * scale) * .5f,
                        (Screen.height - height * scale) * .5f, 0f),
                    Quaternion.identity, new Vector3(scale, scale, 1f));
                try
                {
                    string summary = finished && Result.HasValue
                        ? "Finished in " + Result.Value.Seconds.ToString("F1") + "s\n" +
                          "Collisions: " + Result.Value.Collisions + "\n" +
                          Result.Value.Difficulty + " / " + (Result.Value.Cooperative ? "Co-op" : "Solo")
                        : "PAUSED";
                    GUI.Box(new Rect(0f, 0f, width, height), summary, boxStyle);
                    if (GUI.Button(new Rect(15f, 75f, 115f, 40f), "Retry")) Retry();
                    if (GUI.Button(new Rect(140f, 75f, 115f, 40f), "Main menu")) ReturnToMenu();
                }
                finally
                {
                    GUI.matrix = previousMatrix;
                }
            }
            float footerWidth = Mathf.Min(1040f, Screen.width - 16f);
            float footerHeight = controlsHidden ? 40f : 74f, footerTop = Screen.height - 8f - footerHeight;
            GUI.Box(new Rect(8f, footerTop, footerWidth, footerHeight), "");
            // Clickable while the mouse is free (paused, co-op, third person); the mouse looks around in solo first person.
            if (GUI.Button(new Rect(8f, footerTop - 34f, 160f, 30f), controlsHidden ? "Show controls (H)" : "Hide controls (H)"))
                ToggleControls();
            GUI.Label(new Rect(16f, footerTop + (controlsHidden ? 7f : 14f), footerWidth - 16f, footerHeight - 12f),
                (controlsHidden ? "" : "Q+E forward • Q/E steer • A+D reverse • Mouse look • Ctrl+wheel zoom • C view • Tab mode • Esc pause • F recover • R retry\n") +
                (cameraModes != null && cameraModes.Cooperative ? "CO-OP" : "SOLO") + "  |  " +
                (cameraModes != null && cameraModes.FirstPerson ? "FIRST PERSON" : "THIRD PERSON") +
                "  |  Speed " + (boat != null ? boat.Speed.ToString("F1") : "0") +
                " m/s  |  Collisions " + (collisions != null ? collisions.Count : 0) +
                "  |  Checkpoints " + nextCheckpoint + "/" + CheckpointCount, style);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (mapCamera != null) mapCamera.targetTexture = null;
            if (mapTexture != null)
            {
                if (RenderTexture.active == mapTexture) RenderTexture.active = null;
                Destroy(mapTexture);
            }
        }
    }
}
