using UnityEngine;

namespace RealisticWater
{
    /// <summary>One complete mood: sky, sunlight, mist and water that belong together.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [CreateAssetMenu(menuName = "Rowing/Water Look")]
    public sealed class WaterLook : ScriptableObject
    {
        [Header("Photographed sky")]
        public Texture2D sky;
        [Tooltip("Where the sun stands in the photo, in degrees from its middle")] public float skySun;
        public float skyBrightness = 1f;
        [Header("Light (linear, as bright as the sky photo)")]
        public float sunHeight = 30f;
        public Vector3 sunColor, zenith, horizon, glow;
        [Header("Mist")]
        public float groundFog = .012f;
        public float haze = .0014f;
        public float fogDepth = 2f;
        [Header("Ground (empty keeps the course's own)")]
        public Texture2D bed;
        public Texture2D bedBump;
        [Header("Water")]
        public Material water;
        [Tooltip("Heading of each wave is measured from the river's direction")] public GerstnerWave[] waves;
        [Header("Mirror")]
        [Range(.1f, 1f)] public float mirrorScale = .5f;
        public bool mirrorShadows;
        [Tooltip("Index in the pipeline asset's renderer list")] public int mirrorRenderer = 1;

        /// <summary>Tries another look without changing any scene. Null uses the one saved in the scene.</summary>
        public static WaterLook Preview { get; set; }
    }
}
