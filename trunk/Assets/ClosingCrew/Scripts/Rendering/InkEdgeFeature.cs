using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ClosingCrew
{
    /// <summary>
    /// Screen-space ink contour on every opaque shape (Juice pass 2, finding A1): shelves, walls, poles, cars and props
    /// get an unbroken #15110C outline instead of the per-voxel tile grid. Added to PC_Renderer and Mobile_Renderer.
    ///
    /// One full-screen triangle (Sh/ClosingCrewInkEdge.shader) drawn straight onto the camera colour just before the
    /// transparent queue, alpha-blended, reading only depth (plus the depth-normals texture on PC, which SSAO already
    /// renders, so PC pays no extra prepass). No colour copy. Sprite characters, enemies, customers, loot, VFX, the mist
    /// and the UI draw after it, so they keep their own ink and are never outlined twice.
    ///
    /// Width: <see cref="Settings.pixelsPer540"/> x screen height / 540 (2 px at 1080p on PC), capped by
    /// <see cref="Settings.maxPixels"/>. The pass samples +-half of that, so the line straddles the edge.
    /// Mobile: depth only (no normals prepass) with <see cref="Settings.onePixel"/>, so the line is 1 px (round 2 R4,
    /// A1). If the Mobile frame budget fails, untick the feature on Mobile_Renderer (it is then off on that tier only).
    /// Perf A/B: launch with <c>-ccInkOff</c>, or on WebGL add <c>?ccInkOff</c> to the page URL, to skip the pass without
    /// editing the renderer assets.
    /// </summary>
    public class InkEdgeFeature : ScriptableRendererFeature
    {
        [Serializable]
        public class Settings
        {
            [Tooltip("Ink colour (#15110C, the palette's ink).")]
            public Color color = new Color32(0x15, 0x11, 0x0C, 0xFF);
            [Tooltip("Line width in pixels per 540 px of screen height (1 = 2 px at 1080p, 4 px at 2160p).")]
            public float pixelsPer540 = 1f;
            [Tooltip("Upper limit on the line width in pixels.")]
            public float maxPixels = 4f;
            [Tooltip("A depth jump bigger than this (metres) is a silhouette.")]
            public float depthThreshold = 0.1f;
            [Tooltip("1 - dot(n, n') above this is a crease (PC, needs the depth-normals texture).")]
            public float normalThreshold = 0.4f;
            [Tooltip("Depth only: second difference of depth per metre of sample span above this is a crease.")]
            public float creaseThreshold = 0.35f;
            [Tooltip("Depth only, 16-bit depth buffer: the crease threshold is raised to at least this, so the depth steps don't speckle flat floors.")]
            public float creaseThreshold16Bit = 0.6f;
            [Tooltip("Off: skip the depth-normals texture and find creases from depth alone (Mobile).")]
            public bool useNormals = true;
            [Tooltip("1 px line: a 1 px offset, ink on one side of each edge only (Mobile). Ignores the width settings.")]
            public bool onePixel = false;
        }

        public Settings settings = new Settings();
        [Tooltip("Hidden/ClosingCrew/InkEdge. Loaded from Resources/ClosingCrewInkEdge when empty.")]
        public Shader shader;

        /// <summary>Resources path (no extension) of the shader.</summary>
        public const string ShaderResource = "ClosingCrewInkEdge";
        public const string OffArgument = "-ccInkOff";
        /// <summary>WebGL players get no command line, so the page URL's query string is checked for this instead.</summary>
        public const string OffUrlFlag = "ccInkOff";

        static bool? runtimeEnabled;

        /// <summary>
        /// Runtime switch (false skips the pass). Starts false when launched with <see cref="OffArgument"/>, or on WebGL
        /// with <see cref="OffUrlFlag"/> in the URL query. Read lazily: Application.absoluteURL can't be called while the
        /// renderer asset deserializes.
        /// </summary>
        public static bool RuntimeEnabled
        {
            get
            {
                if (!runtimeEnabled.HasValue) runtimeEnabled = !HasArgument(OffArgument) && !UrlHasFlag(OffUrlFlag);
                return runtimeEnabled.Value;
            }
            set { runtimeEnabled = value; }
        }

        Material material;
        InkEdgePass pass;

        public override void Create()
        {
            if (shader == null) shader = Resources.Load<Shader>(ShaderResource);
            if (shader != null && material == null) material = CoreUtils.CreateEngineMaterial(shader);
            pass = new InkEdgePass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!RuntimeEnabled || material == null || pass == null) return;
            CameraType type = renderingData.cameraData.cameraType;
            if (type == CameraType.Preview || type == CameraType.Reflection) return;

            pass.Setup(material, settings);
            pass.ConfigureInput(settings.useNormals
                ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal
                : ScriptableRenderPassInput.Depth);
            pass.requiresIntermediateTexture = true;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        /// <summary>Line width in pixels for a target <paramref name="height"/> px tall (pure, so tests can check it).</summary>
        public static float LineWidth(Settings s, int height)
        {
            if (s.onePixel) return 1f;
            return Mathf.Clamp(s.pixelsPer540 * height / 540f, 1f, Mathf.Max(1f, s.maxPixels));
        }

        /// <summary>Sample offset in whole pixels: half the line width, at least 1 (always 1 with <see cref="Settings.onePixel"/>).</summary>
        public static int SampleOffset(Settings s, int height)
        {
            return Mathf.Max(1, Mathf.RoundToInt(LineWidth(s, height) * 0.5f));
        }

        /// <summary>
        /// Depth-only crease threshold for a depth buffer of <paramref name="depthBits"/> bits (0 = unknown). A 16-bit
        /// buffer steps about 2.3 mm over the game camera's range, which puts the floor's second difference near 0.35 at
        /// ortho 7 and above it at ortho 5.5 (D16), so it gets <see cref="Settings.creaseThreshold16Bit"/>.
        /// </summary>
        public static float CreaseThreshold(Settings s, int depthBits)
        {
            return depthBits > 0 && depthBits <= 16 ? Mathf.Max(s.creaseThreshold, s.creaseThreshold16Bit) : s.creaseThreshold;
        }

        static bool HasArgument(string arg)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (string.Equals(args[i], arg, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool UrlHasFlag(string flag)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string url = Application.absoluteURL;
            int query = string.IsNullOrEmpty(url) ? -1 : url.IndexOf('?');
            return query >= 0 && url.IndexOf(flag, query, StringComparison.OrdinalIgnoreCase) >= 0;
#else
            return false;
#endif
        }

        class InkEdgePass : ScriptableRenderPass
        {
            static readonly int ColorId = Shader.PropertyToID("_InkColor");
            static readonly int ParamsId = Shader.PropertyToID("_InkParams");
            static readonly int TargetId = Shader.PropertyToID("_InkTarget");
            static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
            const string DepthOnlyKeyword = "_INK_DEPTH_ONLY";
            const string OnePixelKeyword = "_INK_ONE_PX";

            Material material;
            Settings settings;
            bool logged;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public InkEdgePass() { profilingSampler = new ProfilingSampler("Ink Edge"); }

            public void Setup(Material m, Settings s) { material = m; settings = s; }

            class PassData
            {
                internal Material material;
                internal MaterialPropertyBlock block;
                internal Color color;
                internal Vector4 parameters;
                internal Vector4 target;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                if (resources.isActiveTargetBackBuffer) return; // never draw on the back buffer (flip and MSAA resolve)
                if (!resources.cameraDepthTexture.IsValid()) return;
                bool normals = settings.useNormals && resources.cameraNormalsTexture.IsValid();
                CoreUtils.SetKeyword(material, DepthOnlyKeyword, !normals);
                CoreUtils.SetKeyword(material, OnePixelKeyword, settings.onePixel);

                RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor; // already scaled by the render scale
                int width = Mathf.Max(1, desc.width), height = Mathf.Max(1, desc.height);
                Camera cam = cameraData.camera;
                float viewHeight = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 0f;

                // The depth texture's precision is the lower of its own format and the attachment it was copied from
                // (URP copies into an R32 colour texture on some platforms, which reports 0 depth bits).
                int texBits = GraphicsFormatUtility.GetDepthBits(renderGraph.GetTextureDesc(resources.cameraDepthTexture).format);
                int attBits = GraphicsFormatUtility.GetDepthBits(desc.depthStencilFormat);
                int depthBits = texBits > 0 && attBits > 0 ? Mathf.Min(texBits, attBits) : Mathf.Max(texBits, attBits);
                float crease = CreaseThreshold(settings, depthBits);

                if (!logged && cameraData.cameraType == CameraType.Game)
                {
                    // One line per renderer, so a perf capture (or the WebGL console) shows which ink setup was measured.
                    logged = true;
                    Debug.Log($"[InkEdge] on: {LineWidth(settings, height)} px, {(normals ? "depth + normals" : "depth only")}, " +
                              $"{depthBits}-bit depth, crease {crease:0.##}, {width}x{height}");
                }

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>("Ink Edge", out PassData data, profilingSampler))
                {
                    data.material = material;
                    data.block = block;
                    data.color = settings.color;
                    data.parameters = new Vector4(SampleOffset(settings, height), settings.depthThreshold,
                        settings.normalThreshold, crease);
                    // Metres per pixel (orthographic). Perspective views (scene view) fall back to ~1 cm, which is
                    // only used by the depth-only crease test.
                    data.target = new Vector4(width, height, viewHeight > 0f ? viewHeight / height : 0.01f, 0f);

                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    if (normals) builder.UseTexture(resources.cameraNormalsTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                    {
                        d.block.Clear();
                        d.block.SetColor(ColorId, d.color);
                        d.block.SetVector(ParamsId, d.parameters);
                        d.block.SetVector(TargetId, d.target);
                        d.block.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, d.block);
                    });
                }
            }
        }
    }
}
