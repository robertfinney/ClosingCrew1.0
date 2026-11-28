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

        /// <summary>The cart's wire basket has flush corners: every part's outer faces lie on the basket's outer box, the
        /// sides fit between the front and back walls, and nothing rises above the front rim at the front corners.</summary>
        [UnityTest]
        public IEnumerator CartBasketCornersAreFlush()
        {
            ShoppingCart cart = ShoppingCart.Spawn(null, new Vector3(300f, 0f, 300f));
            cart.transform.rotation = Quaternion.identity;
            yield return null;
            const float eps = 0.0005f;
            float hw = ShoppingCart.BasketHalfWidth, hl = ShoppingCart.BasketHalfLength, wire = ShoppingCart.Wire;
            foreach (string name in new[] { "BasketFloor", "BasketBack", "BasketFront", "BasketLeft", "BasketRight", "Handle" })
            {
                Transform t = cart.transform.Find(name);
                Assert.IsNotNull(t, name);
                Vector3 min = t.localPosition - t.localScale * 0.5f, max = t.localPosition + t.localScale * 0.5f;
                Assert.LessOrEqual(max.x, hw + eps, name + " juts out on the right");
                Assert.GreaterOrEqual(min.x, -hw - eps, name + " juts out on the left");
                if (name == "Handle")
                {
                    Assert.AreEqual(-hl, max.z, eps, "handle is flush behind the back wall");
                    Assert.AreEqual(ShoppingCart.BackRim, max.y, eps, "handle top is level with the back rim");
                    Assert.AreEqual(2f * hw, max.x - min.x, eps, "handle spans the basket width");
                    continue;
                }
                Assert.LessOrEqual(max.z, hl + eps, name + " juts out at the front");
                Assert.GreaterOrEqual(min.z, -hl - eps, name + " juts out at the back");
                if (name == "BasketLeft" || name == "BasketRight")
                {
                    Assert.AreEqual(hw, Mathf.Max(Mathf.Abs(min.x), Mathf.Abs(max.x)), eps, name + " outer face is on the basket edge");
                    Assert.AreEqual(hl - wire, max.z, eps, name + " meets the front wall's inner face");
                    Assert.AreEqual(-(hl - wire), min.z, eps, name + " meets the back wall's inner face");
                    Assert.LessOrEqual(max.y, ShoppingCart.FrontRim + eps, name + " pokes above the front rim");
                }
                if (name == "BasketFront" || name == "BasketBack") Assert.AreEqual(2f * hw, max.x - min.x, eps, name + " spans the full width");
            }
            Object.Destroy(cart.gameObject);
        }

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
                if (k < 2) // the first layer stands on the open basket's floor, inside its walls (LEV-27)
                {
                    Assert.Greater(box.transform.localPosition.y, ShoppingCart.FloorTop, "box " + k + " sinks into the basket floor");
                    Assert.Less(box.transform.localPosition.y, ShoppingCart.FrontRim, "box " + k + " sits above the basket rim");
                }
            }

            // A full cart takes no more: the crew member keeps carrying the next box.
            ProductBox extra = ProductBox.Spawn(Gm.WorldRoot, Crew.transform.position);
            yield return Frames(3);
            Assert.IsFalse(cart.CanLoad);
            Assert.AreEqual(ShoppingCart.Capacity, cart.load.Count);
            Assert.AreSame(extra, Crew.carriedBox);
            Assert.AreEqual(BoxState.Carried, extra.state);
        }

        /// <summary>The sprite body is an upright card slid toward the camera; a carried box (and the larger
        /// cardboard stack footprint) must sit wholly in front of it, or the head is drawn through the load.</summary>
        [UnityTest]
        public IEnumerator CarriedBox_IsDrawnInFrontOfTheHead()
        {
            Assert.IsNotNull(Crew.Body, "the crew member has no sprite body");
            CharacterBillboard card = Crew.Body.rig.GetComponent<CharacterBillboard>();
            Assert.IsNotNull(card);

            ProductBox box = ProductBox.Spawn(Gm.WorldRoot, Crew.transform.position);
            yield return Frames(3);
            Assert.AreSame(box, Crew.carriedBox, "the crew member did not pick the box up");

            for (int step = 0; step < 2; step++)
            {
                Vector3 fwd = card.ViewForward;
                Vector3 flat = new Vector3(fwd.x, 0f, fwd.z).normalized;
                float cardDepth = Vector3.Dot(card.transform.position, flat); // the card is upright: its plane's normal is flat
                foreach (Renderer r in box.GetComponentsInChildren<Renderer>())
                {
                    Bounds b = r.bounds; // the box is not rotated while carried, so its bounds are exact
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                        Assert.Less(Vector3.Dot(corner, flat), cardDepth, r.name + " corner " + i + " is behind the sprite card (step " + step + ")");
                    }
                }
                // The cardboard stack (0.9 x 0.7 around the same carry point) must clear the card too.
                Vector3 cp = Crew.CarryPoint.position;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 corner = cp + new Vector3((i & 1) == 0 ? -0.45f : 0.45f, 0f, (i & 2) == 0 ? -0.35f : 0.35f);
                    Assert.Less(Vector3.Dot(corner, flat), cardDepth, "cardboard corner " + i + " is behind the sprite card");
                }
                // Same on-screen spot as over the feet: the slide is along the view axis only.
                Vector3 rest = Crew.transform.position + Vector3.up * CrewMember.CarryHeight;
                Vector3 off = cp - rest;
                Assert.Less((off - fwd * Vector3.Dot(off, fwd)).magnitude, 1e-3f, "the carry point moved on screen");

                // Walk a little and check again while moving.
                Crew.Teleport(Crew.transform.position + Vector3.right * 0.5f);
                yield return Frames(2);
            }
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
