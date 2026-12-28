using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Rowing.Boat;

// Repeatable editor-side builder for the original placeholder boat. Never runs in a player build.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class RowboatBuilder
{
    private static readonly List<Vector3> Vertices = new List<Vector3>();
    private static readonly List<int> Outer = new List<int>();
    private static readonly List<int> Inner = new List<int>();

    private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool inside = false)
    {
        int start = Vertices.Count;
        Vertices.Add(a);
        Vertices.Add(b);
        Vertices.Add(c);
        Vertices.Add(d);
        var triangles = inside ? Inner : Outer;
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 3);
    }

    private static UnityEngine.Mesh CreateHull()
    {
        float[] z = { -1.85f, -1.55f, -0.55f, 0.75f, 1.35f, 1.90f };
        float[] widths = { 0.45f, 0.78f, 0.92f, 0.86f, 0.62f, 0.07f };
        Vertices.Clear();
        Outer.Clear();
        Inner.Clear();
        for (int i = 0; i < z.Length - 1; i++)
        {
            float x0 = widths[i], x1 = widths[i + 1], z0 = z[i], z1 = z[i + 1];
            Vector3 ol0 = new Vector3(-x0, .48f, z0), ol1 = new Vector3(-x1, .48f, z1);
            Vector3 or0 = new Vector3(x0, .48f, z0), or1 = new Vector3(x1, .48f, z1);
            Vector3 bl0 = new Vector3(-x0 * .66f, -.48f, z0), bl1 = new Vector3(-x1 * .66f, -.48f, z1);
            Vector3 br0 = new Vector3(x0 * .66f, -.48f, z0), br1 = new Vector3(x1 * .66f, -.48f, z1);
            Vector3 il0 = new Vector3(-x0 * .77f, .44f, z0), il1 = new Vector3(-x1 * .77f, .44f, z1);
            Vector3 ir0 = new Vector3(x0 * .77f, .44f, z0), ir1 = new Vector3(x1 * .77f, .44f, z1);
            Vector3 fl0 = new Vector3(-x0 * .60f, -.18f, z0), fl1 = new Vector3(-x1 * .60f, -.18f, z1);
            Vector3 fr0 = new Vector3(x0 * .60f, -.18f, z0), fr1 = new Vector3(x1 * .60f, -.18f, z1);
            Quad(ol0, bl0, bl1, ol1);
            Quad(or0, or1, br1, br0);
            Quad(bl0, br0, br1, bl1);
            Quad(ol0, ol1, il1, il0);
            Quad(ir0, ir1, or1, or0);
            Quad(il0, il1, fl1, fl0, true);
            Quad(ir0, fr0, fr1, ir1, true);
            Quad(fl0, fl1, fr1, fr0, true);
        }
        var mesh = new UnityEngine.Mesh { name = "Rowboat Low-poly Hull" };
        mesh.SetVertices(Vertices);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(Outer, 0);
        mesh.SetTriangles(Inner, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    [MenuItem("Rowing/Repair placeholder rowboat")]
    public static void Repair()
    {
        var boat = GameObject.Find("Rowboat");
        if (boat == null || SceneManager.GetActiveScene().name != "RowingSandbox")
        {
            Debug.LogError("Open RowingSandbox in Edit Mode before repairing the rowboat.");
            return;
        }
        var hull = boat.transform.Find("Hull");
        var bow = boat.transform.Find("Bow") ?? boat.transform.Find("Bow Deck");
        if (hull == null || bow == null)
        {
            Debug.LogError("Original placeholder boat parts not found.");
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Art/Models"))
            AssetDatabase.CreateFolder("Assets/Art", "Models");
        const string meshPath = "Assets/Art/Models/RowboatHull.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(meshPath);
        if (mesh == null)
        {
            mesh = CreateHull();
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Boat.mat");
        var oar = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Oar.mat");
        const string insidePath = "Assets/Art/Materials/Sandbox_Boat_Interior.mat";
        var interior = AssetDatabase.LoadAssetAtPath<Material>(insidePath);
        if (interior == null)
        {
            interior = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "Sandbox_Boat_Interior",
                color = new Color(.25f, .12f, .055f),
            };
            AssetDatabase.CreateAsset(interior, insidePath);
        }

        Undo.RecordObject(hull, "Align rowing hull");
        hull.localPosition = Vector3.zero;
        hull.localRotation = Quaternion.identity;
        hull.localScale = Vector3.one;
        Undo.RecordObject(hull.GetComponent<MeshFilter>(), "Replace rowing hull mesh");
        hull.GetComponent<MeshFilter>().sharedMesh = mesh;
        Undo.RecordObject(hull.GetComponent<MeshRenderer>(), "Set hull materials");
        hull.GetComponent<MeshRenderer>().sharedMaterials = new[] { wood, interior };

        Undo.RecordObject(bow, "Align bow deck");
        bow.name = "Bow Deck";
        bow.localPosition = new Vector3(0f, .13f, 1.55f);
        bow.localScale = new Vector3(.46f, .10f, .5f);
        bow.GetComponent<MeshRenderer>().sharedMaterial = oar;

        if (boat.transform.Find("Rowing Bench") == null)
            Undo.RegisterCreatedObjectUndo(Cube("Rowing Bench", boat.transform,
                new Vector3(0f, .05f, -.52f), new Vector3(1.45f, .12f, .42f), oar), "Add rowing bench");
        if (boat.transform.Find("Stern Transom") == null)
            Undo.RegisterCreatedObjectUndo(Cube("Stern Transom", boat.transform,
                new Vector3(0f, -.05f, -1.79f), new Vector3(.98f, .58f, .12f), wood), "Add stern transom");
        foreach (int side in new[] { -1, 1 })
        {
            var pivot = boat.transform.Find(side < 0 ? "Left Oar Pivot" : "Right Oar Pivot");
            Undo.RecordObject(pivot, "Align rowing oar");
            pivot.localPosition = new Vector3(side * .96f, .17f, -.25f);
            var marker = pivot.GetComponent<RowingOarCollisionPart>();
            if (marker == null) marker = Undo.AddComponent<RowingOarCollisionPart>(pivot.gameObject);
            var serializedMarker = new SerializedObject(marker);
            serializedMarker.FindProperty("leftOar").boolValue = side < 0;
            serializedMarker.ApplyModifiedProperties();
            var shaft = pivot.Find("Oar Shaft");
            if (shaft != null && shaft.GetComponent<Collider>() == null)
            {
                var shaftCollider = Undo.AddComponent<CapsuleCollider>(shaft.gameObject);
                shaftCollider.direction = 1;
                shaftCollider.radius = 1f;
                shaftCollider.height = 2f;
            }
            if (pivot.Find("Paddle Blade") == null)
                Undo.RegisterCreatedObjectUndo(Cube("Paddle Blade", pivot,
                    new Vector3(side * 2.28f, -.10f, 0f), new Vector3(.48f, .055f, .28f), oar), "Add paddle blade");
            var blade = pivot.Find("Paddle Blade");
            if (blade != null && blade.GetComponent<Collider>() == null)
                Undo.AddComponent<BoxCollider>(blade.gameObject);
        }
        Undo.RecordObject(boat.GetComponent<BoxCollider>(), "Match boat collider");
        boat.GetComponent<BoxCollider>().size = new Vector3(1.86f, .72f, 3.8f);
        Undo.RecordObject(boat.GetComponent<Rigidbody>(), "Enable oar sweep collision");
        boat.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        PrefabUtility.ApplyPrefabInstance(boat, InteractionMode.AutomatedAction);
        boat.transform.position = new Vector3(0f, .4f, -22f);
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("Repaired RowboatPlaceholder prefab and RowingSandbox scene.");
    }
}
