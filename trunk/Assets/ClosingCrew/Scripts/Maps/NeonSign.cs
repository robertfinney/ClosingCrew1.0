using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// The store's red neon sign (Style Guide Agent item g.i): "Shop N Drop" in the game title font (Kingthings
    /// Serifique). It has a hot pink-white tube core over a red outer tube, an additive red halo and a red light that
    /// washes the pylon, wall and ground, as in the HUD mockup. A faint hum flicker and a rare stutter keep it alive.
    /// Built at runtime from its settings, so the map prefab holds no font or material copies.
    /// </summary>
    public class NeonSign : MonoBehaviour
    {
        public string text = "Shop N Drop";
        public float size = 1.25f;
        public Color neon = new Color(1f, 0.13f, 0.1f);

        TextMesh core, tube;
        Light glow;
        MeshRenderer halo;
        Material haloMat, tubeMat;
        Font font;
        float baseLight, stutterUntil, nextStutter;

        public TextMesh Core { get { return core; } }
        public Light GlowLight { get { return glow; } }

        /// <summary>Adds a sign under parent (local position, facing -Z like the store front).</summary>
        public static NeonSign Add(Transform parent, string text, Vector3 localPos, float size, Color neon)
        {
            GameObject g = new GameObject("Neon Sign - " + text);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            NeonSign s = g.AddComponent<NeonSign>();
            s.text = text;
            s.size = size;
            s.neon = neon;
            return s;
        }

        void Start() { Build(); }

        void Build()
        {
            if (core != null) return;
            Font f = font = UiSkin.TitleFont;
            tube = Letters("Neon Tube", f, neon, 0.004f, 1.05f);
            core = Letters("Neon Core", f, Color.Lerp(neon, new Color(1f, 0.85f, 0.85f), 0.55f), -0.004f, 1f);

            // Halo behind the letters, sized from the text.
            Bounds b = core.GetComponent<MeshRenderer>().bounds;
            Shader glowShader = Resources.Load<Shader>("ClosingCrewGlow");
            // The outer tube is additive HDR glow shaped by the font atlas, so the letters bloom, not just the halo.
            // It flickers through the material, which doesn't rebuild the text mesh every frame (D15, improvement 13).
            if (glowShader != null && f != null)
            {
                tubeMat = new Material(glowShader) { name = "Neon Tube", hideFlags = HideFlags.DontSave };
                tubeMat.SetTexture("_MainTex", f.material.mainTexture);
                tubeMat.SetColor("_Color", Color.white);
                tubeMat.SetFloat("_Intensity", TubeIntensity);
                tube.GetComponent<MeshRenderer>().sharedMaterial = tubeMat;
            }
            if (glowShader != null)
            {
                GameObject h = new GameObject("Neon Halo");
                h.transform.SetParent(transform, false);
                h.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                Vector3 local = transform.InverseTransformVector(b.size);
                h.transform.localScale = new Vector3(Mathf.Abs(local.x) * 1.5f + size, Mathf.Abs(local.y) * 2.6f + size * 0.6f, 1f);
                h.AddComponent<MeshFilter>().sharedMesh = FlatQuad.Mesh;
                halo = h.AddComponent<MeshRenderer>();
                halo.shadowCastingMode = ShadowCastingMode.Off;
                halo.receiveShadows = false;
                haloMat = new Material(glowShader) { name = "Neon Halo", hideFlags = HideFlags.DontSave };
                haloMat.SetTexture("_MainTex", UiSkin.Soft);
                haloMat.SetColor("_Color", neon);
                haloMat.SetFloat("_Intensity", 0.9f);
                halo.sharedMaterial = haloMat;
            }

            GameObject lg = new GameObject("Neon Light");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0f, -0.4f, -1.4f);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = neon;
            glow.range = 11f;
            glow.intensity = baseLight = 9f;
            glow.shadows = LightShadows.None;
            nextStutter = Time.time + Random.Range(6f, 14f);
        }

        TextMesh Letters(string name, Font f, Color c, float z, float scale)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, 0f, z);
            g.transform.localScale = Vector3.one * scale;
            TextMesh t = g.AddComponent<TextMesh>();
            t.text = text;
            t.font = f;
            t.fontSize = 96;
            t.characterSize = size / 15f;
            t.anchor = TextAnchor.MiddleCenter;
            t.alignment = TextAlignment.Center;
            t.color = c;
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            if (f != null) r.sharedMaterial = f.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        void Update()
        {
            if (core == null) return;
            float hum = 0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 7f, transform.position.x);
            if (Time.time >= nextStutter)
            {
                stutterUntil = Time.time + Random.Range(0.12f, 0.35f);
                nextStutter = Time.time + Random.Range(8f, 20f);
            }
            float k = hum;
            if (Time.time < stutterUntil) k *= Mathf.PerlinNoise(Time.time * 40f, 3.1f) > 0.45f ? 1f : 0.25f;
            if (glow != null) glow.intensity = baseLight * k;
            if (haloMat != null) haloMat.SetFloat("_Intensity", 0.9f * k);
            if (tubeMat != null)
            {
                if (font != null && tubeMat.mainTexture != font.material.mainTexture) tubeMat.mainTexture = font.material.mainTexture; // dynamic atlas rebuilt
                tubeMat.SetFloat("_Intensity", TubeIntensity * Mathf.Lerp(0.4f, 1f, k));
            }
        }

        /// <summary>HDR intensity of the outer tube: above the bloom threshold (1), so the letters glow.</summary>
        public const float TubeIntensity = 2.6f;

        public Material TubeMaterial { get { return tubeMat; } }

        void OnDestroy()
        {
            if (haloMat != null) Destroy(haloMat);
            if (tubeMat != null) Destroy(tubeMat);
        }
    }
}
