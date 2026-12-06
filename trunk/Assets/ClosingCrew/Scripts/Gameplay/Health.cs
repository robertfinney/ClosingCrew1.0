using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Health for crew members, customers and enemies. Supports temporary health (alcohol products)
    /// and armor damage reduction.
    /// </summary>
    public class Health : Hittable
    {
        public float max = 10f;
        public float current = 10f;
        public float temp;
        public float damageReduction;
        /// <summary>Damage taken is multiplied by this (a stunned boss takes extra damage).</summary>
        public float damageTakenMultiplier = 1f;
        /// <summary>How far from the centre an attack still connects (a boss is hit at its body radius, not 0.5).</summary>
        public float hitRadius = 0.5f;
        public bool invulnerable;
        public Transform visual;

        float tempExpire;
        float punch;

        public event System.Action<Health, CrewMember> Died;
        /// <summary>Raised after damage is applied (amount actually taken, after armor and temp health).</summary>
        public event System.Action<Health, float> Damaged;

        public bool IsDead { get { return current <= 0f; } }
        public override bool Targetable { get { return !IsDead; } }
        public override float HitRadius { get { return hitRadius; } }

        public void Init(float maxHealth)
        {
            max = maxHealth;
            current = maxHealth;
            temp = 0f;
        }

        public override void ReceiveHit(float damage, Team attackerTeam, CrewMember attacker)
        {
            if (!GameConfig.CanHit(attackerTeam, team)) return;
            TakeDamage(damage, attacker);
        }

        CrewMember crew;

        public void TakeDamage(float damage, CrewMember attacker)
        {
            if (IsDead || invulnerable || damage <= 0f) return;
            damage *= 1f - Mathf.Clamp01(damageReduction);
            damage *= Mathf.Max(0f, damageTakenMultiplier);
            if (temp > 0f)
            {
                float absorbed = Mathf.Min(temp, damage);
                temp -= absorbed;
                damage -= absorbed;
            }
            current -= damage;
            punch = 0.15f;
            FeelHit(damage);
            if (Damaged != null) Damaged(this, damage);
            HitFx(current <= 0f);
            Sfx.Play(SfxId.Hit, 0.5f);
            if (current <= 0f)
            {
                current = 0f;
                if (Died != null) Died(this, attacker);
            }
        }

        /// <summary>
        /// LAN client: health as the host sends it. A drop punches and flashes the body like a hit here would,
        /// but no damage logic runs (the host already did that).
        /// </summary>
        public void SetReplicated(float cur, float maxHealth, float tempHealth, bool isInvulnerable)
        {
            float before = current + temp;
            max = maxHealth;
            current = cur;
            temp = tempHealth;
            invulnerable = isInvulnerable;
            float lost = before - (cur + tempHealth);
            if (lost > 0.001f)
            {
                punch = 0.15f;
                FeelHit(lost); // LAN clients feel their own crew's hits too (evaluation D2)
                if (Damaged != null) Damaged(this, lost);
                HitFx(cur <= 0f);
            }
        }

        /// <summary>A12: how far past a melee weapon's reach a swing still counts as the one that landed (LAN snapshots trail).</summary>
        public const float MeleeReachSlack = 0.6f;
        /// <summary>A12: an enemy this close (plus its hit radius) is taken to be the one that hurt a crew member.</summary>
        public const float EnemyReach = 2.4f;

        /// <summary>
        /// A12: the feedback of a landed hit, run from the damage itself so the host and every LAN client play the
        /// same thing (clients only see the health drop, never the swing's hit test):
        /// - an enemy hurt while a crew member swings a melee weapon at it: an inked hit spark between them, the
        ///   attacker's own hit-stop (40 ms, 70 ms on a kill) and, on the attacker's PC, a 0.12 shake;
        /// - a crew member (or customer) hurt with an enemy at arm's length: a hit spark at the body.
        /// Shots throw their own spark at the projectile (Projectile), so a ranged hit is not doubled here.
        /// Hit-stop is per Animator, never Time.timeScale (LAN- and WebGL-safe).
        /// </summary>
        void HitFx(bool killed)
        {
            if (team == Team.Neutral) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            Transform world = gm.WorldRoot != null ? gm.WorldRoot : transform.parent;
            Vector3 at = transform.position + Vector3.up * 0.9f;
            if (team == Team.Enemy)
            {
                CrewMember striker = MeleeStriker(gm);
                if (striker == null) return;
                Vector3 to = striker.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) at += to.normalized * Mathf.Min(hitRadius, to.magnitude) * 0.6f;
                Vfx.HitSpark(world, at, true);
                if (striker.Body != null && striker.Body.rig != null)
                    striker.Body.rig.HitStop(killed ? CharacterRig.KillHitStopTime : CharacterRig.AttackerHitStopTime);
                if (Net.IsLocalSlot(striker.slot)) ScreenShake.Add(ScreenShake.MeleeHit);
                return;
            }
            Enemy near = NearestEnemy();
            if (near == null) return;
            Vector3 from = near.transform.position - transform.position;
            from.y = 0f;
            if (from.sqrMagnitude > 1e-4f) at += from.normalized * hitRadius * 0.6f;
            Vfx.HitSpark(world, at, true);
        }

        /// <summary>A12: the crew member whose melee swing just landed on this body, or null (a shot, a fire, a trap).
        /// LAN clients get IsSwinging in the same snapshot as the health drop.</summary>
        CrewMember MeleeStriker(GameManager gm)
        {
            CrewMember best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive || !c.IsSwinging) continue;
                WeaponDef w = c.CurrentWeapon;
                if (w == null || w.ranged || w.cls == WeaponClass.Flame) continue;
                float d = Art.FlatDistance(c.transform.position, transform.position);
                if (d > w.range + hitRadius + MeleeReachSlack || d >= bestD) continue;
                bestD = d;
                best = c;
            }
            return best;
        }

        Enemy NearestEnemy()
        {
            Enemy best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || !e.IsAlive) continue;
                Health eh = e.GetComponent<Health>();
                float d = Art.FlatDistance(e.transform.position, transform.position);
                if (d > EnemyReach + hitRadius + (eh != null ? eh.hitRadius : 0.5f) || d >= bestD) continue;
                bestD = d;
                best = e;
            }
            return best;
        }

        /// <summary>The red pulse and screen shake when a crew member played on this PC is hurt (host or LAN client).</summary>
        void FeelHit(float damage)
        {
            if (team != Team.Crew) return;
            if (crew == null) crew = GetComponent<CrewMember>();
            if (crew == null || !Net.IsLocalSlot(crew.slot)) return;
            float k = Mathf.Clamp01(damage / Mathf.Max(1f, max * 0.25f));
            PostFx.Hit(new Color(0.8f, 0.05f, 0.05f), 0.25f + 0.35f * k, 0.35f);
            ScreenShake.Add(0.2f + 0.3f * k);
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            current = Mathf.Min(max, current + amount);
        }

        public void AddTemp(float amount, float duration)
        {
            if (IsDead) return;
            temp = Mathf.Max(temp, amount);
            tempExpire = Time.time + duration;
        }

        void Update()
        {
            if (temp > 0f && Time.time >= tempExpire && Net.Simulates) temp = 0f; // LAN client: temp health comes from the host
            if (visual != null)
            {
                if (punch > 0f)
                {
                    punch -= Time.deltaTime;
                    float s = 1f + Mathf.Max(0f, punch) * 1.5f;
                    visual.localScale = new Vector3(s, 1f / s, s);
                }
                else if (visual.localScale != Vector3.one && !IsDead)
                {
                    visual.localScale = Vector3.one;
                }
            }
        }
    }
}
