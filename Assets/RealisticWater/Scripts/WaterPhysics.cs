using System;
using UnityEngine;

namespace RealisticWater
{
    /// <summary>One travelling Gerstner wave.</summary>
    [Serializable]
    public struct GerstnerWave
    {
        [Tooltip("Heading in degrees, clockwise from +Z")] public float direction;
        [Min(.1f), Tooltip("Metres from crest to crest")] public float wavelength;
        [Min(0f), Tooltip("Metres from rest to crest")] public float amplitude;
        [Range(0f, 1f), Tooltip("Q: 0 is a plain sine, 1 is the sharp crest of real water")] public float steepness;
        [Tooltip("1 travels exactly as fast as a real wave of this length")] public float speed;
    }

    /// <summary>
    /// Owns the waves. Sends them to the shader and evaluates the same maths (GerstnerWaves.hlsl) for anything that floats.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // OnDisable clears it
    [DefaultExecutionOrder(-50)]
    public sealed class WaterPhysics : MonoBehaviour
    {
        /// <summary>Number of waves, fixed by the array size in GerstnerWaves.hlsl.</summary>
        public const int Count = 8;
        private const int Refinements = 6;
        private static readonly int ShapeId = Shader.PropertyToID("_GerstnerShape"), MotionId = Shader.PropertyToID("_GerstnerMotion"),
            AreaId = Shader.PropertyToID("_GerstnerArea"), TimeId = Shader.PropertyToID("_GerstnerTime");

        [SerializeField] private GerstnerWave[] waves = new GerstnerWave[0];
        [SerializeField, Tooltip("Where waves exist, in world X and Z")] private Rect area = new Rect(-50f, -50f, 100f, 100f);
        [SerializeField, Min(.01f), Tooltip("Waves calm down over this many metres at the edge")] private float fade = 8f;

        private readonly Vector4[] shape = new Vector4[Count], motion = new Vector4[Count];
        private float total;

        /// <summary>The water in this scene, or null.</summary>
        public static WaterPhysics Active { get; private set; }

        /// <summary>The clock both sides use. Inside FixedUpdate it is the physics time.</summary>
        public static float WaveTime => Time.timeSinceLevelLoad;

        /// <summary>Replaces the waves and the area they cover.</summary>
        public void Configure(GerstnerWave[] newWaves, Rect newArea, float newFade)
        {
            waves = newWaves;
            area = newArea;
            fade = newFade;
            Prepare();
        }

        private void OnEnable()
        {
            Active = this;
            Prepare();
        }

        private void OnValidate() => Prepare();

        private void OnDisable()
        {
            if (Active != this) return;
            Active = null;
            Shader.SetGlobalVector(AreaId, Vector4.zero);
        }

        private void Update() => Shader.SetGlobalVector(TimeId, Clock());

        private Vector4 Clock() => new Vector4(WaveTime, fade, 1f / Mathf.Max(total, 1e-4f), 0f);

        private void Prepare()
        {
            total = 0f;
            for (int i = 0; i < Count; i++)
            {
                GerstnerWave wave = i < waves.Length ? waves[i] : default;
                float k = 2f * Mathf.PI / Mathf.Max(wave.wavelength, .1f), heading = wave.direction * Mathf.Deg2Rad;
                // Real water moves in circles, so it reaches sideways as far as it rises. The limit stops crests from looping over.
                float reach = Mathf.Min(wave.steepness * wave.amplitude, .9f / (k * Count));
                shape[i] = new Vector4(Mathf.Sin(heading), Mathf.Cos(heading), reach, wave.amplitude);
                motion[i] = new Vector4(k, Mathf.Sqrt(9.81f * k) * wave.speed, i * 2.399f, 0f);
                total += wave.amplitude;
            }
            if (Active != this) return;
            Shader.SetGlobalVectorArray(ShapeId, shape);
            Shader.SetGlobalVectorArray(MotionId, motion);
            Shader.SetGlobalVector(AreaId, new Vector4(area.center.x, area.center.y, area.width * .5f, area.height * .5f));
            Shader.SetGlobalVector(TimeId, Clock());
        }

        /// <summary>World height and normal of the water surface directly above or below a point.</summary>
        public void GetWaveHeightAndNormal(Vector3 worldPos, out float height, out Vector3 normal)
        {
            float time = WaveTime;
            // Waves also move water sideways. Walk back to the resting point that ends up at this x and z.
            float x = worldPos.x, z = worldPos.z;
            Vector3 offset = default;
            for (int i = 0; i < Refinements; i++)
            {
                offset = Evaluate(x, z, time, out _);
                x = worldPos.x - offset.x;
                z = worldPos.z - offset.z;
            }
            offset = Evaluate(x, z, time, out normal);
            height = transform.position.y + offset.y;
        }

        /// <summary>World height of the water surface at a point.</summary>
        public float GetWaveHeight(Vector3 worldPos)
        {
            GetWaveHeightAndNormal(worldPos, out float height, out _);
            return height;
        }

        /// <summary>How far the water that rests at (x, z) has moved, and its exact normal. Mirrors GerstnerAt in GerstnerWaves.hlsl.</summary>
        public Vector3 Evaluate(float x, float z, float time, out Vector3 normal)
        {
            Vector3 o = default, dx = default, dz = default;
            for (int i = 0; i < Count; i++)
            {
                Vector4 s = shape[i], m = motion[i];
                float angle = m.x * (s.x * x + s.y * z) - m.y * time + m.z, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
                o += new Vector3(s.z * s.x * cos, s.w * sin, s.z * s.y * cos);
                dx += new Vector3(-s.z * s.x * s.x * sin, s.w * s.x * cos, -s.z * s.x * s.y * sin) * m.x;
                dz += new Vector3(-s.z * s.x * s.y * sin, s.w * s.y * cos, -s.z * s.y * s.y * sin) * m.x;
            }
            Vector2 ex = Edge(x - area.center.x, area.width * .5f), ez = Edge(z - area.center.y, area.height * .5f);
            float edge = ex.x * ez.x;
            Vector3 tangent = Vector3.right + dx * edge + o * (ex.y * ez.x), binormal = Vector3.forward + dz * edge + o * (ex.x * ez.y);
            normal = Vector3.Cross(binormal, tangent).normalized;
            return o * edge;
        }

        private Vector2 Edge(float from, float size)
        {
            float x = Mathf.Clamp01((size - Mathf.Abs(from)) / fade);
            return new Vector2(x * x * (3f - 2f * x), x > 0f && x < 1f ? (from < 0f ? 6f : -6f) * x * (1f - x) / fade : 0f);
        }
    }
}
