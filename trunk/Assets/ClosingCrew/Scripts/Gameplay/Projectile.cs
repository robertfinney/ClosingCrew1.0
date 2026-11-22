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

        Vector3 direction;
        float speed = 20f;
        float damage;
        float life;
        Team team;
        CrewMember owner;

        public static Projectile Fire(Transform parent, Vector3 origin, Vector3 dir, float damage, float range, Team team, CrewMember owner)
        {
            GameObject go = Art.Empty("Projectile", parent, origin);
            Vfx.BuildShockBolt(go.transform); // Style Guide item p: green electrical energy particles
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
            if (!Net.Simulates) return; // LAN client: the host moves projectiles and applies hits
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
                    Destroy(gameObject);
                    return;
                }
            }
            if (life <= 0f)
            {
                Vfx.ShockImpact(transform.parent, transform.position); // fizzles out in a burst of sparks
                Destroy(gameObject);
            }
        }
    }
}
