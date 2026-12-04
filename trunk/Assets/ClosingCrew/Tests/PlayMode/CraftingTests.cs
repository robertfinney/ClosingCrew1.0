using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Day-time preparation: u-boat carts in the back room (stock, storage kept between days, a morning delivery),
    /// crafting (cloth strips, the Molotov, sharpened and spiked weapons, taped armor) and the banana-peel trap.
    /// </summary>
    public class CraftingTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(8642);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true;
            Gm.StartWorkDay();
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            Crew.health.invulnerable = true;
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

        static UBoatCart AtCart(CrewMember c)
        {
            Assert.Greater(UBoatCart.All.Count, 0, "u-boat carts in the back room");
            UBoatCart cart = UBoatCart.All[0];
            c.Teleport(cart.transform.position + cart.transform.forward * 1.2f);
            Assert.IsTrue(cart.InReach(c.transform.position));
            return cart;
        }

        static void ClearItems(CrewMember c) { for (int i = 0; i < c.items.Length; i++) { c.items[i] = null; c.itemVariants[i] = 0; } }

        [UnityTest]
        public IEnumerator BackRoom_HasUBoatCarts_WithTheMorningDelivery()
        {
            Assert.That(UBoatCart.All.Count, Is.InRange(1, MapStoreBuilder.MaxUBoatCarts));
            UBoatCart cart = UBoatCart.All[0];
            Assert.Greater(cart.Count(GameConfig.ToteBag), 0, "tote bags delivered");
            Assert.LessOrEqual(cart.items.Count, GameConfig.UBoatCapacity);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UBoatCarts_Are3D_AndTheBackRoomHasNoDecorativeBoxes()
        {
            yield return null;
            foreach (UBoatCart cart in UBoatCart.All)
            {
                Assert.IsEmpty(cart.GetComponentsInChildren<SpriteRenderer>(), cart.name + " has no sprite card");
                Transform look = cart.transform.Find("Look");
                Assert.IsNotNull(look, cart.name + " has a look");
                MeshRenderer mr = look.GetComponent<MeshRenderer>();
                Assert.IsTrue(mr != null && mr.enabled, cart.name + " draws a 3D mesh");
                Bounds b = mr.bounds;
                Assert.Greater(b.size.y, 1.3f, cart.name + " stands tall (its end frames)");
                Assert.Greater(Mathf.Max(b.size.x, b.size.z), 1.4f, cart.name + " is a long cart");
            }
            int visible = 0;
            foreach (MapRoom back in Object.FindObjectsByType<MapRoom>(FindObjectsSortMode.None))
            {
                if (back.kind != MapRoomKind.BackRoom) continue;
                foreach (Transform c in back.transform)
                {
                    if (c.name != "Pallet") continue;
                    foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) if (r.enabled) visible++;
                    foreach (Collider col in c.GetComponentsInChildren<Collider>()) Assert.IsFalse(col.enabled, "a cleared pallet prop doesn't block the way");
                }
            }
            Assert.AreEqual(0, visible, "no decorative pallet boxes are left in the back room");
        }

        [UnityTest]
        public IEnumerator Recipes_ClothStrips_Molotov_Sharpening_Spikes_AndTape()
        {
            CrewMember c = Crew;
            UBoatCart cart = AtCart(c);
            cart.items.Clear();
            ClearItems(c);
            cart.Add(StoredItem.Of(GameConfig.ToteBag));
            cart.Add(StoredItem.Of(GameConfig.Vodka));
            Recipe strips = Recipe.All[0], molotov = Recipe.All[1], axe = Recipe.All[2], razor = Recipe.All[4], tape = Recipe.All[6];

            Assert.IsEmpty(strips.Missing(c, cart));
            Assert.IsTrue(strips.Apply(c, cart));
            Assert.AreEqual(0, cart.Count(GameConfig.ToteBag), "the tote bag was cut up");
            int stripCount = 0;
            foreach (ProductDef p in c.items) if (p == GameConfig.ClothStrips) stripCount++;
            Assert.AreEqual(2, stripCount, "two cloth strips");

            Assert.IsTrue(molotov.Apply(c, cart));
            Assert.AreEqual(0, cart.Count(GameConfig.Vodka));
            Assert.Contains(GameConfig.Molotov, c.items, "a Molotov cocktail");

            Assert.IsNotEmpty(axe.Missing(c, cart), "needs a fire axe and a whetstone");
            c.EquipForReview(GameConfig.FireAxe, null);
            cart.Add(StoredItem.Of(GameConfig.Whetstone));
            Assert.IsTrue(axe.Apply(c, cart));
            Assert.AreSame(GameConfig.SharpenedFireAxe, c.CurrentWeapon);
            Assert.IsFalse(c.weapons.Contains(GameConfig.FireAxe), "the axe became the sharpened axe");
            Assert.Greater(GameConfig.SharpenedFireAxe.damage, GameConfig.FireAxe.damage);

            c.EquipForReview(GameConfig.BaseballBat, null);
            cart.Add(StoredItem.Of(GameConfig.RazorBlades));
            Assert.IsTrue(razor.Apply(c, cart));
            Assert.AreSame(GameConfig.RazorBat, c.CurrentWeapon);

            c.armor = GameConfig.SafetyVest;
            c.RefreshEquipment();
            float before = c.health.damageReduction;
            cart.Add(StoredItem.Of(GameConfig.DuctTape));
            Assert.IsTrue(tape.Apply(c, cart));
            Assert.AreEqual(before + GameConfig.DuctTapeBonus, c.health.damageReduction, 0.001f, "taped armor protects more");
            Assert.IsNotEmpty(tape.Missing(c, cart), "can't tape it twice");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Crafting_TakesTime_AndStopsIfYouWalkAway()
        {
            CrewMember c = Crew;
            UBoatCart cart = AtCart(c);
            cart.items.Clear();
            ClearItems(c);
            cart.Add(StoredItem.Of(GameConfig.ToteBag));
            c.DoCartAction(cart.index, CartAction.Craft, 0);
            Assert.IsNotNull(c.Crafting, "started");
            yield return null;
            Assert.Greater(c.CraftProgress, 0f);
            Assert.AreEqual(1, cart.Count(GameConfig.ToteBag), "nothing used until it's done");
            for (float t = 0f; t < Recipe.All[0].seconds + 1f && c.Crafting != null; t += Time.deltaTime) yield return null;
            Assert.IsNull(c.Crafting);
            Assert.Contains(GameConfig.ClothStrips, c.items, "done");

            cart.Add(StoredItem.Of(GameConfig.ToteBag));
            ClearItems(c);
            c.DoCartAction(cart.index, CartAction.Craft, 0);
            c.Teleport(cart.transform.position + new Vector3(12f, 0f, 0f));
            yield return null;
            yield return null;
            Assert.IsNull(c.Crafting, "walking away stops it");
            Assert.AreEqual(1, cart.Count(GameConfig.ToteBag), "and uses nothing");
        }

        [UnityTest]
        public IEnumerator Carts_StoreAndGiveBack_ItemsWeaponsAndArmor()
        {
            CrewMember c = Crew;
            UBoatCart cart = AtCart(c);
            cart.items.Clear();
            ClearItems(c);
            c.items[1] = GameConfig.Lasagna;
            c.itemVariants[1] = 2;
            c.EquipForReview(GameConfig.Katana, GameConfig.Breastplate);

            Assert.IsTrue(cart.Store(c, StoreFrom.Item1));
            Assert.IsTrue(cart.Store(c, StoreFrom.Weapon));
            Assert.IsTrue(cart.Store(c, StoreFrom.Armor));
            Assert.IsNull(c.items[1]);
            Assert.IsFalse(c.weapons.Contains(GameConfig.Katana));
            Assert.IsNull(c.armor);
            Assert.AreEqual(3, cart.items.Count);
            Assert.IsFalse(cart.Store(c, StoreFrom.Weapon), "the box cutter stays with you");

            Assert.IsTrue(cart.Take(c, 0));
            Assert.Contains(GameConfig.Lasagna, c.items);
            Assert.IsTrue(cart.Take(c, 0));
            Assert.AreSame(GameConfig.Katana, c.CurrentWeapon);
            c.armor = GameConfig.SafetyVest;
            Assert.IsTrue(cart.Take(c, 0));
            Assert.AreSame(GameConfig.Breastplate, c.armor);
            Assert.AreSame(GameConfig.SafetyVest, cart.items[0].armor, "the worn armor swapped onto the cart");
            yield return null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator CartStorage_IsKept_IntoTheNextWorkDay_PlusADelivery()
        {
            CrewMember c = Crew;
            UBoatCart cart = AtCart(c);
            cart.items.Clear();
            cart.Add(StoredItem.Of(GameConfig.Warhammer));
            typeof(GameManager).GetMethod("Victory", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Gm, null);
            yield return null;
            Gm.ProceedFromEndScreen();
            float until = Time.realtimeSinceStartup + 30f;
            while (Gm.State != GameState.Huddle && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(2, Gm.WorkDay);
            UBoatCart next = UBoatCart.All[0];
            Assert.AreSame(GameConfig.Warhammer, next.items[0].weapon, "stored gear stays on the cart");
            Assert.Greater(next.items.Count, 1, "plus the morning delivery");
        }

        [UnityTest]
        public IEnumerator Banana_LeavesAPeel_ThatTripsEnemies()
        {
            CrewMember c = Crew;
            ClearItems(c);
            // Face +x, so the peel lands between the crew member and the zombie coming at them from that side.
            typeof(CrewMember).GetField("facing", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(c, Vector3.right);
            c.ReceiveProduct(GameConfig.Banana, 1);
            c.UseItem(0);
            Assert.AreSame(GameConfig.BananaPeel, c.items[0], "eating it leaves the peel");
            c.UseItem(0);
            Assert.IsNull(c.items[0]);
            Assert.AreEqual(1, BananaTrap.All.Count, "the peel is on the floor");

            Enemy z = Enemy.Spawn(Gm.Director.transform, BananaTrap.All[0].transform.position + new Vector3(3f, 0f, 0f), GameConfig.Zombie, false);
            z.GetComponent<Health>().Init(100f);
            float until = Time.realtimeSinceStartup + 15f;
            while (!z.Slipping && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(z.Slipping, "the zombie slipped on the peel");
            Assert.AreEqual(0, BananaTrap.All.Count, "the peel is used up");
            Vector3 down = z.transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
            Assert.Less(Art.FlatDistance(down, z.transform.position), 0.3f, "lies still while down");
            for (float t = 0f; t < GameConfig.BananaSlipSeconds + 0.5f; t += Time.deltaTime) yield return null;
            Assert.IsFalse(z.Slipping, "gets back up");
        }

        /// <summary>The fire's scorch mark is ground decoration: it always draws under the flames and embers.</summary>
        [UnityTest]
        public IEnumerator Fire_DrawsOverItsScorchMark()
        {
            FirePatch f = FirePatch.Ignite(Gm.WorldRoot, Crew.transform.position + new Vector3(3f, 0f, 0f), Crew, false, GameConfig.Molotov.fireScale, "Molotov");
            yield return null;
            Renderer scorch = f.transform.Find("Scorch").GetComponent<Renderer>();
            ParticleSystemRenderer[] fx = f.GetComponentsInChildren<ParticleSystemRenderer>();
            Assert.Greater(fx.Length, 0);
            foreach (ParticleSystemRenderer r in fx)
            {
                Assert.Less(scorch.sharedMaterial.renderQueue, r.sharedMaterial.renderQueue, r.name + " must draw after the scorch");
                Assert.Less(scorch.sortingOrder, r.sortingOrder, r.name + " sorts above the scorch");
            }
            RaycastHit ground;
            if (Physics.Raycast(f.transform.position + Vector3.up * 3f, Vector3.down, out ground, 8f, ~0, QueryTriggerInteraction.Ignore))
                Assert.GreaterOrEqual(f.transform.position.y, ground.point.y - 0.01f, "the fire sits on top of the ground, not under it");
            Object.Destroy(f.gameObject);
        }

        [UnityTest]
        public IEnumerator Molotov_IsThrownEvenOnATap_IngredientsAreNotUsedUp()
        {
            CrewMember c = Crew;
            ClearItems(c);
            c.items[0] = GameConfig.Molotov;
            c.items[1] = GameConfig.Whetstone;
            int bottles = ThrownBottle.All.Count;
            c.UseItem(0);
            Assert.AreEqual(bottles + 1, ThrownBottle.All.Count, "a tap throws the Molotov");
            Assert.IsNull(c.items[0]);
            c.UseItem(1);
            Assert.AreSame(GameConfig.Whetstone, c.items[1], "an ingredient's key does nothing");
            Assert.Greater(GameConfig.Molotov.fireScale, 1f, "a bigger fire than a Vodka bottle");
            yield return null;
        }
    }
}
