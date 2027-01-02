using System;
using System.Linq;
using Rowing.Realism;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Repeatable setup: materials, colour grading, render settings, seat cameras, sounds and one component per course.
public static class RowingRealismSetup
{
    private const string Folder = "Assets/Art/Realism/";

    [MenuItem("Rowing/Apply realistic visuals")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save the current scene first.");
        foreach (string name in new[] { "Rock", "Ground", "Gravel", "Bark", "Wood", "Fabric", "Meadow", "Soil", "Mud", "CliffRock" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name + ".png");
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 16;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
            // Kept as plain numbers, not a packed normal map: the shader reads how blurred the bumps are.
            var bumps = (TextureImporter)AssetImporter.GetAtPath(Folder + name + "_N.png");
            bumps.sRGBTexture = false;
            bumps.anisoLevel = 8;
            bumps.textureCompression = TextureImporterCompression.CompressedHQ;
            bumps.SaveAndReimport();
        }

        WaterSetupHelper.Apply();
        // Ground scans from Poly Haven, packed by tools/water/ground_layers.py. Tiling follows their real size.
        var ground = Surface("Ground", "CliffRock", Color.white * .8f, .37f, 1f, .16f, .80f, 1f);
        var cliff = Surface("Cliff", "CliffRock", new Color(.80f, .79f, .77f), .30f, 1.1f, .18f, .56f, 1f);
        foreach (var land in new[] { ground, cliff })
        {
            land.SetFloat("_Land", 1f);
            land.SetFloat("_Layers", 1f);
            foreach (var (field, picture) in new[] { ("_Top", "Meadow"), ("_Soil", "Soil"), ("_Mud", "Mud") })
            {
                land.SetTexture(field + "Map", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + picture + ".png"));
                land.SetTexture(field + "Bump", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + picture + "_N.png"));
            }
        }
        var stone = Surface("Stone", "CliffRock", Color.white * .65f, .37f, 1f, .24f, .22f, 1f);
        var bark = Surface("Bark", "Bark", Color.white * 1.05f, .8f, 1f, .10f, 0f, 0f, true);
        var hull = Surface("HullPlanks", "Wood", new Color(1.12f, .98f, .86f), .9f, .5f, .52f, 0f, 0f, true);
        var wood = Surface("OiledWood", "Wood", new Color(1.55f, 1.42f, 1.24f), 1.1f, .5f, .40f, 0f, 0f, true);
        hull.SetFloat("_Coat", 1f);
        wood.SetFloat("_Coat", .7f);
        var rope = Surface("Rope", "Fabric", new Color(2.1f, 1.7f, 1.15f), 4f, 1f, .06f, 0f, 0f, true);
        var metal = Surface("Metal", "Rock", new Color(.55f, .52f, .48f), 5f, .12f, .74f, 0f, 0f);
        var glove = Surface("Glove", "Rock", new Color(1.25f, .82f, .52f), 6f, .32f, .30f, 0f, 0f);
        var cloth = Surface("Cloth", "Fabric", new Color(.62f, .84f, 1.05f), 5f, .8f, .06f, 0f, 0f, true);
        var buoy = Surface("BuoyPaint", "Wood", new Color(2.4f, .80f, .20f), .25f, .15f, .42f, 0f, 0f);
        var jacket = Surface("Jacket", "Fabric", new Color(.62f, .84f, 1.05f), 6f, .8f, .06f, 0f, 0f);
        var vest = Surface("Vest", "Fabric", new Color(2.1f, .46f, .13f), 11f, .35f, .26f, 0f, 0f);
        var skin = Surface("Skin", null, new Color(2.3f, 1.38f, 1.0f), 9f, 0f, .26f, 0f, 0f);
        var hat = Surface("Hat", "Fabric", new Color(1.05f, .17f, .18f), 3.5f, 1f, .04f, 0f, 0f);
        var trousers = Surface("Trousers", "Fabric", new Color(.66f, .60f, .49f), 7f, .8f, .07f, 0f, 0f);
        // Real blade shapes, so these need no cut-out picture.
        var reeds = Foliage("Reeds", null, new Color(.17f, .25f, .06f), .16f, .4f);
        var petals = Foliage("Petals", null, new Color(.85f, .72f, .80f), 0f, .7f);
        reeds.SetFloat("_Floating", 1f);
        petals.SetFloat("_Floating", 1f);
        var modelImporter = (ModelImporter)AssetImporter.GetAtPath(Folder + "RowingModels.fbx");
        modelImporter.isReadable = true;
        modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
        modelImporter.animationType = ModelImporterAnimationType.None;
        modelImporter.SaveAndReimport();
        var models = AssetDatabase.LoadAllAssetsAtPath(Folder + "RowingModels.fbx").OfType<Mesh>().OrderBy(mesh => mesh.name).ToArray();
        var nature = Nature(out var natureModels);
        models = models.Concat(natureModels).ToArray();
        var sky = Create("Sky", "Rowing/Realistic Sky");
        var water = Create("Water", "Rowing/Realistic Water");
        var fog = Create("HeightFog", "Hidden/Rowing/Height Fog");
        var grading = Grading();
        RenderPipeline(fog);
        SeatCameras();

        foreach (var (name, style, sunHeight, sunHeading, groundFog, haze, depth) in new[]
        {
            ("RowingSandbox", 0, 24f, 62f, .012f, .0014f, 1.6f),
            ("WillowLake", 0, 14f, 48f, .018f, .0016f, 1.9f),
            ("TimberCreek", 1, 21f, -58f, .020f, .0022f, 2.4f),
            ("SerpentGorge", 2, 33f, 40f, .026f, .0024f, 3.2f),
        })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            var scenery = UnityEngine.Object.FindAnyObjectByType<RowingScenery>();
            if (scenery == null) scenery = new GameObject("Realistic Visuals").AddComponent<RowingScenery>();
            var fields = new SerializedObject(scenery);
            fields.FindProperty("landscape").enumValueIndex = style;
            fields.FindProperty("seed").intValue = name.Length;
            fields.FindProperty("sunHeight").floatValue = sunHeight;
            fields.FindProperty("sunHeading").floatValue = sunHeading;
            fields.FindProperty("groundFog").floatValue = groundFog;
            fields.FindProperty("haze").floatValue = haze;
            fields.FindProperty("fogDepth").floatValue = depth;
            fields.FindProperty("grading").objectReferenceValue = grading;
            fields.FindProperty("look").objectReferenceValue = // loaded here, because opening a scene unloads it
                AssetDatabase.LoadAssetAtPath<RealisticWater.WaterLook>("Assets/RealisticWater/Looks/Golden River.asset");
            foreach (var (field, material) in new[] { ("sky", sky), ("water", water), ("ground", ground), ("cliff", cliff), ("stone", stone),
                ("bark", bark), ("hull", hull), ("wood", wood), ("rope", rope),
                ("metal", metal), ("glove", glove), ("cloth", cloth), ("buoy", buoy),
                ("reeds", reeds), ("petals", petals), ("jacket", jacket), ("vest", vest), ("skin", skin), ("hat", hat), ("trousers", trousers) })
                fields.FindProperty(field).objectReferenceValue = material;
            foreach (string effect in new[] { "OarSplash", "BowSpray" })
                fields.FindProperty(char.ToLowerInvariant(effect[0]) + effect.Substring(1)).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<Effekseer.EffekseerEffectAsset>("Assets/VFX/Rowing/" + effect + ".asset");
            var looks = fields.FindProperty("nature");
            looks.arraySize = nature.Length;
            for (int i = 0; i < nature.Length; i++) looks.GetArrayElementAtIndex(i).objectReferenceValue = nature[i];
            var list = fields.FindProperty("models");
            list.arraySize = models.Length;
            for (int i = 0; i < models.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Applied realistic visuals to all four courses.");
    }

    // Trees, ferns, grass and rocks converted from Poly Haven by tools/blender/nature.py, ground.py and pack.py.
    private static Material[] Nature(out Mesh[] shapes)
    {
        const string folder = "Nature/";
        var meshes = new System.Collections.Generic.List<Mesh>();
        foreach (string kind in new[] { "Fir", "Young", "Pine", "Leafy", "Gnarled", "Fern", "RockA", "RockB", "Boulder", "Shrub", "Nettle", "Dandelion", "Stump", "DeadTrunk" })
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Folder + folder + kind + ".fbx");
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.SaveAndReimport();
            meshes.AddRange(AssetDatabase.LoadAllAssetsAtPath(Folder + folder + kind + ".fbx").OfType<Mesh>().OrderBy(mesh => mesh.name));
        }
        shapes = meshes.ToArray();
        void Import(string name, bool cutout)
        {
            var picture = (TextureImporter)AssetImporter.GetAtPath(Folder + folder + name + ".png");
            picture.wrapMode = cutout ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            picture.anisoLevel = cutout ? 4 : 8;
            picture.alphaIsTransparency = false;
            picture.mipMapsPreserveCoverage = cutout && name != "Grass_Leaf"; // it would thicken far grass into solid blobs
            picture.alphaTestReferenceValue = .4f;
            picture.mipMapBias = name == "Grass_Leaf" ? -1f : cutout ? -.4f : 0f;
            picture.textureCompression = TextureImporterCompression.CompressedHQ;
            picture.SaveAndReimport();
            var bumps = (TextureImporter)AssetImporter.GetAtPath(Folder + folder + name + "_N.png");
            bumps.wrapMode = picture.wrapMode;
            bumps.sRGBTexture = false;
            bumps.textureCompression = TextureImporterCompression.CompressedHQ;
            bumps.SaveAndReimport();
        }
        var result = new System.Collections.Generic.List<Material>();
        foreach (var (kind, tint, wind, through) in new[]
        {
            ("Fir", new Color(.74f, .86f, .84f), .10f, .42f), ("Young", new Color(.70f, .84f, .82f), .10f, .42f), ("Pine", new Color(.86f, .96f, .92f), .10f, .45f),
            ("Leafy", new Color(.92f, .94f, .86f), .14f, .85f), ("Gnarled", new Color(.84f, .90f, .84f), .12f, .75f), ("Fern", new Color(1f, 1f, 1f), .05f, 1.0f),
            ("Grass", new Color(.50f, .67f, .35f), .16f, .7f), ("Far", new Color(.80f, .90f, .87f), .10f, .42f),
            ("Shrub", new Color(.60f, .74f, .52f), .07f, .7f), ("Nettle", new Color(.80f, .90f, .74f), .06f, .9f), ("Dandelion", new Color(1f, 1f, 1f), .02f, .8f)
        })
        {
            Import(kind + "_Leaf", true);
            var leaf = Foliage(folder + kind + "_Leaf", folder + kind + "_Leaf", tint, wind, through);
            leaf.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + folder + kind + "_Leaf_N.png"));
            leaf.SetFloat("_Relief", kind == "Far" ? 1f : kind == "Grass" ? .6f : .8f);
            leaf.SetFloat("_Cutoff", kind == "Grass" ? .35f : .4f);
            leaf.SetFloat("_Root", kind == "Grass" ? .4f : 0f);
            leaf.SetFloat("_Picture", kind == "Far" ? 1f : 0f);
            result.Add(leaf);
        }
        foreach (string name in new[] { "Fir_Bark", "Young_Bark", "Pine_Bark", "Leafy_Bark", "Leafy_Trunk", "Gnarled_Bark", "Gnarled_Trunk", "RockA", "RockB", "Boulder", "Stump", "DeadTrunk" })
        {
            Import(name, false);
            bool log = name is "Stump" or "DeadTrunk", rock = !log && !name.Contains("_");
            var solid = Surface(folder + name, folder + name, rock ? Color.white : name == "Fir_Bark" ? new Color(.72f, .70f, .68f) : Color.white, 1f, rock || log ? 1.1f : 1.7f, rock ? .22f : .08f, rock ? .20f : 0f, rock ? 1f : 0f, true);
            solid.SetFloat("_Wind", rock || log ? 0f : name.StartsWith("Leafy") ? .14f : name.StartsWith("Gnarled") ? .12f : .10f);
            result.Add(solid);
        }
        return result.ToArray();
    }

    private static Material Create(string name, string shader)
    {
        string path = Folder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find(shader)), path);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material Surface(string name, string texture, Color tint, float tiling, float relief, float smoothness, float top, float shore, bool uv = false)
    {
        var material = Create(name, "Rowing/Realistic Surface");
        if (texture != null)
        {
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + texture + ".png"));
            material.SetTexture("_BaseBump", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + texture + "_N.png"));
        }
        material.SetTexture("_TopBump", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Ground_N.png"));
        material.SetTexture("_ShoreBump", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Gravel_N.png"));
        material.SetTexture("_TopMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Ground.png"));
        material.SetTexture("_ShoreMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Gravel.png"));
        material.SetVector("_Color", tint);
        material.SetFloat("_Tiling", tiling);
        material.SetFloat("_Relief", relief);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Top", top);
        material.SetFloat("_Shore", shore);
        material.SetFloat("_UseUV", uv ? 1f : 0f);
        return material;
    }

    private static Material Foliage(string name, string texture, Color tint, float wind, float translucency)
    {
        var material = Create(name, "Rowing/Realistic Foliage");
        if (texture != null) material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + texture + ".png"));
        material.SetVector("_Color", tint);
        material.SetFloat("_Wind", wind);
        material.SetFloat("_Translucency", translucency);
        return material;
    }

    private static VolumeProfile Grading()
    {
        const string path = Folder + "Grading.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null) AssetDatabase.CreateAsset(profile = ScriptableObject.CreateInstance<VolumeProfile>(), path);
        T Get<T>() where T : VolumeComponent
        {
            if (profile.TryGet(out T found)) return found;
            var added = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(added, profile);
            return added;
        }
        Get<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var color = Get<ColorAdjustments>();
        color.postExposure.Override(.40f);
        color.contrast.Override(6f);
        color.saturation.Override(-6f);
        var bloom = Get<Bloom>();
        bloom.threshold.Override(1.15f);
        bloom.intensity.Override(.35f);
        bloom.scatter.Override(.72f);
        // Speed streaks the banks; the boat moves with the camera, so it stays crisp.
        var blur = Get<MotionBlur>();
        blur.mode.Override(MotionBlurMode.CameraAndObjects);
        blur.quality.Override(MotionBlurQuality.Medium);
        blur.intensity.Override(.22f);
        blur.clamp.Override(.03f);
        Get<Vignette>().intensity.Override(.20f);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static void RenderPipeline(Material fog)
    {
        const string settings = "Assets/SourceFiles/Settings/";
        var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(settings + "PC_RPAsset.asset"));
        pipeline.FindProperty("m_MSAA").intValue = 4;
        pipeline.FindProperty("m_ShadowDistance").floatValue = 110f;
        pipeline.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
        pipeline.ApplyModifiedPropertiesWithoutUndo();

        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(settings + "PC_Renderer.asset");
        if (!renderer.rendererFeatures.Any(feature => feature is EffekseerURPRenderPassFeature))
            AddFeature(renderer, ScriptableObject.CreateInstance<EffekseerURPRenderPassFeature>(), "Effekseer");
        if (renderer.rendererFeatures.Any(feature => feature is FullScreenPassRendererFeature && feature.name == "Rowing Height Fog")) return;
        var pass = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
        pass.passMaterial = fog;
        pass.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
        pass.requirements = ScriptableRenderPassInput.Depth;
        pass.fetchColorBuffer = false;
        AddFeature(renderer, pass, "Rowing Height Fog");
    }

    private static void AddFeature(UniversalRendererData renderer, ScriptableRendererFeature pass, string name)
    {
        pass.name = name;
        AssetDatabase.AddObjectToAsset(pass, renderer);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(pass, out string _, out long id);
        var data = new SerializedObject(renderer);
        var features = data.FindProperty("m_RendererFeatures");
        var map = data.FindProperty("m_RendererFeatureMap");
        features.arraySize++;
        features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = pass;
        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(renderer);
    }

    private static void Sounds(GameObject boat)
    {
        AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Rowing/" + name + ".wav");
        if (!boat.TryGetComponent(out Rowing.Boat.RowingSounds sounds)) sounds = boat.AddComponent<Rowing.Boat.RowingSounds>();
        var fields = new SerializedObject(sounds);
        fields.FindProperty("river").objectReferenceValue = Clip("River");
        fields.FindProperty("forest").objectReferenceValue = Clip("Forest");
        fields.FindProperty("hullWash").objectReferenceValue = Clip("HullWash");
        fields.FindProperty("hullLap").objectReferenceValue = Clip("HullLap");
        fields.FindProperty("bump").objectReferenceValue = Clip("Bump");
        fields.FindProperty("goal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_PositiveSound01.ogg");
        foreach (var (field, prefix, count) in new[] { ("oars", "Oar", 6), ("pulls", "Pull", 4), ("drips", "Drip", 5), ("rowlocks", "Rowlock", 4) })
        {
            var list = fields.FindProperty(field);
            list.arraySize = count;
            for (int i = 0; i < count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Clip(prefix + (i + 1));
        }
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SeatCameras()
    {
        const string path = "Assets/Prefabs/Boat/RowboatPlaceholder.prefab";
        var boat = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (var (name, x, view) in new[] { ("Solo First Person", 0f, 62f), ("Left First Person", -.42f, 68f), ("Right First Person", .42f, 68f) })
            {
                var camera = boat.transform.Find(name).GetComponent<UnityEngine.Camera>();
                // Seated eye height, looking slightly down so the bow, hands and oars stay in view.
                camera.transform.localPosition = new Vector3(x, .74f, -1.04f);
                camera.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
                camera.fieldOfView = view;
                camera.nearClipPlane = .05f;
            }
            Sounds(boat);
            PrefabUtility.SaveAsPrefabAsset(boat, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(boat);
        }
    }
}
