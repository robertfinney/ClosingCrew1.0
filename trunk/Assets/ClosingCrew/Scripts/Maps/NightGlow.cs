using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// Glowing lamp cores on a map prop (Juice2 A9, A10, A21): car head and tail lights, checkout lane lamps, street
    /// light heads, the freight truck's lamps. Each spot is a hard-edged additive HDR disc (ClosingCrewGlow) - a full
    /// core and one flat outer ring, no airbrushed falloff - bright enough to cross the bloom threshold, so the bloom
    /// supplies the soft halo.
    /// The spots are data saved with the map; the discs are built in play mode only, so nothing generated ends up in a
    /// prefab. Night glows follow the map's lighting: they take their level from a steady street light of the same map
    /// (its lamp fades with the game's 6 s day -> night blend, the 4 s dawn blend, or switches at once), or from
    /// <see cref="MapDayNight.night"/> on a map without street lights. A glow tied to one street light also copies its
    /// stutter. Vehicle glows are off on the Mobile quality tier (frame budget, A47).
    /// </summary>
    public class NightGlow : MonoBehaviour
    {
        [System.Serializable]
        public struct Spot
        {
            [Tooltip("Centre, in this object's local space.")] public Vector3 position;
            [Tooltip("Local direction the disc faces; zero = toward the isometric camera.")] public Vector3 normal;
            [Tooltip("Outer radius in metres; the core is half of it.")] public float radius;
            [Tooltip("HDR colour: rgb x intensity (e.g. a headlight 2.5, 2.2, 1.6).")] public Color color;
        }

        public enum Mode { Night, Always }

        public List<Spot> spots = new List<Spot>();
        public Mode mode = Mode.Night;
        [Tooltip("A parked or driven vehicle: off on the Mobile quality tier.")] public bool vehicle;
        [Tooltip("Copy this street light's level (fade and stutter) instead of the map's.")] public StreetLight follow;

        /// <summary>Strongest channel a spot may ask for; vertex colours carry spot / MaxIntensity, the material the rest.</summary>
        public const float MaxIntensity = 3f;
        /// <summary>The game's camera (CameraRig) and the map review camera look down at this angle.</summary>
        public static readonly Quaternion IsoCamera = Quaternion.Euler(40f, 45f, 0f);
        const int Segments = 12;
        const float RingAlpha = 0.4f, Lift = 0.02f;

        static Material material;
        MeshRenderer disc;
        MeshFilter discFilter;
        MaterialPropertyBlock block;
        MapDayNight dayNight;
        StreetLight reference;
        float shown = -1f;

        void OnEnable()
        {
            if (!Application.isPlaying || spots.Count == 0) return;
            if (vehicle && PostFxProfileFactory.IsMobileTier) return;
            Build();
            dayNight = GetComponentInParent<MapDayNight>();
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
            if (Mathf.Abs(level - shown) < 0.002f) return;
            shown = level;
            disc.enabled = level > 0.001f;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetFloat("_Intensity", MaxIntensity * level);
            disc.SetPropertyBlock(block);
        }

        void Build()
        {
            if (disc != null) return;
            if (material == null)
            {
                Shader sh = Resources.Load<Shader>("ClosingCrewGlow");
                if (sh == null) return;
                material = new Material(sh) { name = "Lamp Glow", hideFlags = HideFlags.DontSave };
                material.SetColor("_Color", Color.white);
                material.SetTexture("_MainTex", Texture2D.whiteTexture);
            }
            GameObject g = new GameObject("Lamp Glow");
            g.hideFlags = HideFlags.DontSave;
            g.transform.SetParent(transform, false);
            discFilter = g.AddComponent<MeshFilter>();
            discFilter.sharedMesh = DiscMesh();
            disc = g.AddComponent<MeshRenderer>();
            disc.sharedMaterial = material;
            disc.shadowCastingMode = ShadowCastingMode.Off;
            disc.receiveShadows = false;
            disc.lightProbeUsage = LightProbeUsage.Off;
            disc.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Every spot as a 12-sided core (alpha 1) inside a flat ring (alpha 0.4): hard steps, no gradient.</summary>
        Mesh DiscMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> tri = new List<int>();
            Vector3 toCamera = transform.InverseTransformDirection(IsoCamera * Vector3.back);
            foreach (Spot s in spots)
            {
                Vector3 n = s.normal.sqrMagnitude > 1e-6f ? s.normal.normalized : toCamera.normalized;
                Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 b = Vector3.Cross(n, a);
                Vector3 centre = s.position + n * Lift;
                float peak = Mathf.Max(s.color.r, Mathf.Max(s.color.g, s.color.b));
                Color hue = peak > 0f ? new Color(s.color.r / peak, s.color.g / peak, s.color.b / peak, 1f) : Color.black;
                float strength = Mathf.Clamp01(peak / MaxIntensity);
                Color core = hue, ring = hue;
                core.a = strength;
                ring.a = strength * RingAlpha;
                float r0 = s.radius * 0.5f, r1 = s.radius;
                int i0 = v.Count;
                v.Add(centre); c.Add(core);
                for (int k = 0; k < Segments; k++)
                {
                    float t = k * Mathf.PI * 2f / Segments;
                    v.Add(centre + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r0); c.Add(core);
                }
                for (int k = 0; k < Segments; k++)
                {
                    tri.Add(i0); tri.Add(i0 + 1 + k); tri.Add(i0 + 1 + (k + 1) % Segments);
                }
                int j0 = v.Count;
                for (int k = 0; k < Segments; k++)
                {
                    float t = k * Mathf.PI * 2f / Segments;
                    Vector3 d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    v.Add(centre + d * r0); c.Add(ring);
                    v.Add(centre + d * r1); c.Add(ring);
                }
                for (int k = 0; k < Segments; k++)
                {
                    int p = j0 + k * 2, q = j0 + ((k + 1) % Segments) * 2;
                    tri.Add(p); tri.Add(p + 1); tri.Add(q + 1);
                    tri.Add(p); tri.Add(q + 1); tri.Add(q);
                }
            }
            Mesh m = new Mesh { name = "Lamp Glow", hideFlags = HideFlags.DontSave };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
