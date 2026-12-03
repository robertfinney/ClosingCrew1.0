using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The moderate difficulty curve over ten work days: day 1 plays as before; later days bring tougher, bigger and
    /// elite enemies, more events, returning bosses, daily mutators, longer nights, hazard pay, harder hits on the store
    /// and less patient customers.
    /// </summary>
    public class DifficultyTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(5150);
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
        }

        static IEnumerator StartDay(int day, bool randomEvents, Mutator m = Mutator.None)
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.SetWorkDayForReview(day);
            Gm.SetMutatorForReview(m);
            Gm.Director.suppressRandomEvents = !randomEvents;
            Gm.StartWorkDay();
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            yield return null;
        }

        [Test]
        public void TheCurve_StartsWhereTheGameWas_AndRoughlyDoublesByTheLastDay()
        {
            int last = GameConfig.WorkDayCount;
            Assert.AreEqual(10, last);
            Assert.AreEqual(1f, Difficulty.EnemyHealthMult(1), 1e-4f, "day 1 unchanged");
            Assert.AreEqual(1f, Difficulty.EnemyDamageMult(1), 1e-4f);
            Assert.AreEqual(EventDirector.MaxEnemies, Difficulty.EnemyCap(1));
            Assert.AreEqual(GameConfig.SalaryPerDay, Difficulty.Salary(1));
            Assert.AreEqual(GameConfig.ClosingStart, Difficulty.ClosingStart(1), 1e-3f);
            Assert.AreEqual(0f, Difficulty.EliteChance(4), "no elites before day 5");
            Assert.AreEqual(0f, Difficulty.CheckoutPatience(2), "patient customers on days 1-2");

            Assert.AreEqual(1.72f, Difficulty.EnemyHealthMult(last), 0.01f);
            Assert.AreEqual(1.45f, Difficulty.EnemyDamageMult(last), 0.01f);
            Assert.AreEqual(1.9f, Difficulty.HordeMult(last, Mutator.None), 0.01f);
            Assert.AreEqual(100, Difficulty.EnemyCap(last));
            Assert.AreEqual(0.25f, Difficulty.EliteChance(last), 0.001f);
            Assert.AreEqual(GameConfig.SalaryPerDay + 90, Difficulty.Salary(last), "hazard pay");
            Assert.AreEqual(Difficulty.NightLength(1) + 60f, Difficulty.NightLength(last), 0.01f, "night grows a minute");
            Assert.AreEqual(60f, Difficulty.CheckoutPatience(last), 0.01f);
            Assert.Greater(Difficulty.StoreDamageMult(last), 1.8f);
            Assert.Greater(GameConfig.HireCost(0, last), GameConfig.HireCost(0, 1), "hires cost more later");
            for (int d = 2; d <= last; d++)
            {
                Assert.GreaterOrEqual(Difficulty.EnemyHealthMult(d), Difficulty.EnemyHealthMult(d - 1), "never easier");
                Assert.GreaterOrEqual(Difficulty.EnemyCap(d), Difficulty.EnemyCap(d - 1));
            }
            int min, max;
            Difficulty.OpeningEvents(2, out min, out max); Assert.AreEqual(new[] { 1, 2 }, new[] { min, max });
            Difficulty.OpeningEvents(5, out min, out max); Assert.AreEqual(new[] { 2, 2 }, new[] { min, max });
            Difficulty.OpeningEvents(8, out min, out max); Assert.AreEqual(new[] { 2, 3 }, new[] { min, max });
            Assert.AreEqual(new[] { 0, 0, 1, 0, 0, 1, 0, 0, 2, 3 }, new[] { Difficulty.BossesOn(1), Difficulty.BossesOn(2), Difficulty.BossesOn(3), Difficulty.BossesOn(4),
                Difficulty.BossesOn(5), Difficulty.BossesOn(6), Difficulty.BossesOn(7), Difficulty.BossesOn(8), Difficulty.BossesOn(9), Difficulty.BossesOn(10) });
            Assert.AreEqual(Mutator.None, Difficulty.Roll(2, Mutator.None), "no mutators on days 1-2");
            for (int i = 0; i < 20; i++) Assert.AreNotEqual(Mutator.Heatwave, Difficulty.Roll(5, Mutator.Heatwave), "never the same twist twice in a row");
        }

        [UnityTest]
        public IEnumerator LaterDays_SpawnTougherEnemies_AndElitesAlwaysDropLoot()
        {
            yield return StartDay(10, false);
            Enemy z = Enemy.Spawn(Gm.Director.transform, Gm.Layout.huddlePoint + new Vector3(20f, 0f, 0f), GameConfig.Zombie, false);
            float hp = z.GetComponent<Health>().max;
            if (!z.Elite) Assert.AreEqual(GameConfig.Zombie.health * Difficulty.EnemyHealthMult(10), hp, 0.01f, "day-10 health");
            Assert.AreEqual(GameConfig.Zombie.damage * Difficulty.EnemyDamageMult(10) * (z.Elite ? 1.25f : 1f), z.HitDamage, 0.01f, "day-10 damage");

            Enemy e = Enemy.Spawn(Gm.Director.transform, Gm.Layout.huddlePoint + new Vector3(22f, 0f, 0f), GameConfig.Protester, false);
            float before = e.GetComponent<Health>().max;
            if (!e.Elite) e.MakeElite();
            else before /= Difficulty.EliteHealth;
            Assert.IsTrue(e.Elite);
            Assert.AreEqual(before * Difficulty.EliteHealth, e.GetComponent<Health>().max, 0.01f, "elite health");
            Assert.Greater(e.transform.localScale.x, 1.1f, "elites are bigger");
            int loot = LootDrop.All.Count;
            e.GetComponent<Health>().TakeDamage(1e6f, Gm.Crew[0]);
            yield return null;
            Assert.Greater(LootDrop.All.Count, loot, "an elite always drops loot");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator LateNights_KeepEscalating_EveryMinute()
        {
            yield return StartDay(8, true);
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.2f);
            for (int f = 0; f < 10 && Gm.Director.active.Count == 0; f++) yield return null;
            int opening = Gm.Director.active.Count;
            Assert.That(opening, Is.InRange(2, 3), "2-3 events open a day-8 night");
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + EventDirector.EscalationDelay + 0.5f);
            for (int f = 0; f < 10; f++) yield return null;
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + EventDirector.EscalationDelay * 2f + 0.5f);
            for (int f = 0; f < 10; f++) yield return null;
            int events = 0;
            foreach (NightEvent e in Gm.Director.active) if (!GameConfig.IsScriptedEvent(e)) events++;
            Assert.GreaterOrEqual(events, Mathf.Min(opening + 2, Gm.Director.RandomOptions().Count + events), "another event every minute from day 7");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator BossesReturn_TwoOnDayNine()
        {
            yield return StartDay(9, true);
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + GameConfig.BossArrivalDelay + 0.5f);
            for (int f = 0; f < 10; f++) yield return null;
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + GameConfig.BossArrivalDelay + Difficulty.BossGap + 0.5f);
            for (int f = 0; f < 10; f++) yield return null;
            int bosses = 0;
            System.Collections.Generic.HashSet<BossKind> kinds = new System.Collections.Generic.HashSet<BossKind>();
            foreach (Enemy e in Enemy.All) if (e != null && e.IsBoss) { bosses++; kinds.Add(e.def.boss.kind); }
            Assert.AreEqual(2, bosses, "two bosses on day 9");
            Assert.AreEqual(2, kinds.Count, "two different bosses");
            Assert.IsTrue(Gm.Director.active.Contains(NightEvent.BossFight));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HazardPay_GrowsWithTheDay_AndShortStaffedRaisesTheGoal()
        {
            yield return StartDay(4, false, Mutator.ShortStaffed);
            Assert.AreEqual(Mathf.RoundToInt(GameConfig.SalesGoalFor(4) * 1.25f), Gm.SalesGoal, "short staffed: a higher goal");
            CrewMember c = Gm.Crew[0];
            c.money = 0;
            typeof(GameManager).GetMethod("Victory", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Gm, null);
            Assert.AreEqual(Difficulty.Salary(4), c.money, "day-4 hazard pay");
            Assert.Greater(Difficulty.Salary(4), GameConfig.SalaryPerDay);
        }

        [UnityTest]
        public IEnumerator Heatwave_DrainsStaminaFaster_BlackoutKillsTheStoreLights()
        {
            yield return StartDay(5, false, Mutator.Heatwave);
            Assert.AreEqual(1.5f, Difficulty.StaminaDrainMult(Difficulty.Today), 1e-4f);
            Assert.AreEqual("HEATWAVE", Difficulty.MutatorName(Gm.Mutator));

            yield return StartDay(5, false, Mutator.Blackout);
            Light[] lights = Gm.Layout.map.GetComponentsInChildren<Light>(true);
            Bounds b = Gm.Store.bounds;
            b.Expand(new Vector3(1f, 20f, 1f));
            int storeLights = 0, lit = 0;
            foreach (Light l in lights) if (l.type == LightType.Point && b.Contains(l.transform.position)) { storeLights++; if (l.enabled) lit++; }
            Assert.Greater(storeLights, 0);
            Assert.AreEqual(storeLights, lit, "lights on in the daytime");
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 1f);
            for (int f = 0; f < 5; f++) yield return null;
            lit = 0;
            foreach (Light l in lights) if (l.type == LightType.Point && b.Contains(l.transform.position) && l.enabled) lit++;
            Assert.AreEqual(0, lit, "a blackout at night");
        }
    }
}
