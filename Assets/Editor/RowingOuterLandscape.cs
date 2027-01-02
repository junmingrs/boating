using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Extra scenery only: never edits the authored ground, water, banks or colliders.
public static class RowingOuterLandscape
{
    private const string Models = "Assets/Art/Models/";
    private static readonly float[] Across = { 0f, .08f, .17f, .30f, .48f, .70f, 1f };
    private const int AlongSteps = 6;

    [MenuItem("Rowing/Apply outer landscape")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Rowing_TerrainGrass.mat") ??
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Grass.mat");
        var plants = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Riverbank_Reeds.mat");
        var foliage = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Course_Foliage.mat");
        if (grass == null || plants == null || foliage == null)
            throw new InvalidOperationException("Apply the grounded visual pass first.");

        foreach (string course in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + course + ".unity", OpenSceneMode.Single);
            var ground = GameObject.Find("Grassland");
            var details = GameObject.Find("Shoreline Detail");
            if (ground == null || details == null)
                throw new InvalidOperationException(course + " is missing its ground or shoreline.");
            var original = ground.GetComponent<MeshFilter>().sharedMesh;
            var land = original.vertices;
            if (land.Length % 8 != 0 || land.Length < 40)
                throw new InvalidOperationException(course + " has unexpected ground topology.");

            var terrainVerts = new List<Vector3>();
            var terrainUV = new List<Vector2>();
            var terrainTris = new List<int>();
            var plantVerts = new List<Vector3>();
            var plantUV = new List<Vector2>();
            var plantTris = new List<int>();
            var shrubVerts = new List<Vector3>();
            var shrubUV = new List<Vector2>();
            var shrubTris = new List<int>();
            var landmarks = GameObject.Find("Course Landmarks");
            var occupied = new List<Vector3>();
            if (landmarks != null)
                foreach (Transform child in landmarks.transform)
                    occupied.Add(child.position);

            int segments = land.Length / 8;
            for (int section = 0; section < segments; section++)
            for (int side = 0; side < 2; side++)
            {
                int index = section * 8 + side * 4;
                // Left quad: outer A/B, inner B/A. Right quad: inner A/B, outer B/A.
                Vector3 innerA = land[index + (side == 0 ? 3 : 0)];
                Vector3 innerB = land[index + (side == 0 ? 2 : 1)];
                Vector3 outerA = land[index + (side == 0 ? 0 : 3)];
                Vector3 outerB = land[index + (side == 0 ? 1 : 2)];
                int start = terrainVerts.Count;
                for (int row = 0; row <= AlongSteps; row++)
                {
                    float along = row / (float)AlongSteps;
                    for (int column = 0; column < Across.Length; column++)
                    {
                        var point = Point(innerA, innerB, outerA, outerB, along, Across[column], course);
                        terrainVerts.Add(point);
                        terrainUV.Add(new Vector2(point.x * .09f, point.z * .09f));
                        if (row == 0 || column == 0) continue;
                        int a = start + (row - 1) * Across.Length + column - 1;
                        int b = a + Across.Length;
                        if (side == 1)
                        {
                            terrainTris.Add(a); terrainTris.Add(b); terrainTris.Add(a + 1);
                            terrainTris.Add(a + 1); terrainTris.Add(b); terrainTris.Add(b + 1);
                        }
                        else
                        {
                            terrainTris.Add(a); terrainTris.Add(a + 1); terrainTris.Add(b);
                            terrainTris.Add(a + 1); terrainTris.Add(b + 1); terrainTris.Add(b);
                        }
                    }
                }

                // Sparse, deterministic clumps well beyond the crest and away from landmarks.
                for (int patch = 0; patch < 9; patch++)
                {
                    float seed = section * 47.37f + side * 173.13f + patch * 19.91f;
                    if (Hash(seed) < .24f) continue;
                    float along = (patch + .22f + Hash(seed + 1f) * .55f) / 9f;
                    float across = .23f + .46f * Hash(seed + 2f);
                    var center = Point(innerA, innerB, outerA, outerB, along, across, course);
                    bool clear = true;
                    foreach (var landmark in occupied)
                        if ((new Vector2(center.x - landmark.x, center.z - landmark.z)).sqrMagnitude < 16f)
                        { clear = false; break; }
                    if (!clear) continue;
                    int blades = Hash(seed + 3f) > .72f ? 6 : 3;
                    if (blades == 6)
                        Shrub(shrubVerts, shrubUV, shrubTris, center,
                            .34f + Hash(seed + 6f) * .31f, seed);
                    for (int blade = 0; blade < blades; blade++)
                    {
                        float angle = blade * 2.39996f + seed;
                        float radius = .16f + Hash(seed + blade * 4.1f) * .44f;
                        float t = Mathf.Clamp01(across + Mathf.Cos(angle) * radius /
                            Mathf.Max(8f, Vector3.Distance(innerA, outerA)));
                        var basePoint = Point(innerA, innerB, outerA, outerB,
                            Mathf.Clamp01(along + Mathf.Sin(angle) * radius /
                                Mathf.Max(8f, Vector3.Distance(innerA, innerB))), t, course);
                        float height = .18f + Hash(seed + blade * 2.77f) * (blades == 6 ? .62f : .35f);
                        Blade(plantVerts, plantUV, plantTris, basePoint, angle,
                            height, .065f + height * .07f);
                    }
                }
            }

            var parent = details.transform;
            Visual(parent, "Outer Ground Contours",
                Save(Models + course + "_OuterGround.asset", terrainVerts, terrainUV, terrainTris), grass);
            Visual(parent, "Outer Grass and Shrubs",
                Save(Models + course + "_OuterPlants.asset", plantVerts, plantUV, plantTris), plants);
            Visual(parent, "Outer Shrubs",
                Save(Models + course + "_OuterShrubs.asset", shrubVerts, shrubUV, shrubTris), foliage);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(course + ": visual-only outer contours and sparse plant clusters; " +
                segments + " original ground sections retained.");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
    }

    private static Vector3 Point(Vector3 innerA, Vector3 innerB, Vector3 outerA, Vector3 outerB,
        float along, float across, string course)
    {
        var point = Vector3.Lerp(Vector3.Lerp(innerA, innerB, along),
            Vector3.Lerp(outerA, outerB, along), across);
        float profile = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * across)), 1.7f);
        float seed = course == "WillowLake" ? 2f : course == "TimberCreek" ? 7f : 13f;
        float broad = Mathf.PerlinNoise(point.x * .055f + seed, point.z * .055f + seed);
        float detail = Mathf.PerlinNoise(point.x * .16f + seed, point.z * .12f + seed);
        point.y = -.118f + profile * (.35f + broad * 1.12f + detail * .45f);
        return point;
    }

    private static float Hash(float seed)
    {
        return Mathf.Repeat(Mathf.Sin(seed * 12.9898f) * 43758.5453f, 1f);
    }

    private static void Blade(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
        Vector3 position, float angle, float height, float width)
    {
        Vector3 across = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * width;
        Vector3 tip = position + Vector3.up * height + across * .7f;
        int start = vertices.Count;
        vertices.Add(position - across);
        vertices.Add(position + across);
        vertices.Add(tip);
        uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
    }

    private static void Shrub(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
        Vector3 center, float height, float seed)
    {
        const int sides = 8;
        int start = vertices.Count;
        for (int ring = 0; ring < 3; ring++)
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            float uneven = .86f + .23f * Hash(seed + i * 1.7f);
            float radius = (ring == 0 ? .26f : ring == 1 ? .46f : .18f) * uneven;
            float y = ring == 0 ? .02f : ring == 1 ? height * .56f : height;
            vertices.Add(center + new Vector3(Mathf.Cos(angle) * radius, y,
                Mathf.Sin(angle) * radius));
            uv.Add(new Vector2(Mathf.Cos(angle) * .5f + .5f,
                ring * .45f));
            if (ring == 0) continue;
            int a = start + (ring - 1) * sides + i;
            int b = start + (ring - 1) * sides + (i + 1) % sides;
            int c = start + ring * sides + i;
            int d = start + ring * sides + (i + 1) % sides;
            triangles.Add(a); triangles.Add(c); triangles.Add(b);
            triangles.Add(b); triangles.Add(c); triangles.Add(d);
        }
        int top = vertices.Count;
        vertices.Add(center + Vector3.up * (height * 1.07f));
        uv.Add(new Vector2(.5f, 1f));
        for (int i = 0; i < sides; i++)
        {
            triangles.Add(start + 2 * sides + i);
            triangles.Add(top);
            triangles.Add(start + 2 * sides + (i + 1) % sides);
        }
    }

    private static Mesh Save(string path, List<Vector3> vertices, List<Vector2> uv, List<int> triangles)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void Visual(Transform parent, string name, Mesh mesh, Material material)
    {
        var child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
        }
        var filter = child.GetComponent<MeshFilter>();
        if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = child.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = child.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}
