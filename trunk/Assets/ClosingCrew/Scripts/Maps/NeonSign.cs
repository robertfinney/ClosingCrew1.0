using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// The store's red neon sign (Style Guide Agent item g.i): "Shop N Drop" in the game title font (Kingthings
    /// Serifique). It has a hot pink-white tube core over a red outer tube, an additive red halo and a red light that
    /// washes the pylon, wall and ground, as in the HUD mockup. A faint red reflection lies on the asphalt in front of it
    /// (D6, improvement 13). A faint hum flicker and a rare stutter keep it alive. Built at runtime from its settings, so
    /// the map prefab holds no font or material copies.
    /// </summary>
    public class NeonSign : MonoBehaviour
    {
        public string text = "Shop N Drop";
        public float size = 1.25f;
        public Color neon = new Color(1f, 0.13f, 0.1f);

        TextMesh core, tube;
        Light glow;
        MeshRenderer halo, reflection;
        Material haloMat, tubeMat, reflectionMat;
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
                BuildReflection(glowShader, b);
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

        /// <summary>
        /// The sign's reflection on the ground: one flat additive quad (soft sprite, neon colour, low intensity) on the
        /// ground below the sign, stretched out along the way the sign faces, like neon on damp asphalt.
        /// </summary>
        void BuildReflection(Shader glowShader, Bounds letters)
        {
            Vector3 facing = -transform.forward; // the sign faces -Z like the store front
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.back;
            facing.Normalize();
            // Ground height: cast down in front of the pylon (not onto its own top); fall back to the pylon's foot. A hit
            // well above the foot is a parked car or a prop, not the lot, so it is ignored.
            Vector3 front = transform.position + facing * ReflectionReach;
            float groundY = transform.parent != null ? transform.parent.position.y : transform.position.y - 4f;
            RaycastHit hit;
            if (Physics.Raycast(front, Vector3.down, out hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y - groundY) < 1f) groundY = hit.point.y;

            GameObject r = new GameObject("Neon Reflection");
            r.transform.SetParent(transform, false);
            r.transform.position = new Vector3(front.x, groundY + 0.03f, front.z);
            // The quad's face (-Z) points up; its Y axis runs along the facing, so Y scale stretches the streak outward.
            r.transform.rotation = Quaternion.LookRotation(Vector3.down, facing);
            Vector3 lossy = transform.lossyScale;
            float width = letters.size.x * 1.1f + size, length = ReflectionReach * 2f;
            r.transform.localScale = new Vector3(width / Mathf.Max(Mathf.Abs(lossy.x), 1e-4f), length / Mathf.Max(Mathf.Abs(lossy.z), 1e-4f), 1f);
            r.AddComponent<MeshFilter>().sharedMesh = FlatQuad.Mesh;
            reflection = r.AddComponent<MeshRenderer>();
            reflection.shadowCastingMode = ShadowCastingMode.Off;
            reflection.receiveShadows = false;
            reflectionMat = new Material(glowShader) { name = "Neon Reflection", hideFlags = HideFlags.DontSave };
            reflectionMat.SetTexture("_MainTex", UiSkin.Soft);
            reflectionMat.SetColor("_Color", neon);
            reflectionMat.SetFloat("_Intensity", ReflectionIntensity);
            reflection.sharedMaterial = reflectionMat;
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
            if (reflectionMat != null) reflectionMat.SetFloat("_Intensity", ReflectionIntensity * k);
            if (tubeMat != null)
            {
                if (font != null && tubeMat.mainTexture != font.material.mainTexture) tubeMat.mainTexture = font.material.mainTexture; // dynamic atlas rebuilt
                tubeMat.SetFloat("_Intensity", TubeIntensity * Mathf.Lerp(0.4f, 1f, k));
            }
        }

        /// <summary>HDR intensity of the outer tube: above the bloom threshold (1), so the letters glow.</summary>
        public const float TubeIntensity = 2.6f;

        public Material TubeMaterial { get { return tubeMat; } }

        /// <summary>Additive strength of the ground reflection: faint, below the bloom threshold.</summary>
        public const float ReflectionIntensity = 0.3f;

        /// <summary>How far in front of the sign (metres) the reflection's centre lies; it stretches twice this.</summary>
        const float ReflectionReach = 1.6f;

        public MeshRenderer Reflection { get { return reflection; } }
        public Material ReflectionMaterial { get { return reflectionMat; } }

        void OnDestroy()
        {
            if (haloMat != null) Destroy(haloMat);
            if (tubeMat != null) Destroy(tubeMat);
            if (reflectionMat != null) Destroy(reflectionMat);
        }
    }
}
