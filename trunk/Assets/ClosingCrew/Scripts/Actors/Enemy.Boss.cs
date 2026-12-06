using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The work-day-3 boss brain (<see cref="BossDef"/>), on top of the prototype enemy (pathing, health, loot, XP):
    ///   Hunting     chase crew and customers (customers first for the tentacle beast), else assault the store walls
    ///   regular     a big-reach swing; the boss then stays planted for <see cref="BossDef.recoverTime"/> (Recovering)
    ///   Charging    the heavy attack winds up for <see cref="BossDef.heavyChargeTime"/>; its zone fills on the ground
    ///   heavy       lands on everyone in the zone (and the store walls), then the boss is Stunned
    ///   Stunned     <see cref="BossDef.stunTime"/> seconds of taking <see cref="BossDef.vulnerableMultiplier"/>x damage
    /// The host runs it; LAN clients get the phase, its progress and the heavy attack's zone in each snapshot.
    /// The body plays the generated boss prefab's clips through the Animator parameters <see cref="HeavyChargeParam"/>
    /// (bool), <see cref="HeavyAttackParam"/> (trigger) and <see cref="StunnedParam"/> (bool) when it has them; a
    /// stand-in body (an existing enemy prefab, scaled up) pulses while charging instead.
    /// </summary>
    public partial class Enemy
    {
        public enum BossPhase : byte { Hunting, Recovering, Charging, Stunned }

        public const string HeavyChargeParam = "HeavyCharge", HeavyAttackParam = "HeavyAttack", StunnedParam = "Stunned";
        /// <summary>Extra reach before a queued boss hit counts as having missed.</summary>
        public const float BossHitSlack = 0.8f;

        /// <summary>The boss of the current night (null when none is alive).</summary>
        public static Enemy CurrentBoss { get; private set; }
        public static EnemyDef CurrentBossDef { get { return CurrentBoss != null ? CurrentBoss.def : null; } }
        public static string BossBannerTitle(EnemyDef d) { return "BOSS: " + d.boss.title.ToUpperInvariant(); }

        public bool IsBoss { get { return def != null && def.boss != null; } }
        public BossPhase Phase { get; private set; }
        /// <summary>0-1 through the current Charging or Stunned phase.</summary>
        public float PhaseProgress { get { return phaseLength > 0f ? Mathf.Clamp01(1f - phaseTimer / phaseLength) : netProgress; } }
        public Vector3 HeavyPoint { get; private set; }
        public Vector3 HeavyDir { get; private set; }
        /// <summary>True while the body is an existing enemy prefab scaled up (no generated boss prefab yet).</summary>
        public bool BossStandIn { get; private set; }
        public int HeavyAttacksLanded { get; private set; }

        float phaseTimer, phaseLength, netProgress;
        float heavyCooldownTimer;
        /// <summary>Seconds left assaulting the store because the target can't be reached on the boss NavMesh.</summary>
        float siegeTimer;
        const float SiegeTime = 4f;
        Health bossHitTarget;
        float bossHitTimer;
        BossTelegraph telegraph;
        Vector3 visualBaseScale = Vector3.one;

        /// <summary>Spawn: health for the crew size (host), stand-in scale, no dodging, and the ground telegraph.</summary>
        void SetUpBoss(bool standIn)
        {
            CurrentBoss = this;
            BossStandIn = standIn;
            BossDef b = def.boss;
            if (Net.Simulates)
            {
                GameManager gm = GameManager.Instance;
                int crew = gm != null ? Mathf.Max(1, gm.Crew.Count) : 1;
                health.Init(def.health * (1f + b.healthPerExtraCrew * (crew - 1)) * Difficulty.EnemyHealthMult(Difficulty.Day));
            }
            if (standIn) transform.localScale = Vector3.one * b.standInScale;
            if (Body != null) Body.neverDodges = true;
            health.hitRadius = EnemyAppearance.BossRadius(b.kind); // crew connect at the drawn body's edge, not 0.5 inside it
            Transform pv = PulseVisual;
            if (pv != null) visualBaseScale = pv.localScale;
            heavyCooldownTimer = b.heavyCooldown * 0.5f; // the first heavy attack comes a little sooner
            attackTimer = 0.5f;
            telegraph = BossTelegraph.Create(transform.parent, b);
        }

        /// <summary>Replaces the regular Update for a boss: visuals everywhere, the fight on the host.</summary>
        void BossTick()
        {
            UpdateBossVisuals();
            if (dead || !Net.Simulates) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            BossDef b = def.boss;
            heavyCooldownTimer -= dt;
            attackTimer -= dt;
            siegeTimer -= dt;
            TickBossHit(dt);

            switch (Phase)
            {
                case BossPhase.Recovering:
                case BossPhase.Stunned:
                    mover.Stop();
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f) SetPhase(BossPhase.Hunting, 0f);
                    return;
                case BossPhase.Charging:
                    mover.Stop();
                    Face(b.heavyShape == BossHeavyShape.Cone ? transform.position + HeavyDir : HeavyPoint);
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f) LandHeavy();
                    return;
            }

            retargetTimer -= dt;
            if (retargetTimer <= 0f || target == null || target.IsDead)
            {
                retargetTimer = 0.5f;
                target = FindTarget();
            }
            if (target != null)
            {
                float d = Art.FlatDistance(transform.position, target.transform.position);
                if (heavyCooldownTimer <= 0f && InHeavyRange(d)) { StartHeavy(target.transform.position); return; }
                if (d <= b.reach + target.HitRadius)
                {
                    mover.Stop();
                    Face(target.transform.position);
                    if (attackTimer <= 0f) RegularAttack(target);
                    return;
                }
                if (siegeTimer <= 0f)
                {
                    mover.MoveTo(target.transform.position);
                    if (!mover.BlockedShort) return;
                    siegeTimer = SiegeTime; // the target is where this body doesn't fit (inside the store): go for the walls
                }
            }

            StoreStructure store = StoreStructure.Instance;
            if (store == null) return;
            Vector3 p = store.NearestAttackPoint(transform.position);
            // the boss NavMesh keeps its centre a body radius off the walls, so the stop distance allows for that
            if (mover.Near(p, Mathf.Max(1.6f, EnemyAppearance.BossRadius(b.kind) + 0.3f, b.reach - 0.5f)))
            {
                mover.Stop();
                Face(store.bounds.center);
                if (heavyCooldownTimer <= 0f) { StartHeavy(p); return; }
                if (attackTimer <= 0f)
                {
                    attackTimer = def.attackInterval;
                    attacks++;
                    if (Body != null) Body.PuppetAttack(store.bounds.center);
                    store.Damage(def.storeDamage);
                    SetPhase(BossPhase.Recovering, b.recoverTime);
                }
            }
            else mover.MoveTo(p);
        }

        bool InHeavyRange(float d)
        {
            BossDef b = def.boss;
            switch (b.heavyShape)
            {
                case BossHeavyShape.AroundSelf: return d <= b.heavyRange;
                case BossHeavyShape.Cone: return d <= b.heavyRange;
                default: return d <= b.heavyRange && d > b.reach * 0.5f; // a leap / eruption: worth it at a distance
            }
        }

        void RegularAttack(Health t)
        {
            BossDef b = def.boss;
            attackTimer = def.attackInterval;
            attacks++;
            float delay = Body != null && Body.stats.hitDelay > 0f ? Body.stats.hitDelay : 0.3f;
            if (Body != null) Body.PuppetAttack(t.transform.position);
            bossHitTarget = t;
            bossHitTimer = delay;
            SetPhase(BossPhase.Recovering, delay + b.recoverTime);
        }

        void TickBossHit(float dt)
        {
            if (bossHitTarget == null) return;
            bossHitTimer -= dt;
            if (bossHitTimer > 0f) return;
            Health t = bossHitTarget;
            bossHitTarget = null;
            if (t.IsDead) return;
            if (Art.FlatDistance(transform.position, t.transform.position) <= def.boss.reach + t.HitRadius + BossHitSlack)
                t.ReceiveHit(HitDamage, Team.Enemy, null);
        }

        /// <summary>Begins the charged heavy attack aimed at a point (a target, or the store wall).</summary>
        public void StartHeavy(Vector3 aim)
        {
            BossDef b = def.boss;
            aim.y = 0f;
            Vector3 here = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 dir = aim - here;
            HeavyDir = dir.sqrMagnitude > 0.01f ? dir.normalized : (Body != null ? Body.WorldFacing : transform.forward);
            HeavyPoint = b.heavyShape == BossHeavyShape.AtTarget ? aim : here;
            bossHitTarget = null;
            SetPhase(BossPhase.Charging, b.heavyChargeTime);
            Sfx.Play(b.roar, 0.75f);
            GameManager.Post(b.title + " is charging its " + b.heavyName + "! Get clear!");
        }

        void LandHeavy()
        {
            BossDef b = def.boss;
            if (b.heavyShape == BossHeavyShape.AtTarget) mover.Warp(HeavyPoint); // the pounce / eruption lands there
            for (int i = 0; i < Hittable.All.Count; i++)
            {
                Health h = Hittable.All[i] as Health;
                if (h == null || h.IsDead || (h.team != Team.Crew && h.team != Team.Customer)) continue;
                if (InHeavyZone(h.transform.position, h.HitRadius)) h.ReceiveHit(b.heavyDamage * Difficulty.EnemyDamageMult(Difficulty.Day), Team.Enemy, null);
            }
            StoreStructure store = StoreStructure.Instance;
            if (store != null && InHeavyZone(store.NearestAttackPoint(HeavyPoint), 0.5f)) store.Damage(b.heavyStoreDamage);
            HeavyAttacksLanded++;
            heavyCooldownTimer = b.heavyCooldown;
            attacks++;
            Sfx.Play(SfxId.BossSlam);
            SetPhase(BossPhase.Stunned, b.stunTime);
            GameManager.Post(b.title + " is stunned! Hit it now!");
        }

        /// <summary>True if a point (with a hit radius) is inside the heavy attack's zone.</summary>
        public bool InHeavyZone(Vector3 p, float slack)
        {
            BossDef b = def.boss;
            Vector3 v = new Vector3(p.x - HeavyPoint.x, 0f, p.z - HeavyPoint.z);
            float d = v.magnitude;
            if (b.heavyShape != BossHeavyShape.Cone) return d <= b.heavyRadius + slack;
            if (d > b.heavyRadius + slack) return false;
            if (d < 1f) return true;
            return Vector3.Angle(HeavyDir, v) <= b.coneAngle * 0.5f + Mathf.Rad2Deg * Mathf.Atan2(slack, d);
        }

        void SetPhase(BossPhase p, float length)
        {
            BossPhase prev = Phase;
            Phase = p;
            phaseTimer = phaseLength = length;
            if (health != null) health.damageTakenMultiplier = p == BossPhase.Stunned ? def.boss.vulnerableMultiplier : 1f;
            if (prev != p) OnBossPhaseChanged(prev, p);
            UpdateBossVisuals(); // the zone appears / clears the moment the phase changes
        }

        /// <summary>Animator parameters and screen shake for a phase change (host and LAN clients alike).</summary>
        void OnBossPhaseChanged(BossPhase prev, BossPhase now)
        {
            SetBodyBool(HeavyChargeParam, now == BossPhase.Charging);
            SetBodyBool(StunnedParam, now == BossPhase.Stunned);
            if (prev == BossPhase.Charging && now == BossPhase.Stunned)
            {
                SetBodyTrigger(HeavyAttackParam);
                ScreenShake.Add(0.8f);
            }
        }

        void SetBodyBool(string param, bool on)
        {
            Animator a = Body != null ? Body.animator : null;
            if (a != null && a.isActiveAndEnabled && a.runtimeAnimatorController != null && HasParam(a, param, AnimatorControllerParameterType.Bool)) a.SetBool(param, on);
        }

        void SetBodyTrigger(string param)
        {
            Animator a = Body != null ? Body.animator : null;
            if (a != null && a.isActiveAndEnabled && a.runtimeAnimatorController != null && HasParam(a, param, AnimatorControllerParameterType.Trigger)) a.SetTrigger(param);
        }

        static bool HasParam(Animator a, string name, AnimatorControllerParameterType type)
        {
            foreach (AnimatorControllerParameter p in a.parameters) if (p.type == type && p.name == name) return true;
            return false;
        }

        /// <summary>The stand-in's sprite rig (a child of the body), or the primitive look.</summary>
        Transform PulseVisual
        {
            get
            {
                if (Body != null && Body.rig != null && Body.rig.transform != transform) return Body.rig.transform;
                return health != null ? health.visual : null;
            }
        }

        void UpdateBossVisuals()
        {
            BossDef b = def.boss;
            if (telegraph != null)
            {
                telegraph.Show(!dead && Phase == BossPhase.Charging, HeavyPoint, HeavyDir, PhaseProgress);
                telegraph.ShowStun(!dead && Phase == BossPhase.Stunned, transform.position); // "hit it now", in every facing
            }
            // A stand-in body has no charge clip: it swells and shudders while the heavy attack winds up.
            Transform pv = BossStandIn ? PulseVisual : null;
            if (pv != null)
            {
                float pulse = !dead && Phase == BossPhase.Charging ? 1f + 0.05f * PhaseProgress + 0.03f * Mathf.Sin(Time.time * 40f) : 1f;
                pv.localScale = visualBaseScale * pulse;
            }
        }

        /// <summary>Host: the boss died. Extra loot, the event ends, everyone hears about it.</summary>
        void BossDied()
        {
            SetPhase(BossPhase.Hunting, 0f);
            if (telegraph != null) { telegraph.Show(false, Vector3.zero, Vector3.forward, 0f); telegraph.ShowStun(false, Vector3.zero); }
            if (CurrentBoss == this) CurrentBoss = Enemy.All.Find(x => x != null && x != this && x.IsAlive && x.IsBoss); // the next boss's bar
            if (!Net.Simulates) return;
            for (int i = 1; i < GameConfig.BossLootDrops; i++)
                LootDrop.Roll(transform.parent, transform.position + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f)), def);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Director != null && CurrentBoss == null && !gm.Director.MoreBossesTonight) gm.Director.active.Remove(NightEvent.BossFight);
            ScreenShake.Add(0.6f);
            Sfx.Play(def.boss.roar, 0.6f);
            Sfx.Play(SfxId.LevelUp);
            GameManager.Post("BOSS DEFEATED: " + def.boss.title + "!");
        }

        void OnDestroy()
        {
            if (CurrentBoss == this) CurrentBoss = null;
            if (telegraph != null) Destroy(telegraph.gameObject);
        }

        // ---------------------------------------------------------------- LAN

        public void WriteBossNet(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write((byte)Mathf.RoundToInt(PhaseProgress * 255f));
            w.Write(HeavyPoint.x); w.Write(HeavyPoint.z);
            w.Write(HeavyDir.x); w.Write(HeavyDir.z);
        }

        public void ReadBossNet(BinaryReader r)
        {
            BossPhase p = (BossPhase)r.ReadByte();
            netProgress = r.ReadByte() / 255f;
            HeavyPoint = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
            HeavyDir = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
            phaseLength = 0f; // PhaseProgress reads netProgress
            if (p != Phase)
            {
                BossPhase prev = Phase;
                Phase = p;
                // A pounce or eruption warps the host's body to the landing point, often by less than the replica's
                // snap distance: snap here too, so the landing clip doesn't play while the body glides over.
                if (prev == BossPhase.Charging && p == BossPhase.Stunned && def.boss.heavyShape == BossHeavyShape.AtTarget)
                {
                    NetReplica replica = GetComponent<NetReplica>();
                    if (replica != null) replica.Snap(HeavyPoint);
                }
                OnBossPhaseChanged(prev, p);
            }
        }

        // ---------------------------------------------------------------- tests

        /// <summary>Tests: seconds until the next heavy attack may start (0 starts it as soon as a target is in range).</summary>
        public float HeavyCooldownLeft { get { return heavyCooldownTimer; } set { heavyCooldownTimer = value; } }
    }

    /// <summary>
    /// A boss heavy attack's danger zone on the ground: the whole zone in dark red, and a bright fill that grows to its
    /// edge as the charge completes (a disc for slams and eruptions, a wedge for a breath). Juice2 A28: the zone is
    /// inked like the rest of the art, a <see cref="RimWidth"/> ink rim round its outline and a diagonal ink hatch at
    /// <see cref="HatchAlpha"/> over it (fixed to the zone, so the stripes hold still while the fill grows under them),
    /// so a red-shirted crew member standing in it keeps its contrast. Every piece draws below the characters.
    /// </summary>
    public class BossTelegraph : MonoBehaviour
    {
        Transform zone, fill, hatch, rim, stunRing;
        BossDef boss;
        /// <summary>D23: the zone's meshes are built per boss, so this telegraph owns them and frees them in
        /// <see cref="OnDestroy"/> (they leaked on every boss spawn before).</summary>
        readonly List<Mesh> meshes = new List<Mesh>();

        /// <summary>Tests: the meshes this telegraph built (all destroyed with it).</summary>
        public IReadOnlyList<Mesh> OwnedMeshes { get { return meshes; } }

        public static readonly Color StunGold = new Color(1f, 0.78f, 0.18f);
        /// <summary>The art's ink, #15110C.</summary>
        public static readonly Color Ink = new Color(0.082f, 0.067f, 0.047f);
        /// <summary>Width of the ink rim round the zone's outline (units).</summary>
        public const float RimWidth = 0.12f;
        /// <summary>Opacity of the diagonal hatch over the zone.</summary>
        public const float HatchAlpha = 0.55f;
        /// <summary>Hatch period on the ground (units): one ink stripe every 0.45 m, a quarter of it wide.</summary>
        const float HatchPeriod = 0.45f;
        /// <summary>Sorting order of the zone pieces: under the enemy shadows (-10) and every character.</summary>
        const int ZoneOrder = -20;
        static Material inkMat, hatchMat;

        /// <summary>True while the gold "hit it now" ring is under a stunned boss.</summary>
        public bool StunVisible { get { return stunRing != null && stunRing.gameObject.activeSelf; } }
        /// <summary>The stun ring's inner radius: just outside the boss's body.</summary>
        public float StunRingRadius { get; private set; }

        public bool Visible { get { return zone != null && zone.gameObject.activeSelf; } }

        public static BossTelegraph Create(Transform parent, BossDef b)
        {
            GameObject go = Art.Empty("BossTelegraph", parent, Vector3.zero);
            BossTelegraph t = go.AddComponent<BossTelegraph>();
            t.boss = b;
            float degrees = b.heavyShape == BossHeavyShape.Cone ? b.coneAngle : 360f;
            Mesh shape = t.Own(Fan(b.heavyRadius, degrees));
            t.zone = Piece("Zone", go.transform, shape, new Color(0.45f, 0.04f, 0.03f), 0.03f);
            t.fill = Piece("Fill", go.transform, shape, new Color(1f, 0.22f, 0.08f), 0.05f);
            if (HatchMaterial != null)
                t.hatch = Piece("Hatch", go.transform, t.Own(Fan(b.heavyRadius, degrees, new Color(Ink.r, Ink.g, Ink.b, HatchAlpha))), HatchMaterial, 0.055f);
            t.rim = Piece("Rim", go.transform, t.Own(Outline(b.heavyRadius, degrees, RimWidth)), InkMaterial, 0.06f);
            t.StunRingRadius = EnemyAppearance.BossRadius(b.kind) + 0.4f;
            t.stunRing = Piece("StunRing", parent, t.Own(Ring(t.StunRingRadius, t.StunRingRadius + 0.35f)), StunGold, 0.06f);
            // The gold stun ring gets the same ink edge, inside and out (a child, so it pulses and hides with it).
            Piece("Ink", t.stunRing, t.Own(Ring(t.StunRingRadius - 0.06f, t.StunRingRadius, Ink)), InkMaterial, 0.002f);
            Piece("InkOuter", t.stunRing, t.Own(Ring(t.StunRingRadius + 0.35f, t.StunRingRadius + 0.41f, Ink)), InkMaterial, 0.002f);
            t.Show(false, Vector3.zero, Vector3.forward, 0f);
            t.ShowStun(false, Vector3.zero);
            return t;
        }

        Mesh Own(Mesh m)
        {
            meshes.Add(m);
            return m;
        }

        static Transform Piece(string name, Transform parent, Mesh mesh, Color c, float y)
        {
            return Piece(name, parent, mesh, Art.Mat(c), y);
        }

        static Transform Piece(string name, Transform parent, Mesh mesh, Material mat, float y)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : Art.Mat(Ink);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = ZoneOrder;
            return go.transform;
        }

        /// <summary>Unlit ink (vertex colour) for the rims: alpha-blended, so it sorts with ZoneOrder under the sprites.</summary>
        static Material InkMaterial
        {
            get
            {
                if (inkMat == null) inkMat = LotPropArt.Fx("BossZoneInk", Texture2D.whiteTexture);
                return inkMat;
            }
        }

        /// <summary>The diagonal hatch: a tiling stripe texture (one hard stripe across a quarter of each period) times
        /// the mesh's ink vertex colour at <see cref="HatchAlpha"/>.</summary>
        static Material HatchMaterial
        {
            get
            {
                if (hatchMat != null) return hatchMat;
                const int n = 32;
                Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "BossZoneHatch", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                Color32[] px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        px[y * n + x] = (x + y) % n < n / 4 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                tex.SetPixels32(px);
                tex.Apply(false, true);
                hatchMat = LotPropArt.Fx("BossZoneHatch", tex);
                return hatchMat;
            }
        }

        /// <summary>A flat fan on the ground, pointing along +Z: a full disc at 360 degrees. UVs are ground metres over
        /// the hatch period (the hatch tiles at a fixed size whatever the zone's radius); colour is the vertex colour the
        /// ink and hatch materials multiply by.</summary>
        static Mesh Fan(float radius, float degrees) { return Fan(radius, degrees, Color.white); }

        static Mesh Fan(float radius, float degrees, Color color)
        {
            int seg = Mathf.Max(8, Mathf.CeilToInt(degrees / 6f));
            Vector3[] v = new Vector3[seg + 2];
            int[] tri = new int[seg * 3];
            v[0] = Vector3.zero;
            float start = -degrees * 0.5f;
            for (int i = 0; i <= seg; i++)
            {
                float a = (start + degrees * i / seg) * Mathf.Deg2Rad;
                v[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            }
            for (int i = 0; i < seg; i++) { tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = i + 2; }
            return Build("BossTelegraphFan", v, tri, color);
        }

        /// <summary>The ink rim of a fan: a band <paramref name="width"/> wide just inside its curved edge, and for a wedge
        /// the two straight edges as well, so the whole outline is inked.</summary>
        static Mesh Outline(float radius, float degrees, float width)
        {
            bool wedge = degrees < 359.9f;
            int seg = Mathf.Max(8, Mathf.CeilToInt(degrees / 6f));
            List<Vector3> v = new List<Vector3>();
            List<int> tri = new List<int>();
            float start = -degrees * 0.5f;
            for (int i = 0; i <= seg; i++)
            {
                float a = (start + degrees * i / seg) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * (radius - width));
                v.Add(d * radius);
                if (i == seg) break;
                int k = i * 2;
                tri.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            if (wedge)
            {
                for (int e = 0; e < 2; e++)
                {
                    float a = (e == 0 ? start : start + degrees) * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    // d's derivative along the arc points into the wedge from its first edge, out of it from its last.
                    Vector3 n = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * (e == 0 ? width : -width);
                    int k = v.Count;
                    v.Add(Vector3.zero); v.Add(d * radius); v.Add(n); v.Add(d * radius + n);
                    tri.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
                }
            }
            return Build("BossTelegraphRim", v.ToArray(), tri.ToArray(), Ink);
        }

        static Mesh Build(string name, Vector3[] v, int[] tri, Color color)
        {
            Vector2[] uv = new Vector2[v.Length];
            Color[] col = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                uv[i] = new Vector2(v[i].x, v[i].z) / HatchPeriod;
                col[i] = color;
            }
            Mesh m = new Mesh { name = name };
            m.vertices = v;
            m.uv = uv;
            m.colors = col;
            m.triangles = tri;
            m.RecalculateNormals();
            return m;
        }

        /// <summary>A flat ring on the ground between two radii.</summary>
        static Mesh Ring(float inner, float outer) { return Ring(inner, outer, Color.white); }

        static Mesh Ring(float inner, float outer, Color color)
        {
            const int seg = 48;
            Vector3[] v = new Vector3[seg * 2];
            int[] tri = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v[i * 2] = d * inner;
                v[i * 2 + 1] = d * outer;
                int n = (i + 1) % seg;
                tri[i * 6] = i * 2; tri[i * 6 + 1] = i * 2 + 1; tri[i * 6 + 2] = n * 2;
                tri[i * 6 + 3] = n * 2; tri[i * 6 + 4] = i * 2 + 1; tri[i * 6 + 5] = n * 2 + 1;
            }
            return Build("BossStunRing", v, tri, color);
        }

        /// <summary>The pulsing gold ring under a stunned boss (the 2x damage window).</summary>
        public void ShowStun(bool on, Vector3 at)
        {
            if (stunRing == null) return;
            stunRing.gameObject.SetActive(on);
            if (!on) return;
            stunRing.position = new Vector3(at.x, 0.06f, at.z);
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 9f);
            stunRing.localScale = new Vector3(pulse, 1f, pulse);
        }

        void OnDestroy()
        {
            if (stunRing != null) Destroy(stunRing.gameObject);
            for (int i = 0; i < meshes.Count; i++)
            {
                if (meshes[i] == null) continue;
                if (Application.isPlaying) Destroy(meshes[i]);
                else DestroyImmediate(meshes[i]); // the editor capture (EnemyPipelineCapture.Boss) builds zones outside play
            }
            meshes.Clear();
        }

        public void Show(bool on, Vector3 point, Vector3 dir, float progress)
        {
            if (zone == null) return;
            zone.gameObject.SetActive(on);
            fill.gameObject.SetActive(on);
            if (hatch != null) hatch.gameObject.SetActive(on);
            if (rim != null) rim.gameObject.SetActive(on);
            if (!on) return;
            transform.position = new Vector3(point.x, 0f, point.z);
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z).normalized);
            float s = Mathf.Lerp(0.05f, 1f, Mathf.Clamp01(progress));
            fill.localScale = new Vector3(s, 1f, s);
        }
    }
}
