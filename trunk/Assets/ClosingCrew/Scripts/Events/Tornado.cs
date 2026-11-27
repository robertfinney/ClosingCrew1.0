using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// EF4 tornado: touches down near the store, wanders randomly for 30 seconds, then leaves the map.
    /// Damages everything it passes over, including the store.
    /// </summary>
    public class Tornado : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<Tornado> All = new System.Collections.Generic.List<Tornado>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public const float Lifetime = 30f;             // then it heads off the map
        public const float Radius = 3.5f;
        public const float Speed = 5f;
        public const float TickInterval = 0.5f;
        public const float TickDamage = 1f;            // to everyone in the funnel: crew, customers and enemies
        public const float StoreDamagePerSecond = 80f; // while the funnel overlaps the store

        float age;
        float tickTimer;
        Vector3 waypoint;
        Vector3 exitPoint;
        Transform funnel;

        public static Tornado Spawn(Transform parent, StoreLayout layout)
        {
            Vector3 start = new Vector3(Random.Range(-25f, 25f), 0f, -28f);
            GameObject go = Art.Empty("Tornado", parent, start);
            Tornado t = go.AddComponent<Tornado>();
            t.funnel = Art.Empty("Funnel", go.transform, start).transform;
            for (int i = 0; i < 7; i++)
            {
                float w = 1.2f + i * 0.9f;
                Art.Prim(PrimitiveType.Cylinder, "Ring", t.funnel, new Vector3(Mathf.Sin(i) * 0.3f, 0.6f + i * 1.3f, 0f), new Vector3(w, 0.6f, w), Color.Lerp(new Color(0.25f, 0.25f, 0.27f), new Color(0.5f, 0.5f, 0.52f), i / 6f), false);
            }
            t.exitPoint = new Vector3(Random.value < 0.5f ? -60f : 60f, 0f, Random.Range(-30f, 20f));
            t.PickWaypoint();
            return t;
        }

        void PickWaypoint()
        {
            waypoint = new Vector3(Random.Range(-22f, 22f), 0f, Random.Range(-28f, 18f));
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            age += dt;
            if (funnel != null) funnel.Rotate(0f, 540f * dt, 0f);
            if (!Net.Simulates) return; // LAN client: the host moves the tornado and deals its damage

            Vector3 goal = age < Lifetime ? waypoint : exitPoint;
            transform.position = Vector3.MoveTowards(transform.position, goal, Speed * dt);
            if (age < Lifetime && Art.FlatDistance(transform.position, waypoint) < 1f) PickWaypoint();
            if (age >= Lifetime && Art.FlatDistance(transform.position, exitPoint) < 1f)
            {
                GameManager.Post("The tornado has left the area.");
                Destroy(gameObject);
                return;
            }

            tickTimer -= dt;
            if (tickTimer <= 0f)
            {
                tickTimer = TickInterval;
                for (int i = Hittable.All.Count - 1; i >= 0; i--)
                {
                    if (i >= Hittable.All.Count) continue;
                    Health h = Hittable.All[i] as Health;
                    if (h == null || h.IsDead) continue;
                    if (Art.FlatDistance(h.transform.position, transform.position) <= Radius)
                        h.TakeDamage(TickDamage, null);
                }
            }

            StoreStructure store = StoreStructure.Instance;
            if (store != null)
            {
                Bounds b = store.bounds;
                b.Expand(new Vector3(Radius * 2f, 10f, Radius * 2f));
                if (b.Contains(new Vector3(transform.position.x, b.center.y, transform.position.z)))
                    store.Damage(StoreDamagePerSecond * dt);
            }
        }
    }
}
