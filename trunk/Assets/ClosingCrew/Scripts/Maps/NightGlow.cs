using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// Glowing lamp cores on a map prop (Juice2 A9, A10, A21): car head and tail lights, checkout lane lamps, street
    /// light heads, the freight truck's lamps. Each spot is a hard-edged additive HDR core (ClosingCrewGlow), an optional
    /// ink ring round it and one flat, larger halo disc at 0.25 alpha - stepped, no airbrushed falloff. The core is bright
    /// enough to cross the bloom threshold but no longer so bright that it blows out to a white sticker (round 2, D7).
    /// The spots are data saved with the map; the discs are built in play mode only, so nothing generated ends up in a
    /// prefab. Night glows follow the map's lighting: they take their level from a steady street light of the same map
    /// (its lamp fades with the game's 6 s day -> night blend, the 4 s dawn blend, or switches at once), or from
    /// <see cref="MapDayNight.night"/> on a map without street lights. A glow tied to one street light also copies its
    /// stutter.
    /// Vehicle glows (round 2, D6) share one material whose level is set once a frame, with no per-renderer property
    /// block, so the SRP Batcher draws every parked car's lamps cheaply; that is why they now stay on in the Mobile tier
    /// (<see cref="VehicleGlowsOnMobile"/>), where night is just as dark.
    /// </summary>
    public class NightGlow : MonoBehaviour
    {
        [System.Serializable]
        public struct Spot
        {
            [Tooltip("Centre, in this object's local space.")] public Vector3 position;
            [Tooltip("Local direction the disc faces; zero = toward the isometric camera.")] public Vector3 normal;
            [Tooltip("Outer (halo) radius in metres.")] public float radius;
            [Tooltip("Core radius in metres; zero = half the radius.")] public float core;
            [Tooltip("Draw an ink ring round the core (lamp heads, D7).")] public bool ink;
            [Tooltip("HDR colour: rgb x intensity (e.g. a headlight 2.5, 2.2, 1.6).")] public Color color;
        }

        public enum Mode { Night, Always }

        public List<Spot> spots = new List<Spot>();
        public Mode mode = Mode.Night;
        [Tooltip("A parked or driven vehicle: its glow shares one batched material and follows the map's level.")] public bool vehicle;
        [Tooltip("Copy this street light's level (fade and stutter) instead of the map's.")] public StreetLight follow;

        /// <summary>Strongest channel a spot may ask for; vertex colours carry spot / MaxIntensity, the material the rest.</summary>
        public const float MaxIntensity = 3f;
        /// <summary>The game's camera (CameraRig) and the map review camera look down at this angle.</summary>
        public static readonly Quaternion IsoCamera = Quaternion.Euler(40f, 45f, 0f);
        /// <summary>Round 2 (D6): vehicle glows are one batched draw per car, so the Mobile tier keeps them. Set false to
        /// go back to the T-pass rule (off on Mobile).</summary>
        public static readonly bool VehicleGlowsOnMobile = true;
        const int Segments = 12;
        /// <summary>Halo alpha (D7: 0.25, was a 0.4 ring), the ink ring's width (about 2 px at play zoom) and colour.</summary>
        const float HaloAlpha = 0.25f, InkWidth = 0.035f, Lift = 0.02f;
        /// <summary>How far a lamp that faces the camera turns toward it, so a car's lamp reads as a dot, not a sliver.</summary>
        const float CameraBias = 0.6f;
        static readonly Color Ink = new Color(0x15 / 255f, 0x11 / 255f, 0x0C / 255f, 0.92f);

        static Material material, vehicleMaterial, inkMaterial;
        static int vehicleFrame = -1;
        MeshRenderer disc;
        MeshFilter discFilter;
        MaterialPropertyBlock block;
        MapDayNight dayNight;
        StreetLight reference;
        float shown = -1f;

        void OnEnable()
        {
            if (!Application.isPlaying || spots.Count == 0) return;
            if (vehicle && !VehicleGlowsOnMobile && PostFxProfileFactory.IsMobileTier) return;
            Build();
            if (disc == null) return; // the glow shaders are missing from the build
            dayNight = GetComponentInParent<MapDayNight>();
            if (dayNight == null && mode == Mode.Night && follow == null) dayNight = FindAnyObjectByType<MapDayNight>(); // D6: a vehicle outside its map
            reference = null;
            shown = -1f;
            Apply(Level());
        }

        void OnDisable()
        {
            if (disc != null) Destroy(disc.gameObject);
            if (discFilter != null && discFilter.sharedMesh != null) Destroy(discFilter.sharedMesh);
            disc = null;
            discFilter = null;
        }

        /// <summary>Rebuilds the discs after the spots change (a glow added at runtime gets its spots after OnEnable).</summary>
        public void Rebuild()
        {
            OnDisable();
            if (isActiveAndEnabled) OnEnable();
        }

        void LateUpdate()
        {
            if (disc != null) Apply(Level());
        }

        /// <summary>0 dark .. 1 full.</summary>
        float Level()
        {
            if (mode == Mode.Always) return 1f;
            if (follow != null) return LampLevel(follow);
            if (dayNight == null) return 0f;
            if (reference == null)
            {
                foreach (StreetLight sl in dayNight.streetLights)
                    if (sl != null && sl.lamp != null && !sl.IsFailing) { reference = sl; break; }
            }
            return reference != null ? LampLevel(reference) : (dayNight.night ? 1f : 0f);
        }

        static float LampLevel(StreetLight sl)
        {
            if (sl.lamp == null || !sl.lamp.enabled || sl.fullIntensity <= 0f) return 0f;
            return Mathf.Clamp01(sl.lamp.intensity / sl.fullIntensity);
        }

        void Apply(float level)
        {
            if (vehicle && mode == Mode.Night)
            {
                // One shared level for every parked car: set it on the shared material once a frame.
                if (vehicleFrame != Time.frameCount && vehicleMaterial != null)
                {
                    vehicleFrame = Time.frameCount;
                    vehicleMaterial.SetFloat("_Intensity", MaxIntensity * level);
                }
                bool on = level > 0.001f;
                if (disc.enabled != on) disc.enabled = on;
                return;
            }
            if (Mathf.Abs(level - shown) < 0.002f) return;
            shown = level;
            disc.enabled = level > 0.001f;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetFloat("_Intensity", MaxIntensity * level);
            disc.SetPropertyBlock(block);
        }

        static bool LoadMaterials()
        {
            if (material != null && vehicleMaterial != null && inkMaterial != null) return true;
            Shader glow = Resources.Load<Shader>("ClosingCrewGlow");
            Shader alpha = Resources.Load<Shader>("ClosingCrewParticleAlpha");
            if (glow == null || alpha == null) return false;
            if (material == null) material = GlowMaterial(glow, "Lamp Glow");
            if (vehicleMaterial == null) vehicleMaterial = GlowMaterial(glow, "Vehicle Lamp Glow");
            if (inkMaterial == null)
            {
                inkMaterial = new Material(alpha) { name = "Lamp Glow Ink", hideFlags = HideFlags.DontSave };
                inkMaterial.SetTexture("_MainTex", Texture2D.whiteTexture);
                inkMaterial.SetFloat("_Boost", 1f);
            }
            return true;
        }

        static Material GlowMaterial(Shader sh, string name)
        {
            Material m = new Material(sh) { name = name, hideFlags = HideFlags.DontSave };
            m.SetColor("_Color", Color.white);
            m.SetTexture("_MainTex", Texture2D.whiteTexture);
            m.SetFloat("_Intensity", MaxIntensity);
            return m;
        }

        void Build()
        {
            if (disc != null) return;
            if (!LoadMaterials()) return;
            bool batched = vehicle && mode == Mode.Night;
            GameObject g = new GameObject("Lamp Glow");
            g.hideFlags = HideFlags.DontSave;
            g.transform.SetParent(transform, false);
            discFilter = g.AddComponent<MeshFilter>();
            bool inked;
            discFilter.sharedMesh = DiscMesh(out inked);
            disc = g.AddComponent<MeshRenderer>();
            Material glow = batched ? vehicleMaterial : material;
            // Submesh 0 glows; submesh 1 (only when a spot asks for it) is the ink ring. The two never overlap, so their
            // draw order doesn't matter.
            disc.sharedMaterials = inked ? new[] { glow, inkMaterial } : new[] { glow };
            disc.shadowCastingMode = ShadowCastingMode.Off;
            disc.receiveShadows = false;
            disc.lightProbeUsage = LightProbeUsage.Off;
            disc.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Every spot as a 12-sided core (full strength), then - for inked spots - a 2 px ink ring, then a flat
        /// halo out to the spot's radius at <see cref="HaloAlpha"/>: hard steps, no gradient (D7).</summary>
        Mesh DiscMesh(out bool inked)
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> glowTri = new List<int>(), inkTri = new List<int>();
            Vector3 toCamera = transform.InverseTransformDirection(IsoCamera * Vector3.back).normalized;
            foreach (Spot s in spots)
            {
                Vector3 n = s.normal.sqrMagnitude > 1e-6f ? s.normal.normalized : toCamera;
                Vector3 centre = s.position + n * Lift;
                // D6: a lamp facing the camera turns part-way toward it, so the flat disc isn't seen edge-on; it moves out
                // by half its radius so the tilted half doesn't sink into the body.
                if (s.normal.sqrMagnitude > 1e-6f && Vector3.Dot(n, toCamera) > 0f)
                {
                    centre += n * (s.radius * 0.5f);
                    n = (n + toCamera * CameraBias).normalized;
                }
                Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 b = Vector3.Cross(n, a);
                float peak = Mathf.Max(s.color.r, Mathf.Max(s.color.g, s.color.b));
                Color hue = peak > 0f ? new Color(s.color.r / peak, s.color.g / peak, s.color.b / peak, 1f) : Color.black;
                float strength = Mathf.Clamp01(peak / MaxIntensity);
                Color core = hue, halo = hue;
                core.a = strength;
                halo.a = strength * HaloAlpha;
                float r0 = s.core > 0f ? Mathf.Min(s.core, s.radius) : s.radius * 0.5f;
                float rInk = s.ink ? Mathf.Min(r0 + InkWidth, s.radius) : r0;
                int i0 = v.Count;
                v.Add(centre); c.Add(core);
                for (int k = 0; k < Segments; k++) { v.Add(centre + Dir(a, b, k) * r0); c.Add(core); }
                for (int k = 0; k < Segments; k++) { glowTri.Add(i0); glowTri.Add(i0 + 1 + k); glowTri.Add(i0 + 1 + (k + 1) % Segments); }
                if (rInk > r0) Ring(v, c, inkTri, centre, a, b, r0, rInk, Ink);
                if (s.radius > rInk) Ring(v, c, glowTri, centre, a, b, rInk, s.radius, halo);
            }
            inked = inkTri.Count > 0;
            Mesh m = new Mesh { name = "Lamp Glow", hideFlags = HideFlags.DontSave };
            m.SetVertices(v);
            m.SetColors(c);
            m.subMeshCount = inked ? 2 : 1;
            m.SetTriangles(glowTri, 0);
            if (inked) m.SetTriangles(inkTri, 1);
            m.RecalculateBounds();
            return m;
        }

        static Vector3 Dir(Vector3 a, Vector3 b, int k)
        {
            float t = k * Mathf.PI * 2f / Segments;
            return a * Mathf.Cos(t) + b * Mathf.Sin(t);
        }

        /// <summary>A flat annulus from rIn to rOut in one colour.</summary>
        static void Ring(List<Vector3> v, List<Color> c, List<int> tri, Vector3 centre, Vector3 a, Vector3 b, float rIn, float rOut, Color col)
        {
            int j0 = v.Count;
            for (int k = 0; k < Segments; k++)
            {
                Vector3 d = Dir(a, b, k);
                v.Add(centre + d * rIn); c.Add(col);
                v.Add(centre + d * rOut); c.Add(col);
            }
            for (int k = 0; k < Segments; k++)
            {
                int p = j0 + k * 2, q = j0 + ((k + 1) % Segments) * 2;
                tri.Add(p); tri.Add(p + 1); tri.Add(q + 1);
                tri.Add(p); tri.Add(q + 1); tri.Add(q);
            }
        }
    }
}
