using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RealisticWater
{
    /// <summary>
    /// Renders what the water mirrors. Each viewing camera gets its own picture, so split screen works.
    /// The surface must be on a layer of its own (Water), which is never drawn into the mirror.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class PlanarReflection : MonoBehaviour
    {
        private const int MaxViews = 4;
        private static readonly int TextureId = Shader.PropertyToID("_PlanarReflection"), MatrixId = Shader.PropertyToID("_PlanarMatrix"),
            ParamsId = Shader.PropertyToID("_PlanarParams"), PassId = Shader.PropertyToID("_PlanarPass");

        [SerializeField, Range(.1f, 1f)] private float resolutionScale = .5f;
        [SerializeField] private LayerMask reflectLayers = ~0;
        [SerializeField, Tooltip("Index in the pipeline asset's renderer list")] private int rendererIndex;
        [SerializeField] private bool shadows;
        [SerializeField, Min(0f), Tooltip("Keeps a little more below the surface, so waves never show a gap at the edge")] private float clipOffset = .06f;
        [SerializeField, Min(1f)] private float farClip = 700f;

        private sealed class View
        {
            public Camera Source;
            public RenderTexture Picture;
            public Matrix4x4 Matrix;
            public int Frame;
        }

        private readonly View[] views = new View[MaxViews];
        private readonly Camera[] cameras = new Camera[16];
        private readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
        private Camera mirror;
        private UniversalAdditionalCameraData mirrorData;
        private bool rendering;

        /// <summary>Sets quality before first use.</summary>
        public void Configure(float scale, int renderer, bool withShadows)
        {
            resolutionScale = scale;
            rendererIndex = renderer;
            shadows = withShadows;
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Bind;

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Bind;
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            Shader.SetGlobalTexture(TextureId, null);
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null) Release(views[i]);
                views[i] = null;
            }
            if (mirror != null) DestroyNow(mirror.gameObject);
            mirror = null;
        }

        private void LateUpdate()
        {
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
            {
                RenderFor(cameras[i]);
                cameras[i] = null;
            }
        }

        /// <summary>Draws the mirror picture for one camera now. LateUpdate does this for every enabled camera.</summary>
        public void RenderFor(Camera source)
        {
            // Maps look straight down, where water mirrors nothing worth drawing.
            if (rendering || source == null || source == mirror || source.orthographic || source.cameraType != CameraType.Game) return;
            float surface = transform.position.y;
            Vector3 eye = source.transform.position;
            if (eye.y <= surface + clipOffset + .02f) return;
            View view = Find(source);
            if (view == null) return;
            if (mirror == null) CreateMirror();

            // A camera cannot be left-handed, so it stands in the mirrored place and sees the picture flipped left to right.
            // The matrix below carries that flip, which spares every shader from reversed triangles.
            Vector3 ahead = source.transform.forward, up = source.transform.up;
            ahead.y = -ahead.y;
            up.y = -up.y;
            eye.y = 2f * surface - eye.y;
            mirror.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(ahead, up));
            mirror.fieldOfView = source.fieldOfView;
            mirror.aspect = source.aspect;
            mirror.nearClipPlane = source.nearClipPlane;
            mirror.farClipPlane = Mathf.Min(farClip, source.farClipPlane);
            mirror.cullingMask = reflectLayers & source.cullingMask & ~(1 << gameObject.layer);
            mirror.ResetProjectionMatrix();
            view.Matrix = mirror.projectionMatrix * mirror.worldToCameraMatrix;

            // Tilt the near plane onto the water, so nothing below the surface gets into the picture.
            Matrix4x4 toEye = mirror.worldToCameraMatrix;
            Vector3 normal = toEye.MultiplyVector(Vector3.up).normalized, point = toEye.MultiplyPoint(new Vector3(0f, surface - clipOffset, 0f));
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));

            // Ripples blur the picture, so trees one step simpler look the same in it.
            float bias = QualitySettings.lodBias;
            int finest = QualitySettings.maximumLODLevel;
            rendering = true;
            try
            {
                Shader.SetGlobalVector(PassId, new Vector4(1f, surface, shadows ? 1f : 0f, 0f));
                QualitySettings.SetLODSettings(bias * .5f, Mathf.Max(finest, 1), false);
                request.destination = view.Picture;
                RenderPipeline.SubmitRenderRequest(mirror, request);
            }
            finally
            {
                QualitySettings.SetLODSettings(bias, finest, false);
                Shader.SetGlobalVector(PassId, Vector4.zero);
                rendering = false;
            }
            view.Picture.GenerateMips();
            view.Frame = Time.frameCount;
        }

        private void Bind(ScriptableRenderContext context, Camera source)
        {
            if (source == mirror) return;
            for (int i = 0; i < views.Length; i++)
                if (views[i] != null && views[i].Source == source && views[i].Frame == Time.frameCount && !source.orthographic)
                {
                    Shader.SetGlobalTexture(TextureId, views[i].Picture);
                    Shader.SetGlobalMatrix(MatrixId, views[i].Matrix);
                    Shader.SetGlobalVector(ParamsId, new Vector4(1f, views[i].Picture.height, 0f, 0f));
                    return;
                }
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
        }

        private View Find(Camera source)
        {
            int free = -1;
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null && views[i].Source == null)
                {
                    Release(views[i]);
                    views[i] = null;
                }
                if (views[i] == null) free = free < 0 ? i : free;
                else if (views[i].Source == source) free = i;
                if (views[i] != null && views[i].Source == source) break;
            }
            if (free < 0) return null;
            View view = views[free] ??= new View { Source = source };
            int width = Mathf.Max(16, Mathf.RoundToInt(source.pixelWidth * resolutionScale)), height = Mathf.Max(16, Mathf.RoundToInt(source.pixelHeight * resolutionScale));
            if (view.Picture != null && view.Picture.width == width && view.Picture.height == height) return view;
            Release(view);
            view.Picture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Water Mirror", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            view.Picture.Create();
            return view;
        }

        private void CreateMirror()
        {
            var holder = new GameObject("Water Mirror Camera") { hideFlags = HideFlags.HideAndDontSave };
            mirror = holder.AddComponent<Camera>();
            mirror.enabled = false;
            mirror.allowMSAA = false;
            mirror.allowHDR = true;
            mirrorData = holder.AddComponent<UniversalAdditionalCameraData>();
            mirrorData.renderPostProcessing = false;
            mirrorData.requiresColorOption = CameraOverrideOption.Off;
            mirrorData.requiresDepthOption = CameraOverrideOption.Off;
            mirrorData.renderShadows = shadows;
            mirrorData.SetRenderer(rendererIndex);
        }

        private static void Release(View view)
        {
            if (view.Picture == null) return;
            view.Picture.Release();
            DestroyNow(view.Picture);
            view.Picture = null;
        }

        private static void DestroyNow(Object item)
        {
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }
    }
}
