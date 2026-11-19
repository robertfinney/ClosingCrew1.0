using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// GDD Procedures: "If the crew member moves near a cart while carrying a product box, they will put
    /// the box on the cart." Built by the Goal Agent (gap G2). A loaded cart pushed up to a shelf unloads
    /// onto the shelf's edge, and a loaded cart can't be returned to the corral.
    /// </summary>
    public class CartLoadingTests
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
            // Leave an empty scene behind: test classes that run next (e.g. CharacterPipelineTests) spawn
            // characters at the origin and must not walk into this store's colliders.
            Scene empty = SceneManager.CreateScene("CartLoadingTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!condition())
            {
                if (Time.time > end) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        /// <summary>The stray cart farthest from every shelf, so loading is never pre-empted by a shelf.</summary>
        static ShoppingCart OpenCart()
        {
            ShoppingCart best = null;
            float bestD = -1f;
            foreach (ShoppingCart c in ShoppingCart.All)
            {
                float d = float.MaxValue;
                foreach (ProductContainer pc in ProductContainer.Containers) d = Mathf.Min(d, Art.FlatDistance(pc.Anchor, c.transform.position));
                if (d > bestD) { bestD = d; best = c; }
            }
            Assert.IsNotNull(best, "No carts in the work day");
            Assert.Greater(bestD, 4f, "Every cart is next to a shelf");
            return best;
        }

        [UnityTest]
        public IEnumerator CarryingABox_NearACart_LoadsIt_UpToCapacity()
        {
            ShoppingCart cart = OpenCart();
            Crew.Teleport(cart.transform.position + Vector3.right * 1f);
            yield return Frames(2);

            for (int k = 0; k < ShoppingCart.Capacity; k++)
            {
                ProductBox box = ProductBox.Spawn(Gm.WorldRoot, Crew.transform.position);
                yield return Frames(3);
                Assert.AreEqual(BoxState.OnCart, box.state, "box " + k + " was not loaded");
                Assert.AreSame(cart, box.cart);
                Assert.AreSame(cart.transform, box.transform.parent, "a loaded box rides with the cart");
                Assert.IsNull(Crew.carriedBox, "the crew member still holds the box");
                Assert.AreEqual(k + 1, cart.load.Count);
            }

            // A full cart takes no more: the crew member keeps carrying the next box.
            ProductBox extra = ProductBox.Spawn(Gm.WorldRoot, Crew.transform.position);
            yield return Frames(3);
            Assert.IsFalse(cart.CanLoad);
            Assert.AreEqual(ShoppingCart.Capacity, cart.load.Count);
            Assert.AreSame(extra, Crew.carriedBox);
            Assert.AreEqual(BoxState.Carried, extra.state);
        }

        [UnityTest]
        public IEnumerator PushedCart_UnloadsItsBoxesOntoAShelf()
        {
            ProductContainer shelf = null;
            foreach (ProductContainer pc in ProductContainer.Containers)
                if (pc.CanStage && pc.staged.Count == 0) { shelf = pc; break; }
            Assert.IsNotNull(shelf, "No empty shelf");

            ShoppingCart cart = OpenCart();
            ProductBox a = ProductBox.Spawn(Gm.WorldRoot, cart.transform.position + Vector3.up * 5f);
            ProductBox b = ProductBox.Spawn(Gm.WorldRoot, cart.transform.position + Vector3.up * 5f);
            Assert.IsTrue(cart.Load(a));
            Assert.IsTrue(cart.Load(b));

            Crew.Teleport(shelf.Anchor);
            Crew.pushedCart = cart;
            cart.Grab(Crew);
            yield return WaitUntil(() => cart.load.Count == 0, 3f, "the cart to unload at the shelf");

            foreach (ProductBox box in new[] { a, b })
            {
                Assert.AreEqual(BoxState.StagedSealed, box.state, "box was not placed on the shelf edge");
                Assert.AreSame(shelf, box.container);
                Assert.IsNull(box.cart);
                Assert.AreNotSame(cart.transform, box.transform.parent);
                Assert.AreEqual(1f, box.transform.localScale.x, 0.01f, "a box off the cart is full size again");
            }
            Assert.AreEqual(2, shelf.staged.Count);
            Assert.IsTrue(a.Targetable && b.Targetable, "staged boxes can be attacked open");
        }

        [UnityTest]
        public IEnumerator LoadedCart_CannotBeReturned_UntilItIsEmpty()
        {
            ShoppingCart cart = OpenCart();
            ProductBox box = ProductBox.Spawn(Gm.WorldRoot, cart.transform.position + Vector3.up * 5f);
            Assert.IsTrue(cart.Load(box));

            Crew.Teleport(ShoppingCart.CorralPoint);
            Crew.pushedCart = cart;
            cart.Grab(Crew);
            yield return new WaitForSeconds(0.75f);
            Assert.IsFalse(cart.parked, "a loaded cart was parked with its boxes");
            StringAssert.Contains("Unload", Crew.errorText);

            Assert.AreSame(box, cart.Unload());
            box.gameObject.SetActive(false);
            yield return WaitUntil(() => cart.parked, 3f, "the empty cart to park");
            Assert.IsFalse(cart.CanLoad, "a parked cart takes no boxes");
        }
    }
}
