using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Repeatable, editor-only setup. Keeps authored routes and collision geometry intact.
public static class RowingWaterPolish
{
    private const string MaterialPath = "Assets/Art/Materials/Course_River.mat";
    private const string ShaderPath = "Assets/Art/Shaders/RowingRiver.shader";

    [MenuItem("Rowing/Apply river visual polish")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the active scene before polishing.");

        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Rowing river shader must import successfully first.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "Course_River" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        foreach (string name in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            var water = GameObject.Find("River Water");
            if (water == null) throw new InvalidOperationException(name + " has no River Water.");
            var mesh = water.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            if (vertices.Length % 4 != 0) throw new InvalidOperationException(name + " water mesh layout changed.");

            var uv = new List<Vector2>(vertices.Length);
            float distance = 0f;
            for (int i = 0; i < vertices.Length; i += 4)
            {
                Vector3 start = (vertices[i] + vertices[i + 3]) * 0.5f;
                Vector3 end = (vertices[i + 1] + vertices[i + 2]) * 0.5f;
                float next = distance + Vector3.Distance(start, end);
                uv.Add(new Vector2(0f, distance));
                uv.Add(new Vector2(0f, next));
                uv.Add(new Vector2(1f, next));
                uv.Add(new Vector2(1f, distance));
                distance = next;
            }
            Undo.RecordObject(mesh, "Add river flow coordinates");
            mesh.SetUVs(0, uv);
            EditorUtility.SetDirty(mesh);
            var renderer = water.GetComponent<MeshRenderer>();
            Undo.RecordObject(renderer, "Use stylized river material");
            renderer.sharedMaterial = material;
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Applied shoreline foam and flow visuals to all three courses.");
    }
}
