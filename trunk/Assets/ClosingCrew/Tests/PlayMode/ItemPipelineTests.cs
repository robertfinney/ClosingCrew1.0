#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Item Generator Pipeline batch 2 acceptance tests: the 33 item prefabs (Prefabs/Items: 8 products x 3 variants,
    /// Prefabs/Weapons: 6, Prefabs/Armor: 3) and their ItemDefinitions, sprites, gear mounts, the Idle / Pickup / Use
    /// clips and the ItemReview scene. Run Closing Crew > Item Pipeline > Build All first.
    /// </summary>
    public class ItemPipelineTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ItemReview.unity";
        const string AnimDir = "Assets/ClosingCrew/Art/Items/Animations/";

        readonly List<Object> spawned = new List<Object>();

        T Track<T>(T o) where T : Object { spawned.Add(o); return o; }

        [SetUp]
        public void SetUp()
        {
            GameObject cam = Track(new GameObject("Test Camera"));
            cam.tag = "MainCamera";
            Camera c = cam.AddComponent<Camera>();
            c.orthographic = true;
            cam.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            cam.transform.position = -cam.transform.forward * 30f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
        }

        // ---------------------------------------------------------------- expected items

        static string FolderFor(ItemKind k)
        {
            return k == ItemKind.Product ? "Assets/Prefabs/Items" : k == ItemKind.Weapon ? "Assets/Prefabs/Weapons" : "Assets/Prefabs/Armor";
        }

        /// <summary>Every item ID with its kind: CandyBar1..Beer3, the 6 weapon IDs, the 3 armor IDs.</summary>
        static List<KeyValuePair<string, ItemKind>> Expected()
        {
            List<KeyValuePair<string, ItemKind>> ids = new List<KeyValuePair<string, ItemKind>>();
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Products)
                for (int v = 1; v <= 3; v++) ids.Add(new KeyValuePair<string, ItemKind>(p.baseId + v, ItemKind.Product));
            foreach (ItemCatalog.WeaponEntry w in ItemCatalog.Weapons) ids.Add(new KeyValuePair<string, ItemKind>(w.id, ItemKind.Weapon));
            foreach (ItemCatalog.ArmorEntry a in ItemCatalog.Armor) ids.Add(new KeyValuePair<string, ItemKind>(a.id, ItemKind.Armor));
            return ids;
        }

        static GameObject Prefab(string id, ItemKind k) { return AssetDatabase.LoadAssetAtPath<GameObject>(FolderFor(k) + "/" + id + ".prefab"); }

        static ItemDefinition Def(string id, ItemKind k)
        {
            GameObject p = Prefab(id, k);
            ItemPickup ip = p != null ? p.GetComponent<ItemPickup>() : null;
            return ip != null ? ip.definition : null;
        }

        static IEnumerator Seconds(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        // ---------------------------------------------------------------- prefabs, definitions, library

        [Test]
        public void ThirtyThreePrefabs_NamedAndFiledByKind()
        {
            List<KeyValuePair<string, ItemKind>> ids = Expected();
            Assert.AreEqual(33, ids.Count);
            foreach (KeyValuePair<string, ItemKind> e in ids)
            {
                GameObject p = Prefab(e.Key, e.Value);
                Assert.IsNotNull(p, "Missing " + FolderFor(e.Value) + "/" + e.Key + ".prefab");
                Assert.AreEqual(e.Key, p.name);
                ItemPickup ip = p.GetComponent<ItemPickup>();
                Assert.IsNotNull(ip, e.Key + " has no ItemPickup");
                Assert.IsNotNull(ip.definition, e.Key + " ItemPickup has no ItemDefinition");
                Assert.AreEqual(e.Key, ip.definition.id);
                Assert.AreEqual(e.Value, ip.definition.kind);
                ItemVisual v = p.GetComponent<ItemVisual>();
                Assert.IsNotNull(v, e.Key + " has no ItemVisual");
                Assert.AreSame(v, ip.visual);
                Assert.AreSame(ip.definition, v.definition);
                Animator a = p.GetComponent<Animator>();
                Assert.IsNotNull(a, e.Key + " has no Animator");
                Assert.IsNotNull(a.runtimeAnimatorController, e.Key + " Animator has no controller");
                Assert.AreSame(a, v.animator);
                Assert.IsNotNull(p.transform.Find("Visual").GetComponent<CharacterBillboard>(), e.Key + " sprite card is not billboarded");
                Assert.IsNotNull(v.shadow, e.Key + " shadow");
                Assert.IsNotNull(v.glow, e.Key + " loot glow");
            }
            Assert.AreEqual(24, AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Items" }).Length, "Prefabs/Items holds exactly the 24 product variants");
            Assert.AreEqual(6, AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Weapons" }).Length, "Prefabs/Weapons holds exactly the 6 weapons");
            Assert.AreEqual(3, AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Armor" }).Length, "Prefabs/Armor holds exactly the 3 armors");
        }

        [Test]
        public void EveryDefinition_Validates_AndIsInTheLibrary()
        {
            ItemLibrary.Reload();
            ItemLibrary lib = ItemLibrary.Load();
            Assert.IsNotNull(lib, "Resources/ItemLibrary.asset missing");
            Assert.AreEqual(33, lib.items.Length);
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                ItemDefinition d = Def(e.Key, e.Value);
                Assert.IsNotNull(d, e.Key);
                List<string> errors = d.Validate();
                Assert.IsEmpty(errors, e.Key + ": " + string.Join("; ", errors.ToArray()));
                Assert.AreSame(d, ItemLibrary.Get(e.Key), e.Key + ": the prefab and the library hold different definitions");
            }
        }

        [Test]
        public void Validate_CatchesStatDrift()
        {
            ItemDefinition d = Object.Instantiate(Def("CandyBar2", ItemKind.Product));
            try
            {
                Assert.IsEmpty(d.Validate());
                d.price += 1;
                Assert.IsNotEmpty(d.Validate(), "a price that differs from GameConfig must fail validation");
            }
            finally { Object.DestroyImmediate(d); }
        }

        [Test]
        public void EveryPrefab_HasIconAndWorldSprite()
        {
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                ItemDefinition d = Def(e.Key, e.Value);
                Assert.IsNotNull(d.worldSprite, e.Key + " world sprite");
                Assert.IsNotNull(d.icon, e.Key + " icon");
                Assert.AreEqual("world_" + e.Key, d.worldSprite.name);
                Assert.AreEqual("icon_" + e.Key, d.icon.name);
                ItemVisual v = Prefab(e.Key, e.Value).GetComponent<ItemVisual>();
                Assert.IsNotNull(v.sprite, e.Key + " has no sprite renderer");
                Assert.AreSame(d.worldSprite, v.sprite.sprite, e.Key + " prefab does not show its world sprite");
            }
        }

        [Test]
        public void ProductVariants_DistinctSprites_IdenticalStats()
        {
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Products)
            {
                ItemDefinition[] v = new ItemDefinition[3];
                for (int i = 0; i < 3; i++) v[i] = Def(p.baseId + (i + 1), ItemKind.Product);
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(i + 1, v[i].variant);
                    Assert.AreEqual(p.baseId, v[i].baseId);
                    for (int j = i + 1; j < 3; j++)
                    {
                        string pair = v[i].id + " / " + v[j].id;
                        Assert.AreNotSame(v[i].worldSprite, v[j].worldSprite, pair + " share a world sprite");
                        Assert.AreNotSame(v[i].worldSprite.texture, v[j].worldSprite.texture, pair + " share a world texture");
                        Assert.AreNotSame(v[i].icon, v[j].icon, pair + " share an icon");
                        Assert.AreNotEqual(v[i].flavour, v[j].flavour, pair + " flavour");
                        Assert.AreEqual(v[i].category, v[j].category, pair + " category");
                        Assert.AreEqual(v[i].price, v[j].price, pair + " price");
                        Assert.AreEqual(v[i].heal, v[j].heal, pair + " heal");
                        Assert.AreEqual(v[i].tempHp, v[j].tempHp, pair + " temp HP");
                        Assert.AreEqual(v[i].tempHpDuration, v[j].tempHpDuration, pair + " temp HP duration");
                        Assert.AreEqual(v[i].speedBonus, v[j].speedBonus, pair + " speed bonus");
                        Assert.AreEqual(v[i].speedBonusDuration, v[j].speedBonusDuration, pair + " speed duration");
                        Assert.AreEqual(v[i].liquor, v[j].liquor, pair + " liquor");
                        Assert.AreEqual(v[i].throwable, v[j].throwable, pair + " throwable");
                        Assert.AreEqual(v[i].flammable, v[j].flammable, pair + " flammable");
                        Assert.AreEqual(v[i].color, v[j].color, pair + " colour");
                    }
                }
            }
        }

        [Test]
        public void WeaponsAndArmor_HaveGearSpritesAndMounts()
        {
            List<Sprite> armorGear = new List<Sprite>();
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                if (e.Value == ItemKind.Product)
                {
                    Assert.IsNull(Prefab(e.Key, e.Value).GetComponent<GearMount>(), e.Key + ": products carry no gear mount");
                    continue;
                }
                ItemDefinition d = Def(e.Key, e.Value);
                Assert.IsNotNull(d.gearSprite, e.Key + " gear sprite");
                Assert.AreEqual("gear_" + e.Key, d.gearSprite.name);
                GearMount g = Prefab(e.Key, e.Value).GetComponent<GearMount>();
                Assert.IsNotNull(g, e.Key + " has no GearMount");
                Assert.AreSame(d.gearSprite, g.gearSprite);
                Assert.AreEqual(e.Value == ItemKind.Weapon ? GearSlot.Weapon : GearSlot.Armor, g.slot, e.Key + " slot");
                if (e.Value == ItemKind.Weapon) Assert.AreEqual(ItemCatalog.Weapon(e.Key).gearAngle, g.holdAngle, 0.001f, e.Key + " hold angle");
                Vector2 pivot = GearMount.PivotOf(d.gearSprite);
                Assert.AreEqual(pivot.x, g.gripPivot.x, 0.001f, e.Key + " grip pivot");
                Assert.AreEqual(pivot.y, g.gripPivot.y, 0.001f, e.Key + " grip pivot");
                if (e.Value == ItemKind.Armor) armorGear.Add(d.gearSprite);
            }
            Assert.AreEqual(3, armorGear.Count);
            Assert.AreNotSame(armorGear[1], armorGear[2], "Alien Plating has its own gear sprite (no longer the riot armor's)");
            Assert.AreNotSame(armorGear[0], armorGear[1]);
        }

        [Test]
        public void ClipsAndController_Exist()
        {
            foreach (string c in new[] { "Idle", "Pickup", "Use", "Use_Throw", "Use_Swing", "Use_Fire" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir + c + ".anim"), "Missing clip " + c);
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir + "Idle.anim").isLooping, "Idle loops");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimDir + "Item.controller"));
            Assert.AreEqual(ItemVisual.UseStyle.Throw, ItemVisual.StyleOf(Def(ItemCatalog.VodkaFirebombId, ItemKind.Weapon)));
            Assert.AreEqual(ItemVisual.UseStyle.Fire, ItemVisual.StyleOf(Def("ShockRifle", ItemKind.Weapon)));
            Assert.AreEqual(ItemVisual.UseStyle.Swing, ItemVisual.StyleOf(Def("FireAxe", ItemKind.Weapon)));
            Assert.AreEqual(ItemVisual.UseStyle.Consume, ItemVisual.StyleOf(Def("Beer2", ItemKind.Product)));
        }

        // ---------------------------------------------------------------- animation

        ItemVisual Spawn(string id, ItemKind k, Vector3 at)
        {
            GameObject go = Track(Object.Instantiate(Prefab(id, k), at, Quaternion.identity));
            return go.GetComponent<ItemVisual>();
        }

        /// <summary>Waits for a state and records how far the Motion bone moved from rest (scale and position).</summary>
        static IEnumerator Watch(ItemVisual v, string state, float seconds, float[] result)
        {
            float end = Time.time + seconds;
            bool entered = false;
            float minScale = 99f, maxScale = 0f, maxX = 0f, maxY = 0f, maxRot = 0f;
            while (Time.time < end)
            {
                if (v.InState(state)) entered = true;
                Vector3 s = v.motion.localScale, p = v.motion.localPosition;
                minScale = Mathf.Min(minScale, s.x, s.y);
                maxScale = Mathf.Max(maxScale, s.x, s.y);
                maxX = Mathf.Max(maxX, Mathf.Abs(p.x));
                maxY = Mathf.Max(maxY, p.y);
                maxRot = Mathf.Max(maxRot, Mathf.Abs(Mathf.DeltaAngle(0f, v.motion.localEulerAngles.z)));
                yield return null;
            }
            result[0] = entered ? 1f : 0f; result[1] = minScale; result[2] = maxScale; result[3] = maxX; result[4] = maxY; result[5] = maxRot;
        }

        [UnityTest]
        public IEnumerator IdleBobs_UseAndPickupPlay()
        {
            ItemVisual v = Spawn("CandyBar2", ItemKind.Product, Vector3.zero);
            float[] r = new float[6];
            yield return Watch(v, ItemVisual.IdleState, 1.3f, r);
            Assert.AreEqual(1f, r[0], "Idle is the default state");
            Assert.Greater(r[4], ItemVisual.RestLift + 0.03f, "Idle bobs the sprite up");
            Assert.Greater(r[5], 1.5f, "Idle wobbles the sprite (2D, about its base)");

            v.PlayUse();
            yield return Watch(v, ItemVisual.UseState, 0.7f, r);
            Assert.AreEqual(1f, r[0], "Use never played");
            Assert.Less(r[1], 0.85f, "Use squashes");
            Assert.Greater(r[2], 1.12f, "Use stretches");
            yield return Seconds(0.2f);
            Assert.IsTrue(v.InState(ItemVisual.IdleState), "Use returns to Idle");

            v.PlayPickup();
            yield return Watch(v, ItemVisual.PickupState, 0.5f, r);
            Assert.AreEqual(1f, r[0], "Pickup never played");
            Assert.Greater(r[2], 1.2f, "Pickup pops up");
            Assert.Less(r[1], 0.3f, "Pickup shrinks out");
            yield return Seconds(0.2f);
            Assert.IsTrue(v.InState(ItemVisual.IdleState), "an uncollected item pops back to Idle (review replay)");
        }

        [UnityTest]
        public IEnumerator Firebomb_ThrowsInAnArc_MeleeSwings_RifleRecoils()
        {
            ItemVisual bomb = Spawn(ItemCatalog.VodkaFirebombId, ItemKind.Weapon, Vector3.zero);
            ItemVisual axe = Spawn("FireAxe", ItemKind.Weapon, new Vector3(3f, 0f, 0f));
            ItemVisual rifle = Spawn("ShockRifle", ItemKind.Weapon, new Vector3(-3f, 0f, 0f));
            yield return null;
            float[] r = new float[6];

            bomb.PlayUse();
            yield return Watch(bomb, ItemVisual.UseState, 0.62f, r);
            Assert.AreEqual(1f, r[0], "the firebomb never played Use");
            Assert.Greater(r[3], 0.6f, "the throw travels sideways");
            Assert.Greater(r[4], ItemVisual.RestLift + 0.35f, "the throw arcs up");
            Assert.Greater(r[5], 60f, "the bottle spins");

            axe.PlayUse();
            yield return Watch(axe, ItemVisual.UseState, 0.5f, r);
            Assert.AreEqual(1f, r[0], "the axe never played Use");
            Assert.Greater(r[5], 50f, "melee weapons swing");

            rifle.PlayUse();
            yield return Watch(rifle, ItemVisual.UseState, 0.4f, r);
            Assert.AreEqual(1f, r[0], "the rifle never played Use");
            Assert.Greater(r[3], 0.06f, "the rifle kicks back");
        }

        [UnityTest]
        public IEnumerator Collect_PlaysPickupThenRemovesTheItem()
        {
            ItemVisual v = Spawn("Beer1", ItemKind.Product, Vector3.zero);
            ItemPickup p = v.GetComponent<ItemPickup>();
            yield return null;
            Assert.IsTrue(p.InReach(new Vector3(0.5f, 0f, 0.5f)));
            Assert.IsFalse(p.InReach(new Vector3(5f, 0f, 0f)));
            p.Collect();
            Assert.IsTrue(p.Collected);
            yield return null;
            yield return null;
            Assert.IsTrue(v.InState(ItemVisual.PickupState));
            yield return Seconds(ItemVisual.PickupLength + 0.2f);
            Assert.IsTrue(p == null, "a collected item is destroyed after its Pickup clip");
        }

        // ---------------------------------------------------------------- review scene

        [UnityTest]
        public IEnumerator ReviewScene_ContainsEveryItem_DummyEquipsGear()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "ItemReview.unity missing");
            AsyncOperation op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            while (!op.isDone) yield return null;
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            try
            {
                ItemReviewDirector director = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (director == null) director = root.GetComponentInChildren<ItemReviewDirector>();
                Assert.IsNotNull(director, "No ItemReviewDirector in the review scene");
                yield return null;

                List<KeyValuePair<string, ItemKind>> ids = Expected();
                Assert.AreEqual(ids.Count, director.items.Count);
                HashSet<string> seen = new HashSet<string>();
                for (int i = 0; i < ids.Count; i++)
                {
                    Assert.IsNotNull(director.items[i], "review item " + i);
                    Assert.AreEqual(ids[i].Key, director.items[i].definition.id, "review order");
                    seen.Add(director.items[i].definition.id);
                }
                Assert.AreEqual(33, seen.Count, "every item once");

                // Rows: a product's three variants share a row, side by side; rows are stacked.
                Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right, fwd = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
                for (int p = 0; p < 8; p++)
                {
                    float depth = Vector3.Dot(director.items[p * 3].transform.position, fwd);
                    for (int v = 1; v < 3; v++)
                    {
                        Transform t = director.items[p * 3 + v].transform;
                        Assert.AreEqual(depth, Vector3.Dot(t.position, fwd), 0.05f, "variants share a row");
                        Assert.That(Vector3.Dot(t.position - director.items[p * 3 + v - 1].transform.position, right), Is.InRange(1.5f, 3.5f), "variants side by side");
                    }
                    if (p > 0) Assert.Greater(Vector3.Dot(director.items[(p - 1) * 3].transform.position, fwd), depth + 1f, "one row per product");
                }

                Assert.IsNotNull(director.dummy, "crew dummy");
                Assert.IsNotNull(director.DummyRig, "crew dummy rig");
                Assert.IsNotNull(director.customer, "customer");
                Assert.IsNotNull(director.Cart, "cart");
                Assert.AreEqual(2, director.Cart.load.Count, "the cart holds two boxes");
                Assert.IsNotNull(director.CustomerRig.Part("Item").sprite, "the customer holds the basket");
                Assert.AreSame(director.basketSprite, director.CustomerRig.Part("Item").sprite);

                foreach (string gearId in new[] { "ShockRifle", "AlienPlating" })
                {
                    int index = ids.FindIndex(e => e.Key == gearId);
                    director.Select(index);
                    Assert.IsTrue(director.EquipCurrent(), gearId + " equips");
                    yield return null;
                    GearMount g = director.items[index].GetComponent<GearMount>();
                    Assert.AreSame(g.gearSprite, director.DummyRig.Part(g.RigSlot).sprite, gearId + " shows on the dummy");
                }
                director.Select(0);
                Assert.IsFalse(director.EquipCurrent(), "products are not equipped");

                director.PlayUse();
                yield return Seconds(0.1f);
                Assert.IsTrue(director.Current.InState(ItemVisual.UseState));
            }
            finally
            {
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
#endif
