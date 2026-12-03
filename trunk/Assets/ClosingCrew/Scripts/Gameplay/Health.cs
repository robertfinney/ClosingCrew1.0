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
            }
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
