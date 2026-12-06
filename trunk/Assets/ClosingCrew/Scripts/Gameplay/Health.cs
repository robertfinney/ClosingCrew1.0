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
            hitByEnemy = attackerTeam == Team.Enemy;
            TakeDamage(damage, attacker);
            hitByEnemy = false;
        }

        /// <summary>
        /// R2 / D4: a crew member's melee swing landing on this body (host). Only this hit plays the melee feedback
        /// (spark, the striker's hit-stop and shake); a shot, a fire tick or a blast no longer gets it by guesswork.
        /// The hit is handed to the striker (CrewMember.NoteMeleeHit), which plays it and sends it to LAN clients.
        /// </summary>
        public void ReceiveMeleeHit(float damage, CrewMember striker)
        {
            if (!GameConfig.CanHit(Team.Crew, team)) return;
            meleeStriker = striker;
            TakeDamage(damage, striker);
            meleeStriker = null;
        }

        CrewMember crew;
        // Set only for the length of one ReceiveHit / ReceiveMeleeHit call (host): what dealt the damage.
        CrewMember meleeStriker;
        bool hitByEnemy;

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
            HitFx(current <= 0f, false);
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
                HitFx(cur <= 0f, true);
            }
        }

        /// <summary>A12: an enemy this close (plus its hit radius) is taken to be the one that hurt a crew member.</summary>
        public const float EnemyReach = 2.4f;
        /// <summary>LAN client: an enemy whose attack started this long ago can still be the one whose blow landed
        /// (the longest hitDelay plus snapshot lag).</summary>
        public const float EnemyBlowWindow = 1.2f;

        /// <summary>
        /// A12: the feedback of a landed hit, run from the damage itself:
        /// - R2 / D4: a crew member's melee swing (only <see cref="ReceiveMeleeHit"/>, never a guess): the spark point
        ///   goes to the striker, which plays the swing's feedback once (CrewMember.PlayMeleeHitFx) and sends it to LAN
        ///   clients in its snapshot. Clients no longer read it from the health drop, so a shot, fire tick or blast on
        ///   an enemy next to a swinging crew member gets none.
        /// - a crew member (or customer) hurt by an enemy's blow: a hit spark at the body, on the side of the nearest
        ///   enemy. The host knows the blow came from an enemy (Team.Enemy); a LAN client takes it from an enemy at
        ///   arm's length whose attack started within <see cref="EnemyBlowWindow"/> (Enemy.LastAttackTime).
        /// Shots throw their own spark at the projectile (Projectile), so a ranged hit is not doubled here.
        /// </summary>
        void HitFx(bool killed, bool replicated)
        {
            if (team == Team.Neutral) return;
            if (meleeStriker != null)
            {
                meleeStriker.NoteMeleeHit(MeleeSparkPoint(meleeStriker.transform.position), killed);
                return;
            }
            if (team == Team.Enemy || (!replicated && !hitByEnemy)) return;
            Enemy near = NearestEnemy(replicated);
            if (near == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            Vector3 p = transform.position + Vector3.up * 0.9f;
            Vector3 from = near.transform.position - transform.position;
            from.y = 0f;
            if (from.sqrMagnitude > 1e-4f) p += from.normalized * hitRadius * 0.6f;
            Vfx.HitSpark(gm.WorldRoot != null ? gm.WorldRoot : transform.parent, p, true);
        }

        /// <summary>Where a melee spark flies: chest high, on this body's edge toward the striker.</summary>
        Vector3 MeleeSparkPoint(Vector3 strikerPos)
        {
            Vector3 at = transform.position + Vector3.up * 0.9f;
            Vector3 to = strikerPos - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-4f) at += to.normalized * Mathf.Min(hitRadius, to.magnitude) * 0.6f;
            return at;
        }

        /// <summary>The nearest living enemy at arm's length (LAN client: only one whose attack just started).</summary>
        Enemy NearestEnemy(bool recentAttackOnly)
        {
            Enemy best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || !e.IsAlive) continue;
                if (recentAttackOnly && Time.time - e.LastAttackTime > EnemyBlowWindow) continue;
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
