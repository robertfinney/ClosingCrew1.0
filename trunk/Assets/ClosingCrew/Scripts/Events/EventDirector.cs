using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Dynamic event director. When nighttime begins a variable number of events fire in succession or
    /// simultaneously, and more are added as the night goes on (GDD "Survive at all costs").
    /// </summary>
    public class EventDirector : MonoBehaviour
    {
        public readonly List<NightEvent> active = new List<NightEvent>();
        public const int MaxEnemies = 70;
        public const int OpeningEventsMin = 1, OpeningEventsMax = 2; // random events when night falls
        public const float EscalationDelay = 60f;  // one more random event this long into the night
        public const float MobSpawnInterval = 0.35f;
        public const float ZombieSpawnInterval = 0.25f;
        public const float RivalSpawnInterval = 0.3f;
        public const int HordeEdgeGroup = 6;       // a horde picks a new map-edge spawn point every this many enemies
        public const float PortalGapMin = 1.5f, PortalGapMax = 3f; // seconds between Hell on Earth portals
        public const float WormHoleGapMin = 1.5f, WormHoleGapMax = 3f; // seconds between Giant Worms holes

        StoreLayout layout;
        bool nightStarted;
        bool escalated;
        int bossesSpawned;
        int escalations;
        bool merchantRolled;
        float merchantAt = -1f;
        MerchantCaravan merchant;

        /// <summary>The caravan of the current day (tests), or null.</summary>
        public MerchantCaravan Merchant { get { return merchant; } }
        bool mistOn;

        /// <summary>
        /// Review only (Style Guide perf runs and tests): the director fires no random or escalation events, so a
        /// measured window holds only the events a scenario triggers by name (N3). Off in play.
        /// </summary>
        public bool suppressRandomEvents;

        public void Init(StoreLayout l)
        {
            layout = l;
            RenderSettings.fog = false;
        }

        MistVolume mist;

        void OnDisable()
        {
            if (mistOn) RenderSettings.fog = false;
            if (mist != null) Destroy(mist.gameObject);
        }

        /// <summary>The visible mist (null until the mist event): fades in over 3 s, clears around local players.</summary>
        public MistVolume Mist { get { return mist; } }

        public void StartNight()
        {
            if (nightStarted) return;
            nightStarted = true;
            if (suppressRandomEvents) return;
            int min, max;
            Difficulty.OpeningEvents(WorkDay, out min, out max); // more events per night on later days
            int count = Random.Range(min, max + 1);
            for (int i = 0; i < count; i++) TriggerRandom();
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing || !Net.Simulates) return;
            UpdateMerchant(gm);
            if (!nightStarted) return;
            // Boss nights (Difficulty.BossesOn): the first boss a little after the opening events, any others 40 s apart.
            int bosses = suppressRandomEvents ? 0 : Difficulty.BossesOn(gm.WorkDay);
            if (bossesSpawned < bosses && gm.DayElapsed >= GameConfig.DaytimeLength + GameConfig.BossArrivalDelay + bossesSpawned * Difficulty.BossGap)
                Trigger(NightEvent.BossFight);
            if (escalated && !Difficulty.RepeatsEscalation(gm.WorkDay)) return;
            // One more event a minute into the night; from day 7, another every minute after that.
            if (gm.DayElapsed >= GameConfig.DaytimeLength + EscalationDelay * (escalations + 1) && !suppressRandomEvents)
            {
                escalated = true;
                escalations++;
                TriggerRandom();
            }
        }

        /// <summary>The work day the random picks are for (the GameManager's; 1 without one).</summary>
        public int WorkDay { get { GameManager gm = GameManager.Instance; return gm != null ? gm.WorkDay : 1; } }

        /// <summary>The events a random pick can choose tonight: on today's work day (NightEventStats.csv Work Day
        /// column) and not already running.</summary>
        public List<NightEvent> RandomOptions()
        {
            List<NightEvent> options = new List<NightEvent>();
            int day = WorkDay;
            foreach (NightEvent e in System.Enum.GetValues(typeof(NightEvent)))
                if (!active.Contains(e) && !GameConfig.IsScriptedEvent(e) && GameConfig.EventOnDay(e, day)) options.Add(e);
            return options;
        }

        void TriggerRandom()
        {
            List<NightEvent> options = RandomOptions();
            if (options.Count == 0) return;
            Trigger(options[Random.Range(0, options.Count)]);
        }

        public void Trigger(NightEvent e)
        {
            if (e == NightEvent.BossFight) { StartBossFight(); return; }
            if (e == NightEvent.MerchantCaravan) { StartMerchant(); return; }
            active.Add(e);
            GameManager.Post("EVENT: " + GameConfig.EventName(e) + "!");
            Sfx.Play(SfxId.Alarm);
            switch (e)
            {
                case NightEvent.PanickedMob: StartCoroutine(Horde(GameConfig.Protester, Difficulty.Horde(Random.Range(GameConfig.MobMin, GameConfig.MobMax + 1)), MobSpawnInterval, null)); break;
                case NightEvent.ZombieOutbreak: StartCoroutine(Horde(GameConfig.Zombie, Difficulty.Horde(Random.Range(GameConfig.ZombieMin, GameConfig.ZombieMax + 1)), ZombieSpawnInterval, null)); break;
                case NightEvent.RivalStore: StartCoroutine(RivalVans()); break;
                case NightEvent.Mist: StartMist(); break;
                case NightEvent.Tornado: Tornado.Spawn(transform, layout); break;
                case NightEvent.AlienInvasion: AlienShip.Spawn(transform, layout); break;
                case NightEvent.HellOnEarth: StartCoroutine(HellOnEarth()); break;
                case NightEvent.GiantWorms: StartCoroutine(GiantWorms()); break;
                case NightEvent.RobotUprising: RobotUprising(); break;
            }
        }

        /// <summary>
        /// The merchant caravan, work days 4 on: once a day there's a <see cref="GameConfig.MerchantChance"/> it rolls into
        /// the parking lot some time in the daytime; it drives off when night falls.
        /// </summary>
        void UpdateMerchant(GameManager gm)
        {
            if (gm.Phase != DayPhase.Daytime)
            {
                if (merchant != null) { merchant.Leave(); merchant = null; }
                active.Remove(NightEvent.MerchantCaravan);
                return;
            }
            if (!merchantRolled)
            {
                merchantRolled = true;
                bool comes = !suppressRandomEvents && gm.WorkDay >= GameConfig.MerchantFirstDay && Random.value < GameConfig.MerchantChance;
                merchantAt = comes ? Random.Range(GameConfig.MerchantArriveMin, GameConfig.MerchantArriveMax) : -1f;
            }
            if (merchantAt >= 0f && merchant == null && gm.DayElapsed >= merchantAt) { merchantAt = -1f; StartMerchant(); }
        }

        void StartMerchant()
        {
            if (merchant != null) return;
            Vector3 at;
            if (!GameManager.StrayCartSpot(layout, new List<Vector3>(), out at)) at = EdgePoint();
            merchant = MerchantCaravan.Spawn(transform, at, new System.Random(Random.Range(int.MinValue, int.MaxValue)));
            if (!active.Contains(NightEvent.MerchantCaravan)) active.Add(NightEvent.MerchantCaravan);
            GameManager.Post("EVENT: A merchant caravan pulls into the parking lot! Spend your salary on one-of-a-kind gear before nightfall.");
            Sfx.Play(SfxId.Alarm);
            Sfx.Play(SfxId.Cash);
        }

        /// <summary>True while tonight still has bosses to come.</summary>
        public bool MoreBossesTonight { get { return bossesSpawned < Difficulty.BossesOn(WorkDay); } }

        /// <summary>The boss of the last boss fight (tests).</summary>
        public Enemy LastBoss { get; private set; }

        /// <summary>Tests and review: the next boss fight uses this boss instead of a random one.</summary>
        public BossKind? forcedBoss;

        /// <summary>
        /// Work day 3's boss: one of the five, rolled at random, walks in from the edge of the map. The banner names it
        /// ("BOSS: BIGFOOT") and its own roar plays over the event alarm.
        /// </summary>
        void StartBossFight()
        {
            bossesSpawned++;
            BossKind kind = forcedBoss ?? PickBoss();
            forcedBoss = null;
            GameManager gmb = GameManager.Instance;
            if (gmb != null) gmb.bossesFought.Add(kind);
            EnemyDef def = GameConfig.Boss(kind);
            LastBoss = Enemy.Spawn(transform, EdgePoint(), def, false);
            if (!active.Contains(NightEvent.BossFight)) active.Add(NightEvent.BossFight);
            GameManager.Post("BOSS: " + def.boss.title + " is coming for the store!");
            Sfx.Play(SfxId.Alarm);
            Sfx.Play(def.boss.roar);
            ScreenShake.Add(0.5f);
        }

        /// <summary>A boss not fought yet this run (or not yet tonight), else any.</summary>
        BossKind PickBoss()
        {
            GameManager gm = GameManager.Instance;
            List<BossKind> fresh = new List<BossKind>();
            for (int i = 0; i < GameConfig.Bosses.Length; i++)
            {
                BossKind k = (BossKind)i;
                if (gm == null || !gm.bossesFought.Contains(k)) fresh.Add(k);
            }
            if (fresh.Count == 0)
                for (int i = 0; i < GameConfig.Bosses.Length; i++)
                {
                    BossKind k = (BossKind)i;
                    bool tonight = false;
                    foreach (Enemy e in Enemy.All) if (e != null && e.IsAlive && e.IsBoss && e.def.boss.kind == k) tonight = true;
                    if (!tonight) fresh.Add(k);
                }
            if (fresh.Count == 0) return (BossKind)Random.Range(0, GameConfig.Bosses.Length);
            return fresh[Random.Range(0, fresh.Count)];
        }

        Vector3 EdgePoint()
        {
            if (layout == null || layout.edgeSpawnPoints.Count == 0) return new Vector3(0f, 0f, -40f);
            Vector3 p = layout.edgeSpawnPoints[Random.Range(0, layout.edgeSpawnPoints.Count)];
            return p + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
        }

        IEnumerator Horde(EnemyDef def, int count, float interval, Vector3? origin)
        {
            Vector3 spawn = origin.HasValue ? origin.Value : EdgePoint();
            for (int i = 0; i < count; i++)
            {
                while (Enemy.All.Count >= Difficulty.EnemyCap(WorkDay)) yield return new WaitForSeconds(1f);
                if (i % HordeEdgeGroup == 0 && !origin.HasValue) spawn = EdgePoint();
                Vector3 p = spawn + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                Enemy.Spawn(transform, p, def, false);
                yield return new WaitForSeconds(interval);
            }
        }

        /// <summary>Demons spawned by Hell on Earth across all its groups (tests: 2-5).</summary>
        public int LastHellDemonCount { get; private set; }

        /// <summary>
        /// Hell on Earth: 2-5 demons split into 1-3 groups (every group at least one demon). Each group climbs out of
        /// its own fiery portal in the ground, a couple of seconds apart, somewhere outside the store.
        /// </summary>
        IEnumerator HellOnEarth()
        {
            int demons = Difficulty.Horde(Random.Range(GameConfig.DemonMin, GameConfig.DemonMax + 1));
            int groups = Mathf.Min(Random.Range(1, GameConfig.HellPortalsMax + 1), demons);
            int[] sizes = new int[groups];
            for (int g = 0; g < groups; g++) sizes[g] = 1;
            for (int i = groups; i < demons; i++) sizes[Random.Range(0, groups)]++;
            LastHellDemonCount = demons;
            List<Vector3> used = new List<Vector3>();
            for (int g = 0; g < groups; g++)
            {
                Vector3 p = PortalPoint(used);
                used.Add(p);
                HellPortal.Spawn(transform, p, sizes[g]);
                yield return new WaitForSeconds(Random.Range(PortalGapMin, PortalGapMax));
            }
        }

        /// <summary>Giant worms spawned by Giant Worms across all its holes (tests: 10-20).</summary>
        public int LastWormCount { get; private set; }

        /// <summary>
        /// Giant Worms: 10-20 worms split into 1-3 groups (each at least one worm). Each group bursts out of its own hole
        /// in the ground outside the store, the holes opening a couple of seconds apart.
        /// </summary>
        IEnumerator GiantWorms()
        {
            int worms = Difficulty.Horde(Random.Range(GameConfig.WormMin, GameConfig.WormMax + 1));
            int[] sizes = Split(worms, GameConfig.WormHolesMax);
            LastWormCount = worms;
            List<Vector3> used = new List<Vector3>();
            for (int g = 0; g < sizes.Length; g++)
            {
                Vector3 p = PortalPoint(used, WormHole.Radius);
                used.Add(p);
                WormHole.Spawn(transform, p, sizes[g]);
                yield return new WaitForSeconds(Random.Range(WormHoleGapMin, WormHoleGapMax));
            }
        }

        /// <summary>count split into 1..maxGroups groups of at least one.</summary>
        static int[] Split(int count, int maxGroups)
        {
            int groups = Mathf.Max(1, Mathf.Min(Random.Range(1, maxGroups + 1), count));
            int[] sizes = new int[groups];
            for (int g = 0; g < groups; g++) sizes[g] = 1;
            for (int i = groups; i < count; i++) sizes[Random.Range(0, groups)]++;
            return sizes;
        }

        /// <summary>Synthetic robots spawned by the last Robot Uprising (tests: 5-10).</summary>
        public int LastRobotCount { get; private set; }

        /// <summary>
        /// Robot Uprising: 5-10 synthetic robots appear all at once at the ambush points outside the store, each in a
        /// burst of sparks, and march on the store (they hunt crew and customers in range, else assault the walls).
        /// </summary>
        void RobotUprising()
        {
            int count = Difficulty.Horde(Random.Range(GameConfig.RobotMin, GameConfig.RobotMax + 1));
            LastRobotCount = count;
            for (int i = 0; i < count; i++)
            {
                if (Enemy.All.Count >= Difficulty.EnemyCap(WorkDay)) break; // NightEventStats: at most MaxEnemies alive at once (eval D9)
                Vector3 p = AmbushPoint();
                Enemy.Spawn(transform, p, GameConfig.SyntheticRobot, false);
                Vfx.ShockImpact(transform, p + Vector3.up * 1f); // an electric flash as each robot powers up
            }
        }

        Vector3 AmbushPoint()
        {
            if (layout != null && layout.ambushPoints.Count > 0)
                return layout.ambushPoints[Random.Range(0, layout.ambushPoints.Count)] + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
            return new Vector3(Random.Range(-20f, 20f), 0f, Random.Range(-30f, -14f));
        }

        Vector3 PortalPoint(List<Vector3> others) { return PortalPoint(others, HellPortal.Radius); }

        /// <summary>A walkable spot outside the store for a hell portal or worm hole, kept apart from the others.</summary>
        Vector3 PortalPoint(List<Vector3> others, float radius)
        {
            Vector3 best = Vector3.zero;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 p;
                if (layout != null && layout.ambushPoints.Count > 0)
                    p = layout.ambushPoints[Random.Range(0, layout.ambushPoints.Count)] + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                else p = new Vector3(Random.Range(-20f, 20f), 0f, Random.Range(-30f, -14f));
                UnityEngine.AI.NavMeshHit hit;
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
                p.y = 0f;
                best = p;
                bool clear = true;
                foreach (Vector3 o in others) if (Art.FlatDistance(o, p) < radius * 4f) { clear = false; break; }
                if (clear) break;
            }
            return best;
        }

        IEnumerator RivalVans()
        {
            int total = Difficulty.Horde(Random.Range(GameConfig.RivalMin, GameConfig.RivalMax + 1));
            int vans = GameConfig.RivalVans;
            for (int v = 0; v < vans; v++)
            {
                Vector3 p = EdgePoint() * 0.8f;
                p.y = 0f;
                GameObject van = RivalVan.Build(transform, p).gameObject;
                van.transform.rotation = Quaternion.LookRotation(Art.Flat(-p).normalized + Vector3.forward * 0.001f);
                yield return StartCoroutine(Horde(GameConfig.RivalCrew, total / vans, RivalSpawnInterval, p + van.transform.right * 2.5f));
            }
        }

        public bool MistOn { get { return mistOn; } }

        void FogOn()
        {
            mistOn = true;
            // Style Guide items k, l: the mist sheets fade in over 3 s and clear around each local player; a light
            // distance fog fades in with them (MistVolume drives its density from 0).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0f;
            RenderSettings.fogColor = new Color(0.2f, 0.23f, 0.24f);
            if (mist == null) mist = MistVolume.Create(transform, StoreInterior());
            GameManager gm = GameManager.Instance;
            if (PostFx.Instance != null && gm != null) PostFx.Instance.SetMood(gm.Phase, true); // desaturated, low-contrast mist grade
        }

        /// <summary>LAN client: the host's active events (shown on the HUD) and its mist.</summary>
        public void ApplyNet(List<NightEvent> events, bool mist)
        {
            active.Clear();
            active.AddRange(events);
            if (mist && !mistOn) FogOn();
        }

        /// <summary>The store's floor area, where the mist is thinner.</summary>
        Bounds StoreInterior()
        {
            // The store building's own walls (generated map), else the prototype store's size (Tech Director audit).
            if (layout != null && layout.map != null)
            {
                DestructibleBuilding store = null;
                foreach (DestructibleBuilding d in layout.map.GetComponentsInChildren<DestructibleBuilding>(true))
                    if (d.buildingName == "Grocery Store") { store = d; break; }
                if (store != null)
                {
                    Renderer[] rs = store.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        Bounds b = rs[0].bounds;
                        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                        return b;
                    }
                }
            }
            return new Bounds(Vector3.zero, new Vector3(36f, 5f, 22f));
        }

        void StartMist()
        {
            FogOn();
            int count = Difficulty.Horde(Random.Range(GameConfig.BeastMin, GameConfig.BeastMax + 1));
            for (int i = 0; i < count; i++)
            {
                Vector3 p;
                if (layout != null && layout.ambushPoints.Count > 0)
                    p = layout.ambushPoints[Random.Range(0, layout.ambushPoints.Count)] + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                else p = new Vector3(Random.Range(-20f, 20f), 0f, Random.Range(-30f, -14f));
                Enemy.Spawn(transform, p, GameConfig.TentacleBeast, false); // they come out of the mist hunting
            }
        }
    }

    /// <summary>A rival grocery store's van (Fight with other grocery store). Registered so LAN clients see it too.</summary>
    public class RivalVan : MonoBehaviour
    {
        public static readonly List<RivalVan> All = new List<RivalVan>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static RivalVan Build(Transform parent, Vector3 p)
        {
            GameObject van = Art.Empty("RivalStoreVan", parent, p);
            // "Value Barn" step van (voxel body, front toward +z), the red sign panels and their white lettering (LEV-69).
            LotPropArt.Part("Body", van.transform, Vector3.zero, LotPropModels.VanBody(), LotPropArt.AtlasOr(new Color(0.85f, 0.85f, 0.8f)));
            LotPropArt.Part("Logo", van.transform, Vector3.zero, LotPropModels.VanSignPanels(), LotPropArt.Tinted(LotPropModels.BarnRed));
            LotPropArt.Part("LogoText", van.transform, Vector3.zero, LotPropModels.VanLettering(), LotPropArt.AtlasOr(Color.white));
            return van.AddComponent<RivalVan>();
        }
    }
}
