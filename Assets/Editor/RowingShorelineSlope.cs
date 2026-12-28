using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Replaces only the *rendered* cube banks. Their original BoxColliders remain intact.
public static class RowingShorelineSlope
{
    private static readonly float[] Across =
        { -.5f, -.44f, -.34f, -.18f, 0f, .18f, .38f, .58f, .82f, 1.12f, 1.55f, 2f };
    private static readonly float[] Height =
        { -.5f, -.18f, .05f, .29f, .43f, .49f, .5f, .46f, .34f, .14f, -.10f, -.37f };
    internal const int ProfileCount = 12;
    internal const int Steps = 16;

    [MenuItem("Rowing/Apply sloped visual shorelines")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        var earth = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Art/Materials/Rowing_BankSoil.mat") ??
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Riverbank_Earth.mat");
        var grass = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Art/Materials/Rowing_TerrainGrass.mat") ??
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Grass.mat");
        if (earth == null || grass == null)
            throw new InvalidOperationException("Apply the grounded visual pass before sloping shorelines.");

        foreach (string course in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            Scene scene = EditorSceneManager.OpenScene(
                "Assets/Scenes/" + course + ".unity", OpenSceneMode.Single);
            var details = GameObject.Find("Shoreline Detail");
            if (details == null)
                throw new InvalidOperationException(course + " is missing Shoreline Detail.");

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var earthTris = new List<int>();
            var grassTris = new List<int>();
            int banks = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                bool left = root.name.StartsWith("Left Bank ", StringComparison.Ordinal);
                bool right = root.name.StartsWith("Right Bank ", StringComparison.Ordinal);
                if (!left && !right) continue;
                var collider = root.GetComponent<BoxCollider>();
                var renderer = root.GetComponent<MeshRenderer>();
                if (collider == null || renderer == null)
                    throw new InvalidOperationException(root.name + " needs its original cube bank.");

                AddBank(root.transform, left ? -1f : 1f,
                    vertices, uv, earthTris, grassTris);
                renderer.enabled = false; // Keep its BoxCollider and transform untouched.
                banks++;
            }
            if (banks < 10) throw new InvalidOperationException(course + " has too few banks.");

            string path = "Assets/Art/Models/" + course + "_BankSlope.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = course + "_BankSlope" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(earthTris, 0);
            mesh.SetTriangles(grassTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var surface = details.transform.Find("Sloped Earth");
            if (surface == null)
            {
                surface = new GameObject("Sloped Earth").transform;
                surface.SetParent(details.transform, false);
            }
            var filter = surface.GetComponent<MeshFilter>();
            if (filter == null) filter = surface.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var meshRenderer = surface.GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = surface.gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = new[] { earth, grass };

            // These caps were created by RowingNaturalLook and are superseded
            // by the continuous grassy slope. Do not touch other scene objects.
            for (int i = details.transform.childCount - 1; i >= 0; i--)
            {
                var child = details.transform.GetChild(i);
                if ((child.name.StartsWith("Left Bank ", StringComparison.Ordinal) ||
                     child.name.StartsWith("Right Bank ", StringComparison.Ordinal)) &&
                    child.name.EndsWith(" Grass Cap", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            EditorSceneManager.SaveScene(scene);
            Debug.Log(course + ": " + banks +
                " sloped visual banks; original bank colliders unchanged.");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
    }

    private static void AddBank(Transform bank, float outward,
        List<Vector3> vertices, List<Vector2> uv,
        List<int> earth, List<int> grass)
    {
        int first = vertices.Count;
        float length = bank.localScale.z;
        // The original cube extends 0.75 m past its authored endpoints.
        float half = .5f - .375f / length;
        for (int step = 0; step <= Steps; step++)
        {
            float along = Mathf.Lerp(-half, half, step / (float)Steps);
            for (int a = 0; a < Across.Length; a++)
            {
                float broad = Mathf.PerlinNoise(bank.position.x * .06f + step * .11f,
                    bank.position.z * .06f + a * .21f);
                float edge = a == 0 || a == Across.Length - 1 ? 0f :
                    (broad - .5f) * .06f;
                float grassEdge = a == 6 ?
                    (Mathf.PerlinNoise(bank.position.x * .09f + step * .16f,
                        bank.position.z * .09f + step * .18f) - .5f) * .23f : 0f;
                Vector3 point = bank.TransformPoint(
                    new Vector3(outward * (Across[a] + grassEdge), Height[a] + edge, along));
                vertices.Add(point);
                uv.Add(new Vector2(point.x * .1f, point.z * .1f));
                if (step == 0 || a == 0) continue;
                int before = first + (step - 1) * Across.Length + a - 1;
                int after = first + step * Across.Length + a - 1;
                var triangles = a <= 6 ? earth : grass;
                if (outward < 0f)
                {
                    triangles.Add(before); triangles.Add(before + 1); triangles.Add(after + 1);
                    triangles.Add(before); triangles.Add(after + 1); triangles.Add(after);
                }
                else
                {
                    triangles.Add(before); triangles.Add(after + 1); triangles.Add(before + 1);
                    triangles.Add(before); triangles.Add(after); triangles.Add(after + 1);
                }
            }
        }
    }
}
