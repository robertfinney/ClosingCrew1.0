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
    /// Item Generator Pipeline batch 2 acceptance tests: the item prefabs (Prefabs/Items: 8 products x 3 variants and,
    /// since LEV-65, the single-variant crafting and merchant items; Prefabs/Weapons and Prefabs/Armor: every catalog
    /// weapon and armor) and their ItemDefinitions, sprites, gear mounts and armor pieces, the library's ammo boxes,
    /// projectiles, effects and props, the Idle / Pickup / Use clips and the ItemReview scene. Run Closing Crew > Item
    /// Pipeline > Build All first.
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

        /// <summary>Every item ID with its kind: CandyBar1..Beer3, the weapon IDs, the armor IDs, then the single-variant
        /// crafting and merchant items (LEV-65).</summary>
        static List<KeyValuePair<string, ItemKind>> Expected()
        {
            List<KeyValuePair<string, ItemKind>> ids = new List<KeyValuePair<string, ItemKind>>();
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Products)
                for (int v = 1; v <= 3; v++) ids.Add(new KeyValuePair<string, ItemKind>(p.baseId + v, ItemKind.Product));
            foreach (ItemCatalog.WeaponEntry w in ItemCatalog.Weapons) ids.Add(new KeyValuePair<string, ItemKind>(w.id, ItemKind.Weapon));
            foreach (ItemCatalog.ArmorEntry a in ItemCatalog.Armor) ids.Add(new KeyValuePair<string, ItemKind>(a.id, ItemKind.Armor));
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Items) ids.Add(new KeyValuePair<string, ItemKind>(p.baseId, ItemKind.Product));
            return ids;
        }

        /// <summary>The catalog sizes (LEV-65): 24 product variants + 12 single items, 32 weapons, 13 armors.</summary>
        const int ProductPrefabs = 24 + 12, WeaponPrefabs = 32, ArmorPrefabs = 13, AllPrefabs = ProductPrefabs + WeaponPrefabs + ArmorPrefabs;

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
        public void EveryPrefab_NamedAndFiledByKind()
        {
            List<KeyValuePair<string, ItemKind>> ids = Expected();
            Assert.AreEqual(AllPrefabs, ids.Count);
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
                // I2: the prefab's card is the same ItemCard as shelf stock and baskets (no per-frame raycasts).
                Assert.IsNotNull(p.transform.Find("Visual").GetComponent<ItemCard>(), e.Key + " sprite card is not an ItemCard");
                Assert.IsNull(p.GetComponentInChildren<CharacterBillboard>(true), e.Key + " still ray-probes with a CharacterBillboard");
                Assert.IsNotNull(v.shadow, e.Key + " shadow");
                Assert.IsNotNull(v.glow, e.Key + " loot glow");
                // I1 / D1: the definition points back at its prefab, which is what LootDrop spawns.
                Assert.AreSame(ip, ip.definition.prefab, e.Key + ": ItemDefinition.prefab is not this prefab");
            }
            Assert.AreEqual(ProductPrefabs, AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Items" }).Length, "Prefabs/Items holds exactly the 24 product variants and the 12 single items");
            Assert.AreEqual(WeaponPrefabs, AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Weapons" }).Length, "Prefabs/Weapons holds exactly the catalog weapons");
            Assert.AreEqual(ArmorPrefabs, AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Armor" }).Length, "Prefabs/Armor holds exactly the catalog armors");
        }

        [Test]
        public void EveryDefinition_Validates_AndIsInTheLibrary()
        {
            ItemLibrary.Reload();
            ItemLibrary lib = ItemLibrary.Load();
            Assert.IsNotNull(lib, "Resources/ItemLibrary.asset missing");
            Assert.AreEqual(AllPrefabs, lib.items.Length);
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                ItemDefinition d = Def(e.Key, e.Value);
                Assert.IsNotNull(d, e.Key);
                List<string> errors = d.Validate();
                Assert.IsEmpty(errors, e.Key + ": " + string.Join("; ", errors.ToArray()));
                Assert.AreSame(d, ItemLibrary.Get(e.Key), e.Key + ": the prefab and the library hold different definitions");
            }
        }

        [System.Serializable] class PartsJson { public float basketHandleHeight; }

        /// <summary>LEV-44 (LEV-33 N3): ItemCatalog.BasketHandleHeight hangs the basket from the fist, so it must match
        /// the basket art: the value generate_item_parts.py writes to parts.json, and the top of both basket sprites
        /// sits just above it (the handle's peak plus the halo margin, or the full basket's product tops).</summary>
        [Test]
        public void BasketHandleHeight_MatchesTheBasketArt()
        {
            string json = System.IO.File.ReadAllText("Assets/ClosingCrew/Art/Items/Parts/parts.json");
            StringAssert.Contains("\"basketHandleHeight\"", json, "parts.json has no basketHandleHeight: re-run generate_item_parts.py");
            float art = JsonUtility.FromJson<PartsJson>(json).basketHandleHeight;
            Assert.AreEqual(art, ItemCatalog.BasketHandleHeight, 1e-3f, "ItemCatalog.BasketHandleHeight drifted from the generator's handle peak");

            ItemLibrary.Reload();
            ItemLibrary lib = ItemLibrary.Load();
            Assert.IsNotNull(lib, "Resources/ItemLibrary.asset missing");
            foreach (Sprite s in new[] { lib.basket, lib.basketEmpty })
            {
                Assert.IsNotNull(s, "a basket sprite is not set by the builder");
                float above = s.bounds.max.y - ItemCatalog.BasketHandleHeight;
                Assert.GreaterOrEqual(above, 0f, s.name + ": the sprite is shorter than the handle height");
                Assert.LessOrEqual(above, 0.1f, s.name + ": the sprite reaches " + above + " above the handle height");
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

        /// <summary>Minimum RGB distance between two variants' mean cue colours (see <see cref="MeanCueColour"/>). The
        /// pre-I7 art measured 0.022 (Teriyaki Bowl), 0.032 (Wine) and 0.053 (Beef Jerky); the I7 art is 0.076 or more.</summary>
        const float VariantCueMinDistance = 0.06f;

        /// <summary>Mean colour of a world sprite's opaque, non-ink pixels, read from its PNG. Downscaling keeps the mean,
        /// so this is what the variant's colour block adds up to at ortho 12, where the art details are below a pixel.</summary>
        static Vector3 MeanCueColour(Sprite s)
        {
            string path = AssetDatabase.GetAssetPath(s.texture);
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes(path)), path + " is not a PNG");
                double r = 0, g = 0, b = 0;
                int n = 0;
                foreach (Color32 c in t.GetPixels32())
                {
                    if (c.a < 128 || (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f < 0.12f) continue;   // clear, ink or rim
                    r += c.r; g += c.g; b += c.b; n++;
                }
                Assert.Greater(n, 0, path + " has no coloured pixels");
                return new Vector3((float)(r / n / 255.0), (float)(g / n / 255.0), (float)(b / n / 255.0));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>I7: the three variants of every product read apart at gameplay zoom (ortho 12). Each carries a large
        /// flavour colour block, so their mean cue colours sit apart (re-render the world sprites if this fails).</summary>
        [Test]
        public void ProductVariants_TellApartAtGameZoom()
        {
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Products)
            {
                Vector3[] m = new Vector3[3];
                for (int i = 0; i < 3; i++) m[i] = MeanCueColour(Def(p.baseId + (i + 1), ItemKind.Product).worldSprite);
                for (int i = 0; i < 3; i++)
                    for (int j = i + 1; j < 3; j++)
                        Assert.GreaterOrEqual(Vector3.Distance(m[i], m[j]), VariantCueMinDistance,
                            p.baseId + (i + 1) + " / " + p.baseId + (j + 1) + " look alike at ortho 12 (I7)");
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
            Assert.AreEqual(ArmorPrefabs, armorGear.Count);
            Assert.AreNotSame(armorGear[1], armorGear[2], "Alien Plating has its own gear sprite (no longer the riot armor's)");
            Assert.AreNotSame(armorGear[0], armorGear[1]);
        }

        /// <summary>LEV-43 (D9 rest): the fist is drawn over the Weapon slot, so a firebomb gripped mid-body showed only
        /// its neck and flame. The grip sits at the bottle's base (pivot in the bottom ~10 % of the sprite, was 23 %) and
        /// the bottle tilts outward off the forearm, like the melee weapons.</summary>
        [Test]
        public void FirebombGear_GrippedAtTheBase_TiltedOutward()
        {
            float angle = ItemCatalog.Weapon(ItemCatalog.VodkaFirebombId).gearAngle;
            Assert.That(angle, Is.InRange(-45f, -30f), "the bottle tilts 30-45 degrees outward, not straight up the arm");
            ItemDefinition d = Def(ItemCatalog.VodkaFirebombId, ItemKind.Weapon);
            Assert.AreEqual(angle, d.gearAngle, 0.001f, "definition hold angle");
            Assert.Less(GearMount.PivotOf(d.gearSprite).y, 0.12f, "grip at the base of the bottle (re-render gear_VodkaFirebomb)");
        }

        /// <summary>D3 / D5 (I3): shadow and glow sized from the footprint and capped, drawn without sliced mode, the glow
        /// clearly above the shadow; the Pickup clip swells the glow by 1.2 at most.</summary>
        [Test]
        public void GlowAndShadow_CappedToTheFootprint_NoSlicedSeam()
        {
            float productGlow = 0f, widestGlow = 0f;
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                ItemVisual v = Prefab(e.Key, e.Value).GetComponent<ItemVisual>();
                foreach (SpriteRenderer r in new[] { v.shadow, v.glow })
                {
                    Assert.IsNotNull(r.sprite, e.Key + " " + r.transform.parent.name + " sprite");
                    Assert.AreEqual(SpriteDrawMode.Simple, r.drawMode, e.Key + " " + r.transform.parent.name + " is sliced (the dark seam, D5)");
                    Assert.AreEqual("Fx", r.name, e.Key + ": the clips scale the " + r.transform.parent.name + " node, the size sits on its Fx child");
                }
                float glow = v.glow.sprite.bounds.size.x * v.glow.transform.localScale.x * v.glow.transform.parent.localScale.x;
                float shadow = v.shadow.sprite.bounds.size.x * v.shadow.transform.localScale.x * v.shadow.transform.parent.localScale.x;
                Assert.LessOrEqual(glow, ItemVisual.GlowMax + 0.001f, e.Key + " glow is oversized (D3)");
                Assert.LessOrEqual(shadow, ItemVisual.ShadowMax + 0.001f, e.Key + " shadow is oversized (D3)");
                Assert.Greater(glow, shadow, e.Key + ": the glow ring shows round the shadow");
                Assert.GreaterOrEqual(v.glow.transform.parent.localPosition.y - v.shadow.transform.parent.localPosition.y, 0.01f, e.Key + ": glow and shadow nearly coplanar (D5)");
                Assert.Greater(v.glow.sortingOrder, v.shadow.sortingOrder, e.Key + ": the glow draws over the shadow");
                if (e.Value == ItemKind.Product) productGlow = Mathf.Max(productGlow, glow);
                widestGlow = Mathf.Max(widestGlow, glow);
            }
            Assert.LessOrEqual(widestGlow, productGlow * 1.8f, "a weapon's glow dwarfs a product's (was about 3x)");

            AnimationClip pickup = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir + "Pickup.anim");
            AnimationCurve swell = AnimationUtility.GetEditorCurve(pickup, EditorCurveBinding.FloatCurve("Glow", typeof(Transform), "m_LocalScale.x"));
            Assert.IsNotNull(swell, "the Pickup clip scales the glow");
            float peak = 0f;
            foreach (Keyframe k in swell.keys) peak = Mathf.Max(peak, k.value);
            Assert.LessOrEqual(peak, ItemVisual.PickupGlowSwell + 0.001f, "the Pickup clip swells the glow past 1.2 (D3)");
        }

        /// <summary>The GameConfig colour an item id takes its CSV colour from (ItemPipelineBuilder: the product, the
        /// weapon, the armor; the Vodka Firebomb takes the Vodka's).</summary>
        static Color GameConfigColour(string id, ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Weapon:
                    ItemCatalog.WeaponEntry w = ItemCatalog.Weapon(id);
                    Assert.IsNotNull(w, id);
                    return w.def != null ? w.def.color : ItemCatalog.FirebombProduct.color;
                case ItemKind.Armor:
                    ItemCatalog.ArmorEntry a = ItemCatalog.ArmorEntryFor(id);
                    Assert.IsNotNull(a, id);
                    return a.def.color;
                default:
                    string baseId; int variant; ItemKind kind;
                    Assert.IsTrue(ItemCatalog.TryParse(id, out baseId, out variant, out kind), id);
                    return ItemCatalog.Product(baseId).def.color;
            }
        }

        /// <summary>D10 (I5): dark items (Wine, Riot Armor, the Crowbar, and the LEV-65 guns, helmet and leathers) glow
        /// brighter and stronger; every glow is bright. Gear Revision D4: the dark set is derived from the GameConfig
        /// colours (luminance below <see cref="ItemVisual.DarkLuminance"/>, after the builder's 8-bit hex round trip),
        /// so new dark gear can no longer leave a stale hand-written list behind.</summary>
        [Test]
        public void DarkItems_GlowBrighterAndStronger()
        {
            HashSet<string> dark = new HashSet<string>();
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                Color c;
                Assert.IsTrue(ColorUtility.TryParseHtmlString(ItemCatalog.Hex(GameConfigColour(e.Key, e.Value)), out c), e.Key);
                if (ItemVisual.Luminance(c) < ItemVisual.DarkLuminance) dark.Add(e.Key);
            }
            foreach (string id in new[] { "Wine1", "Wine2", "Wine3", "RiotArmor", "Crowbar" })
                Assert.IsTrue(dark.Contains(id), id + " is no longer dark by its GameConfig colour");
            foreach (KeyValuePair<string, ItemKind> e in Expected())
            {
                ItemDefinition d = Def(e.Key, e.Value);
                ItemVisual v = Prefab(e.Key, e.Value).GetComponent<ItemVisual>();
                Assert.AreEqual(dark.Contains(e.Key), ItemVisual.IsDark(d), e.Key + " dark");
                Assert.GreaterOrEqual(ItemVisual.Luminance(ItemVisual.GlowColor(d)), ItemVisual.MinGlowLuminance - 0.005f, e.Key + " glow is too dark for the night lot");
                if (dark.Contains(e.Key)) Assert.Greater(v.GlowAlphaFor(d), v.glowAlpha, e.Key + " glow is not boosted");
                else Assert.AreEqual(v.glowAlpha, v.GlowAlphaFor(d), 1e-4f, e.Key + " glow is boosted");
            }
        }

        /// <summary>D2 (I6): no review row is wider than three items; the six weapons wrap to two rows of three.</summary>
        [Test]
        public void ReviewLayout_EveryRowAtMostThree_WeaponsWrap()
        {
            List<ItemDefinition> defs = Expected().ConvertAll(e => Def(e.Key, e.Value));
            List<ItemReviewDirector.Row> rows = ItemReviewDirector.Layout(defs);
            Assert.AreEqual(ItemReviewDirector.Rows, rows.Count, "8 products + the wrapped weapon, armor and item rows");
            int next = 0;
            foreach (ItemReviewDirector.Row r in rows)
            {
                Assert.That(r.items.Count, Is.InRange(1, ItemReviewDirector.MaxPerRow), r.name);
                foreach (int i in r.items) Assert.AreEqual(next++, i, "rows keep the review order");
                for (int i = 1; i < r.items.Count; i++)
                    Assert.AreEqual(ItemReviewDirector.RowKey(defs[r.items[0]]), ItemReviewDirector.RowKey(defs[r.items[i]]), r.name + " mixes groups");
            }
            Assert.AreEqual(defs.Count, next);
            Assert.AreEqual("Weapons", rows[8].name);
            Assert.AreEqual("Weapons2", rows[9].name);
            Assert.AreEqual("WEAPONS (2)", rows[9].label);
            Assert.AreEqual(3, rows[8].items.Count);
            Assert.AreEqual(3, rows[9].items.Count);
            int armorRow = 8 + (WeaponPrefabs + ItemReviewDirector.MaxPerRow - 1) / ItemReviewDirector.MaxPerRow;
            Assert.AreEqual("Armor", rows[armorRow].name);
            Assert.AreEqual("Items", rows[rows.Count - 1 - (ItemCatalog.Items.Length - 1) / ItemReviewDirector.MaxPerRow].name);

            // The last column's label plate (2.15 wide, 0.45 left of its item) clears the crew dummy and the cart.
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            float plateRight = Vector3.Dot(ItemReviewDirector.GridPosition(0, ItemReviewDirector.MaxPerRow - 1), right) - 0.45f + 2.15f * 0.5f;
            Assert.Less(plateRight, Vector3.Dot(ItemReviewDirector.CartPosition, right) - 1f, "the lineup runs into the cart");
            Assert.Less(plateRight, Vector3.Dot(ItemReviewDirector.DummyPosition, right) - 1f, "the lineup runs into the crew dummy");
        }

        // ---------------------------------------------------------------- LEV-65: the new weapons, armor and items

        /// <summary>LEV-65: every GameConfig weapon, armor and item has a catalog entry under its own id (the art matches
        /// the ids exactly), so each has a prefab, definition, icon and world sprite.</summary>
        [Test]
        public void Catalog_CoversEveryGameConfigWeaponArmorAndItem()
        {
            foreach (WeaponDef w in GameConfig.AllWeapons)
            {
                ItemCatalog.WeaponEntry e = ItemCatalog.Weapon(w);
                Assert.IsNotNull(e, w.id + " has no ItemCatalog weapon entry");
                Assert.AreEqual(w.id, e.id, "weapon art id");
                Assert.IsNotNull(Def(e.id, ItemKind.Weapon), "Prefabs/Weapons/" + e.id + ".prefab");
            }
            foreach (ArmorDef a in GameConfig.AllArmors)
            {
                ItemCatalog.ArmorEntry e = ItemCatalog.ArmorEntryFor(a);
                Assert.IsNotNull(e, a.id + " has no ItemCatalog armor entry");
                Assert.AreEqual(a.id, e.id, "armor art id");
                Assert.IsNotNull(Def(e.id, ItemKind.Armor), "Prefabs/Armor/" + e.id + ".prefab");
            }
            foreach (ProductDef p in GameConfig.AllItems)
            {
                ItemCatalog.ProductEntry e = ItemCatalog.Product(p);
                Assert.IsNotNull(e, p.id + " has no ItemCatalog product entry");
                if (!string.IsNullOrEmpty(p.id)) Assert.AreEqual(p.id, e.baseId, "item art id");   // shelf products have no id
                for (int v = 1; v <= ItemCatalog.VariantsOf(e); v++)
                    Assert.IsNotNull(Def(ItemCatalog.ProductId(p, v), ItemKind.Product), p.id + " variant " + v + " prefab");
            }
        }

        /// <summary>LEV-65: the crafting and merchant items have one look: ID = ProductDef.id, every variant number resolves
        /// to it (ItemSprites.Def / Icon), and the definition copies the GameConfig stats.</summary>
        [Test]
        public void SingleVariantItems_ResolveForEveryVariantNumber()
        {
            Assert.AreEqual(GameConfig.CraftItems.Length + GameConfig.MerchantItems.Length, ItemCatalog.Items.Length);
            foreach (ItemCatalog.ProductEntry e in ItemCatalog.Items)
            {
                Assert.IsTrue(e.single, e.baseId);
                Assert.AreEqual(1, ItemCatalog.VariantsOf(e), e.baseId);
                ItemDefinition d = Def(e.baseId, ItemKind.Product);
                Assert.IsNotNull(d, e.baseId);
                Assert.AreEqual(e.def.name, d.displayName, e.baseId + " has no flavour in its name");
                Assert.AreEqual(e.def.price, d.price, e.baseId + " price");
                for (int v = 0; v <= 3; v++)
                {
                    Assert.AreSame(d, ItemSprites.Def(e.def, v), e.baseId + " variant " + v);
                    Assert.AreSame(d.icon, ItemSprites.Icon(e.def, v), e.baseId + " icon for variant " + v);
                }
            }
            foreach (ItemCatalog.ProductEntry e in ItemCatalog.Products) Assert.AreEqual(3, ItemCatalog.VariantsOf(e), e.baseId + " keeps 3 variants");
        }

        /// <summary>LEV-65: every armor carries GameConfig's covers and has art for each body part it covers (helmet in
        /// three views, sleeves, upper arms, forearms, hips, thighs, shins: ArmorDress.RequiredPieces), and none for parts
        /// it leaves bare (except the shoulder pads of a torso armor, Gear Revision D6).</summary>
        [Test]
        public void Armor_HasArtForEveryBodyPartItCovers()
        {
            foreach (ItemCatalog.ArmorEntry e in ItemCatalog.Armor)
            {
                ItemDefinition d = Def(e.id, ItemKind.Armor);
                Assert.AreEqual(e.def.covers, d.covers, e.id + " covers");
                foreach (string piece in ArmorDress.RequiredPieces(d.covers))
                    Assert.IsTrue(ArmorDress.HasPiece(d, piece), e.id + " covers " + d.covers + " but has no " + ItemCatalog.PieceSprite(e.id, piece) + " (re-render, then Build All)");
                foreach (ItemDefinition.GearPiece p in d.pieces)
                {
                    Assert.IsNotNull(p.sprite, e.id + " piece " + p.name);
                    Assert.AreEqual(ItemCatalog.PieceSprite(e.id, p.name), p.sprite.name, e.id + " piece sprite name");
                    bool head = p.name.StartsWith("head"), leg = p.name.StartsWith("hips") || p.name.StartsWith("thigh") || p.name.StartsWith("shin") || p.name.StartsWith("boot");
                    if (head) Assert.AreNotEqual((ArmorCover)0, d.covers & ArmorCover.Head, e.id + " draws a helmet but does not cover the head");
                    else if (leg) Assert.AreNotEqual((ArmorCover)0, d.covers & ArmorCover.Legs, e.id + " draws " + p.name + " but does not cover the legs");
                    else if (p.name == ArmorDress.SleevePiece && ArmorDress.PadsShoulders(d)) continue; // shoulder pads of a torso armor (D6)
                    else if (p.name != ArmorDress.BackPiece) Assert.AreNotEqual((ArmorCover)0, d.covers & ArmorCover.Arms, e.id + " draws " + p.name + " but does not cover the arms");
                }
                // Gear Revision D6: an armor flagged with shoulder pads draws them as its sleeve piece.
                if (e.shoulderPads) Assert.IsNotNull(d.Piece(ArmorDress.SleevePiece), e.id + " has shoulder pads but no " + ItemCatalog.PieceSprite(e.id, ArmorDress.SleevePiece));
            }
            // The ticket's coverage list.
            Assert.AreEqual(ArmorCover.Head, GameConfig.MotorcycleHelmet.covers);
            Assert.AreEqual(ArmorCover.Torso | ArmorCover.Head, GameConfig.FootballGear.covers);
            Assert.AreEqual(ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs | ArmorCover.Head, GameConfig.HazmatSuit.covers);
        }

        /// <summary>LEV-65: the library holds an ammo box per AmmoKind (world and icon), a sprite per ProjectileStyle (the
        /// Shock Rifle's bolt stays a Vfx), the rocket's smoke, the flame and blast flipbooks and the three props.</summary>
        [Test]
        public void Library_HasAmmoBoxesProjectilesEffectsAndProps()
        {
            ItemLibrary.Reload();
            foreach (AmmoKind k in System.Enum.GetValues(typeof(AmmoKind)))
            {
                if (k == AmmoKind.None) { Assert.IsNull(ItemSprites.Ammo(k)); continue; }
                Sprite w = ItemSprites.Ammo(k), i = ItemSprites.Ammo(k, true);
                Assert.IsNotNull(w, k + " ammo box");
                Assert.IsNotNull(i, k + " ammo icon");
                Assert.AreEqual("world_" + ItemCatalog.AmmoId(k), w.name);
                Assert.AreEqual("icon_" + ItemCatalog.AmmoId(k), i.name);
            }
            foreach (ProjectileStyle s in System.Enum.GetValues(typeof(ProjectileStyle)))
            {
                Sprite p = ItemSprites.ProjectileSprite(s);
                if (s == ProjectileStyle.Shock) { Assert.IsNull(p, "the Shock Rifle's bolt is drawn by Vfx"); continue; }
                Assert.IsNotNull(p, s + " projectile");
                Assert.AreEqual(ItemCatalog.ProjectileSprite(s), p.name);
                Assert.Greater(p.bounds.size.x, p.bounds.size.y * 0.9f, s + " points along +x");
            }
            Assert.IsNotNull(ItemSprites.Smoke, "rocket smoke");
            Assert.GreaterOrEqual(ItemSprites.FlameFrames.Length, 4, "flame flipbook");
            Assert.GreaterOrEqual(ItemSprites.BlastFrames.Length, 4, "explosion flipbook");
            Assert.IsNotNull(ItemSprites.UBoatCart(false), "u-boat cart");
            Assert.IsNotNull(ItemSprites.UBoatCart(true), "u-boat cart end-on");
            Assert.IsNotNull(ItemSprites.Caravan, "merchant caravan");
            Assert.Greater(ItemSprites.UBoatCart(false).bounds.size.x, ItemSprites.UBoatCart(true).bounds.size.x, "the long side is wider than the end");
            Assert.That(ItemSprites.Caravan.bounds.size.x, Is.InRange(2.6f, 4.4f), "the caravan is about the wagon's 3.2 world units wide");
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
                Assert.AreEqual(AllPrefabs, seen.Count, "every item once");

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

                // I6 (D2): the final arrangement. Every item stands on its slot of the wrapped layout (weapons in two rows
                // of three), so the whole lineup fits the overview with nothing clipped.
                List<ItemReviewDirector.Row> rows = ItemReviewDirector.Layout(director.items.ConvertAll(v => v.definition));
                Assert.AreEqual(ItemReviewDirector.Rows, rows.Count);
                for (int r = 0; r < rows.Count; r++)
                    for (int c = 0; c < rows[r].items.Count; c++)
                    {
                        Vector3 want = ItemReviewDirector.GridPosition(r, c), got = director.items[rows[r].items[c]].transform.position;
                        Assert.Less(Vector3.Distance(want, got), 0.01f, rows[r].name + " column " + c + ": rebuild the scene (Item Pipeline > Build All)");
                    }

                Assert.IsNotNull(director.dummy, "crew dummy");
                Assert.IsNotNull(director.DummyRig, "crew dummy rig");
                Assert.IsNotNull(director.customer, "customer");
                Assert.IsNotNull(director.Cart, "cart");
                Assert.AreEqual(2, director.Cart.load.Count, "the cart holds two boxes");
                Assert.IsNotNull(director.CustomerRig.Part("Item").sprite, "the customer holds the basket");
                Assert.AreSame(director.basketSprite, director.CustomerRig.Part("Item").sprite);

                foreach (string gearId in new[] { "ShockRifle", "AlienPlating", "Katana", "BulletproofVest" })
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
