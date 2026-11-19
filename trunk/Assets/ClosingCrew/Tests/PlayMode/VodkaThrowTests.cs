using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// GDD Products: Vodka "Gain 10 temporary health for 2 minutes. Flammable." Target: "Self or throwable".
    /// Built by the Goal Agent (gap G3). A tap on the item key drinks it; holding the key throws the bottle,
    /// which bursts into a fire patch that burns enemies (not crew or customers) and burns out.
    /// </summary>
    public class VodkaThrowTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(1234);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            Crew.health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("VodkaThrowTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!condition())
            {
                if (Time.time > end) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        /// <summary>A flat direction from the crew member with nothing in the way for 6 m.</summary>
        static Vector3 OpenDirection()
        {
            Vector3 from = Crew.transform.position + Vector3.up * 1.2f;
            for (int k = 0; k < 16; k++)
            {
                Vector3 d = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                if (!Physics.SphereCast(from + d * 0.6f, 0.3f, d, out _, 6f, ~0, QueryTriggerInteraction.Ignore)) return d;
            }
            Assert.Fail("No open throwing lane around the crew member");
            return Vector3.forward;
        }

        [Test]
        public void Vodka_IsFlammableAndThrowable_OtherProductsAreNot()
        {
            Assert.IsTrue(GameConfig.Vodka.throwable);
            Assert.IsTrue(GameConfig.Vodka.flammable);
            foreach (ProductDef p in GameConfig.AllProducts)
                if (p != GameConfig.Vodka) Assert.IsFalse(p.throwable, p.name + " should not be throwable");

            Crew.items[0] = GameConfig.Beer;
            Assert.IsFalse(Crew.ThrowItem(0, Crew.transform.position + Vector3.forward * 4f), "beer was thrown");
            Assert.AreSame(GameConfig.Beer, Crew.items[0], "a failed throw used up the item");
        }

        [Test]
        public void TappingTheKey_DrinksVodka()
        {
            Crew.items[1] = GameConfig.Vodka;
            Crew.UpdateItemKey(1, true, true, 0.016f);  // key down
            Assert.AreSame(GameConfig.Vodka, Crew.items[1], "vodka is used on release, not on key down");
            Assert.Greater(Crew.ThrowCharge(1), 0f);
            Crew.UpdateItemKey(1, false, false, 0.016f); // released early: a tap
            Assert.IsNull(Crew.items[1]);
            Assert.AreEqual(10f, Crew.health.temp, 0.01f, "drinking vodka gives 10 temp health");
            Assert.AreEqual(0, ThrownBottle.All.Count, "a tap must not throw");
        }

        [Test]
        public void TappingANonThrowable_UsesItOnKeyDown()
        {
            Crew.items[2] = GameConfig.Beer;
            Crew.UpdateItemKey(2, true, true, 0.016f);
            Assert.IsNull(Crew.items[2], "beer is drunk the moment the key goes down, as before");
            Assert.AreEqual(4f, Crew.health.temp, 0.01f);
        }

        [UnityTest]
        public IEnumerator HoldingTheKey_ThrowsVodka_InsteadOfDrinkingIt()
        {
            Vector3 from = Crew.transform.position;
            Crew.items[0] = GameConfig.Vodka;
            Crew.UpdateItemKey(0, true, true, 0.016f);
            float held = 0f;
            while (Crew.items[0] != null && held < 2f)
            {
                Crew.UpdateItemKey(0, false, true, 0.05f);
                held += 0.05f;
            }
            Assert.IsNull(Crew.items[0], "holding the key did not throw the vodka");
            Assert.GreaterOrEqual(held, GameConfig.ThrowHoldTime - 0.06f, "thrown before the hold time");
            Assert.AreEqual(0f, Crew.health.temp, "a thrown vodka must not be drunk");
            Assert.AreEqual(1, ThrownBottle.All.Count, "no bottle in the air");

            yield return WaitUntil(() => FirePatch.All.Count > 0, 2f, "the bottle to shatter into fire");
            Assert.AreEqual(0, ThrownBottle.All.Count);
            Assert.LessOrEqual(Art.FlatDistance(FirePatch.All[0].transform.position, from), GameConfig.ThrowRange + 0.5f, "thrown past its range");
        }

        [UnityTest]
        public IEnumerator ThrownVodka_BurstsIntoFire_ThatBurnsEnemies()
        {
            Vector3 dir = OpenDirection();
            Vector3 target = Crew.transform.position + dir * 4f;
            Enemy zombie = Enemy.Spawn(Gm.WorldRoot, target, GameConfig.Zombie, false);
            Health zh = zombie.GetComponent<Health>();
            int xpBefore = Crew.xp + Crew.level * 1000;

            Crew.items[0] = GameConfig.Vodka;
            Assert.IsTrue(Crew.ThrowItem(0, target));
            Assert.IsNull(Crew.items[0]);

            yield return WaitUntil(() => FirePatch.All.Count > 0, 2f, "the bottle to shatter into fire");
            FirePatch fire = FirePatch.All[0];
            Assert.Less(Art.FlatDistance(fire.transform.position, zombie.transform.position), GameConfig.FireRadius, "the fire missed the zombie");

            // Stand in the fire (it spares the crew) so the zombie comes to fight inside it.
            Crew.Teleport(fire.transform.position);
            yield return WaitUntil(() => zh.IsDead, 4f, "the zombie in the fire to burn to death");
            Assert.Greater(Crew.xp + Crew.level * 1000, xpBefore, "the thrower gets the XP for a burn kill");
        }

        [UnityTest]
        public IEnumerator Fire_SparesTheCrew_AndBurnsOut()
        {
            Crew.health.invulnerable = false;
            float hp = Crew.health.current;
            FirePatch fire = FirePatch.Ignite(Gm.WorldRoot, Crew.transform.position, Crew);
            Assert.IsTrue(fire.Contains(Crew.transform.position));

            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(hp, Crew.health.current, 0.001f, "the fire hurt a crew member");

            yield return WaitUntil(() => fire == null, GameConfig.FireDuration + 1f, "the fire to burn out");
            Assert.AreEqual(0, FirePatch.All.Count);
        }
    }
}
