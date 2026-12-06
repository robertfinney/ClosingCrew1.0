using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>How a projectile looks: the Shock Rifle's bolt, a bullet or pellet, an arrow or bolt, a rocket, a
    /// spinning knife, or a lobbed rotten avocado.</summary>
    public enum ProjectileStyle : byte { Shock, Bullet, Pellet, Arrow, Bolt, Rocket, Knife, Avocado }

    /// <summary>Shots from ranged weapons. Distance-checked against Hittables each frame; rockets and avocados burst.</summary>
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
            bool hit = NearATarget();
            if (Style == ProjectileStyle.Rocket || Style == ProjectileStyle.Avocado)
            {
                FlamePuff.Blast(parent, transform.position, Style == ProjectileStyle.Rocket ? 3.5f : 2.2f, Style == ProjectileStyle.Rocket ? new Color(1f, 0.55f, 0.15f) : new Color(0.45f, 0.55f, 0.15f));
                ScreenShake.Add(BlastShake(Style)); // A30: the blast shakes every PC's view, as on the host
            }
            else if (Style == ProjectileStyle.Shock) Vfx.ShockImpact(parent, transform.position);
            else if (hit && SparksOnHit(Style) && TakeSpark()) Vfx.HitSpark(parent, transform.position, true); // A12, as on the host
            if (firedHere == 1 && hit) FeelHit(Style); // our own shot despawned on a target: it hit
        }

        /// <summary>The weak green pulse when a bolt fired by a crew member played on this PC hits (LEV-22).</summary>
        public static readonly Color HitPulse = new Color(0.3f, 1f, 0.4f);
        /// <summary>A5 / A12: the warm pulse when any other shot fired on this PC hits (green is the shock rifle's alone).</summary>
        public static readonly Color HitPulseWarm = new Color(1f, 0.66f, 0.3f);

        /// <summary>A12: the shooter's feel of a landed shot: a short pulse and a small shake (a full shotgun spread sums to a firm kick).</summary>
        static void FeelHit(ProjectileStyle style)
        {
            PostFx.Hit(style == ProjectileStyle.Shock ? HitPulse : HitPulseWarm, 0.15f, 0.3f);
            if (style != ProjectileStyle.Shock) ScreenShake.Add(ScreenShake.ShotHit);
        }

        /// <summary>A12: styles whose landed hit throws the inked hit spark (the shock bolt has its own burst, blasts their flash).</summary>
        public static bool SparksOnHit(ProjectileStyle style)
        {
            return style == ProjectileStyle.Bullet || style == ProjectileStyle.Pellet || style == ProjectileStyle.Arrow
                || style == ProjectileStyle.Bolt || style == ProjectileStyle.Knife;
        }

        /// <summary>A30: screen-shake trauma of a blast: a rocket 0.8 (about 0.22 units), a rotten avocado 0.25.</summary>
        public static float BlastShake(ProjectileStyle style)
        {
            return style == ProjectileStyle.Rocket ? ScreenShake.Rocket : style == ProjectileStyle.Avocado ? ScreenShake.Avocado : 0f;
        }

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
        float explodeRadius, explodeDamage;
        public ProjectileStyle Style { get; private set; }
        Transform look;

        public static ProjectileStyle StyleFor(WeaponDef w)
        {
            switch (w.cls)
            {
                case WeaponClass.Launcher: return ProjectileStyle.Rocket;
                case WeaponClass.Bow: return w.ammo == AmmoKind.Bolts ? ProjectileStyle.Bolt : ProjectileStyle.Arrow;
                case WeaponClass.Thrown: return w.ammo == AmmoKind.Avocados ? ProjectileStyle.Avocado : ProjectileStyle.Knife;
                case WeaponClass.Gun: return w.ammo == AmmoKind.None ? ProjectileStyle.Shock : w.pellets > 1 ? ProjectileStyle.Pellet : ProjectileStyle.Bullet;
            }
            return ProjectileStyle.Shock;
        }

        public static Projectile Fire(Transform parent, Vector3 origin, Vector3 dir, float damage, float range, Team team, CrewMember owner)
        {
            return Fire(parent, origin, dir, damage, range, team, owner, ProjectileStyle.Shock, 0f, 0f, 0f);
        }

        public static Projectile Fire(Transform parent, Vector3 origin, Vector3 dir, float damage, float range, Team team, CrewMember owner,
                                      ProjectileStyle style, float speed, float explodeRadius, float explodeDamage)
        {
            return Fire(parent, origin, dir, damage, range, team, owner, style, speed, explodeRadius, explodeDamage, origin);
        }

        /// <summary>
        /// LAN client: a crew member's shot from the host's snapshot (NetEntities). R2 / D19: the snapshot first shows
        /// it a little way down its flight, so its muzzle flash goes to the shooter's muzzle (the crew member just behind
        /// it on its line, <see cref="ReplicaOwner"/>), as on the host; with no such crew member, where it appeared.
        /// </summary>
        public static Projectile FireReplica(Transform parent, Vector3 at, Vector3 dir, ProjectileStyle style)
        {
            CrewMember shooter = ReplicaOwner(at, dir);
            return Fire(parent, at, dir, 0f, 1f, Team.Crew, shooter, style, 0f, 0f, 0f, shooter != null ? shooter.MuzzlePoint : at);
        }

        /// <summary>How far behind its first snapshot position a replicated shot still looks for its shooter (the
        /// fastest shot's flight over a snapshot or two), and how far to the side of its line.</summary>
        public const float ReplicaOwnerBack = 12f, ReplicaOwnerSide = 1f;

        /// <summary>The living crew member whose muzzle lies on the shot's line, behind it, nearest the line.</summary>
        public static CrewMember ReplicaOwner(Vector3 at, Vector3 dir)
        {
            GameManager gm = GameManager.Instance;
            dir.y = 0f;
            if (gm == null || dir.sqrMagnitude < 1e-6f) return null;
            dir.Normalize();
            CrewMember best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive) continue;
                Vector3 back = at - c.MuzzlePoint;
                back.y = 0f;
                float along = Vector3.Dot(back, dir);
                if (along < -0.5f || along > ReplicaOwnerBack) continue;
                float side = (back - dir * along).magnitude;
                if (side > ReplicaOwnerSide) continue;
                float score = side + along * 0.05f;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        // ---------------------------------------------------------------- shotgun volleys (R2 / D18)

        /// <summary>R2 / D18: hit sparks one shotgun shot throws at most (from its first pellets to land).</summary>
        public const int VolleySparks = 3;

        /// <summary>The pellets of one shot: fired in one frame by one crew member (host), or arriving in one snapshot
        /// (LAN client), so every PC groups them the same way.</summary>
        sealed class Volley { public int sparks; }

        static Volley volley;
        static int volleyFrame = -1;
        static CrewMember volleyOwner;
        Volley shot;

        /// <summary>A pellet of a new shot starts a volley (true: it gets the shot's one muzzle flash); the rest of the
        /// shot join it.</summary>
        static bool StartsVolley(Projectile p, CrewMember owner)
        {
            bool fresh = volley == null || volleyFrame != Time.frameCount || volleyOwner != owner;
            if (fresh) { volley = new Volley(); volleyFrame = Time.frameCount; volleyOwner = owner; }
            p.shot = volley;
            return fresh;
        }

        /// <summary>A hit spark for this shot's landed hit: always, except past a shotgun volley's first <see cref="VolleySparks"/>.</summary>
        bool TakeSpark()
        {
            return shot == null || shot.sparks++ < VolleySparks;
        }

        static Projectile Fire(Transform parent, Vector3 origin, Vector3 dir, float damage, float range, Team team, CrewMember owner,
                               ProjectileStyle style, float speed, float explodeRadius, float explodeDamage, Vector3 flashAt)
        {
            GameObject go = Art.Empty("Projectile", parent, origin);
            Projectile p = go.AddComponent<Projectile>();
            p.Style = style;
            if (style == ProjectileStyle.Shock) Vfx.BuildShockBolt(go.transform); // Style Guide item p: green electrical energy particles
            else p.look = BuildLook(go.transform, style, dir);
            // A5: green for the shock rifle only, warm for every other gun, none for bows and throws.
            // R2 / D18: one flash (and one flash light) per shotgun shot, not one per pellet (it was 8 of each).
            bool flash = style != ProjectileStyle.Pellet || StartsVolley(p, owner);
            if (parent != null && flash) Vfx.MuzzleFlash(parent, flashAt, style);
            p.direction = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            if (speed > 0f) p.speed = speed;
            p.damage = damage;
            p.life = range / p.speed;
            p.team = team;
            p.owner = owner;
            p.explodeRadius = explodeRadius;
            p.explodeDamage = explodeDamage;
            go.transform.rotation = Quaternion.LookRotation(p.direction);
            return p;
        }

        /// <summary>The projectile's sprite (LEV-65: Item Generator Pipeline proj_&lt;Style&gt;, facing the camera and
        /// pointing along the flight; knives and avocados tumble, rockets trail smoke), or a placeholder shape when the
        /// ItemLibrary has no sprite for it.</summary>
        static Transform BuildLook(Transform t, ProjectileStyle style, Vector3 dir)
        {
            float spin = style == ProjectileStyle.Knife ? -900f : style == ProjectileStyle.Avocado ? -420f : 0f;
            ProjectileCard card = ProjectileCard.Build(t, ItemSprites.ProjectileSprite(style), dir, spin, style == ProjectileStyle.Rocket ? 0.05f : 0f);
            if (card != null) return card.transform;
            switch (style)
            {
                case ProjectileStyle.Bullet: return Art.Box("Bullet", t, Vector3.zero, new Vector3(0.06f, 0.06f, 0.35f), new Color(1f, 0.85f, 0.4f), false).transform;
                case ProjectileStyle.Pellet: return Art.Box("Pellet", t, Vector3.zero, new Vector3(0.05f, 0.05f, 0.18f), new Color(1f, 0.8f, 0.35f), false).transform;
                case ProjectileStyle.Arrow: return Art.Box("Arrow", t, Vector3.zero, new Vector3(0.04f, 0.04f, 0.8f), new Color(0.55f, 0.38f, 0.2f), false).transform;
                case ProjectileStyle.Bolt: return Art.Box("Bolt", t, Vector3.zero, new Vector3(0.05f, 0.05f, 0.5f), new Color(0.4f, 0.3f, 0.2f), false).transform;
                case ProjectileStyle.Rocket: return Art.Box("Rocket", t, Vector3.zero, new Vector3(0.16f, 0.16f, 0.6f), new Color(0.35f, 0.4f, 0.25f), false).transform;
                case ProjectileStyle.Knife: return Art.Box("Knife", t, Vector3.zero, new Vector3(0.05f, 0.02f, 0.35f), new Color(0.8f, 0.82f, 0.86f), false).transform;
                case ProjectileStyle.Avocado: return Art.Prim(PrimitiveType.Sphere, "Avocado", t, Vector3.zero, new Vector3(0.28f, 0.22f, 0.34f), new Color(0.25f, 0.33f, 0.1f), false).transform;
            }
            return null;
        }

        /// <summary>Rockets and rotten avocados: damage to every enemy in the radius, a flash and a bang.</summary>
        void Explode()
        {
            Vector3 at = transform.position;
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                if (i >= Hittable.All.Count) continue;
                Hittable h = Hittable.All[i];
                if (h == null || !h.Targetable || h.team == Team.Neutral || !GameConfig.CanHit(team, h.team)) continue;
                if (Art.FlatDistance(h.transform.position, at) <= explodeRadius + h.HitRadius) h.ReceiveHit(explodeDamage, team, owner);
            }
            bool rocket = Style == ProjectileStyle.Rocket;
            FlamePuff.Blast(transform.parent, at, explodeRadius, rocket ? new Color(1f, 0.55f, 0.15f) : new Color(0.45f, 0.55f, 0.15f));
            Sfx.Play(rocket ? SfxId.Explosion : SfxId.Splat, rocket ? 0.9f : 0.7f);
            ScreenShake.Add(BlastShake(Style)); // A30 (a rocket was 0.5: about 0.09 units, too weak)
        }

        void Update()
        {
            if (!Net.Simulates) // LAN client: the host moves projectiles and applies hits
            {
                if (firedHere == 0) firedHere = owner != null ? (Net.IsLocalSlot(owner.slot) ? 1 : -1) : FiredHere() ? 1 : -1;
                return;
            }
            float step = speed * Time.deltaTime;
            transform.position += direction * step;
            life -= Time.deltaTime;
            if (look != null && (Style == ProjectileStyle.Knife || Style == ProjectileStyle.Avocado)) look.Rotate(720f * Time.deltaTime, 0f, 0f, Space.Self);
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                Hittable h = Hittable.All[i];
                if (h == null || !h.Targetable || h.team == Team.Neutral || !GameConfig.CanHit(team, h.team)) continue;
                if (Art.FlatDistance(h.transform.position, transform.position) <= h.HitRadius + 0.3f)
                {
                    h.ReceiveHit(damage, team, owner);
                    if (explodeRadius > 0f) Explode();
                    else if (Style == ProjectileStyle.Shock) Vfx.ShockImpact(transform.parent, transform.position);
                    else if (SparksOnHit(Style) && TakeSpark()) Vfx.HitSpark(transform.parent, transform.position, true); // A12
                    if (owner != null && Net.IsLocalSlot(owner.slot)) FeelHit(Style);
                    if (Style == ProjectileStyle.Shock) Vfx.ReleaseShockBolt(transform); // the orb / arcs / light go back to the VFX pool
                    Destroy(gameObject);
                    return;
                }
            }
            if (life <= 0f)
            {
                if (explodeRadius > 0f) Explode(); // a rocket or avocado bursts where it lands
                else if (Style == ProjectileStyle.Shock) Vfx.ShockImpact(transform.parent, transform.position); // fizzles out in a burst of sparks
                if (Style == ProjectileStyle.Shock) Vfx.ReleaseShockBolt(transform);
                Destroy(gameObject);
            }
        }
    }
}
