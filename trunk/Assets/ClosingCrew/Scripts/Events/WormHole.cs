using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Giant Worms: the ground splits into a crater of broken asphalt and earth, giant worms (the Enemy Generator
    /// Pipeline's worm prefabs) burst out of it one after another, and the hole caves back in. The worms stay and hunt
    /// (<see cref="GameConfig.GiantWorm"/>).
    ///
    /// Same timing model as <see cref="HellPortal"/>: it grows open and shrinks shut through its root scale, which LAN
    /// snapshots already carry, so a client sees the same hole open and close. While worms are coming up the rubble
    /// heaves.
    /// </summary>
    public class WormHole : MonoBehaviour
    {
        public static readonly List<WormHole> All = new List<WormHole>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public const float Radius = 1.8f;
        public const float OpenTime = 1.2f;
        public const float SpawnInterval = 1f;
        public const float LingerTime = 2.5f;
        public const float CloseTime = 1.2f;
        const int Chunks = 12;

        /// <summary>Worms still waiting to come up (host).</summary>
        public int WormsLeft { get { return wormsLeft; } }
        /// <summary>Hole age when its last worm came up (host; tests).</summary>
        public float LastSpawnAge { get { return lastSpawnAge; } }
        /// <summary>Hole age when it started to cave in, or -1 while open (host; tests).</summary>
        public float CloseStartAge { get; private set; } = -1f;
        /// <summary>Worms this hole released (host; tests).</summary>
        public readonly List<Enemy> Released = new List<Enemy>();

        int wormsLeft;
        float age;
        float spawnTimer;
        float closeTimer = -1f;
        float lastSpawnAge;
        float heave;
        readonly List<Transform> chunks = new List<Transform>();
        readonly List<Vector3> chunkRest = new List<Vector3>();

        /// <param name="worms">How many worms come up (0 on a LAN client: the host spawns them).</param>
        public static WormHole Spawn(Transform parent, Vector3 at, int worms)
        {
            at.y = 0f;
            GameObject go = Art.Empty("WormHole", parent, at);
            WormHole h = go.AddComponent<WormHole>();
            h.wormsLeft = Mathf.Max(0, worms);
            h.spawnTimer = OpenTime * 0.6f; // the first worm breaks through as the hole finishes opening
            float d = Radius * 2f;

            Transform pit = Art.Empty("Pit", go.transform, at).transform;
            Art.Prim(PrimitiveType.Cylinder, "Spoil", pit, new Vector3(0f, 0.02f, 0f), new Vector3(d * 1.25f, 0.01f, d * 1.25f), new Color(0.24f, 0.17f, 0.11f), false);
            Art.Prim(PrimitiveType.Cylinder, "Earth", pit, new Vector3(0f, 0.035f, 0f), new Vector3(d * 0.95f, 0.01f, d * 0.95f), new Color(0.14f, 0.09f, 0.06f), false);
            Art.Prim(PrimitiveType.Cylinder, "Abyss", pit, new Vector3(0f, 0.05f, 0f), new Vector3(d * 0.62f, 0.01f, d * 0.62f), new Color(0.03f, 0.02f, 0.015f), false);

            // A ring of tilted asphalt slabs and earth clods heaved up around the rim.
            Color[] tones = { new Color(0.2f, 0.2f, 0.21f), new Color(0.32f, 0.23f, 0.15f), new Color(0.15f, 0.15f, 0.16f), new Color(0.4f, 0.3f, 0.2f) };
            for (int i = 0; i < Chunks; i++)
            {
                float a = (i + Random.Range(-0.3f, 0.3f)) / Chunks * Mathf.PI * 2f;
                float r = Radius * Random.Range(0.62f, 0.9f);
                Vector3 local = new Vector3(Mathf.Cos(a) * r, 0.12f, Mathf.Sin(a) * r);
                Vector3 size = new Vector3(Random.Range(0.35f, 0.7f), Random.Range(0.12f, 0.22f), Random.Range(0.3f, 0.55f));
                GameObject c = Art.Box("Chunk", go.transform, local, size, tones[i % tones.Length], false);
                // Tip each slab outward, as if the ground was pushed up from below.
                c.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))) * Quaternion.Euler(-Random.Range(20f, 45f), Random.Range(-20f, 20f), 0f);
                h.chunks.Add(c.transform);
                h.chunkRest.Add(c.transform.localPosition);
            }
            go.transform.localScale = Vector3.one * 0.05f;
            return h;
        }

        /// <summary>0 shut .. 1 fully open (from the root scale, so a LAN client follows the host).</summary>
        public float Openness { get { return Mathf.Clamp01(transform.localScale.x); } }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            // The rubble heaves while the hole is open (both host and client: cosmetic only).
            heave += dt * 14f;
            float amp = 0.035f * Openness;
            for (int i = 0; i < chunks.Count; i++)
                if (chunks[i] != null) chunks[i].localPosition = chunkRest[i] + Vector3.up * (amp * Mathf.Abs(Mathf.Sin(heave + i * 1.7f)));
            if (!Net.Simulates) return; // LAN client: the host opens, closes and removes the hole and spawns the worms

            age += dt;
            if (closeTimer < 0f)
            {
                SetOpen(Mathf.Clamp01(age / OpenTime));
                spawnTimer -= dt;
                if (wormsLeft > 0 && spawnTimer <= 0f)
                {
                    spawnTimer = SpawnInterval;
                    if (Enemy.All.Count < Difficulty.EnemyCap(Difficulty.Day))
                    {
                        Vector3 p = transform.position + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                        Released.Add(Enemy.Spawn(transform.parent, p, GameConfig.GiantWorm, false));
                        wormsLeft--;
                        lastSpawnAge = age;
                    }
                }
                // NightEventStats: each hole closes LingerTime after its last worm (eval D7), not after it opened.
                if (wormsLeft <= 0 && age >= Mathf.Max(OpenTime, lastSpawnAge) + LingerTime)
                {
                    closeTimer = CloseTime;
                    CloseStartAge = age;
                }
                return;
            }

            closeTimer -= dt;
            SetOpen(Mathf.Clamp01(closeTimer / CloseTime));
            if (closeTimer <= 0f) Destroy(gameObject);
        }

        void SetOpen(float t)
        {
            float s = Mathf.Max(0.05f, Mathf.SmoothStep(0f, 1f, t));
            transform.localScale = Vector3.one * s;
        }
    }
}
