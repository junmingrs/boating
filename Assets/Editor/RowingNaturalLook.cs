using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Repeatable visual-only pass. Does not replace course geometry, boat physics or colliders.
public static class RowingNaturalLook
{
    private const string Art = "Assets/Art/Materials/";
    private const string TextureFolder = "Assets/Art/Textures";
    private static readonly string[] Courses = { "WillowLake", "TimberCreek", "SerpentGorge" };

    [MenuItem("Rowing/Apply grounded visual pass")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        if (!AssetDatabase.IsValidFolder(TextureFolder))
            AssetDatabase.CreateFolder("Assets/Art", "Textures");

        var grass = Texture("Riverbank_Grass", 1);
        var wood = Texture("Rowboat_Wood", 2);
        var stone = Texture("River_Stone", 3);
        var soil = Texture("Riverbank_Soil", 4);
        SetLit("Sandbox_Grass", grass, Color.white, .08f, 1.8f);
        SetLit("Sandbox_Rock", stone, Color.white, .12f, 2f);
        SetLit("Sandbox_Boat", wood, new Color(.84f, .78f, .70f), .32f, 2.5f);
        SetLit("Sandbox_Boat_Interior", wood, new Color(.47f, .39f, .31f), .18f, 2.5f);
        SetLit("Sandbox_Oar", wood, new Color(1f, .94f, .79f), .3f, 2.5f);
        SetLit("Course_Trunk", wood, new Color(.59f, .53f, .46f), .13f, 2f);
        SetLit("Course_Foliage", grass, new Color(.62f, .74f, .58f), .13f, 2f);
        var earth = AssetDatabase.LoadAssetAtPath<Material>(Art + "Riverbank_Earth.mat");
        if (earth == null)
        {
            earth = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Riverbank_Earth" };
            AssetDatabase.CreateAsset(earth, Art + "Riverbank_Earth.mat");
        }
        Configure(earth, soil, Color.white, .08f, 3f);
        var reeds = AssetDatabase.LoadAssetAtPath<Material>(Art + "Riverbank_Reeds.mat");
        if (reeds == null)
        {
            reeds = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Riverbank_Reeds" };
            AssetDatabase.CreateAsset(reeds, Art + "Riverbank_Reeds.mat");
        }
        Configure(reeds, grass, new Color(.67f, .78f, .52f), .03f, 1f);
        reeds.SetFloat("_Cull", 0f);
        reeds.SetColor("_EmissionColor", new Color(.07f, .09f, .035f));
        reeds.EnableKeyword("_EMISSION");

        var water = AssetDatabase.LoadAssetAtPath<Material>(Art + "Course_River.mat");
        if (water == null) throw new InvalidOperationException("Missing shared river material.");
        water.SetColor("_DeepColor", new Color(.045f, .18f, .21f));
        water.SetColor("_ShallowColor", new Color(.12f, .26f, .24f));
        water.SetColor("_FoamColor", new Color(.30f, .40f, .36f));
        water.SetFloat("_FlowSpeed", .22f);
        EditorUtility.SetDirty(water);

        AddUV("Assets/Art/Models/RowboatHull.asset", true);
        AddUV("Assets/Art/Models/Course_FacetedRock.asset", false);
        AddUV("Assets/Art/Models/Course_FacetedCanopy.asset", false);
        DecorateBoat();

        foreach (string name in Courses)
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            var ground = GameObject.Find("Grassland");
            if (ground == null) throw new InvalidOperationException(name + " is missing Grassland.");
            AddUV(ground.GetComponent<MeshFilter>().sharedMesh, false);

            var detail = GameObject.Find("Shoreline Detail");
            if (detail == null) detail = new GameObject("Shoreline Detail");
            bool hasSlope = detail.transform.Find("Sloped Earth") != null;
            var bankRoots = new List<Transform>();
            foreach (var root in scene.GetRootGameObjects())
            {
                var bank = root.transform;
                if (!bank.name.StartsWith("Left Bank ", StringComparison.Ordinal) &&
                    !bank.name.StartsWith("Right Bank ", StringComparison.Ordinal)) continue;
                var renderer = bank.GetComponent<MeshRenderer>();
                if (renderer == null) continue;
                bankRoots.Add(bank);
                renderer.sharedMaterial = earth;
                if (hasSlope) continue;
                string capName = bank.name + " Grass Cap";
                if (detail.transform.Find(capName) != null) continue;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = capName;
                UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(detail.transform, false);
                cap.transform.SetPositionAndRotation(
                    bank.position + Vector3.up * (bank.localScale.y * .5f + .025f), bank.rotation);
                cap.transform.localScale = new Vector3(
                    bank.localScale.x + .08f, .05f, bank.localScale.z);
                cap.GetComponent<MeshRenderer>().sharedMaterial =
                    AssetDatabase.LoadAssetAtPath<Material>(Art + "Sandbox_Grass.mat");
            }
            AddReeds(name, bankRoots, reeds, detail.transform);
            AddBackdrop(name, ground.GetComponent<MeshRenderer>().sharedMaterial, detail.transform);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.67f, .73f, .71f);
            RenderSettings.fogStartDistance = 75f;
            RenderSettings.fogEndDistance = 220f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.49f, .53f, .52f);
            var map = GameObject.Find("Minimap Camera");
            if (map != null)
                map.GetComponent<Camera>().backgroundColor = new Color(.045f, .17f, .18f);
            foreach (var root in scene.GetRootGameObjects())
            {
                var sun = root.GetComponent<Light>();
                if (sun == null || sun.type != LightType.Directional) continue;
                sun.intensity = 1.15f;
                sun.color = name == "SerpentGorge"
                    ? new Color(.86f, .91f, 1f) : new Color(1f, .95f, .85f);
                sun.shadowStrength = .45f;
                sun.shadows = LightShadows.Soft;
            }
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
        Debug.Log("Grounded boat, river, shoreline and daylight applied to all three courses.");
    }

    private static Texture2D Texture(string name, int type)
    {
        string path = TextureFolder + "/" + name + ".png";
        const int size = 256;
        var image = new Texture2D(size, size, TextureFormat.RGB24, true);
        var colors = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (float)size, v = y / (float)size;
            float broad = Mathf.PerlinNoise(u * 7f + type * 9f, v * 7f + type * 4f);
            float fine = Mathf.PerlinNoise(u * 38f + type * 3f, v * 38f + type * 11f);
            float shade = (broad - .5f) * .27f + (fine - .5f) * .13f;
            Color baseColor;
            switch (type)
            {
                case 1:
                    baseColor = Color.Lerp(new Color(.23f, .30f, .16f),
                        new Color(.38f, .43f, .24f), Mathf.Clamp01(broad));
                    break;
                case 2:
                    float grain = Mathf.PerlinNoise(u * 2.5f + 14f, v * 80f + 5f);
                    shade += (grain - .5f) * .25f;
                    baseColor = new Color(.43f, .25f, .12f);
                    break;
                case 3:
                    baseColor = new Color(.38f, .41f, .38f);
                    break;
                default:
                    baseColor = new Color(.35f, .31f, .24f);
                    break;
            }
            colors[y * size + x] = baseColor * (1f + shade);
        }
        image.SetPixels(colors);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void SetLit(string name, Texture2D texture, Color tint, float smooth, float tiling)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(Art + name + ".mat");
        if (material == null) throw new InvalidOperationException("Missing material " + name);
        Configure(material, texture, tint, smooth, tiling);
    }

    private static void Configure(Material material, Texture2D texture, Color tint, float smooth, float tiling)
    {
        material.SetTexture("_BaseMap", texture);
        material.SetTextureScale("_BaseMap", Vector2.one * tiling);
        material.SetColor("_BaseColor", tint);
        material.SetFloat("_Smoothness", smooth);
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
    }

    private static void AddUV(string path, bool hull)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) throw new InvalidOperationException("Missing visual mesh " + path);
        AddUV(mesh, hull);
    }

    private static void AddUV(Mesh mesh, bool hull)
    {
        var vertices = mesh.vertices;
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < uv.Length; i++)
            uv[i] = hull ? new Vector2(vertices[i].y + vertices[i].x * .1f, vertices[i].z * .36f)
                : new Vector2(vertices[i].x * .09f, vertices[i].z * .09f);
        mesh.uv = uv;
        EditorUtility.SetDirty(mesh);
    }

    private static void DecorateBoat()
    {
        const string path = "Assets/Prefabs/Boat/RowboatPlaceholder.prefab";
        var boat = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var visuals = boat.transform.Find("Hull Visuals");
            var details = visuals.Find("Natural Boat Details");
            if (details == null)
            {
                details = new GameObject("Natural Boat Details").transform;
                details.SetParent(visuals, false);
            }
            var trim = AssetDatabase.LoadAssetAtPath<Material>(Art + "Sandbox_Oar.mat");
            var dark = AssetDatabase.LoadAssetAtPath<Material>(Art + "Sandbox_Boat_Interior.mat");
            float[] z = { -1.84f, -1.55f, -.55f, .75f, 1.35f, 1.88f };
            float[] width = { .45f, .78f, .92f, .86f, .62f, .07f };
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < z.Length - 1; i++)
            {
                var a = new Vector3(side * width[i], .51f, z[i]);
                var b = new Vector3(side * width[i + 1], .51f, z[i + 1]);
                Cylinder(details, "Gunwale " + side + " " + i, a, b, .035f, trim);
                a = new Vector3(side * width[i] * .90f, .07f, z[i]);
                b = new Vector3(side * width[i + 1] * .90f, .07f, z[i + 1]);
                Cylinder(details, "Hull Strake " + side + " " + i, a, b, .018f, dark);
            }
            foreach (int side in new[] { -1, 1 })
                Cylinder(details, "Oarlock " + side,
                    new Vector3(side * .85f, .5f, -.25f),
                    new Vector3(side * .85f, .66f, -.25f), .08f, dark);
            PrefabUtility.SaveAsPrefabAsset(boat, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(boat);
        }
    }

    private static void Cylinder(Transform parent, string name, Vector3 a, Vector3 b,
        float radius, Material material)
    {
        if (parent.Find(name) != null) return;
        var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        UnityEngine.Object.DestroyImmediate(cylinder.GetComponent<Collider>());
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = (a + b) * .5f;
        cylinder.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        cylinder.transform.localScale = new Vector3(radius, Vector3.Distance(a, b) * .5f, radius);
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void AddReeds(string course, List<Transform> banks,
        Material material, Transform parent)
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        foreach (var bank in banks)
        {
            float side = bank.name.StartsWith("Left", StringComparison.Ordinal) ? -1f : 1f;
            for (int i = 0; i < 9; i++)
            {
                float along = (i + .37f) / 9f - .5f;
                var center = bank.position + bank.forward * (along * bank.localScale.z) +
                    bank.right * (side * bank.localScale.x * .25f) +
                    Vector3.up * (bank.localScale.y * .5f + .06f);
                for (int blade = 0; blade < 3; blade++)
                {
                    float seed = Mathf.Sin((i + 1) * 19.17f + bank.position.z * .87f +
                        bank.position.x * 1.11f + blade * 7.23f);
                    var basePoint = center + bank.right * ((blade - 1) * .11f);
                    float height = .18f + .20f * Mathf.Abs(seed);
                    var lean = bank.forward * (.08f * seed) +
                        bank.right * (side * (.06f + .04f * blade));
                    var across = bank.forward * (.028f + .012f * blade);
                    int start = vertices.Count;
                    vertices.Add(basePoint - across);
                    vertices.Add(basePoint + across);
                    vertices.Add(basePoint + lean + Vector3.up * height);
                    uv.Add(new Vector2(0f, 0f));
                    uv.Add(new Vector2(1f, 0f));
                    uv.Add(new Vector2(.5f, 1f));
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                }
            }
        }
        var mesh = SaveVisualMesh("Assets/Art/Models/" + course + "_Reeds.asset",
            vertices, uv, triangles);
        VisualMesh(parent, "Shoreline Reeds", mesh, material);
    }

    internal static void AddBackdrop(string course, Material material, Transform parent)
    {
        float end = course == "WillowLake" ? 75f : course == "TimberCreek" ? 96f : 119f;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i < 24; i++)
        {
            float x0 = -96f + i * 8f, x1 = x0 + 8f;
            float h0 = 3f + 3f * Mathf.PerlinNoise(i * .22f + 2f, .4f);
            float h1 = 3f + 3f * Mathf.PerlinNoise((i + 1) * .22f + 2f, .4f);
            float z0 = end + 42f + 3f * Mathf.Sin(i * .32f);
            float z1 = end + 42f + 3f * Mathf.Sin((i + 1) * .32f);
            int start = vertices.Count;
            vertices.Add(new Vector3(x0, -.15f, end + 1f));
            vertices.Add(new Vector3(x0, h0, z0));
            vertices.Add(new Vector3(x1, h1, z1));
            vertices.Add(new Vector3(x1, -.15f, end + 1f));
            for (int j = 0; j < 4; j++)
                uv.Add(new Vector2(vertices[start + j].x * .09f, vertices[start + j].z * .09f));
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }
        var mesh = SaveVisualMesh("Assets/Art/Models/" + course + "_Backdrop.asset",
            vertices, uv, triangles);
        VisualMesh(parent, "Distant River Hills", mesh, material);
    }

    private static Mesh SaveVisualMesh(string path, List<Vector3> vertices,
        List<Vector2> uv, List<int> triangles)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void VisualMesh(Transform parent, string name, Mesh mesh, Material material)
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
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
