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
            FirePatch.Ignite(gm != null ? gm.WorldRoot : transform.parent, at, owner);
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
        Transform[] flames;
        Light glow;

        public static FirePatch Ignite(Transform parent, Vector3 at, CrewMember owner, bool announce = true)
        {
            at.y = 0f;
            GameObject go = Art.Empty("Fire", parent, at);
            FirePatch f = go.AddComponent<FirePatch>();
            f.owner = owner;
            float d = f.radius * 2f;
            Art.Prim(PrimitiveType.Cylinder, "Spill", go.transform, Vector3.up * 0.03f, new Vector3(d, 0.02f, d), new Color(0.95f, 0.35f, 0.05f), false);
            f.flames = new Transform[7];
            for (int i = 0; i < f.flames.Length; i++)
            {
                float a = i * Mathf.PI * 2f / f.flames.Length;
                float r = i == 0 ? 0f : f.radius * 0.55f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0.4f, Mathf.Sin(a) * r);
                Color c = i % 2 == 0 ? new Color(1f, 0.55f, 0.1f) : new Color(1f, 0.85f, 0.2f);
                f.flames[i] = Art.Box("Flame", go.transform, p, new Vector3(0.35f, 0.8f, 0.35f), c, false).transform;
            }
            GameObject lightGo = Art.Empty("Glow", go.transform, at + Vector3.up * 1.5f);
            f.glow = lightGo.AddComponent<Light>();
            f.glow.type = LightType.Point;
            f.glow.color = new Color(1f, 0.55f, 0.2f);
            f.glow.range = f.radius * 3f;
            f.glow.intensity = 3f;
            if (announce) GameManager.Post((owner != null ? owner.DisplayName : "Someone") + "'s Vodka bursts into flames!");
            return f;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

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
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                float h = (0.5f + 0.5f * Mathf.PerlinNoise(Time.time * 6f, i * 3.7f)) * fade;
                flames[i].localScale = new Vector3(0.35f * fade, 0.3f + h, 0.35f * fade);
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
