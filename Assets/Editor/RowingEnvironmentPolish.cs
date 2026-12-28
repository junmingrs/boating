using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Material-only pass: no mesh, route, collider or boat changes.
public static class RowingEnvironmentPolish
{
    private const string Materials = "Assets/Art/Materials/";

    [MenuItem("Rowing/Polish river and terrain materials")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/RowingTerrain.shader");
        var originalGrass = AssetDatabase.LoadAssetAtPath<Material>(Materials + "Sandbox_Grass.mat");
        var originalEarth = AssetDatabase.LoadAssetAtPath<Material>(Materials + "Riverbank_Earth.mat");
        var river = AssetDatabase.LoadAssetAtPath<Material>(Materials + "Course_River.mat");
        if (shader == null || !shader.isSupported || originalGrass == null ||
            originalEarth == null || river == null)
            throw new InvalidOperationException("Import the terrain shader and existing materials first.");

        Material grass = TerrainMaterial("Rowing_TerrainGrass", shader,
            originalGrass.GetTexture("_BaseMap"),
            new Color(.72f, .82f, .71f), new Color(1.12f, 1.11f, .91f),
            0f, .38f, .12f);
        Material earth = TerrainMaterial("Rowing_BankSoil", shader,
            originalEarth.GetTexture("_BaseMap"),
            new Color(.62f, .66f, .65f), new Color(.78f, 1.08f, .88f),
            .20f, .62f, .24f);

        river.SetColor("_DeepColor", new Color(.045f, .18f, .21f));
        river.SetColor("_ShallowColor", new Color(.12f, .26f, .24f));
        river.SetColor("_FoamColor", new Color(.30f, .40f, .36f));
        river.SetFloat("_FlowSpeed", .22f);
        EditorUtility.SetDirty(river);

        foreach (string course in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + course + ".unity",
                OpenSceneMode.Single);
            Set(GameObject.Find("Grassland").transform, grass);
            Transform detail = GameObject.Find("Shoreline Detail").transform;
            Set(detail.Find("Outer Ground Contours"), grass);
            FarTerrainSkirt(detail, course, grass);
            foreach (string name in new[] { "Sloped Earth", "Closed End Bank", "Finish Shore Seam" })
                Set(detail.Find(name), earth, grass);
            WaterApron(detail, course, river);
            foreach (string name in new[] { "Start Boom", "Start Barrier" })
            {
                // They marked the old water cutoff behind the camera. Keep
                // the barrier's collider, but not its floating visible strip.
                var marker = GameObject.Find(name);
                if (marker != null) marker.GetComponent<MeshRenderer>().enabled = false;
            }
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
        Debug.Log("Water, wet banks and world-varied terrain materials saved to all courses.");
    }

    private static Material TerrainMaterial(string name, Shader shader, Texture baseMap,
        Color low, Color high, float blendHeight, float blendWidth, float scale)
    {
        string path = Materials + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetTexture("_BaseMap", baseMap);
        material.SetColor("_LowColor", low);
        material.SetColor("_HighColor", high);
        material.SetFloat("_BlendHeight", blendHeight);
        material.SetFloat("_BlendWidth", blendWidth);
        material.SetFloat("_TextureScale", scale);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Set(Transform target, params Material[] materials)
    {
        if (target == null) throw new InvalidOperationException("Missing expected terrain surface.");
        var renderer = target.GetComponent<MeshRenderer>();
        if (renderer == null) throw new InvalidOperationException("Missing renderer on " + target.name);
        renderer.sharedMaterials = materials;
    }

    private static void WaterApron(Transform parent, string course, Material river)
    {
        // Continue the rendered river behind the starting boat so the chase
        // camera never sees the authored map's straight rear cut. No collider.
        var water = GameObject.Find("River Water").GetComponent<MeshFilter>().sharedMesh;
        var vertices = water.vertices;
        Vector3 left = vertices[0], right = vertices[3];
        Vector3 forward = ((vertices[1] + vertices[2]) -
            (left + right)).normalized;
        const float reach = 45f;
        string path = "Assets/Art/Models/" + course + "_StartWaterApron.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = course + "_StartWaterApron" };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.vertices = new[] { left - forward * reach, left, right, right - forward * reach };
        mesh.uv = new[] {
            new Vector2(0f, -reach), Vector2.zero,
            Vector2.right, new Vector2(1f, -reach)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var visual = parent.Find("Start Water Continuation");
        if (visual == null)
        {
            visual = new GameObject("Start Water Continuation").transform;
            visual.SetParent(parent, false);
        }
        var filter = visual.GetComponent<MeshFilter>();
        if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        if (visual.GetComponent<MeshRenderer>() == null)
            visual.gameObject.AddComponent<MeshRenderer>();
        Set(visual, river);
    }

    private static void FarTerrainSkirt(Transform parent, string course, Material grass)
    {
        // Extend the rendered land beyond the ±55 m authored map edges.
        // The outer edge sits in fog; existing course meshes/colliders stay put.
        var ground = GameObject.Find("Grassland").GetComponent<MeshFilter>().sharedMesh.vertices;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        float[] distance = { 0f, 20f, 50f, 90f };
        for (int segment = 0; segment < ground.Length / 8; segment++)
        for (int side = 0; side < 2; side++)
        {
            int start = vertices.Count;
            Vector3 a = ground[segment * 8 + (side == 0 ? 0 : 7)];
            Vector3 b = ground[segment * 8 + (side == 0 ? 1 : 6)];
            float outward = side == 0 ? -1f : 1f;
            for (int row = 0; row < distance.Length; row++)
            for (int end = 0; end < 2; end++)
            {
                Vector3 p = (end == 0 ? a : b) + Vector3.right * outward * distance[row];
                float ridge = Mathf.PerlinNoise(p.z * .018f + (side + 1) * 19f,
                    p.x * .017f + 4f);
                p.y = row == 0 ? -.13f :
                    row == 1 ? .14f + ridge * .32f :
                    row == 2 ? .28f + ridge * .6f : .24f + ridge * 2.1f;
                vertices.Add(p);
                uv.Add(new Vector2(p.x * .1f, p.z * .1f));
                if (row == 0) continue;
                int before = start + (row - 1) * 2;
                int after = start + row * 2;
                if (side == 0)
                {
                    triangles.Add(before); triangles.Add(after + 1); triangles.Add(before + 1);
                    triangles.Add(before); triangles.Add(after); triangles.Add(after + 1);
                }
                else
                {
                    triangles.Add(before); triangles.Add(before + 1); triangles.Add(after + 1);
                    triangles.Add(before); triangles.Add(after + 1); triangles.Add(after);
                }
            }
        }
        string path = "Assets/Art/Models/" + course + "_FarTerrain.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = course + "_FarTerrain" };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var visual = parent.Find("Distant Terrain");
        if (visual == null)
        {
            visual = new GameObject("Distant Terrain").transform;
            visual.SetParent(parent, false);
        }
        var filter = visual.GetComponent<MeshFilter>();
        if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        if (visual.GetComponent<MeshRenderer>() == null)
            visual.gameObject.AddComponent<MeshRenderer>();
        Set(visual, grass);
    }
}
