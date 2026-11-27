using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Shock Rifle bolt. Distance-checked against Hittables each frame.</summary>
    public class Projectile : MonoBehaviour
    {
        public static readonly List<Projectile> All = new List<Projectile>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>
        /// LAN client: the host despawns the bolt where it hit or fizzled, so the client plays the burst here
        /// (evaluation D3). Skipped while the world is being torn down, and once the day has ended so no burst plays
        /// over the Victory or Defeat screen (N4).
        /// </summary>
        void OnDestroy()
        {
            if (Net.Simulates) return; // the host already burst it in Update
            Transform parent = transform.parent;
            GameManager gm = GameManager.Instance;
            if (parent == null || !parent.gameObject.activeInHierarchy || gm == null || gm.WorldRoot == null) return;
            if (gm.State != GameState.Playing) return;
            Vfx.ShockImpact(parent, transform.position);
            if (firedHere == 1 && NearATarget()) FeelHit(); // our own bolt despawned on a target: it hit
        }

        /// <summary>The weak green pulse when a bolt fired by a crew member played on this PC hits (LEV-22).</summary>
        public static readonly Color HitPulse = new Color(0.3f, 1f, 0.4f);

        static void FeelHit() { PostFx.Hit(HitPulse, 0.15f, 0.3f); }

        // LAN client: 1 when the bolt appeared at a crew member played on this PC, -1 when not, 0 not checked yet.
        int firedHere;

        bool FiredHere()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            CrewMember best = null;
            float bestD = 2.5f;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive) continue;
                float d = Art.FlatDistance(c.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best != null && Net.IsLocalSlot(best.slot);
        }

        /// <summary>LAN client: was the bolt on a target when the host removed it (a hit, not a fizzle)? The last
        /// snapshot can trail the hit by a little, hence the margin.</summary>
        bool NearATarget()
        {
            for (int i = 0; i < Hittable.All.Count; i++)
            {
                Hittable h = Hittable.All[i];
                if (h == null || !h.Targetable || h.team == Team.Neutral || !GameConfig.CanHit(Team.Crew, h.team)) continue;
                if (Art.FlatDistance(h.transform.position, transform.position) <= h.HitRadius + 1.2f) return true;
            }
            return false;
        }

        Vector3 direction;
        float speed = GameConfig.ProjectileSpeed;
        float damage;
        float life;
        Team team;
        CrewMember owner;

        public static Projectile Fire(Transform parent, Vector3 origin, Vector3 dir, float damage, float range, Team team, CrewMember owner)
        {
            GameObject go = Art.Empty("Projectile", parent, origin);
            Vfx.BuildShockBolt(go.transform); // Style Guide item p: green electrical energy particles
            if (parent != null) Vfx.MuzzleFlash(parent, origin);
            Projectile p = go.AddComponent<Projectile>();
            p.direction = dir.normalized;
            p.damage = damage;
            p.life = range / p.speed;
            p.team = team;
            p.owner = owner;
            return p;
        }

        void Update()
        {
            if (!Net.Simulates) // LAN client: the host moves projectiles and applies hits
            {
                if (firedHere == 0) firedHere = FiredHere() ? 1 : -1;
                return;
            }
            float step = speed * Time.deltaTime;
            transform.position += direction * step;
            life -= Time.deltaTime;
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                Hittable h = Hittable.All[i];
                if (h == null || !h.Targetable || h.team == Team.Neutral || !GameConfig.CanHit(team, h.team)) continue;
                if (Art.FlatDistance(h.transform.position, transform.position) <= h.HitRadius + 0.3f)
                {
                    h.ReceiveHit(damage, team, owner);
                    Vfx.ShockImpact(transform.parent, transform.position);
                    if (owner != null && Net.IsLocalSlot(owner.slot)) FeelHit();
                    Vfx.ReleaseShockBolt(transform); // the orb / arcs / light go back to the VFX pool
                    Destroy(gameObject);
                    return;
                }
            }
            if (life <= 0f)
            {
                Vfx.ShockImpact(transform.parent, transform.position); // fizzles out in a burst of sparks
                Vfx.ReleaseShockBolt(transform);
                Destroy(gameObject);
            }
        }
    }
}
