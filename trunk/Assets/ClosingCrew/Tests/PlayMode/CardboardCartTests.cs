using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// GDD Procedures: "The empty cardboard product box will immediately be loaded on the lower shelf of the
    /// closest product cart, or the nearby ground." Built by the Goal Agent (gap G4). A cart pushed to the baler
    /// hands its cardboard over, and a cart with cardboard can't be returned to the corral.
    /// </summary>
    public class CardboardCartTests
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
            Scene empty = SceneManager.CreateScene("CardboardCartTests_Empty_" + Time.frameCount);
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

        static ShoppingCart AnyCart()
        {
            foreach (ShoppingCart c in ShoppingCart.All) if (c != null && !c.parked) return c;
            Assert.Fail("No carts in the work day");
            return null;
        }

        /// <summary>Flattens an empty box standing at <paramref name="at"/> the way a box cutter does.</summary>
        static void FlattenBoxAt(Vector3 at)
        {
            ProductBox box = ProductBox.Spawn(Gm.WorldRoot, at);
            box.SetEmpty();
            box.ReceiveHit(1f, Team.Crew, Crew);
        }

        [UnityTest]
        public IEnumerator FlattenedBox_GoesOnTheClosestCartsLowerShelf()
        {
            Crew.frozen = true; // keep the crew member from picking anything up
            ShoppingCart near = AnyCart();
            Vector3 at = near.transform.position + Vector3.right * 1.5f;
            ShoppingCart closest = null;
            float best = float.MaxValue;
            foreach (ShoppingCart c in ShoppingCart.All)
            {
                float d = Art.FlatDistance(c.transform.position, at);
                if (!c.parked && d < best) { best = d; closest = c; }
            }

            int before = Cardboard.All.Count;
            FlattenBoxAt(at);
            yield return null;

            Assert.AreEqual(before + 1, Cardboard.All.Count, "no cardboard was made");
            Assert.AreEqual(1, closest.cardboard.Count, "the cardboard is not on the closest cart");
            Cardboard cb = closest.cardboard[0];
            Assert.AreSame(closest, cb.cart);
            Assert.AreSame(closest.transform, cb.transform.parent, "cardboard on a cart rides with it");
            Assert.Less(cb.transform.localPosition.y, 0.5f, "cardboard belongs on the lower shelf, under the basket");
            Assert.AreEqual(0, closest.load.Count, "cardboard must not take a box spot");
        }

        [UnityTest]
        public IEnumerator NoCartWithRoom_CardboardLandsOnTheGround()
        {
            Crew.frozen = true;
            ShoppingCart cart = AnyCart();
            Vector3 at = cart.transform.position + Vector3.right * 1.5f;

            // Fill every cart's lower shelf, then flatten one more box.
            foreach (ShoppingCart c in ShoppingCart.All)
                while (c.CanTakeCardboard) Assert.IsTrue(c.LoadCardboard(Cardboard.Spawn(Gm.WorldRoot, c.transform.position)));
            FlattenBoxAt(at);
            yield return null;

            Cardboard loose = null;
            foreach (Cardboard cb in Cardboard.All) if (cb.cart == null) loose = cb;
            Assert.IsNotNull(loose, "with every cart full, the cardboard should be on the ground");
            Assert.Less(Art.FlatDistance(loose.transform.position, at), 1.5f, "ground cardboard lands near the box");
            Assert.AreEqual(0f, loose.transform.position.y, 0.01f);
            foreach (ShoppingCart c in ShoppingCart.All) Assert.AreEqual(ShoppingCart.CardboardCapacity, c.cardboard.Count);
        }

        [UnityTest]
        public IEnumerator PushingTheCartToTheBaler_DepositsItsCardboard()
        {
            Baler baler = Baler.Instance;
            Assert.IsNotNull(baler, "No baler");
            ShoppingCart cart = AnyCart();
            for (int i = 0; i < 3; i++) Assert.IsTrue(cart.LoadCardboard(Cardboard.Spawn(Gm.WorldRoot, cart.transform.position)));
            int pendingBefore = baler.pending;
            int balesBefore = baler.bales;
            int allBefore = Cardboard.All.Count;

            Crew.Teleport(baler.Anchor);
            Crew.pushedCart = cart;
            cart.Grab(Crew);
            yield return WaitUntil(() => cart.cardboard.Count == 0, 3f, "the cart to unload at the baler");

            Assert.AreEqual(0, Crew.carriedCardboard, "the pusher must not take the cardboard off their own cart");
            Assert.AreEqual(allBefore - 3, Cardboard.All.Count, "the sheets should leave the world");
            Assert.IsTrue(baler.pending == pendingBefore + 3 || baler.bales > balesBefore, "the baler did not receive the cardboard");
        }

        [UnityTest]
        public IEnumerator CartWithCardboard_CannotBeReturned()
        {
            ShoppingCart cart = AnyCart();
            Assert.IsTrue(cart.LoadCardboard(Cardboard.Spawn(Gm.WorldRoot, cart.transform.position)));

            Crew.Teleport(ShoppingCart.CorralPoint);
            Crew.pushedCart = cart;
            cart.Grab(Crew);
            yield return new WaitForSeconds(0.75f);
            Assert.IsFalse(cart.parked, "a cart was parked with cardboard on it");
            StringAssert.Contains("baler", Crew.errorText);
            Assert.AreEqual(1, cart.cardboard.Count);
        }

        /// <summary>Removes every cart but <paramref name="keep"/> from reach, so only it can take cardboard.</summary>
        static void ParkAllBut(ShoppingCart keep)
        {
            foreach (ShoppingCart c in ShoppingCart.All) if (c != keep) c.parked = true;
        }

        [UnityTest]
        public IEnumerator CarriedCardboard_WithinSixMetres_LandsOnTheCart()
        {
            ShoppingCart cart = AnyCart();
            ParkAllBut(cart);
            Crew.frozen = true;
            Crew.Teleport(cart.transform.position + Vector3.right * (ShoppingCart.CardboardReach - 0.5f));
            Crew.carriedCardboard = 3;
            Crew.frozen = false;
            yield return WaitUntil(() => Crew.carriedCardboard == 0, 2f, "the carried cardboard to land on the cart");
            Assert.AreEqual(3, cart.cardboard.Count);
            foreach (Cardboard cb in cart.cardboard) Assert.AreSame(cart.transform, cb.transform.parent);
        }

        [UnityTest]
        public IEnumerator CarriedCardboard_BeyondSixMetres_StaysCarried()
        {
            ShoppingCart cart = AnyCart();
            ParkAllBut(cart);
            Crew.frozen = true;
            Crew.Teleport(cart.transform.position + Vector3.right * (ShoppingCart.CardboardReach + 1.5f));
            Crew.carriedCardboard = 2;
            Crew.frozen = false;
            yield return new WaitForSeconds(0.5f);
            if (Baler.Instance != null && Art.FlatDistance(Baler.Instance.Anchor, Crew.transform.position) <= Baler.Instance.radius + 0.5f)
                Assert.Inconclusive("the test spot is at the baler");
            Assert.AreEqual(2, Crew.carriedCardboard, "cardboard jumped to a cart more than 6 m away");
            Assert.AreEqual(0, cart.cardboard.Count);
        }

        [UnityTest]
        public IEnumerator CardboardOnACart_IsNotPickedUpByWalkingPast()
        {
            ShoppingCart cart = AnyCart();
            for (int i = 0; i < 2; i++) Assert.IsTrue(cart.LoadCardboard(Cardboard.Spawn(Gm.WorldRoot, cart.transform.position)));

            Crew.Teleport(cart.transform.position + Vector3.right * 0.8f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, Crew.carriedCardboard);
            Assert.AreEqual(2, cart.cardboard.Count, "the cart's cardboard should stay on it");
        }

        [UnityTest]
        public IEnumerator FullCart_CrewKeepsTheRest()
        {
            ShoppingCart cart = AnyCart();
            ParkAllBut(cart);
            for (int i = 0; i < ShoppingCart.CardboardCapacity - 1; i++) Assert.IsTrue(cart.LoadCardboard(Cardboard.Spawn(Gm.WorldRoot, cart.transform.position)));
            Crew.frozen = true;
            Crew.Teleport(cart.transform.position + Vector3.right * 2f);
            Crew.carriedCardboard = 3;
            Crew.frozen = false;
            yield return WaitUntil(() => cart.cardboard.Count == ShoppingCart.CardboardCapacity, 2f, "the cart to fill up");
            yield return null;
            Assert.AreEqual(2, Crew.carriedCardboard, "only one sheet fits; the crew member keeps the rest");
        }
    }
}
