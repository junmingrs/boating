using System;
using System.Collections.Generic;
using System.Linq;
using Rowing.Environment;
using Rowing.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Authored route points, not a runtime procedural course generator.
public static class RowingCourseBuilder
{
    private struct Bend
    {
        public readonly float X, Z, Width;
        public Bend(float x, float z, float width) { X = x; Z = z; Width = width; }
        public Vector3 Center => new Vector3(X, 0f, Z);
    }

    private sealed class Design
    {
        public string Name;
        public Bend[] Route;
        public int[] Checkpoints;
        public int[] RockSections;
        public int[] LogSections;
        public int[] CurrentSections;
        public int IslandSection = -1;
        public float CurrentForce;
    }

    private static Design GetDesign(string name)
    {
        switch (name)
        {
            case "WillowLake": return new Design
            {
                Name = name,
                Route = new[] {
                    new Bend(0,-35,22), new Bend(0,-22,22), new Bend(3,-9,19),
                    new Bend(6,4,19), new Bend(6,19,16), new Bend(2,33,21),
                    new Bend(-3,47,18), new Bend(-3,61,15), new Bend(0,75,18),
                },
                Checkpoints = new[] { 4, 6 }, RockSections = new[] { 2, 5 },
                LogSections = Array.Empty<int>(), CurrentSections = Array.Empty<int>(),
            };
            case "TimberCreek": return new Design
            {
                Name = name,
                Route = new[] {
                    new Bend(0,-42,20), new Bend(1,-29,18), new Bend(7,-16,17),
                    new Bend(12,-3,20), new Bend(11,11,16), new Bend(1,24,19),
                    new Bend(-8,38,16), new Bend(-8,53,21), new Bend(1,67,17),
                    new Bend(8,81,15), new Bend(7,96,18),
                },
                Checkpoints = new[] { 3, 6, 8 }, RockSections = new[] { 2, 4, 8 },
                LogSections = new[] { 5, 9 }, CurrentSections = new[] { 4, 7 },
                IslandSection = 7, CurrentForce = 48f,
            };
            case "SerpentGorge": return new Design
            {
                Name = name,
                Route = new[] {
                    new Bend(0,-47,19), new Bend(6,-34,17), new Bend(12,-21,14),
                    new Bend(4,-7,17), new Bend(-7,7,13), new Bend(-12,21,18),
                    new Bend(-2,35,12), new Bend(10,49,18), new Bend(12,63,14),
                    new Bend(3,77,13), new Bend(-9,91,17), new Bend(-8,105,14),
                    new Bend(4,119,19),
                },
                Checkpoints = new[] { 3, 6, 8, 11 }, RockSections = new[] { 1, 3, 5, 7, 9 },
                LogSections = new[] { 4, 10 }, CurrentSections = new[] { 2, 5, 8, 10 },
                IslandSection = 7, CurrentForce = 85f,
            };
            default: throw new ArgumentException("Unknown handcrafted course: " + name);
        }
    }

    private static GameObject Root(Scene scene, string name)
    {
        return scene.GetRootGameObjects().FirstOrDefault(go => go.name == name);
    }

    private static Material Material(string filename)
    {
        return AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/" + filename + ".mat");
    }

    private static void Link(UnityEngine.Object owner, string property, UnityEngine.Object target)
    {
        var serialized = new SerializedObject(owner);
        serialized.FindProperty(property).objectReferenceValue = target;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Vector3 Tangent(Bend[] bends, int index)
    {
        int previous = Mathf.Max(index - 1, 0);
        int next = Mathf.Min(index + 1, bends.Length - 1);
        return (bends[next].Center - bends[previous].Center).normalized;
    }

    private static Vector3 Side(Bend[] bends, int index)
    {
        var tangent = Tangent(bends, index);
        return new Vector3(tangent.z, 0f, -tangent.x);
    }

    private static void Quad(List<Vector3> vertices, List<int> triangles,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int start = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
    }

    private static Mesh SaveMesh(string path, List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void Surface(string title, Mesh mesh, Material material)
    {
        var go = new GameObject(title);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void CreateRiver(Design design)
    {
        var waterVerts = new List<Vector3>();
        var waterTris = new List<int>();
        var landVerts = new List<Vector3>();
        var landTris = new List<int>();
        var bends = design.Route;
        for (int i = 0; i < bends.Length - 1; i++)
        {
            var leftA = bends[i].Center - Side(bends, i) * bends[i].Width * .5f;
            var leftB = bends[i+1].Center - Side(bends, i+1) * bends[i+1].Width * .5f;
            var rightA = bends[i].Center + Side(bends, i) * bends[i].Width * .5f;
            var rightB = bends[i+1].Center + Side(bends, i+1) * bends[i+1].Width * .5f;
            Quad(waterVerts, waterTris, leftA + Vector3.down*.06f,
                leftB + Vector3.down*.06f, rightB + Vector3.down*.06f, rightA + Vector3.down*.06f);
            Quad(landVerts, landTris, new Vector3(-55,-.13f,bends[i].Z),
                new Vector3(-55,-.13f,bends[i+1].Z), leftB + Vector3.down*.13f,
                leftA + Vector3.down*.13f);
            Quad(landVerts, landTris, rightA + Vector3.down*.13f,
                rightB + Vector3.down*.13f, new Vector3(55,-.13f,bends[i+1].Z),
                new Vector3(55,-.13f,bends[i].Z));
            Bank("Left Bank " + i, leftA, leftB);
            Bank("Right Bank " + i, rightA, rightB);
        }
        string folder = "Assets/Art/Models";
        Surface("River Water", SaveMesh(folder+"/"+design.Name+"_Water.asset",waterVerts,waterTris),
            Material("Sandbox_Water"));
        Surface("Grassland", SaveMesh(folder+"/"+design.Name+"_Ground.asset",landVerts,landTris),
            Material("Sandbox_Grass"));
    }

    private static void Bank(string name, Vector3 a, Vector3 b)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = (a + b)*.5f + Vector3.up*.35f;
        go.transform.rotation = Quaternion.LookRotation(b - a);
        go.transform.localScale = new Vector3(1.25f, 1.3f, Vector3.Distance(a,b)+.75f);
        go.GetComponent<MeshRenderer>().sharedMaterial = Material("Sandbox_Grass");
    }

    private static Vector3 Along(Design design, int section, float fraction, float offset = 0f)
    {
        var a = design.Route[section];
        var b = design.Route[section+1];
        var normal = Vector3.Lerp(Side(design.Route,section),Side(design.Route,section+1),fraction).normalized;
        return Vector3.Lerp(a.Center,b.Center,fraction) + normal * offset;
    }

    private static void Rock(Design design, int section, int index)
    {
        float offset = design.Name == "WillowLake"
            ? (index % 2 == 0 ? -8f : 8f)
            : design.Name == "TimberCreek"
                ? (index == 2 ? -7.7f : index % 2 == 0 ? -6.2f : 6f)
                : (index % 2 == 0 ? -3.7f : 3.5f);
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Rock " + (index+1);
        go.transform.position = Along(design, section, .55f, offset) + Vector3.up*.48f;
        go.transform.rotation = Quaternion.Euler(0f,section*37f,8f);
        go.transform.localScale = new Vector3(2.2f,1.1f,2.2f);
        go.GetComponent<MeshRenderer>().sharedMaterial = Material("Sandbox_Rock");
    }

    private static void Island(Design design, int section)
    {
        var island = GameObject.CreatePrimitive(PrimitiveType.Cube);
        island.name = "Fork Island";
        island.transform.position = Along(design,section,.5f) + Vector3.up*.33f;
        island.transform.rotation = Quaternion.LookRotation(
            design.Route[section+1].Center - design.Route[section].Center);
        island.transform.localScale = new Vector3(2.4f,.85f,5f);
        island.GetComponent<MeshRenderer>().sharedMaterial = Material("Sandbox_Grass");
    }

    private static void MovingLog(Design design, int section, int index)
    {
        var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        log.name = "Moving Log " + (index+1);
        log.transform.position = Along(design,section,.45f) + Vector3.up*.2f;
        log.transform.rotation = Quaternion.Euler(0f,0f,90f);
        log.transform.localScale = new Vector3(.27f,1.35f,.27f);
        log.GetComponent<MeshRenderer>().sharedMaterial = Material("Sandbox_Boat");
        var rigidbody = log.AddComponent<Rigidbody>();
        rigidbody.isKinematic = true;
        var mover = log.AddComponent<RowingMovingLog>();
        var serialized = new SerializedObject(mover);
        serialized.FindProperty("travel").vector3Value = Side(design.Route,section)*4f;
        serialized.FindProperty("cyclesPerSecond").floatValue = .10f + index*.025f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Current(Design design, int section, int index)
    {
        var go = new GameObject("Current Zone " + (index+1));
        go.transform.position = Along(design,section,.5f) + Vector3.up*.3f;
        go.transform.rotation = Quaternion.LookRotation(
            design.Route[section+1].Center - design.Route[section].Center);
        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(design.Route[section].Width-3f,1.5f,7f);
        var component = go.AddComponent<RowingCurrentZone>();
        Vector3 direction = Tangent(design.Route,section) +
            Side(design.Route,section)*(index%2==0 ? .25f : -.25f);
        var serialized = new SerializedObject(component);
        serialized.FindProperty("direction").vector3Value = direction.normalized;
        serialized.FindProperty("force").floatValue = design.CurrentForce;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        for (int i = -1; i <= 1; i++)
        {
            var arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.name = "Flow Marker";
            arrow.transform.SetParent(go.transform,false);
            arrow.transform.localPosition = new Vector3(i*2.1f,-.31f,0f);
            arrow.transform.localScale = new Vector3(.16f,.025f,1.8f);
            arrow.GetComponent<MeshRenderer>().sharedMaterial = Material("Sandbox_Finish");
            UnityEngine.Object.DestroyImmediate(arrow.GetComponent<Collider>());
        }
    }

    private static void Buoy(string name, Vector3 location)
    {
        var buoy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        buoy.name = name;
        buoy.transform.position = location + Vector3.up*.45f;
        buoy.transform.localScale = new Vector3(.4f,.5f,.4f);
        buoy.GetComponent<MeshRenderer>().sharedMaterial = Material("Sandbox_Finish");
    }

    private static void Gates(Design design, Scene scene)
    {
        var session = Root(scene,"Sandbox Session").GetComponent<RowingSandboxSession>();
        string courseAssetName = design.Name == "WillowLake" ? "Easy" :
            design.Name == "TimberCreek" ? "Medium" : "Hard";
        var definition = AssetDatabase.LoadAssetAtPath<RowingCourseDefinition>(
            "Assets/ScriptableObjects/Courses/" + courseAssetName + ".asset");
        Link(session,"courseDefinition",definition);
        var checkpoints = new List<RowingCheckpoint>();
        foreach (int index in design.Checkpoints)
        {
            var point = design.Route[index];
            var gate = new GameObject("Checkpoint " + (checkpoints.Count+1));
            gate.transform.SetPositionAndRotation(point.Center+Vector3.up*.4f,
                Quaternion.LookRotation(Tangent(design.Route,index)));
            var collider = gate.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(point.Width-1f,2f,.7f);
            var component = gate.AddComponent<RowingCheckpoint>();
            var serialized = new SerializedObject(component);
            serialized.FindProperty("session").objectReferenceValue = session;
            serialized.FindProperty("order").intValue = checkpoints.Count;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            checkpoints.Add(component);
            var side = Side(design.Route,index);
            Buoy(gate.name+" Left Buoy",point.Center-side*(point.Width*.5f-1f));
            Buoy(gate.name+" Right Buoy",point.Center+side*(point.Width*.5f-1f));
        }
        var sessionData = new SerializedObject(session);
        var array = sessionData.FindProperty("checkpoints");
        array.arraySize = checkpoints.Count;
        for (int i=0;i<checkpoints.Count;i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = checkpoints[i];
        sessionData.ApplyModifiedPropertiesWithoutUndo();

        var last = design.Route[design.Route.Length-1];
        var before = design.Route[design.Route.Length-2];
        var forward = (last.Center-before.Center).normalized;
        var finishPoint = last.Center - forward*3f;
        var finish = Root(scene,"Finish Trigger");
        finish.transform.SetPositionAndRotation(finishPoint+Vector3.up*.4f,
            Quaternion.LookRotation(forward));
        finish.GetComponent<BoxCollider>().size = new Vector3(last.Width-1f,2f,.7f);
        var finishSide = Side(design.Route,design.Route.Length-1);
        Buoy("Finish Left Buoy",finishPoint-finishSide*(last.Width*.5f-1f));
        Buoy("Finish Right Buoy",finishPoint+finishSide*(last.Width*.5f-1f));
    }

    public static void Build(string name)
    {
        var design = GetDesign(name);
        var sandbox = SceneManager.GetSceneByName("RowingSandbox");
        if (!sandbox.IsValid() || !sandbox.isLoaded || sandbox.isDirty)
            throw new InvalidOperationException("Open the saved RowingSandbox before building a course.");
        string path = "Assets/Scenes/" + name + ".unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            throw new InvalidOperationException(path + " exists. Refusing to overwrite it.");
        EditorSceneManager.SaveScene(sandbox,path,true);
        var scene = EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        EditorSceneManager.SetActiveScene(scene);
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "Water" || root.name.Contains("Bank") || root.name.Contains("Narrowing") ||
                root.name.StartsWith("Rock ") || root.name.StartsWith("Checkpoint ") ||
                root.name.StartsWith("Finish Left") || root.name.StartsWith("Finish Right"))
                UnityEngine.Object.DestroyImmediate(root);

        CreateRiver(design);
        for (int i=0;i<design.RockSections.Length;i++) Rock(design,design.RockSections[i],i);
        if (design.IslandSection >= 0) Island(design,design.IslandSection);
        for (int i=0;i<design.LogSections.Length;i++) MovingLog(design,design.LogSections[i],i);
        for (int i=0;i<design.CurrentSections.Length;i++) Current(design,design.CurrentSections[i],i);
        Gates(design,scene);
        var boat = Root(scene,"Rowboat");
        var start = design.Route[0];
        boat.transform.SetPositionAndRotation(start.Center+Vector3.up*.4f+
            Tangent(design.Route,0)*4f, Quaternion.LookRotation(Tangent(design.Route,0)));
        EditorSceneManager.SaveScene(scene);
        var scenes = EditorBuildSettings.scenes.ToList();
        scenes.Add(new EditorBuildSettingsScene(path,true));
        EditorBuildSettings.scenes = scenes.ToArray();
        EditorSceneManager.SetActiveScene(sandbox);
        EditorSceneManager.CloseScene(scene,true);
        AssetDatabase.SaveAssets();
        Debug.Log("Built " + name + ": " + design.Route.Length + " authored river bends, " +
            design.Checkpoints.Length + " checkpoints, " + design.RockSections.Length +
            " rocks, " + design.LogSections.Length + " moving logs, " +
            design.CurrentSections.Length + " current zones.");
    }
}
