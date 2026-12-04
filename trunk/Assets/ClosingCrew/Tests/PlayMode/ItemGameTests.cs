using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Item Generator Pipeline, Batch 3 (game integration, LEV-27): loot, shelves, the hotbar, equipped gear and the
    /// customer basket use the pipeline's sprites; the cart is an open-top basket; every product unit keeps its
    /// cosmetic variant from the shelf or the loot drop to the customer's basket or the crew's slot and back out.
    /// Needs the ItemLibrary built (Closing Crew > Item Pipeline > Build All).
    /// </summary>
    public class ItemGameTests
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
            Scene empty = SceneManager.CreateScene("ItemGameTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        static ItemLibrary Library()
        {
            ItemLibrary lib = ItemLibrary.Load();
            Assert.IsNotNull(lib, "Resources/ItemLibrary is missing: run Closing Crew > Item Pipeline > Build All");
            return lib;
        }

        static ItemDefinition Item(string id)
        {
            ItemDefinition d = Library().Find(id);
            Assert.IsNotNull(d, "no item " + id + " in the ItemLibrary");
            return d;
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

        static void PickUp(CrewMember c, LootDrop l)
        {
            MethodInfo m = typeof(CrewMember).GetMethod("PickUpLoot", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(m, "CrewMember.PickUpLoot");
            m.Invoke(c, new object[] { l });
        }

        static void ClearItems(CrewMember c)
        {
            for (int i = 0; i < c.items.Length; i++) { c.items[i] = null; c.itemVariants[i] = 0; }
        }

        // ------------------------------------------------------------------ loot

        /// <summary>D1 / D4 (I1): loot is the item's prefab (its rig, flat tinted glow and Idle clip), not a bare card
        /// over the old lit gold cylinder.</summary>
        [UnityTest]
        public IEnumerator Loot_IsTheItemsPrefab_WithItsFlatTintedGlow()
        {
            Library();
            Vector3 at = Crew.transform.position + new Vector3(30f, 0f, 30f);
            LootDrop weapon = LootDrop.Spawn(Gm.WorldRoot, at, LootKind.Weapon, GameConfig.ShockRifle, null, null);
            LootDrop armor = LootDrop.Spawn(Gm.WorldRoot, at + Vector3.right, LootKind.Armor, null, GameConfig.AlienPlating, null);
            LootDrop product = LootDrop.Spawn(Gm.WorldRoot, at + Vector3.left, LootKind.Product, null, null, GameConfig.CandyBar, 2);
            yield return null;

            Assert.AreSame(Item("ShockRifle").worldSprite, weapon.Sprite != null ? weapon.Sprite.sprite : null, "the Shock Rifle loot");
            Assert.AreSame(Item("AlienPlating").worldSprite, armor.Sprite != null ? armor.Sprite.sprite : null, "the Alien Plating loot");
            Assert.AreSame(Item("CandyBar2").worldSprite, product.Sprite != null ? product.Sprite.sprite : null, "the product loot shows its variant");
            Assert.AreEqual(2, product.variant);
            string[] ids = { "ShockRifle", "AlienPlating", "CandyBar2" };
            LootDrop[] loot = { weapon, armor, product };
            for (int i = 0; i < loot.Length; i++)
            {
                LootDrop l = loot[i];
                ItemDefinition d = Item(ids[i]);
                Assert.IsNotNull(l.Item, l.DisplayName + " loot is not the item's prefab (D1)");
                Assert.AreSame(d, l.Item.definition, l.DisplayName + " loot spawned the wrong prefab");
                Assert.IsTrue(l.Item.transform.IsChildOf(l.transform));
                ItemVisual v = l.Item.visual;
                Assert.IsNotNull(v);
                Assert.AreSame(v.sprite, l.Sprite, "LootDrop.Sprite is the prefab's sprite");
                Assert.IsTrue(v.InState(ItemVisual.IdleState), l.DisplayName + " does not play its Idle clip");
                Assert.IsEmpty(l.GetComponentsInChildren<MeshRenderer>(), l.DisplayName + ": a primitive (box or the gold cylinder, D4) is left on the loot");
                Assert.IsTrue(v.glow.enabled, l.DisplayName + " glow is off");
                Color want = ItemVisual.GlowColor(d), got = v.glow.color;
                Assert.AreEqual(want.r, got.r, 0.01f, l.DisplayName + " glow is not the item's tint");
                Assert.AreEqual(want.g, got.g, 0.01f, l.DisplayName + " glow is not the item's tint");
                Assert.AreEqual(want.b, got.b, 0.01f, l.DisplayName + " glow is not the item's tint");
                Assert.IsNotNull(l.Item.transform.Find("Visual").GetComponent<ItemCard>(), "the sprite faces the camera");
            }
            LootDrop rolled = LootDrop.Spawn(Gm.WorldRoot, at + Vector3.forward, LootKind.Product, null, null, GameConfig.Beer);
            Assert.That(rolled.variant, Is.InRange(1, 3), "loot rolls a variant when it spawns");
            Assert.AreSame(Item("Beer" + rolled.variant).worldSprite, rolled.Sprite.sprite);
            Assert.AreSame(Item("Beer" + rolled.variant), rolled.Item.definition);
        }

        /// <summary>LEV-39: the perf run's heavy-night loot field is real prefab loot in LootDrop.Roll's kind shares,
        /// inside its radius, and its A/B switch turns every drop's Animator and ItemVisual off, then back on to Idle.</summary>
        [UnityTest]
        public IEnumerator PerfLootField_IsPrefabLoot_AndItsAnimationSwitchesOffAndOn()
        {
            Library();
            Vector3 at = Crew.transform.position + new Vector3(60f, 0f, 60f);
            List<LootDrop> loot = new List<LootDrop>();
            for (int i = 0; i < 20; i++) loot.Add(StyleGuidePerf.SpawnFieldLoot(Gm.WorldRoot, at, i));
            yield return null;

            int products = 0, weapons = 0, armor = 0;
            HashSet<Vector2Int> spots = new HashSet<Vector2Int>();
            foreach (LootDrop l in loot)
            {
                Assert.IsNotNull(l.Item, l.DisplayName + " loot is not the item's prefab");
                Assert.IsTrue(l.Item.visual.animator.enabled && l.Item.visual.enabled, l.DisplayName + " starts animated");
                Assert.LessOrEqual(Art.FlatDistance(l.transform.position, at), StyleGuidePerf.LootFieldRadius + 0.01f);
                Assert.IsTrue(spots.Add(new Vector2Int(Mathf.RoundToInt(l.transform.position.x * 10f), Mathf.RoundToInt(l.transform.position.z * 10f))), "two drops on one spot");
                if (l.kind == LootKind.Product) products++; else if (l.kind == LootKind.Weapon) weapons++; else armor++;
            }
            Assert.AreEqual(new[] { 10, 6, 4 }, new[] { products, weapons, armor }, "products, weapons, armor");

            StyleGuidePerf.SetLootAnimation(loot, false);
            foreach (LootDrop l in loot)
                Assert.IsFalse(l.Item.visual.animator.enabled || l.Item.visual.enabled, l.DisplayName + " is still animated with the switch off");

            StyleGuidePerf.SetLootAnimation(loot, true);
            yield return null;
            foreach (LootDrop l in loot)
            {
                Assert.IsTrue(l.Item.visual.animator.enabled && l.Item.visual.enabled, l.DisplayName + " is not animated again");
                Assert.IsTrue(l.Item.visual.InState(ItemVisual.IdleState), l.DisplayName + " does not return to its Idle clip");
            }
        }

        /// <summary>D1 (I1): picking loot up plays the prefab's Pickup clip (ItemPickup.Collect); the loot itself leaves
        /// LootDrop.All (and the host's snapshot) at once. A LAN client plays the clip when the host removes the loot.</summary>
        [UnityTest]
        public IEnumerator PickingUpLoot_PlaysThePrefabsPickupClip()
        {
            Library();
            CrewMember c = Crew;
            ClearItems(c);
            LootDrop loot = LootDrop.Spawn(Gm.WorldRoot, c.transform.position, LootKind.Product, null, null, GameConfig.EnergyDrink, 3);
            ItemPickup item = loot.Item;
            Assert.IsNotNull(item, "no prefab on the loot");
            yield return null;

            PickUp(c, loot);
            Assert.IsFalse(LootDrop.All.Contains(loot), "picked-up loot is still listed");
            Assert.AreEqual(3, c.itemVariants[0]);
            Assert.IsTrue(item.Collected, "ItemPickup.Collect was not called");
            Assert.IsFalse(item.visual.glow.enabled, "the glow stays on while it is picked up");
            yield return null;
            yield return null;
            Assert.IsTrue(item != null && item.visual.InState(ItemVisual.PickupState), "the Pickup clip does not play");
            float end = Time.time + ItemVisual.PickupLength + 0.3f;
            while (Time.time < end) yield return null;
            Assert.IsTrue(item == null, "the item is not removed after its Pickup clip");

            // LAN client: the host removed loot a crew member took.
            LootDrop remote = LootDrop.Spawn(Gm.WorldRoot, c.transform.position + Vector3.forward * 3f, LootKind.Weapon, GameConfig.Crowbar, null, null);
            ItemPickup remoteItem = remote.Item;
            remote.OnNetDespawn();
            Assert.IsTrue(remoteItem.Collected, "a client does not play the Pickup clip");
            Assert.IsFalse(remoteItem.transform.IsChildOf(remote.transform), "the clip must outlive the despawned loot");
            Object.Destroy(remote.gameObject);
        }

        // ------------------------------------------------------------------ HUD

        [Test]
        public void Hotbar_ResolvesAnIcon_ForEveryProductVariantWeaponAndArmor()
        {
            Library();
            foreach (ProductDef p in GameConfig.AllProducts)
            {
                var seen = new HashSet<Sprite>();
                for (int v = 1; v <= ItemCatalog.VariantsPerProduct; v++)
                {
                    Sprite icon = GameHUD.SlotIcon(p, v, 0f);
                    Assert.IsNotNull(icon, p.name + " variant " + v + " has no slot icon");
                    Assert.AreSame(Item(ItemCatalog.ProductId(p, v)).icon, icon);
                    Assert.IsTrue(seen.Add(icon), p.name + " variants share an icon");
                    LootDrop l = LootDrop.Spawn(Gm.WorldRoot, new Vector3(300f, 0f, 300f), LootKind.Product, null, null, p, v);
                    Assert.AreSame(icon, GameHUD.LootIcon(l), "the pickup prompt's icon");
                    Object.DestroyImmediate(l.gameObject);
                }
                Assert.AreSame(GameHUD.SlotIcon(p, 1, 0f), GameHUD.SlotIcon(p, 0, 0f), "an unrolled unit shows variant 1");
            }
            // Every catalogued weapon and armor (the Item Generator Pipeline's art contract; new gear joins the catalog with its art).
            foreach (ItemCatalog.WeaponEntry e in ItemCatalog.Weapons)
            {
                WeaponDef w = e.def;
                if (w == null) continue; // the Vodka Firebomb is a thrown product
                Assert.IsNotNull(ItemSprites.Icon(w), w.name + " has no W slot icon");
                Assert.AreSame(Item(ItemCatalog.IdOf(w)).icon, ItemSprites.Icon(w));
            }
            foreach (ItemCatalog.ArmorEntry e in ItemCatalog.Armor)
            {
                ArmorDef a = e.def;
                Assert.IsNotNull(ItemSprites.Icon(a), a.name + " has no A slot icon");
                Assert.AreSame(Item(ItemCatalog.IdOf(a)).icon, ItemSprites.Icon(a));
            }
            // LEV-65: the single-variant crafting and merchant items show their one icon for every variant number.
            foreach (ItemCatalog.ProductEntry e in ItemCatalog.Items)
                for (int v = 0; v <= ItemCatalog.VariantsPerProduct; v++)
                {
                    Sprite icon = GameHUD.SlotIcon(e.def, v, 0f);
                    Assert.IsNotNull(icon, e.baseId + " variant " + v + " has no slot icon");
                    Assert.AreSame(Item(e.baseId).icon, icon, e.baseId + " variant " + v);
                }
            Assert.AreSame(Item(ItemCatalog.VodkaFirebombId).icon, GameHUD.SlotIcon(GameConfig.Vodka, 2, 0.5f), "a charging Vodka shows the firebomb");
            Assert.AreSame(Item("Beer2").icon, GameHUD.SlotIcon(GameConfig.Beer, 2, 0.5f), "only throwables turn into the firebomb");
        }

        [Test]
        public void SlotIcons_AreBackLit_DarkItemsMoreStrongly()
        {
            // N1 (LEV-41): the slot fill is nearly the ink rim, so dark icons need a stronger back-light to keep an edge.
            Assert.Greater(ItemSprites.DarkBacklightAlpha, ItemSprites.BacklightAlpha);
            foreach (string id in new[] { "RiotArmor", "Crowbar", "Wine1" })
            {
                ItemDefinition d = Item(id);
                Assert.IsTrue(ItemVisual.IsDark(d), id + " should count as dark");
                Assert.AreEqual(ItemSprites.DarkBacklightAlpha, ItemSprites.BacklightColor(d).a, 1e-4f, id + " back-light");
            }
            foreach (string id in new[] { "SafetyVest", "BaseballBat", "Beer2" })
                Assert.AreEqual(ItemSprites.BacklightAlpha, ItemSprites.BacklightColor(Item(id)).a, 1e-4f, id + " back-light");
            Color glow = ItemVisual.GlowColor(Item("Crowbar")), back = ItemSprites.BacklightColor(Item("Crowbar"));
            Assert.AreEqual(glow.r, back.r, 1e-4f, "the back-light uses the item's loot-glow colour");
            Assert.AreEqual(glow.g, back.g, 1e-4f);
            Assert.AreEqual(glow.b, back.b, 1e-4f);
            // Every slot the hotbar draws resolves to the item, so it gets its back-light.
            Assert.AreSame(Item("Beer2"), GameHUD.SlotDef(GameConfig.Beer, 2, 0f));
            Assert.AreSame(Item(ItemCatalog.VodkaFirebombId), GameHUD.SlotDef(GameConfig.Vodka, 2, 0.5f));
            Assert.AreSame(Item("Crowbar"), ItemSprites.Def(GameConfig.Crowbar));
            Assert.IsFalse(ItemSprites.DrawIcon(new Rect(0, 0, 32, 32), (ItemDefinition)null), "no item, nothing drawn");
        }

        // ------------------------------------------------------------------ equipped gear

        [UnityTest]
        public IEnumerator SetGear_ShockRifleAndAlienPlating_ShowTheirOwnSprites()
        {
            Library();
            CrewMember c = Crew;
            Assert.IsNotNull(c.Body, "no crew sprite body (CrewPrefabSet)");
            c.weapons.Add(GameConfig.ShockRifle);
            c.weaponIndex = c.weapons.Count - 1;
            c.armor = GameConfig.AlienPlating;
            c.SendMessage("RefreshEquipmentVisuals");
            ItemDefinition rifle = Item("ShockRifle"), plating = Item("AlienPlating");
            Assert.AreEqual(Mathf.Repeat(rifle.gearAngle, 360f), Mathf.Repeat(c.Body.rig.Part("Weapon").transform.localEulerAngles.z, 360f), 0.1f, "its hold angle");
            yield return null;

            Assert.IsNotNull(rifle.gearSprite);
            Assert.AreSame(rifle.gearSprite, c.Body.WeaponSprite, "the Shock Rifle is not in hand");
            Assert.AreSame(plating.gearSprite, c.Body.ArmorSprite, "the Alien Plating is not worn");
            Assert.AreNotSame(Item("RiotArmor").gearSprite, c.Body.ArmorSprite, "the Alien Plating borrows the riot armour");

            c.armor = GameConfig.SafetyVest;
            c.weaponIndex = 0;
            c.SendMessage("RefreshEquipmentVisuals");
            Assert.AreSame(Item("BoxCutter").gearSprite, c.Body.WeaponSprite);
            Assert.AreSame(Item("SafetyVest").gearSprite, c.Body.ArmorSprite);

            // A charging Vodka throw shows the firebomb bottle in the hand; releasing early drinks it and the weapon is back.
            MethodInfo late = typeof(CrewBody).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
            ClearItems(c);
            c.items[0] = GameConfig.Vodka;
            c.UpdateItemKey(0, true, true, 0.05f);
            Assert.Greater(c.ThrowCharge(0), 0f, "the throw is charging");
            late.Invoke(c.Body, null);
            Assert.AreSame(Item(ItemCatalog.VodkaFirebombId).gearSprite, c.Body.WeaponSprite, "no firebomb while the throw charges");
            c.UpdateItemKey(0, false, false, 0.05f);
            late.Invoke(c.Body, null);
            Assert.AreSame(Item("BoxCutter").gearSprite, c.Body.WeaponSprite, "the weapon is not back after the drink");
        }

        /// <summary>The armor piece a rig slot shows, "" for the crew's own part, null when the slot is hidden.</summary>
        static string PieceOn(CrewBody body, string slot, string armorId)
        {
            Sprite s = body.PartSprite(slot);
            if (s == null) return null;
            string prefix = "gear_" + armorId + "_";
            return s.name.StartsWith(prefix) ? s.name.Substring(prefix.Length) : "";
        }

        /// <summary>LEV-65: worn armor covers every body part its ArmorDef.covers lists, in all 8 directions: the helmet
        /// replaces the hair (a full-face one also the eyes), the arm and leg slots show its pieces, and taking it off
        /// gives the crew's own parts back. Parts it does not cover keep the crew's art.</summary>
        [UnityTest]
        public IEnumerator Armor_CoversItsBodyParts_InAllEightDirections()
        {
            Library();
            CrewMember c = Crew;
            Assert.IsNotNull(c.Body, "no crew sprite body (CrewPrefabSet)");
            CharacterRig rig = c.Body.rig;
            string[] limbs = { "Sleeve_L", "Sleeve_R", "UpperArm_L", "UpperArm_R", "Forearm_L", "Forearm_R", "Hips", "Thigh_L", "Thigh_R", "Shin_L", "Shin_R" };

            c.armor = GameConfig.TacticalBodyArmor;
            c.SendMessage("RefreshEquipmentVisuals");
            yield return null;
            foreach (CharacterDirection d in System.Enum.GetValues(typeof(CharacterDirection)))
            {
                rig.Direction = d;
                string head = PieceOn(c.Body, "HairFront", "TacticalBodyArmor");
                Assert.IsNotNull(head, d + ": no helmet");
                StringAssert.StartsWith("head", head, d + ": the helmet does not replace the hair");
                Assert.IsNull(c.Body.PartSprite("HairBack"), d + ": the hair shows behind the helmet");
                Assert.IsNull(c.Body.PartSprite("Eye_L"), d + ": the gas mask hides the eyes");
                foreach (string slot in limbs)
                    Assert.IsNotEmpty(PieceOn(c.Body, slot, "TacticalBodyArmor") ?? "", d + ": " + slot + " shows no arm or leg guard");
                Assert.IsNotNull(c.Body.ArmorSprite, d + ": the plate carrier is not worn");
            }

            // Head only: the helmet, no torso piece, the crew's own sleeves.
            rig.Direction = CharacterDirection.Down;
            c.armor = GameConfig.MotorcycleHelmet;
            c.SendMessage("RefreshEquipmentVisuals");
            yield return null;
            StringAssert.StartsWith("head", PieceOn(c.Body, "HairFront", "MotorcycleHelmet") ?? "", "the motorcycle helmet");
            Assert.IsNull(c.Body.PartSprite("Armor"), "a helmet leaves the torso slot empty");
            Assert.AreEqual("", PieceOn(c.Body, "Sleeve_L", "MotorcycleHelmet"), "the helmet does not cover the arms");

            // Road Warrior: one pauldron, so its two sleeves differ.
            c.armor = GameConfig.RoadWarrior;
            c.SendMessage("RefreshEquipmentVisuals");
            yield return null;
            Assert.AreNotSame(c.Body.PartSprite("Sleeve_L"), c.Body.PartSprite("Sleeve_R"), "Road Warrior is asymmetric (one pauldron)");
            Assert.AreEqual("", PieceOn(c.Body, "HairFront", "RoadWarrior") ?? "", "Road Warrior leaves the head bare");

            // Gear Revision D2: the one-sided pieces stay on the same side of the body when the crew turns around. On the
            // rig (facing screen-right; screen-left is its mirror image) the character's right side is the one nearest
            // the camera in every view, front and back: so the pauldron and knee guard ("_L" in the front view) are always
            // on the near side and the thigh plate ("_R") on the far side, and from behind the pauldron draws over the
            // torso armor instead of under it.
            rig.Facing = 1;
            foreach (CharacterDirection d in new[] { CharacterDirection.Down, CharacterDirection.DownRight, CharacterDirection.Right, CharacterDirection.UpRight, CharacterDirection.Up })
            {
                rig.Direction = d;
                string near = CharacterLook.NearSide(d), far = near == "_L" ? "_R" : "_L";
                Assert.AreEqual("sleeve_L", PieceOn(c.Body, "Sleeve" + near, "RoadWarrior"), d + ": the pauldron left its shoulder");
                Assert.AreEqual("sleeve", PieceOn(c.Body, "Sleeve" + far, "RoadWarrior"), d + ": a pauldron on both shoulders");
                Assert.AreEqual("shin_L", PieceOn(c.Body, "Shin" + near, "RoadWarrior"), d + ": the knee guard changed legs");
                Assert.AreEqual("thigh_R", PieceOn(c.Body, "Thigh" + far, "RoadWarrior"), d + ": the thigh plate changed legs");
                Assert.Greater(rig.Part("Sleeve" + near).sortingOrder, rig.Part("Armor").sortingOrder, d + ": the torso armor draws over the pauldron");
            }

            // Gear Revision D6: Football Gear's shoulder pads ride the Sleeve slots (it covers Torso and Head only, so the
            // crew's own sleeves used to draw over the pads): the near pad over the chest plate, the arms bare.
            c.armor = GameConfig.FootballGear;
            c.SendMessage("RefreshEquipmentVisuals");
            yield return null;
            foreach (CharacterDirection d in new[] { CharacterDirection.Down, CharacterDirection.DownRight, CharacterDirection.Right, CharacterDirection.UpRight, CharacterDirection.Up })
            {
                rig.Direction = d;
                string near = CharacterLook.NearSide(d);
                Assert.AreEqual("sleeve", PieceOn(c.Body, "Sleeve_L", "FootballGear"), d + ": no shoulder pad on Sleeve_L");
                Assert.AreEqual("sleeve", PieceOn(c.Body, "Sleeve_R", "FootballGear"), d + ": no shoulder pad on Sleeve_R");
                Assert.Greater(rig.Part("Sleeve" + near).sortingOrder, rig.Part("Armor").sortingOrder, d + ": the chest plate draws over the near pad");
                Assert.AreEqual("", PieceOn(c.Body, "UpperArm" + near, "FootballGear"), d + ": Football Gear does not cover the arms");
                Assert.IsNotNull(c.Body.ArmorSprite, d + ": the chest plate is not worn");
            }
            rig.Direction = CharacterDirection.Down;

            // Off: the crew's own parts come back.
            c.armor = null;
            c.SendMessage("RefreshEquipmentVisuals");
            yield return null;
            foreach (string slot in limbs) Assert.AreEqual("", PieceOn(c.Body, slot, "RoadWarrior") ?? "", slot + " keeps the armor after it came off");
        }

#if UNITY_EDITOR
        /// <summary>A sprite's pixels read from its PNG (the imported textures are not readable).</summary>
        class SpritePixels
        {
            public Color32[] px;
            public int w, h;
            public float k, ppu;
            public Rect rect;
            public Vector2 pivot;

            /// <summary>Alpha at x, y in the sprite's rect pixels (0 outside it).</summary>
            public byte Alpha(float x, float y)
            {
                if (x < 0f || y < 0f || x >= rect.width || y >= rect.height) return 0;
                int ix = Mathf.Clamp((int)((rect.x + x) * k), 0, w - 1), iy = Mathf.Clamp((int)((rect.y + y) * k), 0, h - 1);
                return px[iy * w + ix].a;
            }
        }

        static readonly Dictionary<Sprite, SpritePixels> spritePixels = new Dictionary<Sprite, SpritePixels>();

        static SpritePixels PixelsOf(Sprite s)
        {
            SpritePixels p;
            if (spritePixels.TryGetValue(s, out p)) return p;
            string path = UnityEditor.AssetDatabase.GetAssetPath(s);
            Assert.IsTrue(path.EndsWith(".png"), s.name + " is not a PNG sprite (" + path + ")");
            Texture2D imported = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes(path)), path + " is not a PNG");
                p = new SpritePixels { px = t.GetPixels32(), w = t.width, h = t.height, k = imported != null ? (float)t.width / imported.width : 1f,
                                       rect = s.rect, pivot = s.pivot, ppu = s.pixelsPerUnit };
            }
            finally { Object.DestroyImmediate(t); }
            spritePixels[s] = p;
            return p;
        }

        /// <summary>The share of a gear sprite's opaque pixels that no body part drawn over it (a higher sorting order in
        /// the rig) covers: what of the weapon the camera sees. Every second pixel is sampled.</summary>
        static float VisibleShare(CharacterRig rig, SpriteRenderer gear)
        {
            SpritePixels gp = PixelsOf(gear.sprite);
            var over = new List<KeyValuePair<Matrix4x4, SpriteRenderer>>();
            foreach (CharacterLook.SlotDef slot in CharacterLook.Slots)
            {
                SpriteRenderer r = rig.Part(slot.slot);
                if (r == null || r == gear || !r.enabled || !r.gameObject.activeInHierarchy || r.sprite == null || r.color.a < 0.5f) continue;
                if (r.sortingOrder > gear.sortingOrder) over.Add(new KeyValuePair<Matrix4x4, SpriteRenderer>(r.transform.worldToLocalMatrix, r));
            }
            Matrix4x4 toWorld = gear.transform.localToWorldMatrix;
            int opaque = 0, shown = 0;
            for (int y = 0; y < gp.rect.height; y += 2)
                for (int x = 0; x < gp.rect.width; x += 2)
                {
                    if (gp.Alpha(x, y) < 128) continue;
                    opaque++;
                    Vector3 world = toWorld.MultiplyPoint3x4(new Vector3((x - gp.pivot.x) / gp.ppu * (gear.flipX ? -1f : 1f), (y - gp.pivot.y) / gp.ppu, 0f));
                    bool hidden = false;
                    foreach (KeyValuePair<Matrix4x4, SpriteRenderer> o in over)
                    {
                        SpritePixels op = PixelsOf(o.Value.sprite);
                        Vector3 l = o.Key.MultiplyPoint3x4(world);
                        if (o.Value.flipX) l.x = -l.x;
                        if (op.Alpha(l.x * op.ppu + op.pivot.x, l.y * op.ppu + op.pivot.y) >= 128) { hidden = true; break; }
                    }
                    if (!hidden) shown++;
                }
            Assert.Greater(opaque, 0, gear.sprite.name + " is empty");
            return (float)shown / opaque;
        }

        /// <summary>Gear Revision D1 / D3: every weapon shows outside the crew's body. The Weapon slot is in the far hand,
        /// so in front views it draws behind the torso and legs: the Composite Bow (held upright beside the hip) vanished
        /// completely and the 9 mm pistol showed only a floating slide. At least 35 % of each weapon's pixels must be
        /// uncovered in the front view (the review captures' view; the Box Cutter is the lowest at about 45 %), 70 % of the
        /// pistol's (was about 61 %), and 15 % in the 3/4, profile and back views (screen-left is their mirror image).</summary>
        [Test]
        public void Weapons_ShowOutsideTheCrewSilhouette_InEveryView()
        {
            Library();
            CrewMember c = Crew;
            Assert.IsNotNull(c.Body, "no crew sprite body (CrewPrefabSet)");
            CharacterRig rig = c.Body.rig;
            SpriteRenderer weapon = rig.Part("Weapon");
            Assert.IsNotNull(weapon, "the rig has no Weapon slot");
            var failures = new List<string>();
            try
            {
                rig.Facing = 1;
                foreach (ItemCatalog.WeaponEntry e in ItemCatalog.Weapons)
                {
                    ItemDefinition d = Item(e.id);
                    GearMount m = d.Mount;
                    Sprite s = m != null ? m.gearSprite : d.gearSprite;
                    Assert.IsNotNull(s, e.id + " has no gear sprite");
                    foreach (CharacterDirection v in new[] { CharacterDirection.Down, CharacterDirection.DownRight, CharacterDirection.Right, CharacterDirection.UpRight, CharacterDirection.Up })
                    {
                        rig.Direction = v;
                        rig.SetGear("Weapon", s, m != null ? m.holdAngle : d.gearAngle);
                        float share = VisibleShare(rig, weapon);
                        float min = v != CharacterDirection.Down ? 0.15f : e.id == "Pistol9mm" ? 0.7f : 0.35f;
                        if (share < min) failures.Add(e.id + " facing " + v + ": " + share.ToString("P0") + " shows (needs " + min.ToString("P0") + ")");
                    }
                }
            }
            finally
            {
                rig.Direction = CharacterDirection.Down;
                c.SendMessage("RefreshEquipmentVisuals");
            }
            Assert.IsEmpty(failures, "weapons hidden behind the crew's body: " + string.Join("; ", failures));
        }
#endif

        /// <summary>Gear Revision D19: a rocket's smoke puffs reuse parked cards instead of building a GameObject,
        /// SpriteRenderer, ItemCard and frames array every 0.05 s.</summary>
        [UnityTest]
        public IEnumerator RocketSmoke_ReusesItsCards()
        {
            Library();
            Assert.IsNotNull(ItemSprites.Smoke, "no fx_smoke in the ItemLibrary");
            FlamePuff.ClearSmokePool();
            GameObject root = new GameObject("SmokeRoot");
            try
            {
                Vector3 at = new Vector3(300f, 1f, 300f);
                for (int i = 0; i < 3; i++) FlamePuff.Smoke(root.transform, at);
                FlamePuff[] first = root.GetComponentsInChildren<FlamePuff>();
                Assert.AreEqual(3, first.Length, "three puffs");
                float end = Time.time + 0.8f;
                while (Time.time < end) yield return null;
                Assert.AreEqual(3, FlamePuff.PooledSmoke, "finished puffs are parked for reuse");
                foreach (FlamePuff p in first) Assert.IsTrue(p != null && !p.gameObject.activeSelf, "a finished puff was destroyed instead of parked");

                for (int i = 0; i < 3; i++) FlamePuff.Smoke(root.transform, at + Vector3.right);
                Assert.AreEqual(0, FlamePuff.PooledSmoke, "the next puffs take the parked cards");
                Assert.AreEqual(3, root.GetComponentsInChildren<FlamePuff>(true).Length, "new cards were built while parked ones waited");
                foreach (FlamePuff p in first)
                {
                    Assert.IsTrue(p.gameObject.activeSelf, "a parked card did not come back");
                    SpriteRenderer card = p.GetComponentInChildren<SpriteRenderer>();
                    Assert.AreSame(ItemSprites.Smoke, card.sprite);
                    Assert.AreEqual(1f, card.color.a, 1e-3f, "a reused card starts faded out");
                }
            }
            finally
            {
                FlamePuff.ClearSmokePool();
                Object.Destroy(root);
            }
        }

        /// <summary>LEV-65: ammo loot, projectiles, the flamethrower and explosion effects, the u-boat cart and the merchant
        /// caravan draw the pipeline's sprites instead of placeholder boxes; the caravan's stall stays in front of its
        /// counter.</summary>
        [UnityTest]
        public IEnumerator AmmoProjectilesEffectsAndProps_UseTheirSprites()
        {
            Library();
            Transform world = Gm.WorldRoot;
            Vector3 far = new Vector3(300f, 0f, 300f);
            LootDrop ammo = LootDrop.SpawnAmmo(world, far, AmmoKind.Shells);
            Assert.IsNotNull(ammo.Sprite, "ammo loot has no sprite card");
            Assert.AreSame(ItemSprites.Ammo(AmmoKind.Shells), ammo.Sprite.sprite, "the shells box");
            Object.Destroy(ammo.gameObject);

            foreach (ProjectileStyle style in new[] { ProjectileStyle.Bullet, ProjectileStyle.Rocket, ProjectileStyle.Knife })
            {
                Projectile p = Projectile.Fire(world, far + Vector3.up, Vector3.forward, 1f, 5f, Team.Neutral, null, style, 4f, 0f, 0f);
                ProjectileCard card = p.GetComponentInChildren<ProjectileCard>();
                Assert.IsNotNull(card, style + " has no sprite card");
                Assert.AreSame(ItemSprites.ProjectileSprite(style), card.Renderer.sprite, style + " sprite");
                Object.Destroy(p.gameObject);
            }

            GameObject fx = new GameObject("FxRoot");
            fx.transform.position = far;
            FlamePuff.Burst(fx.transform, far, Vector3.forward, 3f);
            FlamePuff.Blast(fx.transform, far, 2f, Color.red);
            yield return null;
            var frames = new HashSet<Sprite>(ItemSprites.FlameFrames);
            frames.UnionWith(ItemSprites.BlastFrames);
            int cards = 0;
            foreach (SpriteRenderer r in fx.GetComponentsInChildren<SpriteRenderer>())
            {
                Assert.IsTrue(frames.Contains(r.sprite), r.name + " shows " + (r.sprite != null ? r.sprite.name : "nothing"));
                cards++;
            }
            Assert.Greater(cards, 1, "the flame burst and blast draw flipbook cards");
            Object.Destroy(fx);

            UBoatCart cart = UBoatCart.Build(world, far + Vector3.right * 4f, 0f, 0);
            Transform look = cart.transform.Find("Look");
            Assert.IsNotNull(look, "the u-boat cart has no look");
            Assert.IsNull(look.GetComponent<SpriteRenderer>(), "the u-boat cart is 3D, not a sprite card");
            Assert.AreSame(LotPropModels.UBoatCart(), look.GetComponent<MeshFilter>().sharedMesh, "u-boat cart voxel mesh");
            Object.Destroy(cart.gameObject);

            MerchantCaravan caravan = MerchantCaravan.Spawn(world, far + Vector3.right * 10f, new System.Random(1));
            Transform cl = caravan.transform.Find("Look");
            Assert.IsNotNull(cl, "the caravan has no sprite card");
            Assert.AreSame(ItemSprites.Caravan, cl.GetComponent<SpriteRenderer>().sprite);
            Assert.Less(caravan.transform.InverseTransformPoint(caravan.StallPoint).z, MerchantCaravan.CounterFront, "the stall is in front of the counter");
            Object.Destroy(caravan.gameObject);
            yield return null;
        }

        /// <summary>D1 (I1): the crew rig's gear comes from the item prefab's GearMount, so a prefab edit reaches the game.</summary>
        [Test]
        public void Gear_ComesFromThePrefabsGearMount()
        {
            Library();
            foreach (string id in new[] { "ShockRifle", "FireAxe", "AlienPlating" })
            {
                GearMount m = Item(id).Mount;
                Assert.IsNotNull(m, id + " prefab has no GearMount");
                Assert.AreSame(Item(id).prefab.GetComponent<GearMount>(), m);
            }
            Sprite s;
            float angle;
            Assert.IsTrue(ItemSprites.Gear(GameConfig.ShockRifle, out s, out angle));
            Assert.AreSame(Item("ShockRifle").Mount.gearSprite, s);
            Assert.AreEqual(Item("ShockRifle").Mount.holdAngle, angle, 0.001f);
            Assert.AreSame(Item("AlienPlating").Mount.gearSprite, ItemSprites.Gear(GameConfig.AlienPlating));

            // A mount that differs from its definition wins.
            ItemDefinition d = ScriptableObject.CreateInstance<ItemDefinition>();
            GameObject prefab = new GameObject("Mount Test");
            try
            {
                d.kind = ItemKind.Weapon;
                d.gearSprite = Item("BoxCutter").gearSprite;
                d.gearAngle = -30f;
                d.prefab = prefab.AddComponent<ItemPickup>();
                GearMount mount = prefab.AddComponent<GearMount>();
                mount.slot = GearSlot.Weapon;
                mount.gearSprite = Item("FireAxe").gearSprite;
                mount.holdAngle = 12f;
                object[] args = { d, null, 0f };
                bool ok = (bool)typeof(ItemSprites).GetMethod("GearOf", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
                Assert.IsTrue(ok);
                Assert.AreSame(mount.gearSprite, args[1], "the definition's gear sprite was used instead of the prefab's mount");
                Assert.AreEqual(12f, (float)args[2], 0.001f, "the definition's hold angle was used instead of the prefab's mount");
            }
            finally
            {
                Object.DestroyImmediate(prefab);
                Object.DestroyImmediate(d);
            }
        }

        // ------------------------------------------------------------------ customer basket

        [UnityTest]
        public IEnumerator CustomerBasket_IsABillboardedSprite()
        {
            ItemLibrary lib = Library();
            Assert.IsNotNull(lib.basket, "ItemLibrary.basket is not set by the builder");
            Assert.IsNotNull(lib.basketEmpty, "ItemLibrary.basketEmpty is not set by the builder");
            Vector3 at = Crew.transform.position + new Vector3(0f, 0f, 4f);
            Customer shopper = Customer.Spawn(Gm.WorldRoot, at, at, at);
            SpriteRenderer basket = shopper.BasketSprite;
            Assert.IsNotNull(basket, "the basket is not a SpriteRenderer");
            Assert.IsNotNull(basket.GetComponent<ItemCard>(), "the basket does not face the camera");
            Assert.IsNull(basket.GetComponent<MeshFilter>(), "the basket is still the 3D box");

            yield return WaitUntil(() => basket.gameObject.activeSelf, 2f, "the shopper to pick up a basket");
            if (shopper.basket.Count == 0) Assert.AreSame(lib.basketEmpty, basket.sprite, "an empty basket shows basket_empty");
            shopper.basket.Add(GameConfig.Beer);
            shopper.basketVariants.Add(1);
            yield return null;
            yield return null;
            Assert.IsTrue(basket.gameObject.activeSelf);
            Assert.AreSame(lib.basketEmpty, basket.sprite, "a basket with products shows the open basket, its products peeking out");
            Vector3 hand = shopper.transform.position + Vector3.up * Customer.BasketHand.y;
            Assert.Less(Mathf.Abs(basket.transform.position.y - hand.y), Customer.BasketBias + 0.05f, "held at hand height");
        }

        /// <summary>LEV-33 N2: the carried basket mirrors with the shopper, so it stays in the right fist when they face
        /// screen-left.</summary>
        [UnityTest]
        public IEnumerator CustomerBasket_MirrorsWithTheShoppersFacing()
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam);
            Vector3 at = Crew.transform.position + new Vector3(0f, 0f, 4f);
            Customer shopper = Customer.Spawn(Gm.WorldRoot, at, at, at);
            SpriteRenderer basket = shopper.BasketSprite;
            Assert.IsNotNull(basket);
            CharacterRig rig = shopper.GetComponentInChildren<CharacterRig>();
            Assert.IsNotNull(rig, "the shopper has no body rig");
            yield return WaitUntil(() => basket.gameObject.activeSelf, 2f, "the shopper to pick up a basket");
            if (shopper.Body != null) shopper.Body.enabled = false; // hold the facing we set
            Vector3 right = cam.transform.right;
            foreach (int facing in new[] { 1, -1, 1 })
            {
                rig.Facing = facing;
                yield return null;
                yield return null;
                float side = Vector3.Dot(basket.transform.position - shopper.transform.position, right);
                Assert.AreEqual(Customer.BasketHand.x * facing, side, 0.08f, "facing " + facing + ": the basket is not under the right fist");
            }
        }

        /// <summary>D7 / I9: the shopper's real products, in their variant, peek out of the basket.</summary>
        [UnityTest]
        public IEnumerator CustomerBasket_ShowsTheRealProductsVariant()
        {
            Vector3 at = Crew.transform.position + new Vector3(0f, 0f, 4f);
            Customer shopper = Customer.Spawn(Gm.WorldRoot, at, at, at);
            SpriteRenderer basket = shopper.BasketSprite;
            Assert.IsNotNull(basket);
            yield return WaitUntil(() => basket.gameObject.activeSelf, 2f, "the shopper to pick up a basket");
            shopper.basket.Clear();
            shopper.basketVariants.Clear();
            yield return null;
            for (int i = 0; i < Customer.PeekSlots; i++) Assert.IsNull(shopper.PeekSprite(i), "an empty basket shows product " + i);

            Sprite beer2 = ItemSprites.World(GameConfig.Beer, 2);
            Assert.IsNotNull(beer2, "Beer variant 2 has no world sprite");
            Assert.AreNotSame(ItemSprites.World(GameConfig.Beer, 1), beer2, "Beer variants 1 and 2 share a sprite");
            shopper.basket.Add(GameConfig.Beer);
            shopper.basketVariants.Add(2);
            yield return null;
            yield return null;
            SpriteRenderer peek = shopper.PeekSprite(0);
            Assert.IsNotNull(peek, "the beer does not peek out of the basket");
            Assert.AreSame(beer2, peek.sprite, "the basket shows the wrong beer variant");
            Assert.AreSame(basket.transform, peek.transform.parent, "the peeking product does not follow the basket");
            Assert.IsNull(shopper.PeekSprite(1), "a one-product basket shows a second product");
            Assert.Greater(peek.bounds.max.y, basket.bounds.min.y + basket.bounds.size.y * 0.5f, "the beer is hidden in the basket");

            shopper.basket.Clear();
            shopper.basketVariants.Clear();
            yield return null;
            Assert.IsNull(shopper.PeekSprite(0), "an emptied basket still shows the beer");
        }

        /// <summary>D7 / I9 with LEV-33 N2: the peeking products stay inside the basket for both facings.</summary>
        [UnityTest]
        public IEnumerator CustomerBasket_PeekingProductsStayInsideForBothFacings()
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam);
            Vector3 at = Crew.transform.position + new Vector3(0f, 0f, 4f);
            Customer shopper = Customer.Spawn(Gm.WorldRoot, at, at, at);
            SpriteRenderer basket = shopper.BasketSprite;
            CharacterRig rig = shopper.GetComponentInChildren<CharacterRig>();
            Assert.IsNotNull(rig, "the shopper has no body rig");
            yield return WaitUntil(() => basket.gameObject.activeSelf, 2f, "the shopper to pick up a basket");
            if (shopper.Body != null) shopper.Body.enabled = false; // hold the facing we set
            shopper.basket.Clear();
            shopper.basketVariants.Clear();
            shopper.basket.Add(GameConfig.Beer);
            shopper.basketVariants.Add(2);
            shopper.basket.Add(GameConfig.Beer);
            shopper.basketVariants.Add(3);
            Vector3 right = cam.transform.right;
            foreach (int facing in new[] { -1, 1, -1 })
            {
                rig.Facing = facing;
                yield return null;
                yield return null;
                for (int i = 0; i < Customer.PeekSlots; i++)
                {
                    SpriteRenderer peek = shopper.PeekSprite(i);
                    Assert.IsNotNull(peek, "facing " + facing + ": product " + i + " does not peek out");
                    float side = Vector3.Dot(peek.transform.position - basket.transform.position, right);
                    Assert.Less(Mathf.Abs(side), basket.sprite.bounds.extents.x * 0.8f, "facing " + facing + ": product " + i + " is outside the basket");
                    // The back wall's top is ~63% up the basket sprite: each product's base stays below it.
                    Assert.Less(peek.bounds.min.y, basket.bounds.min.y + basket.bounds.size.y * 0.65f, "facing " + facing + ": product " + i + " floats above the basket");
                }
            }
        }

        // ------------------------------------------------------------------ cart

        [UnityTest]
        public IEnumerator Cart_IsOpenTopped_TheFirstTwoBoxesShowFromAboveAndFromTheCamera()
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam);
            Vector3 camFwd = cam.transform.forward;
            Vector3 flat = new Vector3(camFwd.x, 0f, camFwd.z).normalized;
            ShoppingCart cart = ShoppingCart.Spawn(Gm.WorldRoot, new Vector3(400f, 0f, 400f));
            cart.transform.rotation = Quaternion.LookRotation(-flat, Vector3.up); // the low front wall toward the camera
            ProductBox[] boxes = { ProductBox.Spawn(Gm.WorldRoot, cart.transform.position), ProductBox.Spawn(Gm.WorldRoot, cart.transform.position) };
            Assert.IsTrue(cart.Load(boxes[0]));
            Assert.IsTrue(cart.Load(boxes[1]));
            yield return null;

            Assert.IsNull(cart.transform.Find("Basket"), "the solid basket cube is still there");
            foreach (string part in new[] { "BasketFloor", "BasketBack", "BasketFront", "BasketLeft", "BasketRight", "Handle", "Base" })
                Assert.IsNotNull(cart.transform.Find(part), "missing cart part " + part);
            Assert.Less(ShoppingCart.FrontRim, ShoppingCart.BackRim, "the front wall is lower than the back");
            for (int i = 0; i < 2; i++)
            {
                float y = boxes[i].transform.localPosition.y;
                Assert.Greater(y, ShoppingCart.FloorTop, "box " + i + " sinks into the floor");
                Assert.Less(y, ShoppingCart.FrontRim, "box " + i + " sits above the rim");
            }

            // Colliders on every drawn part (the game's cart has none), then look in.
            foreach (MeshRenderer r in cart.GetComponentsInChildren<MeshRenderer>()) if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            for (int i = 0; i < 2; i++)
            {
                Vector3 top = boxes[i].transform.TransformPoint(new Vector3(0f, 0.55f, 0f));
                Assert.IsTrue(FirstCartHit(top + Vector3.up * 3f, Vector3.down, cart, out Collider hit), "nothing under slot " + i);
                Assert.IsTrue(hit.transform.IsChildOf(boxes[i].transform), "slot " + i + " from above hits the cart's " + hit.name + ", not the box");
                Assert.IsTrue(FirstCartHit(top - camFwd * 10f, camFwd, cart, out hit), "nothing on the camera ray to slot " + i);
                Assert.IsTrue(hit.transform.IsChildOf(boxes[i].transform), "the camera sees the cart's " + hit.name + " instead of box " + i);
            }
        }

        /// <summary>The nearest hit on the cart or anything it carries along a ray.</summary>
        static bool FirstCartHit(Vector3 from, Vector3 dir, ShoppingCart cart, out Collider hit)
        {
            hit = null;
            float best = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(from, dir, 20f, ~0, QueryTriggerInteraction.Collide))
            {
                if (!h.collider.transform.IsChildOf(cart.transform) || h.distance >= best) continue;
                best = h.distance;
                hit = h.collider;
            }
            return hit != null;
        }

        // ------------------------------------------------------------------ variants

        [Test]
        public void ShelfUnits_KeepTheirVariant_WhenTaken()
        {
            ProductContainer shelf = ProductContainer.Containers[0];
            int n = GameConfig.ContainerCapacity;
            byte[] units = new byte[n];
            var expected = new List<string>();
            for (int i = 0; i < n; i++)
            {
                ProductDef p = shelf.products[i % shelf.products.Length];
                int v = 1 + i % 3;
                units[i] = (byte)((NetDefs.Product(p) << 2) | v);
                expected.Add(p.name + v);
            }
            shelf.stock = n;
            shelf.ApplyNetUnits(units, n);
            if (ItemLibrary.Load() != null)
                for (int i = 0; i < n; i++)
                    Assert.AreSame(ItemSprites.World(shelf.products[i % shelf.products.Length], 1 + i % 3), shelf.StockSprite(i).sprite, "shelf slot " + i + " shows its unit's variant");

            var taken = new List<string>();
            ProductDef got;
            byte variant;
            while (shelf.TakeUnit(out got, out variant)) taken.Add(got.name + variant);
            Assert.AreEqual(0, shelf.stock);
            CollectionAssert.AreEquivalent(expected, taken, "the shelf's units (product and variant) are what came off it");
        }

        [UnityTest]
        public IEnumerator Variant_SurvivesTheTrip_FromShelfToCustomer()
        {
            ProductContainer shelf = ProductContainer.Containers[0];
            foreach (ProductContainer other in ProductContainer.Containers) other.stock = 0;
            int n = GameConfig.ContainerCapacity;
            byte[] units = new byte[n];
            ProductDef only = shelf.products[0];
            for (int i = 0; i < n; i++) units[i] = (byte)((NetDefs.Product(only) << 2) | 3); // every unit: variant 3
            shelf.stock = n;
            shelf.ApplyNetUnits(units, n);
            ProductDef p;
            byte v;
            Assert.IsTrue(shelf.UnitAt(0, out p, out v));
            Assert.AreEqual(3, v);

            Vector3 spot = shelf.BrowseSpot();
            Customer shopper = Customer.Spawn(Gm.WorldRoot, spot, spot, spot);
            yield return WaitUntil(() => shopper == null || shopper.basket.Count > 0, 20f, "the customer to take a product");
            Assert.IsNotNull(shopper, "the customer left");
            Assert.AreEqual(shopper.basket.Count, shopper.basketVariants.Count, "every basket item has a variant");
            for (int i = 0; i < shopper.basket.Count; i++)
            {
                Assert.AreSame(only, shopper.basket[i]);
                Assert.AreEqual(3, shopper.BasketVariant(i), "the variant changed between the shelf and the basket");
            }
        }

        [UnityTest]
        public IEnumerator Variant_SurvivesTheTrip_FromLootToSlotToDrop()
        {
            CrewMember c = Crew;
            ClearItems(c);
            LootDrop loot = LootDrop.Spawn(Gm.WorldRoot, c.transform.position, LootKind.Product, null, null, GameConfig.Lasagna, 2);
            PickUp(c, loot);
            Assert.AreSame(GameConfig.Lasagna, c.items[0]);
            Assert.AreEqual(2, c.itemVariants[0], "picked up: the loot's variant");
            yield return null;

            int before = LootDrop.All.Count;
            Assert.IsTrue(c.DropItem(0));
            Assert.IsNull(c.items[0]);
            Assert.AreEqual(0, c.itemVariants[0]);
            Assert.AreEqual(before + 1, LootDrop.All.Count);
            LootDrop dropped = LootDrop.All[LootDrop.All.Count - 1];
            Assert.AreSame(GameConfig.Lasagna, dropped.product);
            Assert.AreEqual(2, dropped.variant, "dropped: the slot's variant");
            if (ItemLibrary.Load() != null) Assert.AreSame(Item("Lasagna2").worldSprite, dropped.Sprite.sprite);

            PickUp(c, dropped);
            Assert.AreEqual(2, c.itemVariants[0], "picked up again: still the same unit");
            c.UseItem(0);
            Assert.IsNull(c.items[0]);
            Assert.AreEqual(0, c.itemVariants[0], "used: the slot's variant is cleared");

            // A purchase rolls the unit's variant.
            c.money = 1000;
            PurchaseCounter counter = PurchaseCounter.Instance;
            Assert.IsNotNull(counter);
            counter.TryBuy(c);
            Assert.IsNotNull(c.items[0]);
            Assert.That(c.itemVariants[0], Is.InRange(1, 3), "a bought unit has a variant");
        }

        /// <summary>Full item slots: picking up a product swaps it with the last slot touched, whose product drops.</summary>
        [UnityTest]
        public IEnumerator PickUp_WithFullSlots_SwapsTheLastSlotTouched()
        {
            CrewMember c = Crew;
            ClearItems(c);
            c.ReceiveProduct(GameConfig.Lasagna, 1);
            c.ReceiveProduct(GameConfig.Lasagna, 2);
            c.ReceiveProduct(GameConfig.Lasagna, 3);
            Assert.AreEqual(2, c.lastItemSlot, "the last slot filled is the last slot touched");
            c.lastItemSlot = 1;                   // as if key 2 was the last pressed
            ProductDef other = GameConfig.AllProducts[0] != GameConfig.Lasagna ? GameConfig.AllProducts[0] : GameConfig.AllProducts[1];
            LootDrop loot = LootDrop.Spawn(Gm.WorldRoot, c.transform.position, LootKind.Product, null, null, other, 3);
            PickUp(c, loot);
            yield return null;
            Assert.AreSame(other, c.items[1], "the grabbed product took slot 2");
            Assert.AreEqual(3, c.itemVariants[1]);
            Assert.AreSame(GameConfig.Lasagna, c.items[0]);
            Assert.AreSame(GameConfig.Lasagna, c.items[2]);
            LootDrop dropped = LootDrop.All.Find(l => l != null && l != loot && l.product == GameConfig.Lasagna && l.variant == 2);
            Assert.IsNotNull(dropped, "slot 2's old product went on the ground with its variant");
        }

        /// <summary>Item slots 1-3 swap their products and variants (the hotbar's drag and drop).</summary>
        [UnityTest]
        public IEnumerator SwapItems_SwapsProductsAndVariants()
        {
            CrewMember c = Crew;
            ClearItems(c);
            c.ReceiveProduct(GameConfig.Lasagna, 2);
            Assert.IsTrue(c.SwapItems(0, 2), "a product moves into an empty slot");
            Assert.IsNull(c.items[0]);
            Assert.AreSame(GameConfig.Lasagna, c.items[2]);
            Assert.AreEqual(2, c.itemVariants[2]);
            Assert.AreEqual(2, c.lastItemSlot, "the slot dropped on is the last touched");
            ProductDef other = GameConfig.AllProducts[0] != GameConfig.Lasagna ? GameConfig.AllProducts[0] : GameConfig.AllProducts[1];
            c.ReceiveProduct(other, 1);
            Assert.AreSame(other, c.items[0]);
            Assert.IsTrue(c.SwapItems(2, 0));
            Assert.AreSame(GameConfig.Lasagna, c.items[0]);
            Assert.AreEqual(2, c.itemVariants[0]);
            Assert.AreSame(other, c.items[2]);
            Assert.AreEqual(1, c.itemVariants[2]);
            Assert.IsFalse(c.SwapItems(1, 1), "a slot onto itself is no swap");
            Assert.IsFalse(c.SwapItems(0, 3), "only slots 1-3");
            yield return null;
        }
    }
}
