using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Visual geometry only. Existing rocks, banks and tree placement are untouched.
public static class RowingSceneryPolish
{
    [MenuItem("Rowing/Apply scenery and lighting polish")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        var rock = FindOrCreate("Assets/Art/Models/Course_FacetedRock.asset", false);
        var canopy = FindOrCreate("Assets/Art/Models/Course_FacetedCanopy.asset", true);
        const string treePath = "Assets/Prefabs/Environment/AngularTree.prefab";
        var tree = PrefabUtility.LoadPrefabContents(treePath);
        try
        {
            foreach (string part in new[] { "Lower Canopy", "Upper Canopy" })
            {
                var filter = tree.transform.Find(part)?.GetComponent<MeshFilter>();
                if (filter == null) throw new InvalidOperationException("Missing tree part " + part);
                filter.sharedMesh = canopy;
            }
            PrefabUtility.SaveAsPrefabAsset(tree, treePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(tree);
        }

        foreach (string name in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.name.StartsWith("Rock ", StringComparison.Ordinal)) continue;
                var filter = root.GetComponent<MeshFilter>();
                if (filter == null) throw new InvalidOperationException("Missing mesh on " + root.name);
                filter.sharedMesh = rock;
                count++;
            }
            Light sun = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                sun = root.GetComponentInChildren<Light>(true);
                if (sun != null && sun.type == LightType.Directional) break;
                sun = null;
            }
            if (sun == null) throw new InvalidOperationException(name + " is missing its sun.");
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .42f;
            sun.intensity = name == "WillowLake" ? 1.45f : name == "TimberCreek" ? 1.35f : 1.3f;
            sun.color = name == "WillowLake" ? new Color(1f, .95f, .84f) :
                name == "TimberCreek" ? new Color(1f, .95f, .88f) : new Color(.87f, .94f, 1f);
            // The shared minimap needs geometry, not an extra shadow pass or post-processing.
            var map = GameObject.Find("Minimap Camera");
            if (map == null) throw new InvalidOperationException(name + " is missing its minimap.");
            var mapData = map.GetComponent<UniversalAdditionalCameraData>();
            if (mapData == null) mapData = map.AddComponent<UniversalAdditionalCameraData>();
            mapData.renderShadows = false;
            mapData.renderPostProcessing = false;
            EditorSceneManager.SaveScene(scene);
            Debug.Log(name + ": faceted " + count + " rocks and tuned sunlight.");
        }
        AssetDatabase.SaveAssets();
    }

    private static Mesh FindOrCreate(string path, bool leaves)
    {
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved != null) return saved;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        const int sides = 8;
        var low = new Vector3[sides];
        var middle = new Vector3[sides];
        var high = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            float variation = .9f + .1f * Mathf.Sin(i * 4.7f + .8f);
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
            low[i] = new Vector3(x * .37f * variation, -.5f, z * .37f * variation);
            middle[i] = new Vector3(x * .5f * variation, leaves ? -.03f : -.05f,
                z * .5f * variation);
            high[i] = new Vector3(x * (leaves ? .29f : .33f) * variation, .38f,
                z * (leaves ? .29f : .33f) * variation);
        }
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Face(vertices, indices, low[i], low[next], middle[next]);
            Face(vertices, indices, low[i], middle[next], middle[i]);
            Face(vertices, indices, middle[i], middle[next], high[next]);
            Face(vertices, indices, middle[i], high[next], high[i]);
            Face(vertices, indices, high[i], high[next], new Vector3(0f, .48f, 0f));
        }
        var mesh = new Mesh { name = leaves ? "Faceted Canopy" : "Faceted Rock" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void Face(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        indices.Add(start);
        indices.Add(start + 2);
        indices.Add(start + 1);
    }
}
