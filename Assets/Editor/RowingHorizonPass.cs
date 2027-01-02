using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Hides the finite decorative backdrop and replaces it with a panoramic sky.
public static class RowingHorizonPass
{
    [MenuItem("Rowing/Apply soft horizon and sky")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");

        var sky = Material("Assets/Art/Materials/Rowing_QuietSky.mat",
            "Assets/Art/Shaders/RowingQuietSky.shader");
        sky.SetColor("_Zenith", new Color(.34f, .50f, .66f));
        sky.SetColor("_Horizon", new Color(.66f, .75f, .74f));
        sky.SetColor("_Below", new Color(.54f, .64f, .63f));
        sky.SetColor("_Cloud", new Color(.88f, .89f, .85f));
        EditorUtility.SetDirty(sky);
        var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Sandbox_Grass.mat");
        if (grass == null) throw new InvalidOperationException("Missing original grass material.");
        foreach (string course in new[] { "WillowLake", "TimberCreek", "SerpentGorge" })
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + course + ".unity",
                OpenSceneMode.Single);
            var detail = GameObject.Find("Shoreline Detail");
            if (detail == null || detail.transform.Find("Distant River Hills") == null)
                throw new InvalidOperationException(course + " is missing its original distant hills.");
            // Restore the existing mesh asset before disabling its renderer.
            RowingNaturalLook.AddBackdrop(course, grass, detail.transform);
            var oldHills = detail.transform.Find("Distant River Hills");
            oldHills.GetComponent<MeshRenderer>().enabled = false;
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/RowingMainMenu.unity", OpenSceneMode.Single);
        Debug.Log("Soft sky and seamless distant horizon applied to all three courses.");
    }

    private static Material Material(string path, string shaderPath)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Skybox shader failed to import: " + shaderPath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
        }
        else material.shader = shader;
        EditorUtility.SetDirty(material);
        return material;
    }
}
