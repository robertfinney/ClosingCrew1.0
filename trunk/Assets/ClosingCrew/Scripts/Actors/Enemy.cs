using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Generic event enemy: hunts nearby crew and customers, otherwise assaults the store walls.
    /// Ambushers (mist tentacle beasts) wait at their post until prey comes close.
    /// Its body is a generated enemy prefab (Enemy Generator Pipeline, via <see cref="EnemyPrefabSet"/>) driven as an
    /// <see cref="EnemyController"/> puppet; without the prefab set it falls back to the prototype's primitive look.
    /// </summary>
    public partial class Enemy : MonoBehaviour
    {
        public static readonly List<Enemy> All = new List<Enemy>();

        public EnemyDef def;
        /// <summary>The generated sprite body (null when the primitive fallback is used).</summary>
        public EnemyController Body { get; private set; }
        Health health;
        NavMover mover;
        Health target;
        float retargetTimer;
        float attackTimer;
        // A bite or blow lands when the body's Attack clip connects, not when it starts (Worm/Robot eval D12).
        Health pendingHitTarget;
        float pendingHitTimer;
        bool ambusher;
        Vector3 post;
        bool dead;
        /// <summary>The prefab variant and NPC look rolled at spawn (sent to LAN clients).</summary>
        public int Variant = -1;
        public EnemyAppearance Look;
        public bool Ambusher { get { return ambusher; } }
        /// <summary>Counts attacks so LAN clients play the attack animation.</summary>
        public byte attacks;
        /// <summary>LAN client: when the host's last attack of this enemy arrived (R2 / D4: a crew member's health
        /// drop only sparks on the side of an enemy that actually swung, see Health.HitFx).</summary>
        public float LastAttackTime { get; private set; } = float.NegativeInfinity;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsAlive { get { return !dead; } }
        /// <summary>An attack has started and its hit waits for the body's hitDelay (tests).</summary>
        public bool HitPending { get { return pendingHitTarget != null; } }

        /// <summary>Slack on top of the attack reach before a queued hit counts as having lost its target.</summary>
        public const float HitReachSlack = 0.5f;

        static System.Random lookRng;

        /// <param name="variant">A LAN client passes the host's rolled variant and look; -1 / null rolls them (as before).</param>
        public static Enemy Spawn(Transform parent, Vector3 position, EnemyDef def, bool ambusher, int variant = -1, EnemyAppearance look = null)
        {
            position.y = 0f;
            GameObject go;
            EnemyController body = SpawnBody(parent, position, def, ref variant, ref look);
            Transform visual = null;
            if (body != null)
            {
                go = body.gameObject;
                go.name = def.name + " (" + body.name.Replace("(Clone)", "").Trim() + ")";
            }
            else
            {
                go = Art.Empty(def.name, parent, position);
                visual = Art.Empty("Visual", go.transform, position).transform;
                BuildLook(visual, def);
            }
            Enemy e = go.AddComponent<Enemy>();
            e.def = def;
            e.Variant = variant;
            e.Look = look;
            e.ambusher = ambusher;
            e.post = position;
            e.Body = body;
            e.health = go.GetComponent<Health>();
            if (e.health == null) e.health = go.AddComponent<Health>();
            e.health.team = Team.Enemy;
            e.health.visual = visual; // the sprite body flashes red instead of the primitive scale-punch
            e.health.Init(def.health * (Net.Simulates ? Difficulty.EnemyHealthMult(Difficulty.Day) : 1f)); // tougher on later days (clients get the host's health)
            e.health.Died += e.OnDied;
            e.mover = go.AddComponent<NavMover>();
            e.mover.Init(def.speed * Random.Range(0.9f, 1.1f), def.boss != null && body != null && !EnemyPrefabSet.IsStandIn(def));
            if (body != null)
            {
                UnityEngine.AI.NavMeshAgent agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null) agent.updateRotation = false; // the sprite body faces by itself; keep the root upright
                body.SetMode(EnemyController.ControlMode.Puppet);
            }
            e.attackTimer = Random.Range(0f, def.attackInterval);
            BlobShadow.Attach(e.transform, 0f); // Style Guide item t: soft contact shadow
            if (def.boss != null) e.SetUpBoss(body == null || EnemyPrefabSet.IsStandIn(def));
            else if (Net.Simulates && Random.value < Difficulty.EliteChance(Difficulty.Day)) e.MakeElite();
            return e;
        }

        /// <summary>Instantiates a generated enemy prefab for this definition (random variant; hordes get a random look).</summary>
        static EnemyController SpawnBody(Transform parent, Vector3 position, EnemyDef def, ref int variant, ref EnemyAppearance look)
        {
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            GameObject[] options = set != null ? set.For(def) : null;
            if (options == null || options.Length == 0) return null;
            variant = variant >= 0 && variant < options.Length ? variant : Random.Range(0, options.Length);
            GameObject prefab = options[variant];
            if (prefab == null) return null;
            GameObject go = TakePrewarmed(prefab);
            if (go != null)
            {
                // A pre-warmed body: placed while still inactive, so its Awake / OnEnable run here, as in Instantiate.
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(position, Quaternion.identity);
                go.SetActive(true);
            }
            else go = Instantiate(prefab, position, Quaternion.identity, parent);
            EnemyController body = go.GetComponent<EnemyController>();
            if (body == null) { Destroy(go); return null; }
            if (EnemyPrefabSet.RandomizesLook(def) && body.rig != null)
            {
                if (look == null)
                {
                    if (lookRng == null) lookRng = new System.Random(Random.Range(int.MinValue, int.MaxValue));
                    look = EnemyAppearance.RandomNpc(body.enemyType, lookRng);
                }
                body.rig.ApplyLook(look);
            }
            return body;
        }

        // ---------------------------------------------------------------- pre-warm (D11, improvement 12)

        /// <summary>Spare bodies kept ready per generated enemy prefab.</summary>
        public const int PrewarmPerPrefab = 2;
        static readonly EnemyDef[] prewarmDefs = { GameConfig.Protester, GameConfig.RivalCrew, GameConfig.Zombie, GameConfig.AlienTrooper, GameConfig.TentacleBeast, GameConfig.Demon, GameConfig.GiantWorm, GameConfig.SyntheticRobot };
        static readonly Dictionary<GameObject, Stack<GameObject>> prewarmed = new Dictionary<GameObject, Stack<GameObject>>();
        static readonly List<GameObject> prewarmPrefabs = new List<GameObject>();
        static Transform prewarmRoot;

        /// <summary>Pre-warmed bodies waiting (tests: 0 once the world is gone).</summary>
        public static int PrewarmedCount
        {
            get
            {
                if (prewarmRoot == null) return 0;
                int n = 0;
                foreach (Stack<GameObject> s in prewarmed.Values)
                    foreach (GameObject go in s) if (go != null) n++;
                return n;
            }
        }

        /// <summary>True once every generated prefab has its spare bodies for the current world.</summary>
        public static bool PrewarmFull
        {
            get
            {
                if (prewarmRoot == null || prewarmPrefabs.Count == 0) return false;
                for (int i = 0; i < prewarmPrefabs.Count; i++) if (prewarmed[prewarmPrefabs[i]].Count < PrewarmPerPrefab) return false;
                return true;
            }
        }

        static GameObject TakePrewarmed(GameObject prefab)
        {
            Stack<GameObject> s;
            if (prewarmRoot == null || !prewarmed.TryGetValue(prefab, out s)) return null;
            while (s.Count > 0)
            {
                GameObject go = s.Pop();
                if (go != null) return go;
            }
            return null;
        }

        /// <summary>
        /// One step of pre-warming for this world (<see cref="EnemyPrewarm"/>): instantiates one missing spare body
        /// into an inactive holder under the world, so it dies with the world and its scripts don't wake (no Awake,
        /// no registries, no Random calls) until a spawn takes it. Returns false when every prefab has its spares.
        /// </summary>
        internal static bool PrewarmStep(Transform world)
        {
            if (prewarmRoot == null || prewarmRoot.parent != world)
            {
                prewarmed.Clear();
                prewarmPrefabs.Clear();
                GameObject holder = new GameObject("Enemy Prewarm");
                holder.SetActive(false);
                holder.transform.SetParent(world, false);
                prewarmRoot = holder.transform;
                EnemyPrefabSet set = EnemyPrefabSet.Load();
                if (set != null)
                    foreach (EnemyDef def in prewarmDefs)
                    {
                        GameObject[] options = set.For(def);
                        if (options == null) continue;
                        foreach (GameObject prefab in options)
                            if (prefab != null && prefab.GetComponent<EnemyController>() != null && !prewarmed.ContainsKey(prefab))
                            {
                                prewarmed[prefab] = new Stack<GameObject>(PrewarmPerPrefab);
                                prewarmPrefabs.Add(prefab);
                            }
                    }
            }
            for (int i = 0; i < prewarmPrefabs.Count; i++)
            {
                Stack<GameObject> s = prewarmed[prewarmPrefabs[i]];
                if (s.Count >= PrewarmPerPrefab) continue;
                GameObject go = Instantiate(prewarmPrefabs[i], prewarmRoot);
                go.SetActive(false); // stays asleep when a spawn moves it under an active parent
                s.Push(go);
                return true;
            }
            return false;
        }

        static void BuildLook(Transform v, EnemyDef def)
        {
            float s = def.scale;
            if (def == GameConfig.TentacleBeast)
            {
                Art.Prim(PrimitiveType.Sphere, "Body", v, new Vector3(0f, 0.7f * s, 0f), new Vector3(1.2f, 1f, 1.2f) * s, def.color, false);
                for (int i = 0; i < 5; i++)
                {
                    GameObject t = Art.Prim(PrimitiveType.Capsule, "Tentacle", v, Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0.5f, 0.6f) * s, new Vector3(0.2f, 0.6f, 0.2f) * s, def.color * 0.7f, false);
                    t.transform.localRotation = Quaternion.Euler(50f, i * 72f, 0f);
                }
                Art.Prim(PrimitiveType.Sphere, "Eye", v, new Vector3(0f, 0.9f * s, 0.55f * s), Vector3.one * 0.25f * s, new Color(0.9f, 0.85f, 0.2f), false);
                return;
            }
            Art.Prim(PrimitiveType.Capsule, "Body", v, new Vector3(0f, 0.85f * s, 0f), new Vector3(0.7f, 0.65f, 0.6f) * s, def.color, false);
            Color head = def == GameConfig.AlienTrooper ? new Color(0.5f, 0.9f, 0.5f) : def == GameConfig.Zombie ? new Color(0.5f, 0.6f, 0.45f) : def == GameConfig.Demon ? new Color(0.7f, 0.15f, 0.08f) : new Color(0.8f, 0.65f, 0.5f);
            float hs = def == GameConfig.AlienTrooper ? 0.65f : 0.45f;
            Art.Prim(PrimitiveType.Sphere, "Head", v, new Vector3(0f, 1.6f * s, 0f), Vector3.one * hs * s, head, false);
            if (def == GameConfig.AlienTrooper)
            {
                Art.Prim(PrimitiveType.Sphere, "EyeL", v, new Vector3(-0.13f, 1.65f * s, 0.27f), new Vector3(0.15f, 0.2f, 0.05f), Art.Black, false);
                Art.Prim(PrimitiveType.Sphere, "EyeR", v, new Vector3(0.13f, 1.65f * s, 0.27f), new Vector3(0.15f, 0.2f, 0.05f), Art.Black, false);
                Art.Box("Gun", v, new Vector3(0.35f, 1.0f, 0.4f), new Vector3(0.12f, 0.12f, 0.7f), new Color(0.3f, 1f, 0.7f), false);
            }
            else if (def == GameConfig.Protester)
            {
                Art.Box("Stick", v, new Vector3(0.35f, 1.4f, 0f), new Vector3(0.06f, 1.4f, 0.06f), Art.Brown, false);
                Art.Box("Sign", v, new Vector3(0.35f, 2.2f, 0f), new Vector3(0.05f, 0.5f, 0.8f), new Color(0.85f, 0.85f, 0.8f), false);
            }
            else if (def == GameConfig.RivalCrew)
            {
                Art.Box("Vest", v, new Vector3(0f, 1.0f, 0f), new Vector3(0.78f, 0.55f, 0.62f), new Color(0.9f, 0.85f, 0.2f), false);
            }
            else if (def == GameConfig.Demon)
            {
                Art.Box("HornL", v, new Vector3(-0.15f, 1.95f * s, 0f), new Vector3(0.08f, 0.3f, 0.08f), Art.Black, false);
                Art.Box("HornR", v, new Vector3(0.15f, 1.95f * s, 0f), new Vector3(0.08f, 0.3f, 0.08f), Art.Black, false);
            }
            else if (def == GameConfig.Zombie)
            {
                GameObject a = Art.Box("Arms", v, new Vector3(0f, 1.15f, 0.45f), new Vector3(0.7f, 0.12f, 0.6f), new Color(0.5f, 0.6f, 0.45f), false);
                a.name = "Arms";
            }
        }

        float slipTimer;
        bool netSlipping;
        Vector3 slipBaseScale;
        Transform slipVisual;
        /// <summary>Down on the ground after stepping on a banana peel.</summary>
        public bool Slipping { get { return Net.Simulates ? slipTimer > 0f : netSlipping; } }

        /// <summary>Host: knocks the enemy off its feet for a few seconds (it stops, can't attack, and takes hits).</summary>
        public void Slip(float seconds)
        {
            if (dead) return;
            slipTimer = Mathf.Max(slipTimer, seconds);
            pendingHitTarget = null;
            if (mover != null) mover.Stop();
        }

        /// <summary>A fallen enemy lies squashed flat on the ground (host and LAN clients).</summary>
        void UpdateSlipVisual()
        {
            if (slipVisual == null)
            {
                slipVisual = Body != null && Body.rig != null && Body.rig.transform != transform ? Body.rig.transform : (health != null ? health.visual : null);
                if (slipVisual == null) return;
                slipBaseScale = slipVisual.localScale;
            }
            bool down = Slipping && !dead;
            if (IsBoss && Phase == BossPhase.Charging) return; // the charge pulse owns the scale
            slipVisual.localScale = down ? new Vector3(slipBaseScale.x * 1.3f, slipBaseScale.y * 0.35f, slipBaseScale.z) : slipBaseScale;
        }

        void Update()
        {
            UpdateSlipVisual();
            if (Net.Simulates && slipTimer > 0f && !dead)
            {
                slipTimer -= Time.deltaTime;
                if (mover != null) mover.Stop();
                return;
            }
            if (def != null && def.boss != null) { BossTick(); return; } // work-day-3 boss (Enemy.Boss.cs)
            if (dead || !Net.Simulates) return; // LAN client: the host runs enemy AI
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;

            TickPendingHit(Time.deltaTime);
            retargetTimer -= Time.deltaTime;
            if (retargetTimer <= 0f || target == null || target.IsDead)
            {
                retargetTimer = 0.5f;
                target = FindTarget();
            }

            attackTimer -= Time.deltaTime;
            if (target != null)
            {
                float reach = 1.2f + target.HitRadius;
                if (Art.FlatDistance(transform.position, target.transform.position) <= reach)
                {
                    mover.Stop();
                    Face(target.transform.position);
                    if (attackTimer <= 0f)
                    {
                        attackTimer = def.attackInterval;
                        attacks++;
                        if (Body != null && Body.stats.hitDelay > 0f)
                        {
                            Body.PuppetAttack(target.transform.position);
                            pendingHitTarget = target;
                            pendingHitTimer = Body.stats.hitDelay;
                        }
                        else target.ReceiveHit(HitDamage, Team.Enemy, null);
                    }
                }
                else mover.MoveTo(target.transform.position);
                return;
            }

            if (ambusher)
            {
                if (!mover.Near(post, 1f)) mover.MoveTo(post);
                return;
            }

            StoreStructure store = StoreStructure.Instance;
            if (store == null || def.storeDamage <= 0f) return;
            Vector3 p = store.NearestAttackPoint(transform.position);
            if (mover.Near(p, 1.6f))
            {
                mover.Stop();
                Face(store.bounds.center);
                if (attackTimer <= 0f)
                {
                    attackTimer = def.attackInterval;
                    attacks++;
                    if (Body != null) Body.PuppetAttack(store.bounds.center);
                    store.Damage(def.storeDamage);
                }
            }
            else mover.MoveTo(p);
        }

        /// <summary>
        /// Lands a queued hit once the body's hitDelay has run out. Cancelled if the body dies or dodges, or the target
        /// dies or has moved out of reach.
        /// </summary>
        void TickPendingHit(float dt)
        {
            if (pendingHitTarget == null) return;
            Health t = pendingHitTarget;
            if (t.IsDead || (Body != null && (Body.IsDead || Body.IsDodging))) { pendingHitTarget = null; return; }
            pendingHitTimer -= dt;
            if (pendingHitTimer > 0f) return;
            pendingHitTarget = null;
            if (Art.FlatDistance(transform.position, t.transform.position) <= 1.2f + t.HitRadius + HitReachSlack)
                t.ReceiveHit(HitDamage, Team.Enemy, null);
        }

        /// <summary>A hit on crew or customers, scaled by the work day.</summary>
        public float HitDamage { get { return def.damage * Difficulty.EnemyDamageMult(Difficulty.Day) * (Elite ? 1.25f : 1f); } }

        /// <summary>An elite (from work day 5): bigger, tougher, faster, glowing, and it always drops loot.</summary>
        public bool Elite { get; private set; }

        /// <summary>The elite's warm mark: its glow light (PC), or its backlight sprite's tint (Mobile, A47).</summary>
        public static readonly Color EliteGold = new Color(1f, 0.7f, 0.25f);

        /// <summary>Host (and a LAN client on spawn, for the look): makes this enemy an elite.</summary>
        public void MakeElite()
        {
            if (Elite || IsBoss) return;
            Elite = true;
            if (Net.Simulates && health != null) health.Init(health.max * Difficulty.EliteHealth);
            if (mover != null) mover.SetSpeed(mover.speed * Difficulty.EliteSpeed);
            transform.localScale *= Difficulty.EliteScale;
            // A warm glow marks it out at gameplay zoom. No ring under its feet: the user removed every ground ring
            // (2026-12-06). R2 / A47: on Mobile the glow is no extra light; its backlight sprite turns gold instead.
            if (Vfx.Mobile)
            {
                SpriteRenderer aura = Body != null && Body.rig != null ? Body.rig.Part("Backlight") : null;
                if (aura != null) aura.color = EliteGold;
                return;
            }
            GameObject lightGo = Art.Empty("EliteGlow", transform, transform.position + Vector3.up * 1.5f);
            Light glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = EliteGold;
            glow.range = 3.5f;
            glow.intensity = 2.5f;
        }

        void Face(Vector3 point)
        {
            if (Body != null) Body.PuppetFace(point);
            else mover.Face(point);
        }

        Health FindTarget()
        {
            Vector3 origin = ambusher ? post : transform.position;
            Health best = null;
            float bestD = def.aggroRange;
            for (int i = 0; i < Hittable.All.Count; i++)
            {
                Health h = Hittable.All[i] as Health;
                if (h == null || h.IsDead) continue;
                if (h.team != Team.Crew && h.team != Team.Customer) continue;
                float d = Art.FlatDistance(origin, h.transform.position);
                if (def.preferCustomers ? h.team == Team.Customer : h.team == Team.Crew) d -= 1.5f; // prefer crew slightly (beasts: customers)
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        // ---------------------------------------------------------------- LAN

        public Vector3 NetFacing { get { return Body != null ? Body.WorldFacing : transform.forward; } }

        /// <summary>LAN client: facing, health and attacks as the host sends them.</summary>
        /// <summary>LAN client: whether the host's enemy is down on a banana peel.</summary>
        public void ApplyNetSlip(bool slipping) { netSlipping = slipping; }

        public void ApplyNet(Vector3 facing, float currentHealth, float maxHealth, byte attackCount)
        {
            if (health != null) health.SetReplicated(currentHealth, maxHealth, 0f, false);
            bool isDead = health != null && health.IsDead;
            if (Body != null && !isDead && facing.sqrMagnitude > 0.001f) Body.PuppetFace(transform.position + facing);
            if (attackCount != attacks)
            {
                attacks = attackCount;
                LastAttackTime = Time.time;
                if (Body != null && !isDead) Body.PuppetAttack(transform.position + facing);
            }
            if (isDead && !dead)
            {
                dead = true;
                if (IsBoss) BossDied();
                if (mover != null) mover.Disable();
                if (health.visual != null)
                {
                    health.visual.localScale = Vector3.one;
                    health.visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    health.visual.localPosition = new Vector3(0f, 0.3f, 0f);
                }
            }
        }

        void OnDied(Health h, CrewMember killer)
        {
            dead = true;
            pendingHitTarget = null;
            mover.Disable();
            if (killer != null) killer.GainXp(Elite ? def.xp * 2 : def.xp);
            LootDrop.Roll(transform.parent, transform.position, def, Elite); // elites always drop loot
            if (IsBoss) BossDied();
            if (h.visual != null)
            {
                h.visual.localScale = Vector3.one;
                h.visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                h.visual.localPosition = new Vector3(0f, 0.3f, 0f);
            }
            // R2 / D3: the body fades over the last 0.6 s of this (EnemyController.UpdateCorpseFade, every PC).
            Destroy(gameObject, EnemyController.GameCorpseLinger);
        }
    }

    /// <summary>
    /// Pre-warms generated enemy bodies while a world is in the huddle or the work day (D11, improvement 12): one
    /// spare body every few frames until each prefab has <see cref="Enemy.PrewarmPerPrefab"/>, then it tops them up
    /// as spawns take them. Runs on the host and on LAN clients alike (both build enemy bodies with Enemy.Spawn).
    /// </summary>
    public class EnemyPrewarm : MonoBehaviour
    {
        const int FrameInterval = 3;
        int frame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<EnemyPrewarm>() != null) return;
            GameObject go = new GameObject("Enemy Prewarm Driver");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<EnemyPrewarm>();
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            Transform world = gm != null ? gm.WorldRoot : null;
            if (world == null || !world.gameObject.activeInHierarchy) return;
            if (gm.State != GameState.Huddle && gm.State != GameState.Playing) return;
            if (++frame < FrameInterval) return;
            frame = 0;
            Enemy.PrewarmStep(world);
        }
    }
}
