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

        StoreLayout layout;
        bool nightStarted;
        bool escalated;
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
            int count = Random.Range(OpeningEventsMin, OpeningEventsMax + 1);
            for (int i = 0; i < count; i++) TriggerRandom();
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing || !nightStarted || escalated || !Net.Simulates) return;
            if (gm.DayElapsed >= GameConfig.DaytimeLength + EscalationDelay && !suppressRandomEvents) // one minute into the night
            {
                escalated = true;
                TriggerRandom();
            }
        }

        void TriggerRandom()
        {
            List<NightEvent> options = new List<NightEvent>();
            foreach (NightEvent e in System.Enum.GetValues(typeof(NightEvent)))
                if (!active.Contains(e)) options.Add(e);
            if (options.Count == 0) return;
            Trigger(options[Random.Range(0, options.Count)]);
        }

        public void Trigger(NightEvent e)
        {
            active.Add(e);
            GameManager.Post("EVENT: " + GameConfig.EventName(e) + "!");
            Sfx.Play(SfxId.Alarm);
            switch (e)
            {
                case NightEvent.PanickedMob: StartCoroutine(Horde(GameConfig.Protester, Random.Range(GameConfig.MobMin, GameConfig.MobMax + 1), MobSpawnInterval, null)); break;
                case NightEvent.ZombieOutbreak: StartCoroutine(Horde(GameConfig.Zombie, Random.Range(GameConfig.ZombieMin, GameConfig.ZombieMax + 1), ZombieSpawnInterval, null)); break;
                case NightEvent.RivalStore: StartCoroutine(RivalVans()); break;
                case NightEvent.Mist: StartMist(); break;
                case NightEvent.Tornado: Tornado.Spawn(transform, layout); break;
                case NightEvent.AlienInvasion: AlienShip.Spawn(transform, layout); break;
                case NightEvent.HellOnEarth: StartCoroutine(HellOnEarth()); break;
            }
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
                while (Enemy.All.Count >= MaxEnemies) yield return new WaitForSeconds(1f);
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
            int demons = Random.Range(GameConfig.DemonMin, GameConfig.DemonMax + 1);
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

        /// <summary>A walkable spot outside the store for a hell portal, kept apart from the other portals.</summary>
        Vector3 PortalPoint(List<Vector3> others)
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
                foreach (Vector3 o in others) if (Art.FlatDistance(o, p) < HellPortal.Radius * 4f) { clear = false; break; }
                if (clear) break;
            }
            return best;
        }

        IEnumerator RivalVans()
        {
            int total = Random.Range(GameConfig.RivalMin, GameConfig.RivalMax + 1);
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
            int count = Random.Range(GameConfig.BeastMin, GameConfig.BeastMax + 1);
            for (int i = 0; i < count; i++)
            {
                Vector3 p;
                if (layout != null && layout.ambushPoints.Count > 0)
                    p = layout.ambushPoints[Random.Range(0, layout.ambushPoints.Count)] + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                else p = new Vector3(Random.Range(-20f, 20f), 0f, Random.Range(-30f, -14f));
                Enemy.Spawn(transform, p, GameConfig.TentacleBeast, true);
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
            Art.Box("Body", van.transform, new Vector3(0f, 1.1f, 0f), new Vector3(2.2f, 2f, 4.5f), new Color(0.85f, 0.85f, 0.8f), false);
            Art.Box("Logo", van.transform, new Vector3(1.11f, 1.2f, 0f), new Vector3(0.02f, 0.8f, 2.5f), new Color(0.1f, 0.25f, 0.55f), false);
            return van.AddComponent<RivalVan>();
        }
    }
}
