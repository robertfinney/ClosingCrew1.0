using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Item Generator Pipeline I4 (LEV-34): the in-game capture runner stages what its screenshots claim to show. The
    /// screenshots themselves need the Editor's Game view (IMGUI), so these tests check the staging only, on Map1.
    /// Needs the ItemLibrary built (Closing Crew > Item Pipeline > Build All).
    /// </summary>
    public class ItemInGameCaptureTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(4040);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            yield return ItemInGameCaptureRunner.StartDay(Gm);
            Assert.AreEqual(GameState.Playing, Gm.State);
            // Offline, GameManager.WorldMapIndex stays -1 (only a LAN host records it) and the store is built from
            // StoreBuilder.MapIndex, which StartDay pins to Map1.
            int map = Gm.WorldMapIndex >= 0 ? Gm.WorldMapIndex : StoreBuilder.MapIndex;
            Assert.AreEqual(ItemInGameCaptureRunner.Map1, map, "the captures are of Map1");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            StoreBuilder.MapIndex = -1;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        [UnityTest]
        public IEnumerator EquipForReview_SelectsTheWeaponAndWearsTheArmor()
        {
            Crew.EquipForReview(GameConfig.ShockRifle, GameConfig.AlienPlating);
            Assert.AreSame(GameConfig.ShockRifle, Crew.CurrentWeapon);
            Assert.AreSame(GameConfig.AlienPlating, Crew.armor);
            Assert.AreEqual(GameConfig.AlienPlating.reduction, Crew.health.damageReduction, 1e-4f, "the armor's protection is applied, as a pickup does");
            int count = Crew.weapons.Count;
            Crew.EquipForReview(GameConfig.ShockRifle, null);
            Assert.AreEqual(count, Crew.weapons.Count, "an owned weapon is not added twice");
            Assert.IsNull(Crew.armor);
            Assert.AreEqual(0f, Crew.health.damageReduction, 1e-4f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hotbar_HasAWeaponAnArmorThreeItemsAndAVodkaThatStaysCharging()
        {
            ItemInGameCaptureRunner.StageHotbar(Crew);
            Assert.AreSame(GameConfig.FireAxe, Crew.CurrentWeapon);
            Assert.AreSame(GameConfig.RiotArmor, Crew.armor);
            for (int i = 0; i < Crew.items.Length; i++)
            {
                Assert.IsNotNull(Crew.items[i], "slot " + (i + 1) + " is empty");
                Assert.That(Crew.itemVariants[i], Is.InRange(1, 3), "slot " + (i + 1) + " has no variant");
            }
            int vodka = Crew.items.Length - 1;
            Assert.AreSame(GameConfig.Vodka, Crew.items[vodka]);
            float charge = Crew.ThrowCharge(vodka);
            Assert.That(charge, Is.GreaterThan(0.2f).And.LessThan(1f), "the Vodka is part-way through a throw");
            for (int f = 0; f < 10; f++) yield return null;
            Assert.AreSame(GameConfig.Vodka, Crew.items[vodka], "the released key drank or threw the Vodka");
            Assert.AreEqual(charge, Crew.ThrowCharge(vodka), 1e-5f, "the charge holds while frozen");
            Assert.AreSame(ItemSprites.FirebombIcon, GameHUD.SlotIcon(Crew.items[vodka], Crew.itemVariants[vodka], charge), "the HUD shows the firebomb icon");
        }

        [UnityTest]
        public IEnumerator ServiceDesk_CrewStandsInTheDesksReach()
        {
            Assert.IsNotNull(PurchaseCounter.Instance, "Map1 has no service desk");
            Assert.IsTrue(ItemInGameCaptureRunner.StageServiceDesk(Crew), "no walkable spot in the desk's reach");
            yield return null;
            yield return null;
            Assert.IsTrue(PurchaseCounter.Instance.InRange(Crew.transform.position), "the variant strip only shows in the desk's reach");
        }

        [UnityTest]
        public IEnumerator BasketCustomer_CarriesAFullBasketAndHoldsStill()
        {
            ItemLibrary lib = ItemLibrary.Load();
            Assert.IsNotNull(lib, "Resources/ItemLibrary is missing: run Closing Crew > Item Pipeline > Build All");
            Customer shopper = ItemInGameCaptureRunner.SpawnBasketCustomer(Gm, Crew);
            Assert.AreEqual(3, shopper.basket.Count);
            float t = 0f;
            while (!shopper.BasketSprite.gameObject.activeSelf && t < 2f) { t += Time.deltaTime; yield return null; }
            Assert.IsTrue(shopper.BasketSprite.gameObject.activeSelf, "the basket never showed");
            ItemInGameCaptureRunner.HoldStill(shopper);
            Vector3 at = shopper.transform.position;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Vector3.Distance(at, shopper.transform.position), 0.05f, "the customer walked out of the shot");
            Assert.IsTrue(shopper.BasketSprite.gameObject.activeSelf);
            Assert.AreSame(lib.basketEmpty, shopper.BasketSprite.sprite, "a basket with products shows the open basket (D7 / I9)");
            Assert.IsNotNull(shopper.PeekSprite(0), "the first product does not peek out of the basket");
            Assert.IsNotNull(shopper.PeekSprite(1), "the second product does not peek out of the basket");
        }

        [UnityTest]
        public IEnumerator LoadedCart_IsFullAndFramedByTheGameplayCamera()
        {
            ShoppingCart cart = ItemInGameCaptureRunner.StageLoadedCart(Gm, Crew);
            Assert.IsNotNull(cart);
            Assert.IsFalse(cart.CanLoad, "the cart is not full");
            int onCart = 0;
            foreach (ProductBox b in ProductBox.Boxes) if (b != null && b.cart == cart && b.state == BoxState.OnCart) onCart++;
            Assert.AreEqual(ShoppingCart.Capacity, onCart);
            yield return new WaitForSeconds(1.5f);
            Vector3 v = Camera.main.WorldToViewportPoint(cart.transform.position);
            Assert.That(v.x, Is.InRange(0.15f, 0.85f), "the cart is off the side of the gameplay view");
            Assert.That(v.y, Is.InRange(0.15f, 0.85f), "the cart is off the top or bottom of the gameplay view");
        }

        [UnityTest]
        public IEnumerator NightLoot_RealLootDropsLieOnMap1sLotAtNight()
        {
            List<LootDrop> loot = ItemInGameCaptureRunner.StageNightLoot(Gm, Crew);
            Vector3 spot = ItemInGameCaptureRunner.LotSpot(Gm);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(DayPhase.Nighttime, Gm.Phase);
            Assert.AreEqual(10, loot.Count);
            HashSet<LootKind> kinds = new HashSet<LootKind>();
            foreach (LootDrop l in loot)
            {
                Assert.IsTrue(l != null, "a loot drop is gone");
                kinds.Add(l.kind);
                Assert.IsNotNull(l.GetComponentInChildren<ItemVisual>(true), l.name + " is not the item prefab");
                Assert.Less(Art.FlatDistance(l.transform.position, spot), 3f, "loot strayed from the lot spot");
                Vector3 p = l.transform.position;
                bool inStore = Gm.Store != null && p.x > Gm.Store.bounds.min.x && p.x < Gm.Store.bounds.max.x && p.z > Gm.Store.bounds.min.z && p.z < Gm.Store.bounds.max.z;
                Assert.IsFalse(inStore, "loot is inside the store, not on the lot");
            }
            Assert.AreEqual(3, kinds.Count, "weapons, armor and products");
            Assert.Less(Art.FlatDistance(Crew.transform.position, spot), 0.5f, "the crew member (and so the camera) is at the lot spot");
        }
    }
}
