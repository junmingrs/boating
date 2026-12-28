using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Converts the previous visual mouth into a short solid end bank and finish banner.
public static class RowingFinishClosurePass
{
    private static readonly float[] Depth = { 0f, 1f, 2.7f, 5f, 8f, 12f };
    private static readonly string[] OldMouth =
        { "River Mouth Water", "River Mouth Banks", "River Mouth Reeds", "River Mouth Land Join" };

    [MenuItem("Rowing/Apply closed finish and checkered banner")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        var earth = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Rowing_BankSoil.mat") ??
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Riverbank_Earth.mat");
        var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Rowing_TerrainGrass.mat") ??
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Grass.mat");
        var yellow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Finish.mat");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/RowingFinishCheckers.shader");
        if (earth == null || grass == null || yellow == null || shader == null || !shader.isSupported)
            throw new InvalidOperationException("Finish bank materials and checker shader must import first.");
        const string flagPath = "Assets/Art/Materials/Rowing_FinishCheckers.mat";
        var flag = AssetDatabase.LoadAssetAtPath<Material>(flagPath);
        if (flag == null)
        {
            flag = new Material(shader) { name = "Rowing_FinishCheckers" };
            AssetDatabase.CreateAsset(flag, flagPath);
        }
        flag.shader = shader;
        flag.SetFloat("_Opacity", .55f);
        EditorUtility.SetDirty(flag);

        foreach (string course in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + course + ".unity",
                OpenSceneMode.Single);
            var details = GameObject.Find("Shoreline Detail").transform;
            foreach (string name in OldMouth)
            {
                var old = details.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }

            var finish = GameObject.Find("Finish Trigger").transform;
            var leftPole = GameObject.Find("Finish Left Buoy").transform;
            var rightPole = GameObject.Find("Finish Right Buoy").transform;
            var river = GameObject.Find("River Water").GetComponent<MeshFilter>().sharedMesh.vertices;
            var ground = GameObject.Find("Grassland").GetComponent<MeshFilter>().sharedMesh.vertices;
            int end = river.Length - 4;
            Vector3 left = river[end + 1];
            Vector3 right = river[end + 2];
            Vector3 mapLeft = ground[ground.Length - 7];
            Vector3 mapRight = ground[ground.Length - 2];
            Vector3 forward = finish.forward;
            Vector3 across = (right - left).normalized;
            if (Vector3.Dot(Vector3.Cross(forward, across), Vector3.up) < .7f)
                throw new InvalidOperationException(course + " finish does not face its river end.");

            var closed = details.Find("Closed End Bank");
            if (closed == null)
            {
                closed = new GameObject("Closed End Bank").transform;
                closed.SetParent(details, false);
            }
            var bankMesh = BankMesh(course, mapLeft, left, right, mapRight, forward);
            var filter = closed.GetComponent<MeshFilter>();
            if (filter == null) filter = closed.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = bankMesh;
            var bankRenderer = closed.GetComponent<MeshRenderer>();
            if (bankRenderer == null) bankRenderer = closed.gameObject.AddComponent<MeshRenderer>();
            bankRenderer.sharedMaterials = new[] { earth, grass };
            bankRenderer.receiveShadows = false;
            StitchFinishShore(scene, details, course, earth, grass);
            // The obstacle starts eight metres behind the existing finish trigger.
            // Original shoreline colliders and the finish trigger remain untouched.
            closed.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var barrierTransform = closed.Find("End Barrier");
            if (barrierTransform == null)
            {
                barrierTransform = new GameObject("End Barrier").transform;
                barrierTransform.SetParent(closed, false);
            }
            barrierTransform.SetPositionAndRotation((left + right) * .5f +
                forward * 5f + Vector3.up * .55f, Quaternion.LookRotation(forward));
            var endCollider = barrierTransform.GetComponent<BoxCollider>();
            if (endCollider == null) endCollider = barrierTransform.gameObject.AddComponent<BoxCollider>();
            endCollider.isTrigger = false;
            endCollider.size = new Vector3(Vector3.Distance(left, right) + 3f, 1.7f, 2f);

            var arch = details.Find("Finish Checkered Flag");
            if (arch == null)
            {
                arch = new GameObject("Finish Checkered Flag").transform;
                arch.SetParent(details, false);
            }
            var bannerMesh = FlagMesh(course, leftPole.position, rightPole.position, forward);
            var banner = arch.Find("Checkered Fabric");
            if (banner == null)
            {
                banner = new GameObject("Checkered Fabric").transform;
                banner.SetParent(arch, false);
            }
            var bannerFilter = banner.GetComponent<MeshFilter>();
            if (bannerFilter == null) bannerFilter = banner.gameObject.AddComponent<MeshFilter>();
            bannerFilter.sharedMesh = bannerMesh;
            var bannerRenderer = banner.GetComponent<MeshRenderer>();
            if (bannerRenderer == null) bannerRenderer = banner.gameObject.AddComponent<MeshRenderer>();
            bannerRenderer.sharedMaterial = flag;
            bannerRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bannerRenderer.receiveShadows = false;

            foreach (var pole in new[] { leftPole, rightPole })
            {
                Cylinder(arch, pole.name + " Banner Mast",
                    new Vector3(pole.position.x, .95f, pole.position.z),
                    new Vector3(pole.position.x, 1.95f, pole.position.z), .075f, yellow);
            }
            Cylinder(arch, "Finish Flag Rail",
                new Vector3(leftPole.position.x, 1.92f, leftPole.position.z),
                new Vector3(rightPole.position.x, 1.92f, rightPole.position.z), .035f, yellow);

            if (course == "SerpentGorge")
            {
                // These two decorative cliffs cross the right-hand finish
                // pole from the boat. Hide their renderers only: the authored
                // bank, its collider and the earlier gorge cliffs remain.
                foreach (int index in new[] { 10, 11 })
                {
                    var cliff = GameObject.Find("Cliff " + index + " East");
                    Vector3 start = (river[index * 4] + river[index * 4 + 1]) * .5f;
                    Vector3 edge = (river[index * 4 + 2] + river[index * 4 + 3]) * .5f;
                    Vector3 anchor = edge + (edge - start).normalized * 3.1f;
                    anchor.y = cliff.transform.position.y;
                    cliff.transform.position = anchor;
                    cliff.GetComponent<MeshRenderer>().enabled = false;
                }
            }

            EditorSceneManager.SaveScene(scene);
            Debug.Log(course + ": closed end bank and translucent checkered finish flag.");
        }
        AssetDatabase.SaveAssets();
        // Only assets made for the superseded mouth pass are removed.
        foreach (string course in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        foreach (string suffix in new[] { "MouthWater", "MouthBanks", "MouthReeds", "MouthJoin" })
            AssetDatabase.DeleteAsset("Assets/Art/Models/" + course + "_" + suffix + ".asset");
        AssetDatabase.DeleteAsset("Assets/Art/Materials/Rowing_RiverMouth.mat");
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
    }

    private static void StitchFinishShore(Scene scene, Transform details, string course,
        Material earth, Material grass)
    {
        var slope = details.Find("Sloped Earth").GetComponent<MeshFilter>().sharedMesh.vertices;
        const int profile = RowingShorelineSlope.ProfileCount;
        const int strip = (RowingShorelineSlope.Steps + 1) * profile;
        var roots = scene.GetRootGameObjects();
        var indices = new Dictionary<string, int>();
        int ordinal = 0;
        foreach (var root in roots)
        {
            if (!root.name.StartsWith("Left Bank ", StringComparison.Ordinal) &&
                !root.name.StartsWith("Right Bank ", StringComparison.Ordinal)) continue;
            indices.Add(root.name, ordinal++);
        }
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var earthTris = new List<int>();
        var grassTris = new List<int>();
        foreach (string side in new[] { "Left", "Right" })
        {
            int last = -1;
            foreach (string key in indices.Keys)
                if (key.StartsWith(side + " Bank ", StringComparison.Ordinal))
                    last = Mathf.Max(last, int.Parse(key.Substring((side + " Bank ").Length)));
            if (last < 1) throw new InvalidOperationException(course + " has no last " + side + " bank pair.");
            for (int segment = 1; segment <= last; segment++)
            {
                int previousStart = indices[side + " Bank " + (segment - 1)] * strip;
                int finalStart = indices[side + " Bank " + segment] * strip;
                if (Vector3.Distance(slope[previousStart + RowingShorelineSlope.Steps * profile + 6],
                    slope[finalStart + 6]) > 1f)
                    throw new InvalidOperationException(course + " has an unexpectedly wide shore seam.");
                int start = vertices.Count;
                for (int a = 0; a < profile; a++)
                {
                    Vector3 first = slope[previousStart +
                        RowingShorelineSlope.Steps * profile + a] + Vector3.up * .005f;
                    Vector3 second = slope[finalStart + a] + Vector3.up * .005f;
                    vertices.Add(first);
                    vertices.Add(second);
                    uv.Add(new Vector2(first.x * .1f, first.z * .1f));
                    uv.Add(new Vector2(second.x * .1f, second.z * .1f));
                    if (a == 0) continue;
                    var tris = a <= 6 ? earthTris : grassTris;
                    int before = start + 2 * (a - 1);
                    int after = start + 2 * a;
                    if (side == "Left")
                    {
                        tris.Add(before); tris.Add(after); tris.Add(after + 1);
                        tris.Add(before); tris.Add(after + 1); tris.Add(before + 1);
                    }
                    else
                    {
                        tris.Add(before); tris.Add(after + 1); tris.Add(after);
                        tris.Add(before); tris.Add(before + 1); tris.Add(after + 1);
                    }
                }
            }
        }
        var bridge = details.Find("Finish Shore Seam");
        if (bridge == null)
        {
            bridge = new GameObject("Finish Shore Seam").transform;
            bridge.SetParent(details, false);
        }
        var filter = bridge.GetComponent<MeshFilter>();
        if (filter == null) filter = bridge.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = Save(course + "_FinishShoreSeam", vertices, uv, earthTris, grassTris);
        var renderer = bridge.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = bridge.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { earth, grass };
        renderer.receiveShadows = false;
    }

    private static Mesh BankMesh(string course, Vector3 mapLeft, Vector3 left,
        Vector3 right, Vector3 mapRight, Vector3 forward)
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var earthTris = new List<int>();
        var grassTris = new List<int>();
        // The first row follows the authored ground's rear edge, not an
        // independent rectangle. The outer corners stay on the map's x limits.
        const int flankSamples = 8, riverSamples = 12;
        const int samples = flankSamples * 2 + riverSamples;
        for (int row = 0; row < Depth.Length; row++)
        for (int i = 0; i <= samples; i++)
        {
            bool riverSection = i >= flankSamples && i <= flankSamples + riverSamples;
            float t;
            Vector3 p;
            if (i < flankSamples)
            {
                t = i / (float)flankSamples;
                p = Vector3.Lerp(mapLeft, left, t);
            }
            else if (i <= flankSamples + riverSamples)
            {
                t = (i - flankSamples) / (float)riverSamples;
                p = Vector3.Lerp(left, right, t);
            }
            else
            {
                t = (i - flankSamples - riverSamples) / (float)flankSamples;
                p = Vector3.Lerp(right, mapRight, t);
            }
            // The river end follows its heading; the ground's outside edges
            // instead continue parallel to the outer bounds of the course.
            float riverInfluence = i < flankSamples ? i / (float)flankSamples :
                i > flankSamples + riverSamples ?
                    (samples - i) / (float)flankSamples : 1f;
            p += new Vector3(forward.x * riverInfluence, 0f, forward.z) * Depth[row];
            float centerHeight = row == 0 ? -.105f :
                row == 1 ? .25f : row == 2 ? .62f :
                row == 3 ? .82f : row == 4 ? .55f : .08f;
            float bankHeight = centerHeight;
            if (riverSection && row > 0)
            {
                float edge = Mathf.Pow(Mathf.Abs(t * 2f - 1f), 3f);
                bankHeight += edge * (.85f - centerHeight) * .45f;
            }
            float flank = Mathf.SmoothStep(0f, 1f, riverInfluence);
            p.y = riverSection ? bankHeight :
                Mathf.Lerp(row == 0 ? mapLeft.y : .06f, bankHeight, flank);
            if (row == 0 && !riverSection)
                p.y = Mathf.Lerp(mapLeft.y, -.105f, flank);
            if (row > 0 && row < Depth.Length - 1)
                p.y += .025f * flank * Mathf.Sin(i * 1.47f + row * 2.3f);
            vertices.Add(p);
            uv.Add(new Vector2(p.x * .1f, p.z * .1f));
            if (row == 0 || i == 0) continue;
            int a = (row - 1) * (samples + 1) + i - 1;
            int b = row * (samples + 1) + i - 1;
            var tris = row <= 2 && i > flankSamples &&
                i <= flankSamples + riverSamples ? earthTris : grassTris;
            tris.Add(a); tris.Add(b); tris.Add(b + 1);
            tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
        }
        return Save(course + "_ClosedEndBank", vertices, uv, earthTris, grassTris);
    }

    private static Mesh FlagMesh(string course, Vector3 left, Vector3 right, Vector3 forward)
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        const int columns = 56, rows = 4;
        float width = Vector3.Distance(left, right);
        for (int row = 0; row <= rows; row++)
        for (int i = 0; i <= columns; i++)
        {
            float u = i / (float)columns, v = row / (float)rows;
            Vector3 p = Vector3.Lerp(left, right, u);
            p.y = 1.25f + .67f * v;
            p += forward * (.07f * Mathf.Sin(u * 18f + v * 2f) * Mathf.Sin(u * Mathf.PI));
            vertices.Add(p);
            uv.Add(new Vector2(u * width / .65f, v * 2f));
            if (row == 0 || i == 0) continue;
            int a = (row - 1) * (columns + 1) + i - 1;
            int b = row * (columns + 1) + i - 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(b + 1);
            triangles.Add(a); triangles.Add(b + 1); triangles.Add(a + 1);
        }
        return Save(course + "_FinishFlag", vertices, uv, triangles);
    }

    private static Mesh Save(string name, List<Vector3> vertices, List<Vector2> uv,
        params List<int>[] submeshes)
    {
        string path = "Assets/Art/Models/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = submeshes.Length;
        for (int i = 0; i < submeshes.Length; i++) mesh.SetTriangles(submeshes[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void Cylinder(Transform parent, string name,
        Vector3 a, Vector3 b, float radius, Material material)
    {
        var child = parent.Find(name);
        if (child == null)
        {
            var shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shape.name = name;
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            child = shape.transform;
            child.SetParent(parent, false);
        }
        child.SetPositionAndRotation((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
        child.localScale = new Vector3(radius, Vector3.Distance(a, b) * .5f, radius);
        child.GetComponent<MeshRenderer>().sharedMaterial = material;
    }
}
