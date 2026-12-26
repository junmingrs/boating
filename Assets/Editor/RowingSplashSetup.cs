using System;
using Rowing.Boat;
using UnityEditor;
using UnityEngine;

public static class RowingSplashSetup
{
    [MenuItem("Rowing/Apply oar splashes")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Course_Wake.mat");
        if (material == null) throw new InvalidOperationException("Apply the rowboat wake first.");
        const string meshPath = "Assets/Art/Models/Course_SplashDroplet.asset";
        var droplet = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (droplet == null)
        {
            droplet = new Mesh { name = "Splash Droplet" };
            droplet.vertices = new[] {
                new Vector3(0f, .16f, 0f), new Vector3(-.085f, 0f, 0f),
                new Vector3(0f, -.05f, 0f), new Vector3(.085f, 0f, 0f),
            };
            droplet.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            droplet.RecalculateNormals();
            AssetDatabase.CreateAsset(droplet, meshPath);
        }

        const string path = "Assets/Prefabs/Boat/RowboatPlaceholder.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var left = root.transform.Find("Left Oar Pivot/Paddle Blade");
            var right = root.transform.Find("Right Oar Pivot/Paddle Blade");
            if (left == null || right == null)
                throw new InvalidOperationException("Both oar blades must exist in the rowboat prefab.");

            var component = root.GetComponent<RowingOarSplash>();
            if (component == null) component = root.AddComponent<RowingOarSplash>();
            var leftParticles = AddEmitter(root.transform, "Left Oar Splash", droplet, material);
            var rightParticles = AddEmitter(root.transform, "Right Oar Splash", droplet, material);
            var fields = new SerializedObject(component);
            fields.FindProperty("leftBlade").objectReferenceValue = left;
            fields.FindProperty("rightBlade").objectReferenceValue = right;
            fields.FindProperty("leftSplash").objectReferenceValue = leftParticles;
            fields.FindProperty("rightSplash").objectReferenceValue = rightParticles;
            fields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Added separate drive-stroke splash emitters to the shared boat.");
    }

    private static ParticleSystem AddEmitter(Transform root, string name, Mesh mesh, Material material)
    {
        var child = root.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(root, false);
        }
        child.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var particles = child.GetComponent<ParticleSystem>();
        if (particles == null) particles = child.gameObject.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.24f, .42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(.65f, 1.25f);
        main.gravityModifier = .55f;
        main.maxParticles = 40;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = .1f;
        shape.angle = 24f;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return particles;
    }
}
