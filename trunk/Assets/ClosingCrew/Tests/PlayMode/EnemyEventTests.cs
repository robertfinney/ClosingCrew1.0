using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The generated enemies in the real game: loads ClosingCrew.unity, starts a work day, fires the night events and
    /// checks that every event enemy is a generated prefab body (Enemy Generator Pipeline) driven by the prototype
    /// Enemy brain, that hordes move and fight, and that nothing logs an error. Saves a capture of the night.
    /// </summary>
    public class EnemyEventTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const float Timeout = 240f;

        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(4321);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            // Leave no game world behind (store geometry, camera rig, enemies, NavMesh): later fixtures build their own.
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            UnityEngine.AI.NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
            HellPortal.All.Clear();
            WormHole.All.Clear();
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > Timeout) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator NightEvents_SpawnTheGeneratedEnemies_WhichHuntAndFight()
        {
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            Assert.AreEqual(GameState.Playing, Gm.State);
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true; // keep the day going
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            Assert.IsNotNull(Gm.Director, "No EventDirector");

            foreach (NightEvent e in new[] { NightEvent.ZombieOutbreak, NightEvent.PanickedMob, NightEvent.RivalStore, NightEvent.Mist, NightEvent.AlienInvasion })
                if (!Gm.Director.active.Contains(e)) Gm.Director.Trigger(e);
            Time.timeScale = 4f;
            yield return WaitUntil(() => Enemy.All.Count >= 25, "25 event enemies");

            Dictionary<Enemy, Vector3> start = new Dictionary<Enemy, Vector3>();
            HashSet<EnemyType> types = new HashSet<EnemyType>();
            foreach (Enemy e in Enemy.All)
            {
                Assert.IsNotNull(e.Body, e.name + " is a primitive prototype enemy, not a generated prefab");
                Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
                Assert.IsEmpty(e.GetComponentsInChildren<CrewMemberInput>(true), e.name);
                start[e] = e.transform.position;
                types.Add(e.Body.enemyType);
            }
            Assert.IsTrue(types.Contains(EnemyType.Zombie), "no zombies from the outbreak");
            Assert.IsTrue(types.Contains(EnemyType.Human), "no humans from the mob / rivals");
            Assert.IsTrue(types.Contains(EnemyType.TentacleBeast), "no beasts from the mist");

            bool walked = false, attacked = false;
            float until = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < until && !(walked && attacked))
            {
                foreach (Enemy e in Enemy.All)
                {
                    if (e == null || e.Body == null) continue;
                    if (e.Body.State == EnemyController.EnemyState.Walk) walked = true;
                    if (e.Body.State == EnemyController.EnemyState.Attack) attacked = true;
                }
                yield return null;
            }
            Assert.IsTrue(walked, "no generated enemy walked toward its prey or the store");
            Assert.IsTrue(attacked, "no generated enemy attacked a crew member, customer or the store wall");
            // Hunters walk and strike within frames (mist beasts no longer wait in ambush): give the hordes time to move.
            int moved = 0;
            float moveUntil = Time.realtimeSinceStartup + 60f;
            while (true)
            {
                moved = 0;
                foreach (KeyValuePair<Enemy, Vector3> kv in start)
                    if (kv.Key != null && Vector3.Distance(kv.Key.transform.position, kv.Value) > 1f) moved++;
                if (moved > 5 || Time.realtimeSinceStartup > moveUntil) break;
                yield return null;
            }
            Assert.Greater(moved, 5, "hordes did not move");
            Time.timeScale = 1f;
            Capture();
        }

        [UnityTest]
        public IEnumerator HellOnEarth_FieryPortalsReleaseDemons_WhichHuntTheCrewAndCustomers()
        {
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true; // only this event runs
            Gm.StartWorkDay();
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;

            Assert.AreEqual("Hell on Earth", GameConfig.EventName(NightEvent.HellOnEarth));
            Assert.AreEqual("“A portal to hell opens and demons spill forth...”", GameConfig.EventDescription(NightEvent.HellOnEarth));
            Assert.AreEqual(0f, GameConfig.Demon.storeDamage, "demons hunt people, not the store walls");
            Gm.Director.Trigger(NightEvent.HellOnEarth);
            Assert.IsTrue(Gm.Director.active.Contains(NightEvent.HellOnEarth));
            int total = Gm.Director.LastHellDemonCount;
            Assert.That(total, Is.InRange(2, 5), "2-5 demons");

            yield return WaitUntil(() => HellPortal.All.Count > 0, "a hell portal");
            HellPortal portal = HellPortal.All[0];
            Assert.That(portal.DemonsLeft, Is.InRange(1, 5), "each group has at least one demon");
            // The burning Vodka's fire: scorch decal, flipbook flames and embers, orange glow.
            Assert.IsNotNull(portal.transform.Find("Scorch"), "scorch decal");
            Assert.IsNotNull(portal.transform.Find("Flames"), "fire flames");
            Assert.IsNotNull(portal.transform.Find("Embers"), "fire embers");
            if (Vfx.Mobile) Assert.IsNull(portal.GetComponentInChildren<Light>(), "no portal light on the Mobile tier (Juice2 A47)");
            else Assert.IsNotNull(portal.GetComponentInChildren<Light>(), "fire glow");

            Time.timeScale = 4f;
            HashSet<Enemy> demons = new HashSet<Enemy>();
            int portalsSeen = 0;
            HashSet<HellPortal> portals = new HashSet<HellPortal>();
            bool walked = false, attacked = false;
            float until = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < until && !(demons.Count >= total && walked && attacked && HellPortal.All.Count == 0))
            {
                foreach (HellPortal hp in HellPortal.All) if (portals.Add(hp)) portalsSeen++;
                foreach (Enemy e in Enemy.All)
                {
                    if (e == null || e.def != GameConfig.Demon) continue;
                    if (demons.Add(e))
                    {
                        Assert.IsNotNull(e.Body, e.name + " is not a generated demon prefab");
                        Assert.AreEqual(EnemyType.Demon, e.Body.enemyType);
                        Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
                    }
                    if (e.Body == null) continue;
                    if (e.Body.State == EnemyController.EnemyState.Walk) walked = true;
                    if (e.Body.State == EnemyController.EnemyState.Attack) attacked = true;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(total, demons.Count, "every demon climbed out");
            Assert.That(portalsSeen, Is.InRange(1, 3), "1-3 groups, one portal each");
            Assert.AreEqual(0, HellPortal.All.Count, "the portals seal themselves");
            Assert.IsTrue(walked, "no demon went after anyone");
            Assert.IsTrue(attacked, "no demon attacked a crew member or customer");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GiantWorms_BurstOutOfHolesInTheGround_WhichCloseAgain()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true; // only this event runs
            Gm.StartWorkDay();
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;

            Assert.AreEqual("GIANT WORMS", GameConfig.EventTitle(NightEvent.GiantWorms));
            Gm.Director.Trigger(NightEvent.GiantWorms);
            int total = Gm.Director.LastWormCount;
            Assert.That(total, Is.InRange(GameConfig.WormMin, GameConfig.WormMax), "10-20 giant worms");
            yield return WaitUntil(() => WormHole.All.Count > 0, "a worm hole");
            Assert.That(WormHole.All[0].WormsLeft, Is.InRange(1, GameConfig.WormMax), "each hole has at least one worm");

            Time.timeScale = 4f;
            HashSet<Enemy> worms = new HashSet<Enemy>();
            HashSet<WormHole> holes = new HashSet<WormHole>();
            float until = Time.realtimeSinceStartup + 150f;
            while (Time.realtimeSinceStartup < until && !(worms.Count >= total && WormHole.All.Count == 0))
            {
                foreach (WormHole h in WormHole.All) holes.Add(h);
                foreach (Enemy e in Enemy.All)
                    if (e != null && e.def == GameConfig.GiantWorm) worms.Add(e);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(total, worms.Count, "every worm came up");
            Assert.That(holes.Count, Is.InRange(1, GameConfig.WormHolesMax), "1-3 holes");
            Assert.AreEqual(0, WormHole.All.Count, "the holes cave back in");
            Assert.Greater(GameConfig.GiantWorm.storeDamage, 0f, "worms gnaw at the store when nobody is near");
        }

        [UnityTest]
        public IEnumerator RobotUprising_SpawnsTheWholeRegimentAtOnce_OutsideTheStore()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true;
            Gm.StartWorkDay();
            Assert.AreEqual("ROBOT UPRISING", GameConfig.EventTitle(NightEvent.RobotUprising));
            Gm.Director.Trigger(NightEvent.RobotUprising);
            int total = Gm.Director.LastRobotCount;
            Assert.That(total, Is.InRange(GameConfig.RobotMin, GameConfig.RobotMax), "5-10 robots");
            int robots = 0;
            foreach (Enemy e in Enemy.All)
            {
                if (e == null || e.def != GameConfig.SyntheticRobot) continue;
                robots++;
                Assert.IsFalse(e.Ambusher, "robots march on the store; they don't wait in ambush");
            }
            Assert.AreEqual(total, robots, "all at once, the moment the event fires");
            yield return null;
        }

        /// <summary>Starts a work day with no random events and an invulnerable crew and store.</summary>
        static IEnumerator QuietNight()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true;
            Gm.StartWorkDay();
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return null;
        }

        // Worm/Robot eval D7: NightEventStats says each hole (and portal) closes 2.5 s after its last enemy comes out.
        // Six enemies come out after OpenTime + LingerTime, so the old rule (close at 3.7 s) cut the linger short.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator WormHolesAndHellPortals_CloseLingerTimeAfterTheirLastEnemy()
        {
            yield return QuietNight();
            Transform parent = Gm.Director.transform;
            WormHole hole = WormHole.Spawn(parent, new Vector3(-12f, 0f, -22f), 6);
            HellPortal portal = HellPortal.Spawn(parent, new Vector3(12f, 0f, -22f), 6);
            float holeLast = -1f, holeClose = -1f, portalLast = -1f, portalClose = -1f, maxDt = 0f;
            float until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until && (holeClose < 0f || portalClose < 0f))
            {
                maxDt = Mathf.Max(maxDt, Time.deltaTime);
                if (hole != null && hole.CloseStartAge >= 0f && holeClose < 0f) { holeClose = hole.CloseStartAge; holeLast = hole.LastSpawnAge; }
                if (portal != null && portal.CloseStartAge >= 0f && portalClose < 0f) { portalClose = portal.CloseStartAge; portalLast = portal.LastSpawnAge; }
                yield return null;
            }
            Assert.GreaterOrEqual(holeClose, 0f, "the worm hole starts to close");
            Assert.GreaterOrEqual(portalClose, 0f, "the hell portal starts to seal");
            Assert.Greater(holeLast, WormHole.OpenTime + WormHole.LingerTime - WormHole.SpawnInterval, "six worms: the last comes out late");
            Assert.That(holeClose - holeLast, Is.InRange(WormHole.LingerTime, WormHole.LingerTime + maxDt + 0.001f), "the hole lingers 2.5 s after its last worm");
            Assert.That(portalClose - portalLast, Is.InRange(HellPortal.LingerTime, HellPortal.LingerTime + maxDt + 0.001f), "the portal lingers 2.5 s after its last demon");
        }

        // Worm/Robot eval D9: Robot Uprising respects the 70-enemy cap like every other event.
        [UnityTest]
        public IEnumerator RobotUprising_RespectsTheEnemyCap()
        {
            yield return QuietNight();
            Transform parent = Gm.Director.transform;
            while (Enemy.All.Count < EventDirector.MaxEnemies - 2)
                Enemy.Spawn(parent, new Vector3(Random.Range(-20f, 20f), 0f, Random.Range(-30f, -14f)), GameConfig.Zombie, false);
            Gm.Director.Trigger(NightEvent.RobotUprising);
            Assert.That(Gm.Director.LastRobotCount, Is.GreaterThan(2), "the roll wanted more robots than the cap allows");
            int robots = 0;
            foreach (Enemy e in Enemy.All) if (e != null && e.def == GameConfig.SyntheticRobot) robots++;
            Assert.AreEqual(2, robots, "only the two free slots are filled");
            Assert.AreEqual(EventDirector.MaxEnemies, Enemy.All.Count, "never more than the cap alive at once");
            yield return null;
        }

        // Worm/Robot eval D12: a puppet enemy's hit lands when its Attack clip connects (hitDelay), not when it starts.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PuppetEnemies_HitWhenTheAttackConnects_NotWhenItStarts()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true;
            Gm.StartWorkDay();
            yield return null;
            float lastHit = -1f;
            System.Action<Health, float> onHit = (h, d) => { lastHit = Time.time; };
            List<Health> prey = new List<Health>();
            for (int i = 0; i < Hittable.All.Count; i++)
            {
                Health h = Hittable.All[i] as Health;
                if (h == null || (h.team != Team.Crew && h.team != Team.Customer)) continue;
                h.Init(1e6f);
                h.Damaged += onHit;
                prey.Add(h);
            }
            CrewMember crew = Gm.Crew[0];
            Enemy worm = Enemy.Spawn(Gm.Director.transform, crew.transform.position + new Vector3(1f, 0f, 0f), GameConfig.GiantWorm, false);
            Assert.IsNotNull(worm.Body, "the worm is a generated puppet body");
            worm.GetComponent<Health>().invulnerable = true;
            float hitDelay = worm.Body.stats.hitDelay;
            Assert.Greater(hitDelay, 0.2f, "the worm rears back before it bites");

            float start = Time.realtimeSinceStartup;
            while (worm.attacks == 0)
            {
                if (Time.realtimeSinceStartup - start > 30f) Assert.Fail("the worm never attacked");
                yield return null;
            }
            float attackAt = Time.time;
            Assert.Less(lastHit, attackAt, "no damage on the frame the attack starts");
            Assert.IsTrue(worm.HitPending, "the bite waits for the clip");
            start = Time.realtimeSinceStartup;
            while (lastHit < attackAt && Time.realtimeSinceStartup - start < 10f) yield return null;
            Assert.GreaterOrEqual(lastHit, attackAt, "the bite lands");
            Assert.GreaterOrEqual(lastHit - attackAt, hitDelay - 0.001f, "the bite lands after hitDelay, as the jaws close");
            foreach (Health h in prey) if (h != null) h.Damaged -= onHit;
        }

        /// <summary>The night as the player sees it, for the pipeline README (Documentation/Pipelines/Enemy/Captures).</summary>
        static void Capture()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            const int w = 1920, h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Enemy/Captures"));
            if (Directory.Exists(dir)) File.WriteAllBytes(Path.Combine(dir, "GameNight_Events.png"), tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
