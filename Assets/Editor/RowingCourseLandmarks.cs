using Rowing.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Decorative authored accents added after each course's navigable route is built.
public static class RowingCourseLandmarks
{
    private static Material GetMaterial(string name, Color color)
    {
        string path = "Assets/Art/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = name, color = color,
        };
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 scale,
        Quaternion rotation, Material material, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent,false);
        go.transform.SetPositionAndRotation(position,rotation);
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    private static GameObject TreePrefab(Material foliage, Material trunk)
    {
        const string folder = "Assets/Prefabs/Environment";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Prefabs","Environment");
        const string path = folder+"/AngularTree.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null) return prefab;
        var root = new GameObject("Angular Tree");
        var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stem.name = "Trunk";
        stem.transform.SetParent(root.transform,false);
        stem.transform.localPosition = new Vector3(0f,.9f,0f);
        stem.transform.localScale = new Vector3(.28f,.9f,.28f);
        stem.GetComponent<MeshRenderer>().sharedMaterial = trunk;
        Object.DestroyImmediate(stem.GetComponent<Collider>());
        var crown = Cube("Lower Canopy",root.transform,new Vector3(0f,2.2f,0f),
            new Vector3(2.25f,1.35f,2.25f),Quaternion.Euler(0f,28f,0f),foliage,false);
        crown.transform.localPosition = new Vector3(0f,2.2f,0f);
        var upper = Cube("Upper Canopy",root.transform,new Vector3(0f,3.0f,0f),
            new Vector3(1.45f,1.25f,1.45f),Quaternion.Euler(0f,-18f,0f),foliage,false);
        upper.transform.localPosition = new Vector3(0f,3.0f,0f);
        prefab = PrefabUtility.SaveAsPrefabAsset(root,path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    public static void Add(string name)
    {
        if (name != "WillowLake" && name != "TimberCreek" && name != "SerpentGorge")
            throw new System.ArgumentException("Unknown course " + name);
        var scene = SceneManager.GetSceneByName(name);
        if (!scene.IsValid() || !scene.isLoaded)
            throw new System.InvalidOperationException("Open " + name + " before adding landmarks.");
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "Course Landmarks")
                throw new System.InvalidOperationException("Landmarks already exist; no changes made.");
        EditorSceneManager.SetActiveScene(scene);
        var landmarks = new GameObject("Course Landmarks");
        var foliage = GetMaterial("Course_Foliage",new Color(.12f,.42f,.16f));
        var trunk = GetMaterial("Course_Trunk",new Color(.38f,.22f,.10f));
        var stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Rock.mat");
        var treePrefab = TreePrefab(foliage,trunk);
        var water = GameObject.Find("River Water").GetComponent<MeshFilter>().sharedMesh;
        var v = water.vertices;
        int segments = v.Length / 4;
        for (int i=0;i<segments;i++)
        {
            var left=(v[i*4]+v[i*4+1])*.5f;
            var right=(v[i*4+2]+v[i*4+3])*.5f;
            var normal=(right-left).normalized;
            var tangent=((v[i*4+1]+v[i*4+2])*.5f-(v[i*4]+v[i*4+3])*.5f).normalized;
            if (name == "SerpentGorge")
            {
                for (int side=-1;side<=1;side+=2)
                {
                    var edge=side<0?left:right;
                    Cube("Cliff " + i + (side<0?" West":" East"),landmarks.transform,
                        edge+normal*side*3.1f+Vector3.up*(1.3f+i%3*.25f),
                        new Vector3(3.2f,3.2f+i%3*.5f,Vector3.Distance(v[i*4],v[i*4+1])+.4f),
                        Quaternion.LookRotation(tangent),stone,false);
                }
            }
            bool plant = name == "WillowLake" ? i%2==0 : name=="TimberCreek" || i%4==0;
            if (!plant) continue;
            for (int side=-1;side<=1;side+=2)
            {
                var edge=side<0?left:right;
                var tree=PrefabUtility.InstantiatePrefab(treePrefab,scene) as GameObject;
                tree.name = "Tree " + i + (side<0?" West":" East");
                tree.transform.SetParent(landmarks.transform,true);
                tree.transform.position=edge+normal*side*(name=="SerpentGorge"?7f:4.4f)+Vector3.down*.12f;
                tree.transform.localScale=Vector3.one*(.85f+(i%3)*.12f);
            }
        }
        if (name == "TimberCreek")
        {
            // A tall bridge at a wide recovery pool, leaving both water routes open.
            var bridge= new GameObject("Timber Creek Bridge");
            bridge.transform.SetParent(landmarks.transform,false);
            Vector3 a=v[7*4], b=v[7*4+3];
            var center=(a+b)*.5f;
            var across=(b-a).normalized;
            var forward=Vector3.Cross(across,Vector3.up);
            Cube("Bridge Deck",bridge.transform,center+Vector3.up*3.6f,
                new Vector3(Vector3.Distance(a,b)+2f,.45f,1.8f),
                Quaternion.LookRotation(forward),trunk,false);
            for(int side=-1;side<=1;side+=2)
                Cube("Bridge Pillar",bridge.transform,center+across*side*(Vector3.Distance(a,b)*.5f-.6f)+Vector3.up*1.55f,
                    new Vector3(.9f,3.1f,.9f),Quaternion.identity,stone,true);
        }
        string file = name=="WillowLake" ? "Easy" : name=="TimberCreek" ? "Medium" : "Hard";
        var definition = AssetDatabase.LoadAssetAtPath<RowingCourseDefinition>(
            "Assets/ScriptableObjects/Courses/" + file + ".asset");
        var session = GameObject.Find("Sandbox Session").GetComponent<RowingSandboxSession>();
        var serialized = new SerializedObject(session);
        serialized.FindProperty("courseDefinition").objectReferenceValue=definition;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Saved authored scenery and course identity for " + name);
    }
}
