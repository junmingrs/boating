using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-time, reversible-in-Git layout pass on the three existing authored routes.
// It moves banks and scenery outward, not the route centerline or checkpoint order.
public static class RowingCourseFlowPass
{
    [MenuItem("Rowing/Widen courses and add start barriers")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");
        foreach (string name in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            if (GameObject.Find("Wider River Revision") != null)
                throw new InvalidOperationException(name + " was already widened.");
            Widen(scene, name, name == "SerpentGorge" ? 1.6f : 1.5f);
            EditorSceneManager.SaveScene(scene);
        }
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
    }

    private static void Widen(Scene scene, string name, float factor)
    {
        var water = GameObject.Find("River Water").GetComponent<MeshFilter>().sharedMesh;
        var ground = GameObject.Find("Grassland").GetComponent<MeshFilter>().sharedMesh;
        var old = water.vertices;
        var widened = (Vector3[])old.Clone();
        var land = ground.vertices;
        int segments = old.Length / 4;
        if (old.Length % 4 != 0 || land.Length != segments * 8)
            throw new InvalidOperationException(name + " has unexpected river mesh topology.");
        var landmarkRoot = GameObject.Find("Course Landmarks").transform;
        var widths = new float[segments + 1];

        for (int i = 0; i < segments; i++)
        {
            int v = i * 4;
            var oldLeft = (old[v] + old[v + 1]) * .5f;
            var oldRight = (old[v + 2] + old[v + 3]) * .5f;
            var newLeftA = Expand(old[v], old[v + 3], factor);
            var newLeftB = Expand(old[v + 1], old[v + 2], factor);
            var newRightB = Expand(old[v + 2], old[v + 1], factor);
            var newRightA = Expand(old[v + 3], old[v], factor);
            widened[v] = newLeftA;
            widened[v + 1] = newLeftB;
            widened[v + 2] = newRightB;
            widened[v + 3] = newRightA;

            int g = i * 8;
            land[g + 2] = AtHeight(newLeftB, land[g + 2].y);
            land[g + 3] = AtHeight(newLeftA, land[g + 3].y);
            land[g + 4] = AtHeight(newRightA, land[g + 4].y);
            land[g + 5] = AtHeight(newRightB, land[g + 5].y);
            MoveBank("Left Bank " + i, newLeftA, newLeftB);
            MoveBank("Right Bank " + i, newRightA, newRightB);

            var oldEdge = new[] { oldLeft, oldRight };
            var newEdge = new[] {
                (newLeftA + newLeftB) * .5f, (newRightA + newRightB) * .5f
            };
            for (int side = 0; side < 2; side++)
            {
                string suffix = side == 0 ? " West" : " East";
                foreach (string prefix in new[] { "Tree ", "Cliff " })
                {
                    var part = landmarkRoot.Find(prefix + i + suffix);
                    if (part != null) part.position += newEdge[side] - oldEdge[side];
                }
            }
            widths[i] = Vector3.Distance(newLeftA, newRightA);
            widths[i + 1] = Vector3.Distance(newLeftB, newRightB);
        }
        water.vertices = widened;
        water.RecalculateNormals();
        water.RecalculateBounds();
        ground.vertices = land;
        ground.RecalculateNormals();
        ground.RecalculateBounds();
        EditorUtility.SetDirty(water);
        EditorUtility.SetDirty(ground);

        // Existing rocks now sit nearer the bank, leaving a clear central flow.
        int[] removeRocks = name == "WillowLake" ? new[] { 2 } :
            name == "TimberCreek" ? new[] { 2 } : new[] { 2, 4 };
        foreach (int index in removeRocks)
        {
            var rock = GameObject.Find("Rock " + index);
            if (rock != null) UnityEngine.Object.DestroyImmediate(rock);
        }
        if (name != "WillowLake")
        {
            var extraLog = GameObject.Find("Moving Log 2");
            if (extraLog != null) UnityEngine.Object.DestroyImmediate(extraLog);
        }
        for (int i = 1; i <= 5; i++)
        {
            var rock = GameObject.Find("Rock " + i);
            if (rock == null) continue;
            int section = name == "WillowLake" ? 2 : name == "TimberCreek"
                ? (i == 1 ? 2 : 8) : (i == 1 ? 1 : i == 3 ? 5 : 9);
            int v = section * 4;
            var center = (widened[v] + widened[v + 3] +
                widened[v + 1] + widened[v + 2]) * .25f;
            var side = ((widened[v + 2] + widened[v + 3]) -
                (widened[v] + widened[v + 1])).normalized;
            float sign = name == "SerpentGorge" && i == 3 ? 1f :
                name == "TimberCreek" && i == 3 ? 1f : -1f;
            var position = center + side * sign * (widths[section] * .5f - 3.5f);
            position.y = rock.transform.position.y;
            rock.transform.position = position;
        }

        foreach (var zone in scene.GetRootGameObjects())
        {
            if (!zone.name.StartsWith("Current Zone ", StringComparison.Ordinal)) continue;
            var box = zone.GetComponent<BoxCollider>();
            int section = name == "TimberCreek" ?
                (zone.name.EndsWith("1", StringComparison.Ordinal) ? 4 : 7) :
                zone.name.EndsWith("1", StringComparison.Ordinal) ? 2 :
                zone.name.EndsWith("2", StringComparison.Ordinal) ? 5 :
                zone.name.EndsWith("3", StringComparison.Ordinal) ? 8 : 10;
            var size = box.size;
            size.x = Mathf.Min(widths[section], widths[section + 1]) - 3f;
            box.size = size;
        }
        for (int i = 0; i < widths.Length; i++)
        {
            var gate = GameObject.Find("Checkpoint " + (i + 1));
            if (gate == null) continue;
            SetGateWidth(gate, widths[GateSection(name, i)]);
        }
        SetGateWidth(GameObject.Find("Finish Trigger"), widths[segments]);
        if (name == "TimberCreek")
            WidenBridge(landmarkRoot.Find("Timber Creek Bridge"), widened, widths[7]);
        var firstCenter = (widened[0] + widened[3]) * .5f;
        var nextCenter = (widened[1] + widened[2]) * .5f;
        var barrier = new GameObject("Start Barrier");
        barrier.transform.position = firstCenter + (firstCenter - nextCenter).normalized * 1.1f +
            Vector3.down * .16f;
        barrier.transform.rotation = Quaternion.LookRotation(nextCenter - firstCenter);
        barrier.transform.localScale = new Vector3(widths[0] + 3f, 1f, 1.5f);
        barrier.AddComponent<BoxCollider>();
        var boom = GameObject.CreatePrimitive(PrimitiveType.Cube);
        boom.name = "Start Boom";
        boom.transform.SetParent(barrier.transform, false);
        boom.transform.localPosition = new Vector3(0f, .2f, 0f);
        boom.transform.localScale = new Vector3(1f, .14f, .08f);
        UnityEngine.Object.DestroyImmediate(boom.GetComponent<Collider>());
        boom.GetComponent<MeshRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Boat.mat");

        foreach (var root in scene.GetRootGameObjects())
        {
            var camera = root.GetComponent<Rowing.Camera.RowingSandboxCamera>();
            if (camera == null) continue;
            var serialized = new SerializedObject(camera);
            serialized.FindProperty("followSpeed").floatValue = 3f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        new GameObject("Wider River Revision");
    }

    private static int GateSection(string name, int index)
    {
        var gates = name == "WillowLake" ? new[] { 4, 6 } :
            name == "TimberCreek" ? new[] { 3, 6, 8 } : new[] { 3, 6, 8, 11 };
        return gates[index];
    }

    private static Vector3 Expand(Vector3 edge, Vector3 opposite, float factor)
    {
        var center = (edge + opposite) * .5f;
        return center + (edge - center) * factor;
    }

    private static Vector3 AtHeight(Vector3 position, float height)
    {
        position.y = height;
        return position;
    }

    private static void MoveBank(string name, Vector3 a, Vector3 b)
    {
        var bank = GameObject.Find(name).transform;
        var position = (a + b) * .5f;
        position.y = bank.position.y;
        bank.position = position;
        bank.rotation = Quaternion.LookRotation(b - a);
        var scale = bank.localScale;
        scale.z = Vector3.Distance(a, b) + .75f;
        bank.localScale = scale;
    }

    private static void SetGateWidth(GameObject gate, float width)
    {
        var box = gate.GetComponent<BoxCollider>();
        var size = box.size;
        size.x = width - 1f;
        box.size = size;
        float buoyOffset = width * .5f - 1f;
        foreach (string side in new[] { "Left", "Right" })
        {
            string name = gate.name == "Finish Trigger" ?
                "Finish " + side + " Buoy" : gate.name + " " + side + " Buoy";
            var buoy = GameObject.Find(name);
            if (buoy == null) throw new InvalidOperationException("Missing " + name);
            var position = gate.transform.position +
                gate.transform.right * (side == "Left" ? -buoyOffset : buoyOffset);
            position.y = buoy.transform.position.y;
            buoy.transform.position = position;
        }
    }

    private static void WidenBridge(Transform bridge, Vector3[] water, float width)
    {
        var deck = bridge.Find("Bridge Deck");
        var scale = deck.localScale;
        scale.x = width + 2f;
        deck.localScale = scale;
        var center = (water[7 * 4] + water[7 * 4 + 3]) * .5f;
        var across = (water[7 * 4 + 3] - water[7 * 4]).normalized;
        Transform left = null, right = null;
        foreach (Transform child in bridge)
        {
            if (child.name != "Bridge Pillar") continue;
            if (left == null) left = child;
            else right = child;
        }
        if (left == null || right == null)
            throw new InvalidOperationException("Timber Creek bridge pillars are missing.");
        var a = center - across * (width * .5f - .6f);
        var b = center + across * (width * .5f - .6f);
        a.y = left.position.y;
        b.y = right.position.y;
        left.position = a;
        right.position = b;
    }
}
