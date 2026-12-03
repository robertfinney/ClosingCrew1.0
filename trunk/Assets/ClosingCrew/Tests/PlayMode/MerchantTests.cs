using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The merchant caravan: a daytime event from work day 4 on that sells merchant-only gear for the players' own
    /// money (their salary), each offer once, and drives off at nightfall.
    /// </summary>
    public class MerchantTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(1122);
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

        static IEnumerator StartDay(int day, bool randomEvents)
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.SetWorkDayForReview(day);
            Gm.Director.suppressRandomEvents = !randomEvents;
            Gm.StartWorkDay();
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            Gm.Crew[0].health.invulnerable = true;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Caravan_SellsMerchantOnlyGear_ForThePlayersOwnMoney()
        {
            yield return StartDay(4, false);
            Gm.Director.Trigger(NightEvent.MerchantCaravan);
            MerchantCaravan m = Gm.Director.Merchant;
            Assert.IsNotNull(m, "the caravan arrived");
            Assert.IsTrue(Gm.Director.active.Contains(NightEvent.MerchantCaravan), "its banner");
            Assert.AreEqual("MERCHANT CARAVAN", GameConfig.EventTitle(NightEvent.MerchantCaravan));
            Assert.AreEqual(GameConfig.MerchantOffers, m.offers.Count);
            int unique = 0;
            foreach (MerchantCaravan.Offer o in m.offers)
            {
                bool only = (o.item.weapon != null && o.item.weapon.tier == GameConfig.MerchantTier) || (o.item.armor != null && o.item.armor.tier == GameConfig.MerchantTier)
                            || System.Array.IndexOf(GameConfig.MerchantItems, o.item.product) >= 0;
                if (only) unique++;
                Assert.Greater(o.price, 0);
            }
            Assert.GreaterOrEqual(unique, GameConfig.MerchantOffers - 1, "mostly merchant-only gear");

            CrewMember c = Gm.Crew[0];
            c.Teleport(m.StallPoint);
            Assert.IsTrue(m.InReach(c.transform.position));
            for (int i = 0; i < c.items.Length; i++) c.items[i] = null;
            MerchantCaravan.Offer first = m.offers[0];
            c.money = first.price - 1;
            Assert.IsFalse(m.Buy(c, 0), "can't afford it");
            Assert.IsFalse(first.sold);
            c.money = first.price + 10; // e.g. saved-up salary
            Assert.IsTrue(m.Buy(c, 0), "bought with salary money");
            Assert.AreEqual(10, c.money, "paid from the player's own money");
            Assert.IsTrue(first.sold);
            bool got = (first.item.weapon != null && c.weapons.Contains(first.item.weapon)) || (first.item.armor != null && c.armor == first.item.armor)
                       || (first.item.product != null && System.Array.IndexOf(c.items, first.item.product) >= 0);
            Assert.IsTrue(got, "the crew member has what they bought");
            c.money = 9999;
            Assert.IsFalse(m.Buy(c, 0), "each offer sells once");
        }

        [UnityTest]
        public IEnumerator Caravan_LeavesAtNightfall()
        {
            yield return StartDay(5, false);
            Gm.SetDayElapsedForReview(10f);
            Gm.Director.Trigger(NightEvent.MerchantCaravan);
            Assert.AreEqual(1, MerchantCaravan.All.Count);
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.5f);
            for (int f = 0; f < 5; f++) yield return null;
            Assert.AreEqual(0, MerchantCaravan.All.Count, "gone at night");
            Assert.IsFalse(Gm.Director.active.Contains(NightEvent.MerchantCaravan));
        }

        [UnityTest]
        public IEnumerator Caravan_NeverComesBeforeWorkDayFour()
        {
            int first, last;
            GameConfig.EventWorkDays(NightEvent.MerchantCaravan, out first, out last);
            Assert.AreEqual(4, first);
            Assert.AreEqual(GameConfig.WorkDayCount, last);
            yield return StartDay(3, true);
            Gm.SetDayElapsedForReview(GameConfig.MerchantArriveMax + 1f);
            for (int f = 0; f < 10; f++) yield return null;
            Assert.AreEqual(0, MerchantCaravan.All.Count, "no caravan on work day 3");
            Assert.IsFalse(Gm.Director.RandomOptions().Contains(NightEvent.MerchantCaravan), "never a random night pick");
        }

        [Test]
        public void MerchantGear_NeverDrops_AndIsNotSoldAtTheDesk()
        {
            for (int i = 0; i < 300; i++)
            {
                Assert.Less(LootDrop.RollWeapon(GameConfig.Zombie).tier, GameConfig.MerchantTier);
                Assert.Less(LootDrop.RollArmor(GameConfig.Zombie).tier, GameConfig.MerchantTier);
            }
            for (int day = 1; day <= GameConfig.WorkDayCount; day++)
            {
                Assert.Less(PurchaseCounter.WeaponOfTheDay(day).tier, GameConfig.MerchantTier);
                Assert.Less(PurchaseCounter.ArmorOfTheDay(day).tier, GameConfig.MerchantTier);
            }
        }
    }
}
