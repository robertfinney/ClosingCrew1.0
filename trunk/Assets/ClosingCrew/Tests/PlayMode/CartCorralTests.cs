using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Collect Carts: both cart corrals in the parking lot take carts, and 2 extra stray carts are dropped at random
    /// free spots in the lot (5 in all, on top of the 3 in front of the store). The task needs 3 of the 5.
    /// </summary>
    public class CartCorralTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(4321);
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
            Scene empty = SceneManager.CreateScene("CartCorralTests_Empty_" + Time.frameCount);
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

        static ShoppingCart StrayCart()
        {
            foreach (ShoppingCart c in ShoppingCart.All) if (c != null && !c.parked && c.pusher == null) return c;
            return null;
        }

        static int Parked()
        {
            int n = 0;
            foreach (ShoppingCart c in ShoppingCart.All) if (c.parked) n++;
            return n;
        }

        static ChecklistItem CollectCarts()
        {
            var list = new System.Collections.Generic.List<ChecklistItem>();
            Gm.GetChecklist(list);
            foreach (ChecklistItem item in list) if (item.label == "Collect carts") return item;
            Assert.Fail("no Collect carts task");
            return default(ChecklistItem);
        }

        [UnityTest]
        public IEnumerator CollectCartsNeedsThreeOfTheFive()
        {
            Assert.AreEqual("0/3", CollectCarts().detail);
            Assert.IsFalse(CollectCarts().done);
            int n = 0;
            foreach (ShoppingCart c in ShoppingCart.All)
            {
                c.parked = true;
                n++;
                if (n == 2) { Assert.AreEqual("2/3", CollectCarts().detail); Assert.IsFalse(CollectCarts().done); }
                if (n == 3) { Assert.AreEqual("3/3", CollectCarts().detail); Assert.IsTrue(CollectCarts().done, "3 carts complete the task"); }
            }
            Assert.AreEqual("3/3", CollectCarts().detail, "extra carts beyond 3 don't overflow the count");
            Assert.IsTrue(CollectCarts().done);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CorralsSitInParkingStallsLikeParkedCars()
        {
            int corrals = 0;
            foreach (Transform t in Gm.Layout.map.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Cart Corral") continue;
                corrals++;
                Assert.AreEqual(180f, t.eulerAngles.y, 0.5f, "turned like a parked car, open end to the drive aisle");
                Assert.AreEqual(-37.25f, t.position.z, 0.05f, "in the stall row facing the middle aisle");
                Assert.AreEqual(0f, Mathf.Repeat(t.position.x + 52f, 3f), 0.05f, "centred in a stall");
                foreach (Transform car in Gm.Layout.map.GetComponentsInChildren<Transform>(true))
                    if (car.name == "Parked Car")
                        Assert.IsFalse(Mathf.Abs(car.position.x - t.position.x) < 1.5f && Mathf.Abs(car.position.z - t.position.z) < 2.75f,
                            "a car is parked in the corral's stall at " + car.position);
            }
            Assert.AreEqual(2, corrals);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BothCorralsAcceptCarts()
        {
            Assert.AreEqual(2, ShoppingCart.Corrals.Count, "the map's two cart corrals");
            Assert.Greater(Mathf.Abs(ShoppingCart.Corrals[0].x - ShoppingCart.Corrals[1].x), 10f, "one each side of the lot");

            for (int i = 0; i < ShoppingCart.Corrals.Count; i++)
            {
                Vector3 corral = ShoppingCart.Corrals[i];
                ShoppingCart cart = StrayCart();
                Assert.IsNotNull(cart, "a stray cart to push");
                int before = Parked();
                Crew.Teleport(corral);
                Crew.pushedCart = cart;
                cart.Grab(Crew);
                yield return WaitUntil(() => cart.parked, 3f, "the cart to park in corral " + i);
                Assert.AreEqual(before + 1, Parked(), "counts toward Collect Carts");
                Assert.Less(Art.FlatDistance(cart.transform.position, corral), 1.6f, "parked inside the corral it was pushed into");
                Assert.AreEqual(180f, cart.transform.eulerAngles.y, 0.5f, "lined up along the corral");
                Crew.Teleport(Gm.Layout.huddlePoint);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TwoMoreCartsAreSpreadAroundTheLot()
        {
            Assert.AreEqual(5, ShoppingCart.All.Count, "3 in front of the store + 2 in the lot");
            int inLot = 0;
            foreach (ShoppingCart c in ShoppingCart.All)
            {
                Vector3 p = c.transform.position;
                Assert.IsFalse(c.parked, "every cart starts out stray");
                Assert.AreEqual(-1, ShoppingCart.CorralAt(p), "no cart starts inside a corral");
                foreach (Rect a in Gm.Layout.strayCartAreas)
                    if (a.Contains(new Vector2(p.x, p.z))) { inLot++; break; }
            }
            Assert.GreaterOrEqual(inLot, GameConfig.ExtraLotCarts, "the extra carts are in the parking lot's open areas");
            yield return null;
        }
    }
}
