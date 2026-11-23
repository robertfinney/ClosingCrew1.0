using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ClosingCrew
{
    /// <summary>
    /// The mist event's visible mist (Style Guide Agent items k and l). It is drawn as a few stacked, drifting sheets
    /// (ClosingCrewMist shader).
    ///  - It fades in smoothly from hidden to fully visible over <see cref="FadeInSeconds"/> (3 s).
    ///  - On every PC it clears a soft-edged circle of <see cref="RevealRadius"/> (10 ft = 3.05 m) around each crew
    ///    member played on that PC, like a fog-of-war reveal. Other players' circles are computed on their own PCs.
    ///  - It is thinner inside the store, so "the mist envelopes everything outside".
    /// Cost: five transparent quads and one 128 px noise texture, with no per-frame allocations.
    /// </summary>
    public class MistVolume : MonoBehaviour
    {
        public const float FadeInSeconds = 3f;
        public const float RevealRadius = 3.048f; // 10 feet
        public const float RevealSoftness = 0.9f;

        static readonly float[] Heights = { 0.12f, 0.55f, 1.05f, 1.65f, 2.35f };
        static readonly float[] Densities = { 0.5f, 0.45f, 0.4f, 0.32f, 0.22f };

        static readonly int FadeId = Shader.PropertyToID("_MistFade");
        static readonly int RevealId = Shader.PropertyToID("_MistReveal");
        static readonly int SoftId = Shader.PropertyToID("_MistSoftness");
        static readonly int BoxId = Shader.PropertyToID("_MistClearBox");
        static readonly int InsideId = Shader.PropertyToID("_MistInside");

        public float StartTime { get; private set; }
        /// <summary>0 at the start, 1 once fully visible.</summary>
        public float Fade { get; private set; }
        public readonly Vector4[] reveal = new Vector4[4];

        static Texture2D noise;
        readonly List<Material> materials = new List<Material>();

        public static MistVolume Create(Transform parent, Bounds storeInterior, float size = 420f)
        {
            Shader shader = Resources.Load<Shader>("ClosingCrewMist");
            GameObject go = new GameObject("Mist Volume");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(storeInterior.center.x, 0f, storeInterior.center.z);
            MistVolume m = go.AddComponent<MistVolume>();
            m.StartTime = Time.time;
            Shader.SetGlobalVector(BoxId, new Vector4(storeInterior.min.x, storeInterior.min.z, storeInterior.max.x, storeInterior.max.z));
            Shader.SetGlobalFloat(InsideId, 0.22f);
            Shader.SetGlobalFloat(SoftId, RevealSoftness);
            Shader.SetGlobalFloat(FadeId, 0f);
            Shader.SetGlobalVectorArray(RevealId, m.reveal);
            // The soft blend into geometry reads the depth texture; quality levels that don't keep one get it while the
            // mist is on (Tech Director audit).
            if (CameraRig.Instance != null && CameraRig.Instance.Cam != null)
            {
                UniversalAdditionalCameraData data = CameraRig.Instance.Cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    m.depthCamera = data;
                    m.depthBefore = data.requiresDepthOption; // restored when the mist goes (D14)
                    data.requiresDepthOption = CameraOverrideOption.On;
                }
            }
            if (shader == null)
            {
                Debug.LogWarning("[ClosingCrew] Mist shader missing; the mist is drawn by RenderSettings fog only.");
                return m;
            }
            Mesh quad = FlatQuad.Mesh;
            for (int i = 0; i < Heights.Length; i++)
            {
                GameObject sheet = new GameObject("Mist Sheet " + i);
                sheet.transform.SetParent(go.transform, false);
                sheet.transform.localPosition = new Vector3(0f, Heights[i], 0f);
                sheet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                sheet.transform.localScale = new Vector3(size, size, 1f);
                sheet.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer r = sheet.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                Material mat = new Material(shader) { name = "Mist " + i, hideFlags = HideFlags.DontSave };
                mat.SetTexture("_NoiseTex", Noise);
                mat.SetFloat("_Density", Densities[i]);
                mat.SetFloat("_Layer", i * 1.618f);
                mat.renderQueue = 3050 + i;
                r.sharedMaterial = mat;
                m.materials.Add(mat);
            }
            return m;
        }

        /// <summary>Smoothstep from 0 to 1 over the fade-in time.</summary>
        public static float FadeAt(float secondsSinceStart)
        {
            float t = Mathf.Clamp01(secondsSinceStart / FadeInSeconds);
            return t * t * (3f - 2f * t);
        }

        void Update()
        {
            Fade = FadeAt(Time.time - StartTime);
            Shader.SetGlobalFloat(FadeId, Fade);
            // Distance fog fades in with the sheets, so far shapes go soft as the mist rolls in.
            RenderSettings.fogDensity = Mathf.Lerp(0f, 0.018f, Fade);

            int n = 0;
            GameManager gm = GameManager.Instance;
            if (gm != null)
                for (int i = 0; i < gm.Crew.Count && n < reveal.Length; i++)
                {
                    CrewMember c = gm.Crew[i];
                    if (c == null || !c.IsAlive || !Net.IsLocalSlot(c.slot)) continue;
                    Vector3 p = c.transform.position;
                    reveal[n++] = new Vector4(p.x, p.y, p.z, RevealRadius);
                }
            for (int i = n; i < reveal.Length; i++) reveal[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(RevealId, reveal);
        }

        UniversalAdditionalCameraData depthCamera;
        CameraOverrideOption depthBefore;

        void OnDestroy()
        {
            Shader.SetGlobalFloat(FadeId, 0f);
            if (depthCamera != null) depthCamera.requiresDepthOption = depthBefore; // no depth prepass after the mist (D14)
            foreach (Material m in materials) if (m != null) Destroy(m);
        }

        /// <summary>
        /// The mist's reveal factor at a world point (0 = cleared, 1 = full mist), mirroring ClosingCrewMist.shader's
        /// reveal maths (same radius and softness, passed to the shader as globals); for tests. Keep the two in step.
        /// </summary>
        public float ClearFactorAt(Vector3 world)
        {
            float clear = 1f;
            for (int k = 0; k < reveal.Length; k++)
            {
                if (reveal[k].w <= 0f) continue;
                float d = Vector2.Distance(new Vector2(world.x, world.z), new Vector2(reveal[k].x, reveal[k].z));
                float r = reveal[k].w;
                float t = Mathf.Clamp01((d - (r - RevealSoftness)) / (2f * RevealSoftness));
                clear = Mathf.Min(clear, t * t * (3f - 2f * t));
            }
            return clear;
        }

        /// <summary>Tileable value noise (128 px, 4 octaves), made once.</summary>
        static Texture2D Noise
        {
            get
            {
                if (noise != null) return noise;
                const int s = 128;
                noise = new Texture2D(s, s, TextureFormat.R8, true) { name = "Mist Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                System.Random rng = new System.Random(1234);
                float[,] amp = new float[s, s];
                float total = 0f;
                float a = 1f;
                for (int oct = 0, cells = 4; oct < 4; oct++, cells *= 2, a *= 0.5f)
                {
                    float[,] g = new float[cells, cells];
                    for (int y = 0; y < cells; y++) for (int x = 0; x < cells; x++) g[x, y] = (float)rng.NextDouble();
                    for (int y = 0; y < s; y++)
                        for (int x = 0; x < s; x++)
                        {
                            float fx = x * cells / (float)s, fy = y * cells / (float)s;
                            int x0 = (int)fx, y0 = (int)fy;
                            float tx = fx - x0, ty = fy - y0;
                            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
                            int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                            float v = Mathf.Lerp(Mathf.Lerp(g[x0, y0], g[x1, y0], tx), Mathf.Lerp(g[x0, y1], g[x1, y1], tx), ty);
                            amp[x, y] += v * a;
                        }
                    total += a;
                }
                Color32[] px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(amp[x, y] / total * 255f), 0, 255);
                        px[y * s + x] = new Color32(b, b, b, 255);
                    }
                noise.SetPixels32(px);
                noise.Apply(true, true);
                return noise;
            }
        }
    }
}
