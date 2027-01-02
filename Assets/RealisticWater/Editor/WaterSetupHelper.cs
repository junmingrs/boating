using System.Linq;
using RealisticWater;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Turns on what the water needs in URP and makes its materials and looks. Safe to run again.
public static class WaterSetupHelper
{
    private const string Root = "Assets/RealisticWater/", Settings = "Assets/SourceFiles/Settings/";
    /// <summary>Name of the layer the surface lives on, which the mirror never draws.</summary>
    public const string WaterLayer = "Water";

    [MenuItem("Rowing/Set up realistic water")]
    public static void Apply()
    {
        if (LayerMask.NameToLayer(WaterLayer) < 0) throw new System.InvalidOperationException("Add a layer called Water in Project Settings > Tags and Layers.");
        foreach (var (name, linear, aniso) in new[] { ("RipplesBroad", true, 8), ("RipplesFine", true, 8), ("Caustics", true, 4), ("Foam", true, 8), ("Pebbles", false, 16), ("Pebbles_N", true, 8) })
            Import(Root + "Textures/" + name + ".png", linear, aniso);
        foreach (string name in new[] { "SkyGolden" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "Skies/" + name + ".hdr");
            importer.maxTextureSize = 4096;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        int mirror = Pipeline();
        Looks(mirror);
        AssetDatabase.SaveAssets();
    }

    private static void Import(string path, bool linear, int aniso)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = !linear;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = aniso;
        importer.alphaIsTransparency = false;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }

    // Depth and opaque textures on, and a second, bare renderer: the mirror needs no fog pass, occlusion or effects.
    private static int Pipeline()
    {
        const string path = Settings + "Water_Mirror_Renderer.asset";
        var bare = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (bare == null)
        {
            AssetDatabase.CopyAsset(Settings + "PC_Renderer.asset", path);
            bare = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            var data = new SerializedObject(bare);
            data.FindProperty("m_RendererFeatures").ClearArray();
            data.FindProperty("m_RendererFeatureMap").ClearArray();
            data.FindProperty("m_RenderingMode").intValue = (int)RenderingMode.Forward;
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (var part in AssetDatabase.LoadAllAssetsAtPath(path).Where(part => part is ScriptableRendererFeature).ToArray())
                Object.DestroyImmediate(part, true);
            EditorUtility.SetDirty(bare);
        }
        var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Settings + "PC_RPAsset.asset"));
        pipeline.FindProperty("m_RequireDepthTexture").boolValue = true;
        pipeline.FindProperty("m_RequireOpaqueTexture").boolValue = true;
        pipeline.FindProperty("m_OpaqueDownsampling").intValue = (int)Downsampling.None; // keeps the pebbles sharp
        var list = pipeline.FindProperty("m_RendererDataList");
        int index = Enumerable.Range(0, list.arraySize).FirstOrDefault(i => list.GetArrayElementAtIndex(i).objectReferenceValue == bare);
        if (index == 0)
        {
            index = list.arraySize++;
            list.GetArrayElementAtIndex(index).objectReferenceValue = bare;
        }
        pipeline.ApplyModifiedPropertiesWithoutUndo();
        return index;
    }

    private static GerstnerWave[] Waves(float height, float longest, float speed, float spread, float steepness)
    {
        // Eight lengths and headings that share no common step, so the surface never repeats.
        float[] length = { 1f, .81f, .63f, .52f, .41f, .345f, .29f, .25f }, turn = { .10f, -.55f, .72f, -.23f, .95f, -.88f, .41f, -1f };
        return length.Select((part, i) => new GerstnerWave { direction = 18f + turn[i] * spread, wavelength = longest * part, amplitude = height * Mathf.Pow(part, 1.15f), steepness = steepness, speed = speed }).ToArray();
    }

    private static Material Water(string name, params (string field, Vector4 value)[] values)
    {
        string path = Root + "Materials/" + name + ".mat";
        var shader = Shader.Find("Rowing/Realistic Water Physical");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = new Material(shader), path);
        material.shader = shader;
        material.enableInstancing = true;
        foreach (var (field, texture) in new[] { ("_RippleBroad", "RipplesBroad"), ("_RippleFine", "RipplesFine"), ("_FoamMap", "Foam"), ("_CausticMap", "Caustics") })
            material.SetTexture(field, AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + texture + ".png"));
        foreach (var (field, value) in values)
            if (shader.GetPropertyType(shader.FindPropertyIndex(field)) is UnityEngine.Rendering.ShaderPropertyType.Range or UnityEngine.Rendering.ShaderPropertyType.Float) material.SetFloat(field, value.x);
            else material.SetVector(field, value);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Look(string name, string sky, float skySun, float brightness, float sunHeight, Vector3 sun, Vector3 zenith, Vector3 horizon, Vector3 glow, Vector3 mist, Material water, GerstnerWave[] waves, int mirror)
    {
        string path = Root + "Looks/" + name + ".asset";
        if (!AssetDatabase.IsValidFolder(Root + "Looks")) AssetDatabase.CreateFolder("Assets/RealisticWater", "Looks");
        var look = AssetDatabase.LoadAssetAtPath<WaterLook>(path);
        if (look == null) AssetDatabase.CreateAsset(look = ScriptableObject.CreateInstance<WaterLook>(), path);
        look.sky = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Skies/" + sky + ".hdr");
        look.skySun = skySun;
        look.skyBrightness = brightness;
        look.sunHeight = sunHeight;
        look.sunColor = sun;
        look.zenith = zenith;
        look.horizon = horizon;
        look.glow = glow;
        look.groundFog = mist.x;
        look.haze = mist.y;
        look.fogDepth = mist.z;
        look.bed = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/Pebbles.png");
        look.bedBump = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/Pebbles_N.png");
        look.water = water;
        look.waves = waves;
        look.mirrorRenderer = mirror;
        look.mirrorScale = .4f; // ripples blur it anyway
        EditorUtility.SetDirty(look);
    }

    private static Vector4 F(float value) => new Vector4(value, 0f);

    // Sky colours below were measured from each photo (see tools/water).
    private static void Looks(int mirror)
    {
        Look("Golden River", "SkyGolden", 36f, .44f, 17f, new Vector3(5.3f, 3.5f, 1.85f), new Vector3(.215f, .355f, .50f), new Vector3(.62f, .66f, .59f), new Vector3(1.4f, .92f, .46f), new Vector3(.007f, .0011f, 1.5f),
            Water("Water Golden River", ("_Extinction", new Vector4(.25f, .125f, .14f)), ("_Scatter", new Vector4(.010f, .024f, .020f, 1f)), ("_RippleStrength", new Vector4(.034f, .024f, .013f)), ("_CausticStrength", F(1.4f)), ("_CausticDepth", F(2.6f)), ("_Roughness", F(.026f)), ("_ShoreFoam", F(.2f)), ("_SssStrength", F(.9f)), ("_SunGlint", F(1.1f))),
            Waves(.011f, 6.2f, .75f, 64f, .85f), mirror);
    }
}
