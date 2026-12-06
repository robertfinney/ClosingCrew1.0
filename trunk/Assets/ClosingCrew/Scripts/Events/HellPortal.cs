using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Hell on Earth: a fiery portal to hell tears open in the ground, a small group of demons (the Enemy Generator
    /// Pipeline's demon prefabs) climbs out one after another, and the portal seals itself again. The demons hunt every
    /// crew member and customer on the lot (<see cref="GameConfig.Demon"/>: a long aggro range and no store assault).
    ///
    /// The portal's fire is the burning Vodka's fire (<see cref="FirePatch"/>): the same scorch decal, flipbook flames,
    /// embers and orange glow, with the flames pulled onto the rim of a glowing pit. It grows open and shrinks shut
    /// through its root scale, which LAN snapshots already carry, so a client sees the same portal open and close.
    /// </summary>
    public class HellPortal : MonoBehaviour
    {
        public static readonly List<HellPortal> All = new List<HellPortal>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public const float Radius = 1.8f;
        public const float OpenTime = 1.2f;
        public const float SpawnInterval = 0.7f;
        public const float LingerTime = 2.5f;
        public const float CloseTime = 1.2f;
        const float GlowIntensity = 4f;

        /// <summary>Demons still waiting to climb out (host).</summary>
        public int DemonsLeft { get { return demonsLeft; } }
        /// <summary>Portal age when its last demon climbed out (host; tests).</summary>
        public float LastSpawnAge { get { return lastSpawnAge; } }
        /// <summary>Portal age when it started to seal, or -1 while open (host; tests).</summary>
        public float CloseStartAge { get; private set; } = -1f;
        /// <summary>Demons this portal released (host; tests).</summary>
        public readonly List<Enemy> Released = new List<Enemy>();

        int demonsLeft;
        float age;
        float spawnTimer;
        float closeTimer = -1f;
        float lastSpawnAge;
        Light glow;
        Transform pit;
        ParticleSystem[] fire;

        /// <param name="demons">How many demons climb out (0 on a LAN client: the host spawns them).</param>
        public static HellPortal Spawn(Transform parent, Vector3 at, int demons)
        {
            at.y = 0f;
            GameObject go = Art.Empty("HellPortal", parent, at);
            HellPortal p = go.AddComponent<HellPortal>();
            p.demonsLeft = Mathf.Max(0, demons);
            p.spawnTimer = OpenTime * 0.6f; // the first demon climbs out as the portal finishes opening
            float d = Radius * 2f;

            // The burning Vodka's look: a scorched spill under flipbook flames and embers.
            FirePatch.ScorchDecal(go.transform, d * 1.1f);
            p.pit = Art.Empty("Pit", go.transform, at).transform;
            Art.Prim(PrimitiveType.Cylinder, "Abyss", p.pit, new Vector3(0f, 0.04f, 0f), new Vector3(d * 0.85f, 0.01f, d * 0.85f), new Color(0.08f, 0.01f, 0.01f), false);
            Art.Prim(PrimitiveType.Cylinder, "Magma", p.pit, new Vector3(0f, 0.05f, 0f), new Vector3(d * 0.55f, 0.01f, d * 0.55f), new Color(0.85f, 0.18f, 0.04f), false);
            Art.Prim(PrimitiveType.Cylinder, "Core", p.pit, new Vector3(0f, 0.06f, 0f), new Vector3(d * 0.25f, 0.01f, d * 0.25f), new Color(1f, 0.6f, 0.15f), false);
            p.fire = Vfx.BuildFire(go.transform, Radius);
            foreach (ParticleSystem ps in p.fire)
            {
                // Flames and embers rise from the rim, ringing the pit instead of covering it.
                ParticleSystem.ShapeModule sh = ps.shape;
                sh.radius = Radius * 0.9f;
                sh.radiusThickness = 0.15f;
                // R2 / A47: on Mobile the rim keeps the fire's own (halved) rate and particle cap.
                if (Vfx.Mobile) continue;
                ParticleSystem.EmissionModule e = ps.emission;
                e.rateOverTime = new ParticleSystem.MinMaxCurve(e.rateOverTime.constant * 1.6f);
                ParticleSystem.MainModule m = ps.main;
                m.maxParticles = Mathf.Max(m.maxParticles, 64);
            }
            if (!Vfx.Mobile) // R2 / A47: no extra light on Mobile (the magma pit and flames still read as glowing)
            {
                GameObject lightGo = Art.Empty("Glow", go.transform, at + Vector3.up * 1.5f);
                p.glow = lightGo.AddComponent<Light>();
                p.glow.type = LightType.Point;
                p.glow.color = new Color(1f, 0.32f, 0.12f); // the fire's orange, pushed toward hell's red
                p.glow.range = Radius * 4f;
                p.glow.intensity = 0f;
            }
            go.transform.localScale = Vector3.one * 0.05f;
            return p;
        }

        /// <summary>0 shut .. 1 fully open (from the root scale, so a LAN client follows the host).</summary>
        public float Openness { get { return Mathf.Clamp01(transform.localScale.x); } }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            if (pit != null) pit.Rotate(0f, -40f * dt, 0f);
            if (glow != null) glow.intensity = GlowIntensity * Openness * (0.8f + 0.2f * Mathf.Sin(Time.time * 9f + transform.position.x));
            if (!Net.Simulates) return; // LAN client: the host opens, closes and removes the portal and spawns the demons

            age += dt;
            if (closeTimer < 0f)
            {
                SetOpen(Mathf.Clamp01(age / OpenTime));
                spawnTimer -= dt;
                if (demonsLeft > 0 && spawnTimer <= 0f)
                {
                    spawnTimer = SpawnInterval;
                    if (Enemy.All.Count < Difficulty.EnemyCap(Difficulty.Day))
                    {
                        Vector3 p = transform.position + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                        Released.Add(Enemy.Spawn(transform.parent, p, GameConfig.Demon, false));
                        demonsLeft--;
                        lastSpawnAge = age;
                    }
                }
                // NightEventStats: each portal closes LingerTime after its last demon (Worm/Robot eval D7), not after it opened.
                if (demonsLeft <= 0 && age >= Mathf.Max(OpenTime, lastSpawnAge) + LingerTime)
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
