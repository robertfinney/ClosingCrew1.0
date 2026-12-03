using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Work day 3's boss: it arrives with its own banner and roar, and every boss has a regular attack, a telegraphed
    /// heavy attack and a stun that takes extra damage.
    /// </summary>
    public class BossTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(1357);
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

        static IEnumerator StartDay(int day, bool randomEvents)
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.SetWorkDayForReview(day);
            Gm.Director.suppressRandomEvents = !randomEvents;
            Gm.StartWorkDay();
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return null;
        }

        static IEnumerable<BossKind> AllBosses() { return (BossKind[])System.Enum.GetValues(typeof(BossKind)); }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator BossArrives_OnWorkDayThreesNight_WithItsBannerAndRoar()
        {
            yield return StartDay(2, true);
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.2f);
            for (int f = 0; f < 5; f++) yield return null;
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + GameConfig.BossArrivalDelay + 1f);
            for (int f = 0; f < 10; f++) yield return null;
            Assert.IsFalse(Gm.Director.active.Contains(NightEvent.BossFight), "no boss on work day 2");
            Assert.IsNull(Enemy.CurrentBoss);

            yield return StartDay(GameConfig.BossWorkDay, true);
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            Gm.Director.forcedBoss = BossKind.Bigfoot;
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.2f);
            for (int f = 0; f < 5; f++) yield return null;
            Assert.IsFalse(Gm.Director.active.Contains(NightEvent.BossFight), "the boss waits for the opening events");
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + GameConfig.BossArrivalDelay + 0.2f);
            for (int f = 0; f < 10 && Enemy.CurrentBoss == null; f++) yield return null;

            Assert.IsTrue(Gm.Director.active.Contains(NightEvent.BossFight), "boss event in the banner");
            Assert.IsNotNull(Enemy.CurrentBoss, "the boss spawned");
            Assert.AreSame(GameConfig.BossBigfoot, Enemy.CurrentBoss.def);
            Assert.AreEqual("BOSS: BIGFOOT", GameConfig.EventTitle(NightEvent.BossFight), "the banner names the boss");
            Assert.Greater(Enemy.CurrentBoss.GetComponent<Health>().max, GameConfig.BossBigfoot.health - 0.01f);
            if (EnemyPrefabSet.IsStandIn(GameConfig.BossBigfoot))
                Assert.AreEqual(GameConfig.BossBigfoot.boss.standInScale, Enemy.CurrentBoss.transform.localScale.x, 0.01f, "the stand-in body is scaled up");
            Assert.IsFalse(Gm.Director.RandomOptions().Contains(NightEvent.BossFight), "never a random pick");
        }

        [Test]
        public void EveryBoss_HasItsOwnRecordedRoar()
        {
            HashSet<SfxId> roars = new HashSet<SfxId>();
            foreach (EnemyDef d in GameConfig.Bosses)
            {
                Assert.IsNotNull(d.boss, d.name);
                Assert.IsTrue(roars.Add(d.boss.roar), d.name + " shares a roar");
                Assert.Greater(Sfx.LoadRecorded(d.boss.roar).Count, 0, d.name + " roar clip in Resources/Audio/Sfx");
            }
            Assert.Greater(Sfx.LoadRecorded(SfxId.BossSlam).Count, 0);
            for (int i = 0; i < GameConfig.Bosses.Length; i++) Assert.AreEqual((BossKind)i, GameConfig.Bosses[i].boss.kind, "Bosses is indexed by BossKind");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EveryBoss_AttacksChargesAHeavyAttack_AndIsVulnerableWhenStunned([ValueSource(nameof(AllBosses))] BossKind kind)
        {
            yield return StartDay(GameConfig.BossWorkDay, false);
            CrewMember c = Gm.Crew[0];
            c.health.Init(1000f);
            EnemyDef def = GameConfig.Boss(kind);
            BossDef b = def.boss;
            Vector3 at = c.transform.position + new Vector3(2.5f, 0f, 0f);
            Enemy boss = Enemy.Spawn(Gm.Director.transform, at, def, false);
            Assert.IsTrue(boss.IsBoss);
            Assert.AreSame(boss, Enemy.CurrentBoss);
            if (boss.Body != null) Assert.IsTrue(boss.Body.neverDodges, "bosses don't hop away from swings");
            Health bh = boss.GetComponent<Health>();
            Time.timeScale = 2f;

            // Heavy attack: charges with its zone on the ground, lands on the crew member in it, then the boss is stunned.
            boss.HeavyCooldownLeft = 0f;
            float until = Time.realtimeSinceStartup + 20f;
            while (boss.Phase != Enemy.BossPhase.Charging && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(Enemy.BossPhase.Charging, boss.Phase, kind + " never charged its heavy attack");
            c.Teleport(boss.HeavyPoint + boss.HeavyDir * Mathf.Min(1.5f, b.heavyRadius * 0.5f)); // stand in the zone
            yield return null;
            BossTelegraph tele = Object.FindAnyObjectByType<BossTelegraph>();
            Assert.IsNotNull(tele);
            Assert.IsTrue(tele.Visible, "the heavy attack's zone shows on the ground while it charges");
            float hpBefore = c.health.current;
            while (boss.Phase == Enemy.BossPhase.Charging && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(Enemy.BossPhase.Stunned, boss.Phase, kind + " was not stunned after its heavy attack");
            Assert.AreEqual(1, boss.HeavyAttacksLanded);
            Assert.Less(c.health.current, hpBefore, kind + "'s heavy attack missed a crew member standing in its zone");
            Assert.IsFalse(tele.Visible, "the zone clears when the attack lands");
            Assert.IsTrue(tele.StunVisible, "a gold ring under the stunned boss says 'hit it now' in every facing (LEV-68 D2)");

            // Stunned: the window to punish it.
            Assert.AreEqual(b.vulnerableMultiplier, bh.damageTakenMultiplier, 0.001f);
            float bossHp = bh.current;
            bh.TakeDamage(1f, c);
            Assert.AreEqual(bossHp - b.vulnerableMultiplier, bh.current, 0.01f, "a stunned boss takes extra damage");

            // Regular attack once the stun wears off; afterwards it stays planted for a moment.
            boss.HeavyCooldownLeft = 999f;
            while (boss.Phase == Enemy.BossPhase.Stunned && Time.realtimeSinceStartup < until + 10f) yield return null;
            Assert.AreEqual(1f, bh.damageTakenMultiplier, 0.001f, "normal damage again after the stun");
            Assert.IsFalse(tele.StunVisible, "the stun ring goes with the stun");
            c.Teleport(boss.transform.position + new Vector3(1.2f, 0f, 0f));
            hpBefore = c.health.current;
            until = Time.realtimeSinceStartup + 20f;
            while (boss.Phase != Enemy.BossPhase.Recovering && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(Enemy.BossPhase.Recovering, boss.Phase, kind + " never made its regular attack");
            while (c.health.current >= hpBefore && Time.realtimeSinceStartup < until) yield return null;
            Assert.Less(c.health.current, hpBefore, kind + "'s regular attack missed");
            Time.timeScale = 1f;
        }

        /// <summary>LEV-68 D6: crew connect at the boss's drawn body edge, not 0.5 from its centre.</summary>
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Bosses_AreHitAtTheirBodyRadius([ValueSource(nameof(AllBosses))] BossKind kind)
        {
            yield return StartDay(GameConfig.BossWorkDay, false);
            Enemy boss = Enemy.Spawn(Gm.Director.transform, Gm.Crew[0].transform.position + new Vector3(6f, 0f, 0f), GameConfig.Boss(kind), false);
            Health h = boss.GetComponent<Health>();
            Assert.AreEqual(EnemyAppearance.BossRadius(kind), h.HitRadius, 0.001f, kind + " hit radius");
            float reach = 1.2f; // a short melee weapon
            Assert.LessOrEqual(reach + EnemyAppearance.BossRadius(kind) - 0.1f, reach + h.HitRadius,
                "a crew member standing at the body's edge lands the swing");
            Assert.AreEqual(0.5f, Gm.Crew[0].health.HitRadius, 0.001f, "crew keep the regular hit radius");
        }

        /// <summary>LEV-68 D7: bosses path on their own NavMesh, baked for a 1.4-radius body, so they keep clear of
        /// walls and cars instead of walking half inside them.</summary>
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Bosses_PathOnTheBossNavMesh_ClearOfTheStoreWalls()
        {
            yield return StartDay(GameConfig.BossWorkDay, false);
            Assert.IsTrue(NavMover.BossMeshReady, "the level bakes a boss NavMesh next to the regular one");
            int bossType = NavMover.BossAgentTypeId;
            Assert.AreNotEqual(0, bossType);

            StoreStructure store = StoreStructure.Instance;
            Assert.IsNotNull(store);
            var filter = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = bossType, areaMask = UnityEngine.AI.NavMesh.AllAreas };
            Vector3 wall = store.NearestAttackPoint(store.bounds.center + new Vector3(0f, 0f, -50f));
            UnityEngine.AI.NavMeshHit hit;
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(wall, out hit, 6f, filter), "boss NavMesh outside the store front");
            Vector3 onWall = store.bounds.ClosestPoint(hit.position);
            float clear = Art.FlatDistance(onWall, hit.position);
            Assert.GreaterOrEqual(clear, NavMover.BossAgentRadius - 0.25f, "the boss NavMesh keeps a body radius off the store wall");

            foreach (BossKind kind in AllBosses())
            {
                EnemyDef def = GameConfig.Boss(kind);
                if (EnemyPrefabSet.IsStandIn(def)) continue;
                Enemy boss = Enemy.Spawn(Gm.Director.transform, hit.position + new Vector3(0f, 0f, -4f), def, false);
                NavMover mover = boss.GetComponent<NavMover>();
                Assert.IsNotNull(mover);
                Assert.AreEqual(bossType, mover.AgentTypeId, kind + " paths with the boss agent type");
                Object.Destroy(boss.gameObject);
                yield return null;
            }
            Enemy regular = Enemy.Spawn(Gm.Director.transform, hit.position + new Vector3(0f, 0f, -4f), GameConfig.Zombie, false);
            Assert.AreEqual(0, regular.GetComponent<NavMover>().AgentTypeId, "regular enemies keep the regular NavMesh");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator KillingTheBoss_EndsTheBossEvent_AndDropsLoot()
        {
            yield return StartDay(GameConfig.BossWorkDay, false);
            Gm.Director.forcedBoss = BossKind.Lizard;
            Gm.Director.Trigger(NightEvent.BossFight);
            Enemy boss = Gm.Director.LastBoss;
            Assert.IsNotNull(boss);
            Assert.IsTrue(Gm.Director.active.Contains(NightEvent.BossFight));
            int loot = LootDrop.All.Count;
            boss.GetComponent<Health>().TakeDamage(1e6f, Gm.Crew[0]);
            yield return null;
            Assert.IsFalse(boss.IsAlive);
            Assert.IsNull(Enemy.CurrentBoss);
            Assert.IsFalse(Gm.Director.active.Contains(NightEvent.BossFight), "the boss banner goes when it dies");
            Assert.GreaterOrEqual(LootDrop.All.Count, loot + GameConfig.BossLootDrops, "a boss drops its loot");
        }
    }
}
