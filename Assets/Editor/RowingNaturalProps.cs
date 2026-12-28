using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Rebuilds only visible scenery meshes. All existing colliders and placements stay authored.
public static class RowingNaturalProps
{
    private const string Models = "Assets/Art/Models/";

    [MenuItem("Rowing/Refine natural scenery props")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        Save(Boulder(), Models + "Course_FacetedRock.asset");
        Save(Canopy(), Models + "Course_FacetedCanopy.asset");
        var cliff = Save(Cliff(), Models + "Course_WeatheredCliff.asset");
        var rock = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Art/Materials/Sandbox_Rock.mat");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(
            "Assets/Art/Shaders/RowingCliffStone.shader");
        if (rock == null || shader == null || !shader.isSupported)
            throw new InvalidOperationException("Import the stone material and cliff shader first.");
        const string cliffMaterialPath = "Assets/Art/Materials/Rowing_CliffStone.mat";
        var stone = AssetDatabase.LoadAssetAtPath<Material>(cliffMaterialPath);
        if (stone == null)
        {
            stone = new Material(shader) { name = "Rowing_CliffStone" };
            AssetDatabase.CreateAsset(stone, cliffMaterialPath);
        }
        stone.shader = shader;
        stone.SetTexture("_BaseMap", rock.GetTexture("_BaseMap"));
        stone.SetColor("_StoneTint", new Color(1.13f, 1.16f, 1.12f));
        stone.SetColor("_MossTint", new Color(.53f, .66f, .45f));
        EditorUtility.SetDirty(stone);
        AddBranches();

        foreach (string name in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            int cliffs = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                var landmarks = root.name == "Course Landmarks" ? root.transform : null;
                if (landmarks == null) continue;
                foreach (Transform child in landmarks)
                {
                    if (!child.name.StartsWith("Cliff ", StringComparison.Ordinal)) continue;
                    var filter = child.GetComponent<MeshFilter>();
                    if (filter == null) throw new InvalidOperationException("Missing cliff mesh " + child.name);
                    filter.sharedMesh = cliff;
                    child.GetComponent<MeshRenderer>().sharedMaterial = stone;
                    cliffs++;
                }
            }
            EditorSceneManager.SaveScene(scene);
            Debug.Log(name + ": rounded tree canopy and boulders; " + cliffs + " weathered cliffs.");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
    }

    private static Mesh Save(Mesh generated, string path)
    {
        generated.name = System.IO.Path.GetFileNameWithoutExtension(path);
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved == null)
        {
            AssetDatabase.CreateAsset(generated, path);
            return generated;
        }
        // CopySerialized can assign the old index buffer before the new vertices
        // on Mesh assets, leaving an empty triangle list after import.
        saved.Clear();
        saved.name = System.IO.Path.GetFileNameWithoutExtension(path);
        saved.SetVertices(new List<Vector3>(generated.vertices));
        saved.SetUVs(0, new List<Vector2>(generated.uv));
        saved.SetTriangles(generated.triangles, 0);
        saved.SetNormals(new List<Vector3>(generated.normals));
        saved.RecalculateBounds();
        EditorUtility.SetDirty(saved);
        UnityEngine.Object.DestroyImmediate(generated);
        return saved;
    }

    private static Mesh Boulder()
    {
        const int around = 22;
        float[] heights = { -.5f, -.42f, -.30f, -.15f, .04f, .21f, .36f, .45f, .49f };
        float[] widths = { .29f, .39f, .46f, .5f, .49f, .44f, .35f, .22f, .08f };
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int ring = 0; ring < heights.Length; ring++)
        for (int i = 0; i <= around; i++)
        {
            float angle = i * Mathf.PI * 2f / around;
            float irregularity = .92f + .10f * Mathf.PerlinNoise(
                i % around * .43f + 1.4f, ring * .38f + 5.1f);
            float radius = widths[ring] * irregularity;
            var point = new Vector3(Mathf.Cos(angle) * radius,
                heights[ring] + .018f * Mathf.Sin(i * 2.8f + ring),
                Mathf.Sin(angle) * radius * .92f);
            vertices.Add(point);
            uv.Add(new Vector2(i / (float)around, ring / (float)(heights.Length - 1)));
            if (ring == 0 || i == 0) continue;
            int a = (ring - 1) * (around + 1) + i - 1;
            int b = ring * (around + 1) + i - 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
            triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
        }
        // Cap the top to avoid a visible opening from the elevated follow camera.
        int top = vertices.Count;
        vertices.Add(new Vector3(0f, .48f, 0f));
        uv.Add(new Vector2(.5f, 1f));
        int start = (heights.Length - 1) * (around + 1);
        for (int i = 0; i < around; i++)
        {
            triangles.Add(top);
            triangles.Add(start + i + 1);
            triangles.Add(start + i);
        }
        return Mesh("River Boulder", vertices, uv, triangles);
    }

    private static Mesh Canopy()
    {
        const int around = 26;
        float[] heights = { -.5f, -.45f, -.36f, -.24f, -.07f, .12f, .28f, .4f, .48f };
        float[] widths = { .15f, .27f, .38f, .46f, .50f, .47f, .38f, .25f, .09f };
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int ring = 0; ring < heights.Length; ring++)
        for (int i = 0; i <= around; i++)
        {
            float angle = i * Mathf.PI * 2f / around;
            float lumps = .92f + .11f * Mathf.PerlinNoise(
                (i % around) * .43f + 9f, ring * .61f + 3f);
            var point = new Vector3(Mathf.Cos(angle) * widths[ring] * lumps,
                heights[ring] + .025f * Mathf.Sin(i * 1.9f + ring * 1.7f),
                Mathf.Sin(angle) * widths[ring] * lumps);
            vertices.Add(point);
            uv.Add(new Vector2(i / (float)around, ring / (float)(heights.Length - 1)));
            if (ring == 0 || i == 0) continue;
            int a = (ring - 1) * (around + 1) + i - 1;
            int b = ring * (around + 1) + i - 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
            triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
        }
        int top = vertices.Count;
        vertices.Add(new Vector3(0f, .5f, 0f));
        uv.Add(new Vector2(.5f, 1f));
        int start = (heights.Length - 1) * (around + 1);
        for (int i = 0; i < around; i++)
        {
            triangles.Add(top); triangles.Add(start + i + 1); triangles.Add(start + i);
        }
        return Mesh("Layered Leaf Crown", vertices, uv, triangles);
    }

    private static Mesh Cliff()
    {
        const int sections = 24;
        var profile = new[] {
            new Vector2(-.56f, -.5f), new Vector2(.54f, -.5f),
            new Vector2(.56f, -.30f), new Vector2(.52f, -.10f),
            new Vector2(.47f, .11f), new Vector2(.36f, .30f),
            new Vector2(.19f, .38f), new Vector2(.03f, .47f),
            new Vector2(-.17f, .41f), new Vector2(-.34f, .32f),
            new Vector2(-.47f, .12f), new Vector2(-.53f, -.11f),
            new Vector2(-.56f, -.32f),
        };
        int around = profile.Length;
        int ring = around + 1;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int section = 0; section <= sections; section++)
        for (int i = 0; i <= around; i++)
        {
            float t = section / (float)sections;
            float z = t - .5f;
            Vector2 shape = profile[i % around];
            float taper = Mathf.Lerp(.62f, 1f,
                Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / .13f));
            float stratum = Mathf.PerlinNoise(t * 8f + 3.7f,
                (i % around) * .23f + 1.9f);
            float x = shape.x * taper * (.95f + .1f * stratum) +
                Mathf.Sin(t * 11f + 1.3f) * .035f * taper;
            float y = shape.y > 0f ?
                shape.y * (.67f + .33f * taper) : shape.y;
            if (shape.y > -.3f)
                y += (stratum - .5f) * .08f * taper +
                    .025f * Mathf.Sin(t * 22f + shape.x * 5f);
            vertices.Add(new Vector3(x, y, z));
            uv.Add(new Vector2(z * 3f, i / (float)around * 1.7f));
            if (section == 0) continue;
            if (i == 0) continue;
            int a = (section - 1) * ring + i - 1;
            int b = (section - 1) * ring + i;
            int c = section * ring + i;
            int d = section * ring + i - 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
        int front = vertices.Count;
        vertices.Add(new Vector3(0f, -.42f, -.54f));
        uv.Add(Vector2.zero);
        int back = vertices.Count;
        vertices.Add(new Vector3(0f, -.42f, .54f));
        uv.Add(Vector2.one);
        int last = sections * ring;
        for (int i = 0; i < around; i++)
        {
            triangles.Add(front);
            triangles.Add((i + 1) % around);
            triangles.Add(i);
            triangles.Add(back);
            triangles.Add(last + i);
            triangles.Add(last + (i + 1) % around);
        }
        var mesh = Mesh("Rounded Gorge Cliff", vertices, uv, triangles);
        var normals = mesh.normals;
        for (int section = 0; section <= sections; section++)
        {
            int first = section * ring, lastVertex = first + around;
            Vector3 smooth = (normals[first] + normals[lastVertex]).normalized;
            normals[first] = smooth;
            normals[lastVertex] = smooth;
        }
        mesh.normals = normals;
        return mesh;
    }

    private static Mesh Mesh(string name, List<Vector3> vertices,
        List<Vector2> uv, List<int> triangles)
    {
        for (int i = 0; i < triangles.Count; i++)
            if (triangles[i] < 0 || triangles[i] >= vertices.Count)
                throw new InvalidOperationException(
                    name + " triangle " + i + " index " + triangles[i] +
                    " exceeds " + vertices.Count + " vertices.");
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddBranches()
    {
        const string path = "Assets/Prefabs/Environment/AngularTree.prefab";
        var tree = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Course_Trunk.mat");
            for (int side = -1; side <= 1; side += 2)
            {
                string name = side < 0 ? "West Branch" : "East Branch";
                if (tree.transform.Find(name) != null) continue;
                var branch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                branch.name = name;
                UnityEngine.Object.DestroyImmediate(branch.GetComponent<Collider>());
                branch.transform.SetParent(tree.transform, false);
                var a = new Vector3(0f, 1.27f, 0f);
                var b = new Vector3(side * .66f, 2.18f, side * .24f);
                branch.transform.localPosition = (a + b) * .5f;
                branch.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                branch.transform.localScale = new Vector3(.11f, Vector3.Distance(a, b) * .5f, .11f);
                branch.GetComponent<MeshRenderer>().sharedMaterial = wood;
            }
            PrefabUtility.SaveAsPrefabAsset(tree, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(tree);
        }
    }
}
