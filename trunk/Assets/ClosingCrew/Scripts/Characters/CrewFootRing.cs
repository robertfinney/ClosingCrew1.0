using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// The player's colour ring under a crew member's feet (Juice2 A45): crew all wear the same red shirt and were told
    /// apart only by their heads, so each one stands on a thin ink-edged ring in its HUD swatch colour
    /// (<see cref="Art.SlotColors"/>). Added by <see cref="CharacterLook.ApplyDirection"/> through <see cref="Ensure"/>,
    /// only on a rig that belongs to a <see cref="CrewMember"/> (never customers, enemies or editor previews).
    /// LAN: the colour comes from <see cref="CrewMember.slot"/>, which every PC already gets from the host's crew
    /// identity (NetSession), so the ring needs no replication of its own. A late slot change is picked up in LateUpdate.
    /// </summary>
    public class CrewFootRing : MonoBehaviour
    {
        /// <summary>Ring diameter in metres and its opacity.</summary>
        public const float Size = 0.6f;
        public const float Alpha = 0.6f;
        /// <summary>Height above the feet: just over the blob shadow (0.035) so it sorts on top of it.</summary>
        const float Lift = 0.045f;

        static Sprite ringSprite;
        static Material ringMaterial;

        CrewMember crew;
        SpriteRenderer ring;
        int shownSlot = -1;

        /// <summary>Gives the crew member that owns this rig its foot ring (once). Cheap after the first call.</summary>
        public static void Ensure(CharacterRig rig)
        {
            if (rig == null || !Application.isPlaying) return;
            CrewMember c = rig.GetComponentInParent<CrewMember>();
            if (c == null || c.GetComponent<CrewFootRing>() != null) return;
            c.gameObject.AddComponent<CrewFootRing>().crew = c;
        }

        void Start()
        {
            if (crew == null) crew = GetComponent<CrewMember>();
            Material m = RingMaterial;
            if (crew == null || m == null) { enabled = false; return; }
            GameObject go = new GameObject("Foot Ring");
            go.transform.SetParent(transform, false);
            ring = go.AddComponent<SpriteRenderer>();
            ring.sprite = RingSprite;
            ring.sharedMaterial = m;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (ring == null || crew == null) return;
            if (crew.slot != shownSlot)
            {
                shownSlot = crew.slot;
                Color c = Art.SlotColors[Mathf.Abs(shownSlot) % Art.SlotColors.Length];
                c.a = Alpha;
                ring.color = c;
            }
            bool show = crew.health == null || !crew.health.IsDead;
            if (ring.enabled != show) ring.enabled = show;
            // World-space flat on the ground whatever the crew root's rotation; sized in metres.
            Transform t = ring.transform;
            t.position = transform.position + Vector3.up * Lift;
            t.rotation = Quaternion.Euler(90f, 0f, 0f);
            Vector3 s = transform.lossyScale;
            float k = Size / RingSprite.bounds.size.x;
            t.localScale = new Vector3(k / Mathf.Max(0.01f, Mathf.Abs(s.x)), k / Mathf.Max(0.01f, Mathf.Abs(s.z)), 1f);
        }

        /// <summary>Unlit sprite drawing: the customers' recolour shader with the recolour off draws texture x vertex colour.</summary>
        static Material RingMaterial
        {
            get
            {
                if (ringMaterial != null) return ringMaterial;
                Shader sh = Resources.Load<Shader>("ClosingCrewSpriteRecolor");
                if (sh == null || !sh.isSupported) return null;
                ringMaterial = new Material(sh) { name = "Crew Foot Ring", hideFlags = HideFlags.DontSave };
                ringMaterial.SetFloat("_Amount", 0f);
                return ringMaterial;
            }
        }

        /// <summary>A white band (tinted by the slot colour) with an ink #15110C edge inside and out, anti-aliased.</summary>
        static Sprite RingSprite
        {
            get
            {
                if (ringSprite != null) return ringSprite;
                const int n = 96;
                Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Crew Foot Ring", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                Color ink = new Color(0x15 / 255f, 0x11 / 255f, 0x0C / 255f, 1f);
                Color[] px = new Color[n * n];
                float half = n * 0.5f, aa = 1.5f / half;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float r = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                        // 0.62-0.96 of the radius: ink 0.62-0.70, colour 0.70-0.88, ink 0.88-0.96.
                        float a = Mathf.Clamp01((r - 0.62f) / aa) * Mathf.Clamp01((0.96f - r) / aa);
                        float colour = Mathf.Clamp01((r - 0.70f) / aa) * Mathf.Clamp01((0.88f - r) / aa);
                        Color c = Color.Lerp(ink, Color.white, colour);
                        c.a = a;
                        px[y * n + x] = c;
                    }
                tex.SetPixels(px);
                tex.Apply(false, true);
                ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
                ringSprite.name = "Crew Foot Ring";
                ringSprite.hideFlags = HideFlags.DontSave;
                return ringSprite;
            }
        }
    }
}
