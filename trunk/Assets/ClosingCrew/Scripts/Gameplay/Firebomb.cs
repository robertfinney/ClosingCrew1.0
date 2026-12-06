using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A thrown bottle of a flammable product (GDD Products: Vodka is "Flammable", target "Self or throwable").
    /// It flies in an arc to the aim point and shatters there, on the first enemy it reaches, or on a wall,
    /// leaving a <see cref="FirePatch"/>.
    /// </summary>
    public class ThrownBottle : MonoBehaviour
    {
        public static readonly List<ThrownBottle> All = new List<ThrownBottle>();

        Vector3 start;
        Vector3 end;
        float duration;
        float t;
        CrewMember owner;
        ProductDef product;

        public static ThrownBottle Throw(Transform parent, Vector3 from, Vector3 target, ProductDef product, CrewMember owner)
        {
            from.y = 1.2f;
            target.y = 0.1f;
            GameObject go = Art.Empty("Thrown " + product.name, parent, from);
            Art.Prim(PrimitiveType.Capsule, "Bottle", go.transform, Vector3.zero, new Vector3(0.16f, 0.2f, 0.16f), product.color, false);
            ThrownBottle b = go.AddComponent<ThrownBottle>();
            b.start = from;
            b.end = target;
            b.product = product;
            b.owner = owner;
            b.duration = Mathf.Max(0.15f, Art.FlatDistance(from, target) / GameConfig.ThrowSpeed);
            return b;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            if (!Net.Simulates) return; // LAN client: the host flies the bottle
            Vector3 before = transform.position;
            t = Mathf.Min(duration, t + Time.deltaTime);
            float k = t / duration;
            Vector3 p = Vector3.Lerp(start, end, k);
            p.y += Mathf.Sin(k * Mathf.PI) * GameConfig.ThrowArcHeight;
            transform.position = p;
            transform.Rotate(0f, 0f, 720f * Time.deltaTime);

            // Walls stop the bottle where it hits them.
            Vector3 step = p - before;
            RaycastHit hit;
            if (step.sqrMagnitude > 1e-6f && Physics.Raycast(before, step.normalized, out hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && (owner == null || !hit.transform.IsChildOf(owner.transform)))
            {
                Shatter(hit.point - step.normalized * 0.2f);
                return;
            }

            // Smash on the first enemy in the way.
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                Hittable h = Hittable.All[i];
                if (h == null || !h.Targetable || h.team != Team.Enemy) continue;
                if (Art.FlatDistance(h.transform.position, p) <= h.HitRadius + 0.2f) { Shatter(p); return; }
            }

            if (t >= duration) Shatter(end);
        }

        void Shatter(Vector3 at)
        {
            GameManager gm = GameManager.Instance;
            FirePatch.Ignite(gm != null ? gm.WorldRoot : transform.parent, at, owner, true, product != null ? product.fireScale : 1f, product != null ? product.name : "Vodka");
            Sfx.Play(SfxId.Hit, 0.9f);
            enabled = false;
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Burning spilled liquor. Every tick it damages each enemy standing in it, credited to the thrower
    /// for XP. It uses crew attack rules (<see cref="GameConfig.CanHit"/>), so crew and customers don't burn.
    /// </summary>
    public class FirePatch : MonoBehaviour
    {
        public static readonly List<FirePatch> All = new List<FirePatch>();

        public CrewMember owner;
        public float radius = GameConfig.FireRadius;
        public float remaining = GameConfig.FireDuration;
        float tick;
        ParticleSystem[] particles;
        Light glow;

        public static FirePatch Ignite(Transform parent, Vector3 at, CrewMember owner, bool announce = true, float scale = 1f, string what = "Vodka")
        {
            at.y = GroundHeight(at); // on the walkable surface (the parking lot sits above y = 0), so no flame starts under the ground
            GameObject go = Art.Empty("Fire", parent, at);
            FirePatch f = go.AddComponent<FirePatch>();
            f.owner = owner;
            f.radius *= scale;     // a Molotov burns wider and longer than a thrown Vodka bottle
            f.remaining *= scale;
            float d = f.radius * 2f;
            // A scorched, glowing spill under animated 2D flipbook flames (Style Guide item q: no 3D flame boxes).
            ScorchDecal(go.transform, d);
            f.particles = Vfx.BuildFire(go.transform, f.radius);
            if (!Vfx.Mobile) // R2 / A47: no extra light per fire on Mobile (the scorch decal and flames still glow)
            {
                GameObject lightGo = Art.Empty("Glow", go.transform, at + Vector3.up * 1.5f);
                f.glow = lightGo.AddComponent<Light>();
                f.glow.type = LightType.Point;
                f.glow.color = new Color(1f, 0.55f, 0.2f);
                f.glow.range = f.radius * 3f;
                f.glow.intensity = 3f;
            }
            if (announce) GameManager.Post((owner != null ? owner.DisplayName : "Someone") + "'s " + what + " bursts into flames!");
            return f;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>
        /// The fire's look with no fire logic (no damage, no light, not in <see cref="All"/>), for
        /// <see cref="ShaderWarmup"/>: the scorch decal and the flame and ember systems.
        /// </summary>
        public static void WarmUpVisuals(Transform at)
        {
            ScorchDecal(at, 2f);
            Vfx.BuildFire(at, 1f);
        }

        static Material[] scorch;

        /// <summary>A flat scorch-and-spill stain on the floor under the flames (evaluation D10), one of four frames.</summary>
        public static void ScorchDecal(Transform fire, float diameter)
        {
            if (scorch == null)
            {
                scorch = new Material[4];
                Texture2D sheet = Resources.Load<Texture2D>("scorch_decal");
                Shader sh = Resources.Load<Shader>("ClosingCrewParticleAlpha");
                for (int i = 0; i < 4 && sh != null; i++)
                {
                    Material m = new Material(sh) { name = "Scorch " + i, hideFlags = HideFlags.DontSave };
                    m.SetTexture("_MainTex", sheet != null ? sheet : (Texture)UiSkin.Soft);
                    if (sheet != null) { m.mainTextureScale = new Vector2(0.5f, 0.5f); m.mainTextureOffset = new Vector2((i % 2) * 0.5f, (i / 2) * 0.5f); }
                    m.SetFloat("_Boost", 1.4f);
                    // A ground decal: drawn before every other transparent (the flames, embers, sprites), so the fire
                    // never sinks under its own scorch mark however the camera distances sort them.
                    m.renderQueue = ScorchRenderQueue;
                    scorch[i] = m;
                }
            }
            GameObject g = new GameObject("Scorch");
            g.transform.SetParent(fire, false);
            g.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            g.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            g.transform.localScale = new Vector3(diameter * 1.15f, diameter * 1.15f, 1f);
            g.AddComponent<MeshFilter>().sharedMesh = FlatQuad.Mesh;
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = scorch[Random.Range(0, 4)];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = ScorchSortingOrder;
        }

        /// <summary>
        /// The top of the visible ground under a point: the highest static surface a ray down from above hits (the
        /// voxel lot, the sidewalk, the store floor), skipping characters, loot and anything thrown or moving. The
        /// NavMesh is baked a little below the voxel surface, so it would sink the fire's flames into the ground.
        /// </summary>
        public static float GroundHeight(Vector3 p)
        {
            float best = float.NegativeInfinity;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, p.y + 3f, p.z), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
            {
                Collider c = h.collider;
                if (c == null || c.attachedRigidbody != null || c is CharacterController) continue;
                if (c.GetComponentInParent<Hittable>() != null || c.GetComponentInParent<CrewMember>() != null || c.GetComponentInParent<LootDrop>() != null) continue;
                if (c.GetComponentInParent<ShoppingCart>() != null || c.GetComponentInParent<UBoatCart>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (!float.IsNegativeInfinity(best)) return best;
            UnityEngine.AI.NavMeshHit nav;
            if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x, p.y + 1f, p.z), out nav, 3f, UnityEngine.AI.NavMesh.AllAreas)) return nav.position.y;
            return 0f;
        }

        /// <summary>The scorch decal draws first among transparents (Transparent - 50) and below them in sorting order.</summary>
        public const int ScorchRenderQueue = 2950;
        public const int ScorchSortingOrder = -10;
        /// <summary>The flames and embers always draw over the scorch.</summary>
        public const int FlameSortingOrder = 10;

        public bool Contains(Vector3 p) { return Art.FlatDistance(p, transform.position) <= radius; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Net.Simulates) // LAN client: the host burns enemies and sends the time remaining
            {
                remaining -= dt;
                tick -= dt;
                if (tick <= 0f)
                {
                    tick += GameConfig.FireTick;
                    Burn(GameConfig.FireDamagePerSecond * GameConfig.FireTick);
                }
            }

            float fade = Mathf.Clamp01(remaining / 1f);
            if (particles != null)
                for (int i = 0; i < particles.Length; i++)
                {
                    if (particles[i] == null) continue;
                    ParticleSystem.EmissionModule e = particles[i].emission;
                    e.rateOverTimeMultiplier = (i == 0 ? 16f : 12f) * fade; // the fire thins out as it burns down
                }
            if (glow != null) glow.intensity = (2.5f + Mathf.PerlinNoise(Time.time * 8f, 0f)) * fade;

            if (remaining <= 0f && Net.Simulates)
            {
                enabled = false;
                Destroy(gameObject);
            }
        }

        void Burn(float damage)
        {
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                if (i >= Hittable.All.Count) continue;
                Hittable h = Hittable.All[i];
                if (h == null || !h.Targetable || h.team == Team.Neutral || !GameConfig.CanHit(Team.Crew, h.team)) continue;
                if (Art.FlatDistance(h.transform.position, transform.position) > radius + h.HitRadius * 0.5f) continue;
                h.ReceiveHit(damage, Team.Crew, owner);
            }
        }
    }
}
