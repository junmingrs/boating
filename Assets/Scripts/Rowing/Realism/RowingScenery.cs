using System.Collections.Generic;
using Effekseer;
using Rowing.Boat;
using Unity.Mathematics;
using RealisticWater;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rowing.Realism
{
    // Builds realistic visuals around the authored course when it loads. Colliders, triggers and
    // boat physics are never touched; disable this component to get the original look back.
    [DefaultExecutionOrder(-50)]
    public sealed class RowingScenery : MonoBehaviour
    {
        public enum Landscape { Lake, Forest, Gorge }

        [SerializeField] private Landscape landscape;
        [SerializeField] private int seed = 1;
        [Header("Light and air")]
        [SerializeField, Range(3f, 80f)] private float sunHeight = 16f;
        [SerializeField, Range(-180f, 180f)] private float sunHeading = 50f;
        [SerializeField, Min(0f)] private float groundFog = .02f;
        [SerializeField, Min(0f)] private float haze = .0016f;
        [SerializeField, Min(.1f)] private float fogDepth = 2.5f;
        [Header("Tree detail (share of the screen height a tree must fill)")]
        [SerializeField, Range(.05f, .9f)] private float nearDetail = .42f;
        [SerializeField, Range(.02f, .8f)] private float midDetail = .19f;
        [Header("Assets")]
        [SerializeField] private VolumeProfile grading;
        [SerializeField] private Material sky, water, ground, cliff, stone, bark;
        [SerializeField] private Material hull, wood, rope, metal, glove, cloth, buoy;
        [SerializeField] private Material reeds, petals, jacket, vest, skin, hat, trousers;
        [Header("Made in Blender and Effekseer (see Tools)")]
        [SerializeField] private Mesh[] models;
        [SerializeField, Tooltip("Trees, ferns, grass and rocks from Poly Haven")] private Material[] nature;
        [SerializeField] private EffekseerEffectAsset oarSplash, bowSpray;

        [SerializeField, Tooltip("Sky, light and water that belong together. Empty keeps the painted sky and flat water.")] private WaterLook look;

        private const float WaterLevel = -.06f;
        private const float WaveFade = 8f;
        // Scenery that the minimap camera leaves out, so tree crowns never hide the river.
        private const int MapHiddenLayer = 1;
        private readonly List<Vector2> left = new List<Vector2>(), right = new List<Vector2>();
        private readonly List<Matrix4x4> islands = new List<Matrix4x4>();
        private readonly List<Vector3> islandSizes = new List<Vector3>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> dressed = new List<Material>();
        private Transform root;
        private Rect course;
        private RowingRelief relief;
        private static RowingScenery active;

        // Ground height for the chase camera, which must not sink into a cliff.
        public static float GroundHeight(Vector3 position) =>
            active != null ? active.Height(position.x, position.z) : float.NegativeInfinity;

        private void Awake() => Build();

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes)
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            foreach (Material material in dressed)
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            if (active != this) return;
            active = null;
            Shader.SetGlobalVector("_RowFog", Vector4.zero);
        }

        public void Build()
        {
            if (root != null || !ReadCourse()) return;
            active = this;
            if (WaterLook.Preview != null) look = WaterLook.Preview;
            if (look != null) (sunHeight, groundFog, haze, fogDepth) = (look.sunHeight, look.groundFog, look.haze, look.fogDepth);
            root = new GameObject("Realistic Scenery").transform;
            if (look != null) DressGround();
            BuildLight();
            BuildLand();
            BuildPlants();
            DressCourse();
            var boat = FindAnyObjectByType<RowingBoatController>();
            if (boat != null) DressBoat(boat);
            foreach (var view in FindObjectsByType<UnityEngine.Camera>(FindObjectsInactive.Include))
            {
                bool map = view.orthographic;
                var data = view.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = !map;
                if (map)
                {
                    view.cullingMask &= ~(1 << MapHiddenLayer);
                    data.renderShadows = false;
                }
                else view.farClipPlane = 1200f;
            }
        }

        // ---------------------------------------------------------------- course shape

        private bool ReadCourse()
        {
            var river = GameObject.Find("River Water");
            if (river != null)
            {
                Vector3[] v = river.GetComponent<MeshFilter>().sharedMesh.vertices;
                for (int i = 0; i + 3 < v.Length; i += 4)
                {
                    left.Add(new Vector2(v[i].x, v[i].z));
                    right.Add(new Vector2(v[i + 3].x, v[i + 3].z));
                }
                left.Add(new Vector2(v[v.Length - 3].x, v[v.Length - 3].z));
                right.Add(new Vector2(v[v.Length - 2].x, v[v.Length - 2].z));
                river.GetComponent<Renderer>().enabled = false;
            }
            else
            {
                var pool = GameObject.Find("Water");
                if (pool == null) return false;
                ReadBanks("Left", left, 1f);
                ReadBanks("Right", right, -1f);
                pool.GetComponent<Renderer>().enabled = false;
            }
            course = new Rect(left[0], Vector2.zero);
            foreach (var side in new[] { left, right })
                foreach (Vector2 p in side)
                    course = Rect.MinMaxRect(Mathf.Min(course.xMin, p.x), Mathf.Min(course.yMin, p.y),
                        Mathf.Max(course.xMax, p.x), Mathf.Max(course.yMax, p.y));
            // The river carries on around a bend at both ends instead of stopping dead.
            Extend(true);
            Extend(false);
            foreach (var filter in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
            {
                if (filter.name != "Fork Island") continue;
                islands.Add(Matrix4x4.TRS(filter.transform.position, filter.transform.rotation, Vector3.one).inverse);
                islandSizes.Add(Vector3.Scale(filter.size, filter.transform.lossyScale));
            }
            return true;
        }

        // The training pool has box banks instead of a river mesh.
        private static void ReadBanks(string side, List<Vector2> edge, float inward)
        {
            Bounds bank = GameObject.Find(side + " Bank").GetComponent<Collider>().bounds;
            Bounds narrow = GameObject.Find(side + " Narrowing").GetComponent<Collider>().bounds;
            // Edges sit slightly behind the collider face, as they do on the river courses.
            float wide = bank.center.x + inward * (bank.extents.x - .6f), tight = narrow.center.x + inward * (narrow.extents.x - .6f);
            foreach (Vector2 p in new[] { new Vector2(wide, bank.min.z), new Vector2(wide, narrow.min.z), new Vector2(tight, narrow.min.z + .6f),
                new Vector2(tight, narrow.max.z - .6f), new Vector2(wide, narrow.max.z), new Vector2(wide, bank.max.z) }) edge.Add(p);
        }

        private void Extend(bool start)
        {
            int end = start ? 0 : left.Count - 1, before = start ? 1 : left.Count - 2;
            Vector2 a = (left[end] + right[end]) * .5f, across = (right[end] - left[end]) * .5f;
            Vector2 heading = (a - (left[before] + right[before]) * .5f).normalized;
            for (int i = 0; i < 9; i++)
            {
                float turn = (start ? 9f : -9f) * Mathf.Deg2Rad;
                heading = new Vector2(heading.x * Mathf.Cos(turn) - heading.y * Mathf.Sin(turn), heading.x * Mathf.Sin(turn) + heading.y * Mathf.Cos(turn));
                a += heading * 15f;
                Vector2 normal = new Vector2(heading.y, -heading.x) * (start ? -across.magnitude : across.magnitude);
                left.Insert(start ? 0 : left.Count, a - normal);
                right.Insert(start ? 0 : right.Count, a + normal);
            }
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a, ap = p - a;
            return (ap - ab * Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude)).sqrMagnitude;
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            return !((d1 < 0f || d2 < 0f || d3 < 0f) && (d1 > 0f || d2 > 0f || d3 > 0f));
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        // Metres from the river edge: positive on land, negative over water.
        private float Shore(float x, float z)
        {
            var p = new Vector2(x, z);
            float nearest = float.MaxValue;
            bool inside = false;
            for (int i = 0; i < left.Count - 1; i++)
            {
                nearest = Mathf.Min(nearest, SegmentDistance(p, left[i], left[i + 1]), SegmentDistance(p, right[i], right[i + 1]));
                inside |= InTriangle(p, left[i], left[i + 1], right[i + 1]) || InTriangle(p, left[i], right[i + 1], right[i]);
            }
            float distance = Mathf.Sqrt(nearest);
            return inside ? -distance : distance;
        }

        private static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        private float Height(float x, float z) => Height(x, z, Shore(x, z));

        private float Height(float x, float z, float shore)
        {
            // Bank colliders reach .6 m into the river, so land starts where the hull really stops.
            float d = shore + .6f + (Mathf.PerlinNoise(x * .31f + 50f, z * .31f + 50f) - .5f) * .55f;
            float bed = WaterLevel + Mathf.Max(d * .55f, -1.9f) - .12f * RowingNature.Fbm(x * .5f, z * .5f, 2);
            if (d < 0f)
            {
                float h = bed;
                for (int i = 0; i < islands.Count; i++)
                {
                    Vector3 local = islands[i].MultiplyPoint3x4(new Vector3(x, 0f, z)), half = islandSizes[i] * .5f;
                    var outside = new Vector2(Mathf.Max(Mathf.Abs(local.x) - half.x, 0f), Mathf.Max(Mathf.Abs(local.z) - half.z, 0f));
                    h = Mathf.Max(h, Mathf.Lerp(.62f + .3f * Mathf.PerlinNoise(x, z), -1.6f, Smooth(-.1f, 2.2f, outside.magnitude)));
                }
                return h;
            }
            float height = WaterLevel + .62f * Smooth(0f, 1.5f, d) + Mathf.Min(d, 12f) * .035f + (RowingNature.Fbm(x * .22f, z * .22f, 3) - .45f) * Mathf.Min(d, 3f) * .28f;
            float4 carved = relief.At(x, z);
            float hills = Mathf.Clamp(.46f + carved.x / 34f, .04f, 1.1f);
            if (landscape == Landscape.Gorge)
            {
                // Rock walls rise in broken ledges, never as a smooth fold.
                float start = 1.7f + 3.2f * Mathf.PerlinNoise(x * .07f + 9f, z * .07f + 9f);
                // Gullies cut back into the wall and ridges stand out as buttresses.
                float rise = Smooth(start, start + 6.5f, d + (RowingNature.Fbm(x * .33f, z * .33f, 3) - .45f) * 3.4f + carved.z * 1.5f);
                float top = 6f + 17f * hills;
                float ledge = rise * top / 2.1f, step = Mathf.Floor(ledge);
                height += Mathf.Lerp(rise * top, (step + Smooth(.45f, .95f, ledge - step)) * 2.1f, .62f);
                height += Smooth(start, start + 9f, d) * (RowingNature.Fbm(x * .2f, z * .2f, 4) - .45f) * 4.5f;
            }
            else
            {
                height += Smooth(5f, 75f, d) * hills * (landscape == Landscape.Lake ? 17f : 32f);
                height += Smooth(2f, 14f, d) * (RowingNature.Fbm(x * .09f, z * .09f, 3) - .42f) * 2.6f;
            }
            return height + Smooth(80f, 430f, d) * Mathf.Max(8f, 82f + carved.y * 1.25f);
        }

        // ---------------------------------------------------------------- world

        private void BuildLight()
        {
            Vector3 toSun = Quaternion.Euler(-sunHeight, sunHeading, 0f) * Vector3.forward;
            // Low light crosses more air, so it turns warmer and weaker.
            float high = Mathf.InverseLerp(5f, 45f, sunHeight);
            Color sunColor = Color.Lerp(new Color(1f, .60f, .30f), new Color(1f, .93f, .82f), Mathf.Sqrt(high)) * Mathf.Lerp(3.1f, 3.9f, high);
            Color zenith = Color.Lerp(new Color(.085f, .165f, .33f), new Color(.10f, .24f, .52f), high);
            Color horizon = Color.Lerp(new Color(.38f, .46f, .58f), new Color(.52f, .64f, .78f), high);
            Color glow = Color.Lerp(new Color(1.35f, .70f, .30f), new Color(.75f, .62f, .45f), high);
            if (look != null)
            {
                (sunColor, zenith, horizon, glow) = (Linear(look.sunColor), Linear(look.zenith), Linear(look.horizon), Linear(look.glow));
                Shader.SetGlobalTexture("_RowSkyMap", look.sky);
            }
            // Turns the photo until its sun stands where this course has its sun.
            Shader.SetGlobalVector("_RowSkyTurn", look == null ? Vector4.zero : new Vector4(look.skySun * Mathf.Deg2Rad - Mathf.Atan2(toSun.x, toSun.z), look.skyBrightness, 1f, 0f));
            Shader.SetGlobalVector("_RowSun", toSun);
            Shader.SetGlobalVector("_RowSunColor", (Vector4)sunColor);
            Shader.SetGlobalVector("_RowZenith", (Vector4)zenith);
            Shader.SetGlobalVector("_RowHorizon", (Vector4)horizon);
            Shader.SetGlobalVector("_RowGlow", (Vector4)glow);
            Shader.SetGlobalVector("_RowFog", new Vector4(groundFog, .4f, 1f / fogDepth, haze));
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (light.type != LightType.Directional) continue;
                light.transform.rotation = Quaternion.LookRotation(-toSun);
                light.color = sunColor / sunColor.maxColorComponent;
                light.intensity = 2.2f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 1f;
                RenderSettings.sun = light;
            }
            RenderSettings.skybox = sky;
            RenderSettings.fog = false;
            // Explicit ambient light works in scenes that were never baked.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zenith * .6f + horizon * .4f;
            RenderSettings.ambientEquatorColor = horizon * .7f;
            RenderSettings.ambientGroundColor = horizon * .25f;
            var volume = new GameObject("Colour Grading").AddComponent<Volume>();
            volume.transform.SetParent(root, false);
            volume.isGlobal = true;
            volume.sharedProfile = grading;
        }

        // Copies, so the shared material files never change.
        private void DressGround()
        {
            Material Dress(Material source)
            {
                if (!source.HasTexture("_ShoreMap")) return source;
                var copy = new Material(source) { name = source.name };
                foreach (var (field, texture) in new[] { ("_ShoreMap", look.bed), ("_ShoreBump", look.bedBump) })
                    if (texture != null) copy.SetTexture(field, texture);
                dressed.Add(copy);
                return copy;
            }
            (ground, cliff, stone) = (Dress(ground), Dress(cliff), Dress(stone));
            nature = System.Array.ConvertAll(nature, Dress);
        }

        private static Color Linear(Vector3 light) => new Color(light.x, light.y, light.z);

        private void BuildLand()
        {
            Rect near = Rect.MinMaxRect(course.xMin - 48f, course.yMin - 48f, course.xMax + 48f, course.yMax + 62f);
            relief = new RowingRelief(near.center, 625f, seed);
            Grid("Land", near, .8f, default, landscape == Landscape.Gorge ? cliff : ground);
            Vector2 middle = near.center;
            Grid("Distant Land", new Rect(middle.x - 620f, middle.y - 620f, 1240f, 1240f), 5f, near, landscape == Landscape.Gorge ? cliff : ground);
            if (look != null)
            {
                BuildWater(middle);
                return;
            }
            var surface = new RowingMeshBuilder();
            int a = surface.Add(new Vector3(middle.x - 700f, WaterLevel, middle.y - 700f), Vector3.up, Vector2.zero, Color.white);
            surface.Add(new Vector3(middle.x - 700f, WaterLevel, middle.y + 700f), Vector3.up, Vector2.up, Color.white);
            surface.Add(new Vector3(middle.x + 700f, WaterLevel, middle.y + 700f), Vector3.up, Vector2.one, Color.white);
            surface.Add(new Vector3(middle.x + 700f, WaterLevel, middle.y - 700f), Vector3.up, Vector2.right, Color.white);
            surface.Quad(a, a + 1, a + 2, a + 3);
            Place("Water Surface", surface.ToMesh("Water"), water, root).shadowCastingMode = ShadowCastingMode.Off;
        }

        // A fine mesh wherever the boat can go, so waves really move it, and plain flat water beyond.
        private void BuildWater(Vector2 middle)
        {
            const float cell = .45f, margin = 14f;
            Rect area = Rect.MinMaxRect(course.xMin - margin, course.yMin - margin, course.xMax + margin, course.yMax + margin);
            int columns = Mathf.CeilToInt(area.width / cell), rows = Mathf.CeilToInt(area.height / cell);
            area.size = new Vector2(columns, rows) * cell;
            var surface = new RowingMeshBuilder();
            int[] made = new int[(columns + 1) * (rows + 1)];
            int Point(int c, int r)
            {
                ref int index = ref made[r * (columns + 1) + c];
                if (index == 0) index = 1 + surface.Add(new Vector3(area.x + c * cell, 0f, area.y + r * cell), Vector3.up, Vector2.zero, Color.white);
                return index - 1;
            }
            const int block = 6; // skip whole blocks that lie well inside the banks
            for (int r = 0; r < rows; r += block)
                for (int c = 0; c < columns; c += block)
                {
                    if (Shore(area.x + (c + block * .5f) * cell, area.y + (r + block * .5f) * cell) > 1.2f + block * cell) continue;
                    for (int y = r; y < Mathf.Min(r + block, rows); y++)
                        for (int x = c; x < Mathf.Min(c + block, columns); x++)
                            surface.Quad(Point(x, y), Point(x, y + 1), Point(x + 1, y + 1), Point(x + 1, y));
                }
            void Flat(float x0, float z0, float x1, float z1)
            {
                int a = surface.Add(new Vector3(x0, 0f, z0), Vector3.up, Vector2.zero, Color.white);
                surface.Add(new Vector3(x0, 0f, z1), Vector3.up, Vector2.zero, Color.white);
                surface.Add(new Vector3(x1, 0f, z1), Vector3.up, Vector2.zero, Color.white);
                surface.Add(new Vector3(x1, 0f, z0), Vector3.up, Vector2.zero, Color.white);
                surface.Quad(a, a + 1, a + 2, a + 3);
            }
            float west = middle.x - 700f, east = middle.x + 700f, south = middle.y - 700f, north = middle.y + 700f;
            Flat(west, south, area.xMin, north);
            Flat(area.xMax, south, east, north);
            Flat(area.xMin, south, area.xMax, area.yMin);
            Flat(area.xMin, area.yMax, area.xMax, north);
            Mesh mesh = surface.ToMesh("Water");
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, 1f, 0f)); // waves rise above the resting mesh
            mesh.bounds = bounds;
            var water = Place("Water Surface", mesh, look.water, root);
            water.shadowCastingMode = ShadowCastingMode.Off;
            water.gameObject.layer = LayerMask.NameToLayer("Water");
            water.transform.position = Vector3.up * WaterLevel;
            water.gameObject.AddComponent<WaterPhysics>().Configure(look.waves, area, WaveFade);
            water.gameObject.AddComponent<PlanarReflection>().Configure(look.mirrorScale, look.mirrorRenderer, look.mirrorShadows);
        }

        private void Grid(string label, Rect area, float cell, Rect hole, Material material)
        {
            int columns = Mathf.CeilToInt(area.width / cell), rows = Mathf.CeilToInt(area.height / cell);
            var builder = new RowingMeshBuilder();
            var cut = new Rect(hole.x + cell, hole.y + cell, hole.width - cell * 2f, hole.height - cell * 2f);
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= columns; c++)
                {
                    float x = area.x + c * cell, z = area.y + r * cell;
                    var spot = new Vector2(x, z);
                    bool unseen = hole.width > 0f && cut.Contains(spot + Vector2.one * cell) && cut.Contains(spot - Vector2.one * cell);
                    float shore = unseen ? 0f : Shore(x, z), sink = hole.Contains(spot) ? 3f : 0f;
                    float4 carved = relief.At(x, z);
                    // Green carries the erosion, so gullies look damp and ridges bare.
                    float ridge = Mathf.Lerp(carved.z * Smooth(1f, 9f, shore), carved.w, Smooth(150f, 330f, shore));
                    // Blue is how deep inside a grove this spot lies: leaf litter and bare soil there, meadow outside.
                    builder.Add(new Vector3(x, unseen ? -5f : Height(x, z, shore) - sink, z), Vector3.up, Vector2.zero, new Color(1f, .5f + .5f * ridge, Grove(x, z) * Smooth(2f, 7f, shore)));
                }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    float x = area.x + c * cell, z = area.y + r * cell;
                    if (hole.width > 0f && cut.Contains(new Vector2(x, z)) && cut.Contains(new Vector2(x + cell, z + cell))) continue;
                    int i = r * (columns + 1) + c;
                    builder.Quad(i, i + columns + 1, i + columns + 2, i + 1);
                }
            Place(label, builder.ToMesh(label, true), material, root);
        }

        // Trees stand in groups with clearings between them.
        private float Grove(float x, float z) => Mathf.Clamp01((Mathf.PerlinNoise(x * .035f + seed * 7f, z * .035f) - .30f) * 3.2f);

        private void BuildPlants()
        {
            var random = new System.Random(seed);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var trees = new Dictionary<string, Tree>();
            foreach (string kind in new[] { "Fir 0", "Fir 1", "Fir 2", "Pine 0", "Pine 1", "Young 0", "Young 1", "Young 2", "Leafy 0", "Gnarled 0" })
                trees[kind] = new Tree
                {
                    near = Join(kind + " Near"), mid = Join(kind + " Mid"),
                    far = Model(kind + " Far"), forest = RowingMeshBuilder.From(Model(kind + " Far"))
                };
            Material far = Nature("Far_Leaf"), grass = Nature("Grass_Leaf"), fern = Nature("Fern_Leaf"), shrub = Nature("Shrub_Leaf"), nettle = Nature("Nettle_Leaf"), dandelion = Nature("Dandelion_Leaf");
            RowingMeshBuilder[] Three(string kind) => new[] { RowingMeshBuilder.From(Model(kind + " 0")), RowingMeshBuilder.From(Model(kind + " 1")), RowingMeshBuilder.From(Model(kind + " 2")) };
            RowingMeshBuilder[] shrubs = Three("Shrub"), ferns = Three("Fern"), nettles = Three("Nettle"), dandelions = Three("Dandelion");
            var tufts = new List<RowingMeshBuilder>();
            for (int i = 0; i < 6; i++) tufts.Add(RowingNature.GrassTuft(random));
            var rocks = new List<(RowingMeshBuilder shape, Material look)>();
            foreach (var (set, count) in new[] { ("RockA", 6), ("RockB", 7), ("Boulder", 1) })
                for (int i = 0; i < count; i++) rocks.Add((RowingMeshBuilder.From(Model(set + " " + i + " Small")), Nature(set)));
            var reedClumps = new List<RowingMeshBuilder>();
            for (int i = 0; i < 3; i++) reedClumps.Add(RowingMeshBuilder.From(Model("Reeds " + i)));

            var batches = new Dictionary<(int, int, Material), RowingMeshBuilder>();
            RowingMeshBuilder Batch(float x, float z, Material material)
            {
                // Tiles this size let the camera skip most of the forest behind it.
                var key = (Mathf.FloorToInt(x / 45f), Mathf.FloorToInt(z / 45f), material);
                if (!batches.TryGetValue(key, out var batch)) batches[key] = batch = new RowingMeshBuilder();
                return batch;
            }

            const float reach = 130f, spacing = 4.6f;
            float wild = landscape == Landscape.Lake ? .60f : landscape == Landscape.Forest ? .95f : .66f;
            for (float x = course.xMin - reach; x < course.xMax + reach; x += spacing)
                for (float z = course.yMin - reach; z < course.yMax + reach; z += spacing)
                {
                    float px = x + Next(-2f, 2f), pz = z + Next(-2f, 2f), pick = Next(0f, 1f), size = Next(.72f, 1.35f), yaw = Next(0f, 360f), tone = Next(.25f, .75f), kind = Next(0f, 1f);
                    float shore = Shore(px, pz);
                    if (shore < (landscape == Landscape.Gorge ? 6f : 3.4f)) continue;
                    if (pick > Grove(px, pz) * wild * Mathf.Lerp(.62f, 1f, Smooth(4f, 20f, shore))) continue;
                    float y = Height(px, pz, shore), slope = Mathf.Abs(Height(px + 1.2f, pz) - y) + Mathf.Abs(Height(px, pz + 1.2f) - y);
                    if (slope > (landscape == Landscape.Gorge ? 1.05f : 1.5f)) continue;
                    bool conifer = kind < (landscape == Landscape.Lake ? .48f : .84f);
                    // Pines keep to their own stands. Young firs fill the gaps and the forest edge.
                    bool piney = Mathf.PerlinNoise(px * .021f + 90f, pz * .021f + seed) > .55f;
                    int roll = random.Next(0, 12);
                    string kind_ = !conifer ? roll < 7 ? "Leafy 0" : "Gnarled 0" : roll < 5 ? "Young " + roll % 3 : piney ? "Pine " + roll % 2 : "Fir " + roll % 3;
                    var pose = Matrix4x4.TRS(new Vector3(px, y - .12f, pz), Quaternion.Euler(Next(-2.5f, 2.5f), yaw, Next(-2.5f, 2.5f)), new Vector3(size, size * Next(.9f, 1.18f), size));
                    if (shore < 42f) Plant(trees[kind_], far, pose);
                    else Batch(px, pz, far).Append(trees[kind_].forest, pose, tone);
                }

            const float step = .62f;
            for (float x = course.xMin - 16f; x < course.xMax + 16f; x += step)
                for (float z = course.yMin - 16f; z < course.yMax + 16f; z += step)
                {
                    float px = x + Next(-.3f, .3f), pz = z + Next(-.3f, .3f), pick = Next(0f, 1f), size = Next(.7f, 1.3f), yaw = Next(0f, 360f), tone = Next(.15f, .85f);
                    float shore = Shore(px, pz);
                    if (shore < -.9f || shore > 15f) continue;
                    float patch = Mathf.PerlinNoise(px * .16f + 20f, pz * .16f + 20f);
                    bool reedy = shore < .5f && Mathf.PerlinNoise(px * .06f + 70f, pz * .06f) > .53f;
                    bool boulder = shore > -.45f && shore < 1.9f && pick < (landscape == Landscape.Gorge ? .15f : .055f);
                    bool grassy = shore > .15f && pick < Mathf.Clamp01(patch * 2.6f - .45f) * Mathf.Lerp(1f, .45f, shore / 15f);
                    if (!reedy && !boulder && !grassy) continue;
                    float y = Height(px, pz, shore), slope = Mathf.Abs(Height(px + .5f, pz) - y) + Mathf.Abs(Height(px, pz + .5f) - y);
                    var place = new Vector3(px, y, pz);
                    var turn = Quaternion.Euler(0f, yaw, 0f);
                    if (boulder)
                    {
                        float scale = Mathf.Lerp(.22f, landscape == Landscape.Gorge ? 1.5f : .95f, Mathf.Pow(Next(0f, 1f), 2.2f));
                        // Anything near open water stays small: it has no collider of its own.
                        if (shore < .5f) scale = Mathf.Min(scale, .5f);
                        var rock = rocks[random.Next(rocks.Count)];
                        Batch(px, pz, rock.look).Append(rock.shape, Matrix4x4.TRS(place + Vector3.up * scale * .10f, Quaternion.Euler(Next(-20f, 20f), yaw, Next(-20f, 20f)), new Vector3(scale, scale * Next(.8f, 1.1f), scale) * 1.24f));
                    }
                    else if (reedy && pick < .62f)
                        Batch(px, pz, reeds).Append(reedClumps[random.Next(reedClumps.Count)], Matrix4x4.TRS(place, turn, new Vector3(1.1f, (.95f + .5f * size) - Mathf.Min(y, 0f) * .8f, 1.1f)));
                    else if (grassy && slope < .55f)
                    {
                        if (pick < .012f && shore > 1.4f)
                            Batch(px, pz, shrub).Append(shrubs[random.Next(3)], Matrix4x4.TRS(place - Vector3.up * .16f * size, turn, new Vector3(1.3f, .95f, 1.3f) * size), tone); // sunk, so no bare stems show
                        else if (pick < .034f && shore > 1.2f)
                            Batch(px, pz, fern).Append(ferns[random.Next(3)], Matrix4x4.TRS(place, turn, Vector3.one * size), tone);
                        else if (pick < .052f && shore > .8f)
                            Batch(px, pz, nettle).Append(nettles[random.Next(3)], Matrix4x4.TRS(place, turn, Vector3.one * size), tone);
                        else if (pick < .085f && Grove(px, pz) < .5f)
                            Batch(px, pz, dandelion).Append(dandelions[random.Next(3)], Matrix4x4.TRS(place, turn, Vector3.one * size), tone);
                        else
                        {
                            // Stands square to the slope, so grass and ground catch the same light and the base never floats.
                            var ground = new Vector3(y - Height(px + .5f, pz), .5f, y - Height(px, pz + .5f));
                            Batch(px, pz, grass).Append(tufts[random.Next(tufts.Count)], Matrix4x4.TRS(place - Vector3.up * .05f, Quaternion.FromToRotation(Vector3.up, ground) * turn, new Vector3(1.05f, Mathf.Lerp(.30f, .98f, patch) * size, 1.05f)), tone);
                        }
                    }
                }
            if (landscape == Landscape.Lake) BuildLilies(random);
            BuildSnags(random);
            foreach (var batch in batches)
            {
                var piece = Place("Scenery " + batch.Key.Item3.name, batch.Value.ToMesh("Scenery"), batch.Key.Item3, root);
                piece.gameObject.layer = MapHiddenLayer;
                // Thin grass shadows cost far more than they show.
                if (batch.Key.Item3 == grass || batch.Key.Item3 == reeds) piece.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private struct Tree
        {
            public (Mesh mesh, Material[] looks) near, mid;
            public Mesh far;
            public RowingMeshBuilder forest;
        }

        private Material Nature(string label) => System.Array.Find(nature, material => material.name == label);

        // Leaves and bark of one tree as a single object.
        private (Mesh, Material[]) Join(string label)
        {
            var parts = new List<CombineInstance>();
            var looks = new List<Material>();
            foreach (string part in new[] { "Leaf", "Bark", "Trunk" })
            {
                Mesh mesh = Model(label + " " + part);
                if (mesh == null) continue;
                parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
                looks.Add(Nature(label.Substring(0, label.IndexOf(' ')) + "_" + part));
            }
            var joined = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            joined.CombineMeshes(parts.ToArray(), false);
            return (Keep(joined), looks.ToArray());
        }

        // Every twig up close, fewer and larger ones further off, then a picture of the same tree.
        private void Plant(Tree tree, Material far, Matrix4x4 pose)
        {
            var item = new GameObject("Tree") { layer = MapHiddenLayer };
            item.transform.SetParent(root, false);
            item.transform.SetPositionAndRotation(pose.GetPosition(), pose.rotation);
            item.transform.localScale = pose.lossyScale;
            MeshRenderer Part(string label, Mesh mesh, ShadowCastingMode shadows, params Material[] looks)
            {
                var part = Place(label, mesh, looks[0], item.transform);
                part.gameObject.layer = MapHiddenLayer;
                part.sharedMaterials = looks;
                part.shadowCastingMode = shadows;
                return part;
            }
            // Up close the lighter version casts the shadow: nobody can tell, and it is far cheaper.
            var near = Part("Near", tree.near.mesh, ShadowCastingMode.Off, tree.near.looks);
            var shade = Part("Shade", tree.mid.mesh, ShadowCastingMode.ShadowsOnly, tree.mid.looks);
            var mid = Part("Mid", tree.mid.mesh, ShadowCastingMode.On, tree.mid.looks);
            var picture = Part("Far", tree.far, ShadowCastingMode.On, far);
            float detail = QualitySettings.lodBias;
            var group = item.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(Mathf.Min(.9f, nearDetail * detail), new Renderer[] { near, shade }),
                new LOD(Mathf.Min(.8f, midDetail * detail), new Renderer[] { mid }),
                new LOD(0f, new Renderer[] { picture })
            });
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true; // blends the change over half a second
            group.RecalculateBounds();
        }

        // Lily pads drift in the shallows. The shader hides any that the hull covers.
        private void BuildLilies(System.Random random)
        {
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            RowingMeshBuilder pads = new RowingMeshBuilder(), flowers = new RowingMeshBuilder();
            RowingMeshBuilder[] pad = new RowingMeshBuilder[2], flower = new RowingMeshBuilder[2];
            for (int i = 0; i < 2; i++)
            {
                pad[i] = RowingMeshBuilder.From(Model("Lily Pads " + i));
                flower[i] = RowingMeshBuilder.From(Model("Lily Flowers " + i));
            }
            for (float x = course.xMin; x < course.xMax; x += 1.5f)
                for (float z = course.yMin; z < course.yMax; z += 1.5f)
                {
                    float px = x + Next(-.6f, .6f), pz = z + Next(-.6f, .6f), yaw = Next(0f, 360f), size = Next(.8f, 1.25f), shore = Shore(px, pz);
                    if (shore > -1.3f || shore < -3.2f || Mathf.PerlinNoise(px * .07f + 31f, pz * .07f + 12f) < .56f) continue;
                    var pose = Matrix4x4.TRS(new Vector3(px, WaterLevel + .012f, pz), Quaternion.Euler(0f, yaw, 0f), Vector3.one * size);
                    int kind = random.Next(2);
                    pads.Append(pad[kind], pose);
                    flowers.Append(flower[kind], pose);
                }
            foreach (var (label, builder, material) in new[] { ("Lily Pads", pads, reeds), ("Lily Flowers", flowers, petals) })
                if (!builder.Empty) Place(label, builder.ToMesh(label), material, root).gameObject.layer = MapHiddenLayer;
        }

        // Fallen trees on the banks, well clear of where the hull can reach.
        private void BuildSnags(System.Random random)
        {
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            const float TrunkLean = -5.2f; // the scan rests on a side branch; this lays it down
            Mesh trunk = Model("DeadTrunk 0"), stump = Model("Stump 0");
            Material trunkWood = Nature("DeadTrunk"), stumpWood = Nature("Stump");
            for (int i = 3; i < left.Count - 3; i++)
            {
                var side = random.Next(2) == 0 ? left : right;
                Vector2 along = side[i + 1] - side[i], middle = (left[i] + right[i]) * .5f, p = Vector2.Lerp(side[i], side[i + 1], Next(0f, 1f));
                p += (side[i] - middle).normalized * Next(2.6f, 3.6f);
                bool place = Next(0f, 1f) < .45f;
                float yaw = Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg + Next(-22f, 22f), size = Next(.8f, 1.15f), shore = Shore(p.x, p.y);
                if (!place || shore < 2.2f || shore > 5f) continue;
                Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.5f;
                float y = Height(p.x, p.y), slope = Mathf.Atan2(Height(p.x + ahead.x, p.y + ahead.z) - Height(p.x - ahead.x, p.y - ahead.z), 3f) * Mathf.Rad2Deg;
                Vector3 across = new Vector3(ahead.z, 0f, -ahead.x);
                float tilt = Mathf.Abs(Height(p.x + across.x, p.y + across.z) - Height(p.x - across.x, p.y - across.z));
                if (Mathf.Abs(slope) > 14f || tilt > .8f) continue; // only where a trunk could lie, never on a cliff
                PlaceAt("Fallen Tree", trunk, trunkWood, Matrix4x4.TRS(new Vector3(p.x, y - .46f * size, p.y), Quaternion.Euler(TrunkLean - slope, yaw, 0f), Vector3.one * size));
            }
            for (int i = 3; i < left.Count - 3; i++)
            {
                var side = random.Next(2) == 0 ? left : right;
                Vector2 middle = (left[i] + right[i]) * .5f, p = side[i] + (side[i] - middle).normalized * Next(3.4f, 10f);
                float y = Height(p.x, p.y), size = Next(.7f, 1.1f), yaw = Next(0f, 360f);
                float tilt = Mathf.Max(Mathf.Abs(Height(p.x + .6f, p.y) - y), Mathf.Abs(Height(p.x, p.y + .6f) - y));
                if (Next(0f, 1f) > .4f || tilt > .22f || Shore(p.x, p.y) < 2.6f) continue;
                PlaceAt("Tree Stump", stump, stumpWood, Matrix4x4.TRS(new Vector3(p.x, y - .03f, p.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * size));
            }
        }

        private void DressCourse()
        {
            var random = new System.Random(seed + 40);
            Mesh logMesh = Model("Log"), buoyMesh = Model("Buoy");
            foreach (var source in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (source.transform.IsChildOf(root)) continue;
                string label = source.name;
                Transform parent = source.transform.parent;
                bool inTree = parent != null && parent.name.StartsWith("Tree ", System.StringComparison.Ordinal);
                if (source.transform.root.name == "Shoreline Detail")
                {
                    // Hand-made land and water that this look replaces. Only the finish flag stays; colliders keep working.
                    if (parent.name != "Finish Checkered Flag") source.enabled = false;
                }
                else if (label.Contains("Bank") || label.Contains("Narrowing") || label == "Grassland" || label == "Fork Island" ||
                    label == "Start Barrier" || label.StartsWith("Cliff ", System.StringComparison.Ordinal) || inTree)
                    source.enabled = false;
                else if (label.StartsWith("Rock ", System.StringComparison.Ordinal))
                {
                    // Sunk into the riverbed, with the top matching the collider the hull hits.
                    Vector3 size = source.transform.lossyScale;
                    var pose = Matrix4x4.TRS(source.transform.position + Vector3.down * size.y * .55f, Quaternion.Euler(0f, source.transform.eulerAngles.y, 0f), new Vector3(size.x * 1.26f, size.y * 2.5f, size.z * 1.26f));
                    int pick = random.Next(4);
                    // Turned and widened to follow the plain rock, whose shape was made to match the collider.
                    var (shape, plain, turn, wide) = new[] { ("RockB 3", 0, -210f, 1.25f), ("RockB 5", 1, -60f, 1.25f), ("RockB 4", 2, -330f, 1.15f), ("RockB 5", 2, -15f, 1.2f) }[pick];
                    Bounds box = Model("Rock " + plain).bounds, own = Model(shape + " Big").bounds;
                    var fit = new Vector3(wide * box.size.x / own.size.x, box.size.y / own.size.y, wide * box.size.z / own.size.z);
                    PlaceAt("River Rock", Model(shape + " Big"), stone, pose * Matrix4x4.TRS(box.center, Quaternion.Euler(0f, turn, 0f), fit) * Matrix4x4.Translate(-own.center), 0);
                    source.enabled = false;
                }
                else if (label.Contains("Buoy"))
                {
                    float half = source.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y;
                    source.GetComponent<MeshFilter>().sharedMesh = buoyMesh;
                    source.sharedMaterial = buoy;
                    if (half < .9f) Reshape(source, buoyMesh, new Vector3(1f, half, 1f), Quaternion.identity);
                }
                else if (label.StartsWith("Moving Log", System.StringComparison.Ordinal))
                {
                    source.GetComponent<MeshFilter>().sharedMesh = logMesh;
                    source.sharedMaterial = bark;
                }
                else if (label == "Start Boom") Reshape(source, logMesh, new Vector3(1.7f, .5f, 2f), Quaternion.Euler(0f, 0f, 90f), bark);
                else if (label == "Bridge Pillar") source.sharedMaterial = stone;
                else if (label == "Bridge Deck") DressBridge(source);
            }
        }

        // Swaps the look of a box whose own transform also shapes its collider.
        private void Reshape(MeshRenderer source, Mesh mesh, Vector3 scale, Quaternion turn, Material material = null)
        {
            Vector3 size = source.transform.lossyScale;
            var pose = turn == Quaternion.identity ? Vector3.Scale(size, scale) : new Vector3(size.y * scale.x, size.x * scale.y, size.z * scale.z);
            PlaceAt(source.name, mesh, material != null ? material : source.sharedMaterial, Matrix4x4.TRS(source.transform.position, source.transform.rotation * turn, pose), 0);
            source.enabled = false;
        }

        private void DressBridge(MeshRenderer deck)
        {
            Vector3 size = deck.transform.lossyScale;
            var bridge = new RowingMeshBuilder();
            for (int side = -1; side <= 1; side += 2)
            {
                bridge.Board(new Vector3(0f, -.08f, side * .62f), new Vector3(size.x, .34f, .22f), Quaternion.identity, Color.white, .02f);
                bridge.Board(new Vector3(0f, 1.12f, side * .84f), new Vector3(size.x, .08f, .12f), Quaternion.identity, Color.white, .012f);
                bridge.Board(new Vector3(0f, .68f, side * .84f), new Vector3(size.x, .07f, .05f), Quaternion.identity, Color.white, .01f);
                for (float x = -size.x * .5f + .4f; x < size.x * .5f; x += 1.9f)
                    bridge.Board(new Vector3(x, .60f, side * .84f), new Vector3(.11f, 1.1f, .11f), Quaternion.identity, Color.white, .012f);
            }
            int plank = 0;
            for (float x = -size.x * .5f; x < size.x * .5f; x += .235f, plank++)
                bridge.Board(new Vector3(x, .13f + (plank * 37 % 5) * .003f, 0f), new Vector3(.22f, .06f, 1.86f), Quaternion.Euler(0f, (plank * 53 % 7 - 3) * .25f, 0f), Color.white, .008f);
            PlaceAt("Bridge", Keep(bridge.ToMesh("Bridge")), wood, Matrix4x4.TRS(deck.transform.position, deck.transform.rotation, Vector3.one), 0);
            deck.enabled = false;
        }

        private void DressBoat(RowingBoatController boat)
        {
            Transform body = boat.transform.Find("Hull Visuals");
            if (body == null) return;
            foreach (var old in boat.GetComponentsInChildren<MeshRenderer>()) old.enabled = false;
            // Ribbon wakes are replaced by waves and foam in the water itself.
            foreach (var trail in boat.GetComponentsInChildren<TrailRenderer>()) trail.enabled = false;
            if (boat.TryGetComponent(out RowingOarSplash oldSplash)) oldSplash.enabled = false;
            Place("Planking", RowingBoatModel.Planking(), hull, body);
            Place("Fittings", RowingBoatModel.Fittings(), wood, body);
            Place("Rope", RowingBoatModel.Rope(), rope, body);
            Place("Rowlocks", RowingBoatModel.Rowlocks(), metal, body);
            var rower = boat.gameObject.AddComponent<RowingRowerVisual>();
            rower.Setup(this, wood, glove, jacket);
            foreach (var (seat, side) in new[] { (0f, 0), (-RowingRowerVisual.SharedSeat, -1), (RowingRowerVisual.SharedSeat, 1) })
                SeatRower(rower, body, seat, side);
            boat.gameObject.AddComponent<RowingWaterEffects>().Setup(oarSplash, bowSpray);
        }

        // side: 0 rows alone with both oars, otherwise the side whose oar this rower holds.
        private void SeatRower(RowingRowerVisual rower, Transform body, float seat, int side)
        {
            var hips = new GameObject("Rower").transform;
            hips.SetParent(body, false);
            hips.localPosition = new Vector3(seat, -.02f, -1.10f);
            var back = new GameObject("Upper Body").transform;
            back.SetParent(hips, false);
            foreach (var (part, material) in new[] { ("Jacket", jacket), ("Vest", vest), ("Head", skin), ("Hat", hat) })
                Place(part, Model(part), material, back);
            foreach (var (part, material) in new[] { ("Trousers", trousers), ("Boots", glove) })
                Place(part, Model(part), material, hips);
            if (side != 0)
                foreach (var (part, material) in new[] { ("Rest Arm", jacket), ("Rest Hand", glove) })
                    Place(part, Model(part), material, hips).transform.localScale = new Vector3(-side, 1f, 1f);
            rower.Seat(hips, back, side);
        }

        public Mesh Model(string label) => System.Array.Find(models, mesh => mesh.name == label);

        private Mesh Keep(Mesh mesh)
        {
            // Imported models belong to the project and must survive the scene.
            if (System.Array.IndexOf(models, mesh) < 0) meshes.Add(mesh);
            return mesh;
        }

        public MeshRenderer Place(string label, Mesh mesh, Material material, Transform parent)
        {
            var item = new GameObject(label);
            item.transform.SetParent(parent, false);
            item.AddComponent<MeshFilter>().sharedMesh = Keep(mesh);
            var view = item.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            return view;
        }

        private void PlaceAt(string label, Mesh mesh, Material material, Matrix4x4 pose, int layer = MapHiddenLayer)
        {
            var item = new GameObject(label) { layer = layer };
            item.transform.SetParent(root, false);
            item.transform.SetPositionAndRotation(pose.GetPosition(), pose.rotation);
            item.transform.localScale = pose.lossyScale;
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
