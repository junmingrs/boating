using System;
using Rowing.Boat;
using UnityEditor;
using UnityEngine;

public static class RowingWakeSetup
{
    [MenuItem("Rowing/Apply rowboat wake")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Shaders/RowingWake.shader");
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Rowing wake shader must import successfully first.");
        const string materialPath = "Assets/Art/Materials/Course_Wake.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "Course_Wake" };
            AssetDatabase.CreateAsset(material, materialPath);
        }
        const string prefabPath = "Assets/Prefabs/Boat/RowboatPlaceholder.prefab";
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var component = root.GetComponent<RowingWakeVisual>();
            if (component == null) component = root.AddComponent<RowingWakeVisual>();
            var left = AddTrail(root.transform, "Left Wake", -.48f, material);
            var right = AddTrail(root.transform, "Right Wake", .48f, material);
            var fields = new SerializedObject(component);
            fields.FindProperty("leftWake").objectReferenceValue = left;
            fields.FindProperty("rightWake").objectReferenceValue = right;
            fields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Added speed-gated cosmetic wake to shared boat prefab.");
    }

    private static TrailRenderer AddTrail(Transform root, string name, float x, Material material)
    {
        var child = root.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(root, false);
        }
        child.localPosition = new Vector3(x, -.43f, -1.55f);
        var trail = child.GetComponent<TrailRenderer>();
        if (trail == null) trail = child.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = material;
        trail.time = 1.15f;
        trail.minVertexDistance = .22f;
        trail.widthMultiplier = .42f;
        trail.widthCurve = new AnimationCurve(
            new Keyframe(0f, .25f), new Keyframe(.5f, 1f), new Keyframe(1f, 0f));
        trail.colorGradient = new Gradient
        {
            colorKeys = new[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f) },
            alphaKeys = new[] {
                new GradientAlphaKey(.75f, 0f),
                new GradientAlphaKey(.35f, .6f),
                new GradientAlphaKey(0f, 1f) },
        };
        trail.emitting = false;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        return trail;
    }
}
