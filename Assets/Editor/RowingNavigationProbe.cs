using System.Collections.Generic;
using Rowing.Boat;
using Rowing.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Editor-only automated keyboard smoke test, not a gameplay autopilot.
// It attempts to follow the authored channel in Play Mode without teleporting.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class RowingNavigationProbe
{
    private static readonly List<Vector3> Route = new List<Vector3>();
    private static RowingBoatController boat;
    private static RowingSandboxSession session;
    private static float startedAt;
    private static int nextPoint;
    private static Vector3 lastPosition;
    private static bool running;
    public static string Status { get; private set; } = "Not started";

    public static void Start()
    {
        if (!EditorApplication.isPlaying || running)
        {
            Debug.LogWarning("Navigation probe must start once during Play Mode.");
            return;
        }
        boat = Object.FindAnyObjectByType<RowingBoatController>();
        session = Object.FindAnyObjectByType<RowingSandboxSession>();
        var river = GameObject.Find("River Water");
        if (boat == null || session == null || river == null || Keyboard.current == null)
        {
            Status = "Missing boat, session, river or keyboard";
            return;
        }
        Route.Clear();
        var vertices = river.GetComponent<MeshFilter>().sharedMesh.vertices;
        for (int i = 0; i < vertices.Length; i += 4)
            Route.Add((vertices[i] + vertices[i + 3]) * .5f);
        Route.Add((vertices[vertices.Length - 3] + vertices[vertices.Length - 2]) * .5f);
        nextPoint = 1;
        lastPosition = boat.transform.position;
        startedAt = Time.realtimeSinceStartup;
        Status = "Running " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        running = true;
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Debug.Log("Navigation probe started with " + Route.Count + " route points.");
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingPlayMode) Stop("Stopped when Play Mode exited");
    }

    private static void Stop(string status)
    {
        if (!running) return;
        running = false;
        Status = status;
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        if (Keyboard.current != null)
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        Debug.Log("Navigation probe: " + status);
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || boat == null || session == null)
        {
            Stop("Stopped: scene changed");
            return;
        }
        if (session.Result.HasValue)
        {
            Stop("Finished in " + session.Result.Value.Seconds.ToString("F1") +
                "s; impacts=" + session.Result.Value.Collisions);
            return;
        }
        if (Time.realtimeSinceStartup - startedAt > 150f)
        {
            Stop("Timed out at checkpoint " + session.CheckpointsPassed + "/" +
                session.CheckpointCount + "; position " + boat.transform.position);
            return;
        }
        var position = boat.transform.position;
        // Recovery teleports the boat to a cleared gate. Reacquire the nearby
        // route rather than continuing to aim for a point beyond the next gate.
        if (Vector3.Distance(position, lastPosition) > 4f)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < Route.Count; i++)
            {
                float distance = (Route[i] - position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                nextPoint = i;
            }
        }
        lastPosition = position;
        while (nextPoint < Route.Count - 1)
        {
            Vector3 segment = (Route[nextPoint] - Route[nextPoint-1]).normalized;
            if (Vector3.Dot(position - Route[nextPoint],segment) < -9f) break;
            nextPoint++;
        }
        Vector3 direction = Vector3.ProjectOnPlane(Route[nextPoint] - position, Vector3.up).normalized;
        float angle = Vector3.SignedAngle(boat.transform.forward,direction,Vector3.up);
        float yawRate = boat.GetComponent<Rigidbody>().angularVelocity.y;
        float desiredRate = Mathf.Clamp(angle * Mathf.Deg2Rad * .7f,-.55f,.55f);
        float rateError = desiredRate - yawRate;
        KeyboardState state;
        if (angle > 65f && boat.Speed < 1.5f && rateError > .2f)
            state = new KeyboardState(Key.Q,Key.D);
        else if (angle < -65f && boat.Speed < 1.5f && rateError < -.2f)
            state = new KeyboardState(Key.A,Key.E);
        else if (rateError > .13f) state = new KeyboardState(Key.Q);
        else if (rateError < -.13f) state = new KeyboardState(Key.E);
        else if (Mathf.Abs(angle) < 12f) state = new KeyboardState(Key.Q,Key.E);
        else state = new KeyboardState();
        InputSystem.QueueStateEvent(Keyboard.current,state);
        Status = "Point " + nextPoint + "/" + (Route.Count-1) +
            "; checkpoint " + session.CheckpointsPassed + "/" + session.CheckpointCount +
            "; position " + position + "; heading error " + angle.ToString("F0") + "°";
    }
}
