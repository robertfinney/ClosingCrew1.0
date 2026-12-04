#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// LEV-42: pixel checks on the PNGs generate_item_parts.py renders into Art/Items/Parts. They read the files
    /// directly (no import settings needed), so they go red until the sprites are re-rendered on Windows.
    /// </summary>
    public class ItemSpriteArtTests
    {
        const string PartsDir = "Assets/ClosingCrew/Art/Items/Parts/";

        static Color32[] Pixels(string name)
        {
            string path = PartsDir + name + ".png";
            Assert.IsTrue(System.IO.File.Exists(path), path + " missing: run generate_item_parts.py");
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes(path)), path + " is not a PNG");
                return t.GetPixels32();
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Pixels of the baked contact shadow: pure black (#000) at about its 0.45 opacity. The ink and the
        /// rim are #15110c, so their soft edges never match.</summary>
        static int ContactShadowPixels(string name)
        {
            int n = 0;
            foreach (Color32 c in Pixels(name))
                if (c.a >= 90 && c.a <= 140 && c.r <= 6 && c.g <= 6 && c.b <= 6) n++;
            return n;
        }

        static float Luminance(Color32 c)
        {
            Color l = ((Color)c).linear;
            return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b;
        }

        /// <summary>D5: the thin dark line across weapon glows was a contact shadow baked into the world sprite. It
        /// doubled the prefab's Shadow node and rotated with Swing / Fire / Throw. Weapons drop it, and products keep
        /// it because they also stand as bare cards on shelves. Most of a product's shadow hides under its own rim, so the
        /// product check is a total over all 24; it also proves the detector works.</summary>
        [Test]
        public void WeaponWorldSprites_HaveNoBakedContactShadow_ProductsKeepIt()
        {
            foreach (ItemCatalog.WeaponEntry w in ItemCatalog.Weapons)
            {
                int n = ContactShadowPixels("world_" + w.id);
                Assert.Less(n, 20, "world_" + w.id + " still bakes a contact shadow (" + n + " px): re-render it");
            }
            int products = 0;
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Products)
                for (int v = 1; v <= 3; v++) products += ContactShadowPixels("world_" + p.baseId + v);
            Assert.Greater(products, 200, "the product world sprites lost their contact shadow (" + products + " px)");
        }

        /// <summary>D10 (lot half): at ortho 12 the Crowbar's dark-steel shaft vanished under its ink, leaving only the
        /// red tip. Measured as the share of opaque pixels that are clearly lighter than the ink (resvg render of the
        /// generator's SVG): 11% for the old 7-unit #2c2e34 shaft (only its highlight line counted), 31% for the 11-unit
        /// lighter steel shaft. The Baseball Bat, which reads, is at 18%.</summary>
        [Test]
        public void Crowbar_ShaftReadsLighterThanItsInk()
        {
            int opaque = 0, light = 0;
            foreach (Color32 c in Pixels("world_Crowbar"))
            {
                if (c.a < 230) continue;
                opaque++;
                if (Luminance(c) >= 0.12f) light++;
            }
            Assert.Greater(opaque, 0, "world_Crowbar is empty");
            float share = (float)light / opaque;
            Assert.GreaterOrEqual(share, 0.25f, "only " + share.ToString("P0") + " of the Crowbar is lighter than its ink: re-render it");
        }

        // ---------------------------------------------------------------- LEV-65

        static Texture2D Load(string name)
        {
            string path = PartsDir + name + ".png";
            Assert.IsTrue(System.IO.File.Exists(path), path + " missing: run generate_item_parts.py");
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes(path)), path + " is not a PNG");
            return t;
        }

        static Vector2Int Size(string name)
        {
            Texture2D t = Load(name);
            try { return new Vector2Int(t.width, t.height); }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Share of a sprite's opaque pixels that are clearly lighter than the ink (see the Crowbar test).</summary>
        static float LightShare(string name)
        {
            int opaque = 0, light = 0;
            foreach (Color32 c in Pixels(name))
            {
                if (c.a < 230) continue;
                opaque++;
                if (Luminance(c) >= 0.12f) light++;
            }
            Assert.Greater(opaque, 0, name + " is empty");
            return (float)light / opaque;
        }

        /// <summary>Share of a sprite's opaque pixels in a colour block rather than the ink: more than 40 (of 255) away
        /// from the ink #15110c in some channel. Unlike <see cref="LightShare"/> it counts dark reds and gunmetal as colour,
        /// which read fine against the lot.</summary>
        static float ColourShare(string name)
        {
            int opaque = 0, colour = 0;
            foreach (Color32 c in Pixels(name))
            {
                if (c.a < 230) continue;
                opaque++;
                if (Mathf.Max(Mathf.Abs(c.r - 0x15), Mathf.Abs(c.g - 0x11), Mathf.Abs(c.b - 0x0c)) > 40) colour++;
            }
            Assert.Greater(opaque, 0, name + " is empty");
            return (float)colour / opaque;
        }

        /// <summary>Every sprite the LEV-65 art added, by file name: world sprite and icon of each new weapon, armor and
        /// single item, gear of each weapon and armor, the ammo boxes, projectiles, effects and props.</summary>
        static System.Collections.Generic.List<string> Lev65Sprites()
        {
            var names = new System.Collections.Generic.List<string>();
            string[] firstPass = { "BoxCutter", "BaseballBat", "Crowbar", "FireAxe", "ShockRifle" };
            foreach (WeaponDef w in GameConfig.AllWeapons)
            {
                if (System.Array.IndexOf(firstPass, w.id) >= 0) continue;
                names.Add("world_" + w.id); names.Add("icon_" + w.id); names.Add("gear_" + w.id);
            }
            foreach (ArmorDef a in GameConfig.AllArmors)
            {
                if (a == GameConfig.SafetyVest || a == GameConfig.RiotArmor || a == GameConfig.AlienPlating) continue;
                names.Add("world_" + a.id); names.Add("icon_" + a.id); names.Add("gear_" + a.id);
            }
            foreach (ItemCatalog.ProductEntry e in ItemCatalog.Items) { names.Add("world_" + e.baseId); names.Add("icon_" + e.baseId); }
            foreach (AmmoKind k in System.Enum.GetValues(typeof(AmmoKind)))
                if (k != AmmoKind.None) { names.Add("world_" + ItemCatalog.AmmoId(k)); names.Add("icon_" + ItemCatalog.AmmoId(k)); }
            foreach (ProjectileStyle s in System.Enum.GetValues(typeof(ProjectileStyle)))
                if (ItemCatalog.ProjectileSprite(s) != null) names.Add(ItemCatalog.ProjectileSprite(s));
            names.Add(ItemCatalog.UBoatCartSprite); names.Add(ItemCatalog.UBoatCartEndSprite); names.Add(ItemCatalog.CaravanSprite);
            return names;
        }

        /// <summary>LEV-65: every new sprite is rendered and its colour blocks read through the ink: at least 15% of a
        /// world, gear, projectile or prop sprite's opaque pixels are colour, 7% of an icon's (icons carry the heavier
        /// ink). The first-pass art measures 21% (world_BoxCutter) and 9% (icon_RazorBat) at the lowest (resvg renders).</summary>
        [Test]
        public void Lev65Sprites_RenderedAndReadThroughTheirInk()
        {
            foreach (string name in Lev65Sprites())
            {
                float share = ColourShare(name), min = name.StartsWith("icon_") ? 0.07f : 0.15f;
                Assert.GreaterOrEqual(share, min, name + ": only " + share.ToString("P0") + " of it is colour, the rest ink");
            }
        }

        /// <summary>LEV-65: ammo boxes and single items are product-sized cards with the products' contact shadow; the
        /// new weapons drop it (covered by the weapon test above, which loops the whole catalog).</summary>
        [Test]
        public void AmmoBoxesAndItems_KeepTheProductContactShadow()
        {
            int n = 0;
            foreach (ItemCatalog.ProductEntry e in ItemCatalog.Items) n += ContactShadowPixels("world_" + e.baseId);
            foreach (AmmoKind k in System.Enum.GetValues(typeof(AmmoKind)))
                if (k != AmmoKind.None) n += ContactShadowPixels("world_" + ItemCatalog.AmmoId(k));
            Assert.Greater(n, 150, "the item and ammo world sprites have no contact shadow (" + n + " px)");
        }

        /// <summary>LEV-65: a crafted upgrade reads as its base weapon upgraded: same grip-to-tip length (gear sprite
        /// height within 15%), but not the same picture.</summary>
        [Test]
        public void CraftedUpgrades_KeepTheirBaseWeaponsShape()
        {
            string[,] pairs = { { "SharpenedFireAxe", "FireAxe" }, { "SharpenedCrowbar", "Crowbar" }, { "RazorBat", "BaseballBat" }, { "BarbedWireBat", "BaseballBat" } };
            for (int i = 0; i < pairs.GetLength(0); i++)
            {
                Vector2Int up = Size("gear_" + pairs[i, 0]), b = Size("gear_" + pairs[i, 1]);
                Assert.AreEqual(b.y, up.y, b.y * 0.15f, pairs[i, 0] + " is not the " + pairs[i, 1] + "'s length");
                Assert.AreNotEqual(LightShare("world_" + pairs[i, 1]), LightShare("world_" + pairs[i, 0]), pairs[i, 0] + " looks exactly like the " + pairs[i, 1]);
            }
        }

        /// <summary>Gear Revision D5: the Motorcycle Helmet's navy shell sits within 40 of the ink, so the helmet read as a
        /// black head (10 % colour). Its stripe, crown panel, chin guard and visor rim keep every view above the 15 % floor:
        /// the world sprite, the gear sprite and the head pieces the rig shows from the front, side and back.</summary>
        [Test]
        public void MotorcycleHelmet_ReadsThroughItsInk_InEveryView()
        {
            foreach (string name in new[] { "world_MotorcycleHelmet", "gear_MotorcycleHelmet", "gear_MotorcycleHelmet_head", "gear_MotorcycleHelmet_head_side", "gear_MotorcycleHelmet_head_back" })
            {
                float share = ColourShare(name);
                Assert.GreaterOrEqual(share, 0.15f, name + ": only " + share.ToString("P0") + " of it is colour, the rest ink");
            }
        }

        /// <summary>Share of a sprite's opaque pixels in a strong red (paint or grip, not rust or the warm rim line).</summary>
        static float RedShare(string name)
        {
            int opaque = 0, red = 0;
            foreach (Color32 c in Pixels(name))
            {
                if (c.a < 230) continue;
                opaque++;
                if (c.r >= 120 && c.g <= 70 && c.b <= 70) red++;
            }
            Assert.Greater(opaque, 0, name + " is empty");
            return (float)red / opaque;
        }

        /// <summary>Gear Revision D7a: the Sharpened Crowbar is the Crowbar with a ground hook. Its shaft had turned solid
        /// red, so it no longer read as a Crowbar: it keeps the grey shaft (no more red than the Crowbar's grip).</summary>
        [Test]
        public void SharpenedCrowbar_KeepsTheCrowbarsGreyShaft()
        {
            foreach (string view in new[] { "world_", "gear_", "icon_" })
            {
                float up = RedShare(view + "SharpenedCrowbar"), b = RedShare(view + "Crowbar");
                Assert.LessOrEqual(up, b * 1.3f + 0.01f, view + "SharpenedCrowbar is " + up.ToString("P0") + " red, the Crowbar " + b.ToString("P0"));
            }
        }

        /// <summary>Gear Revision D7b / D17: misreads fixed by shape. The Tote Bag (read as a padlock) is a slouched bag
        /// wider than it is tall; the Whetstone (read as a black book) and Cloth Strips (read as paper) are lying shapes,
        /// clearly wider than tall.</summary>
        [Test]
        public void ToteBagWhetstoneAndClothStrips_AreWiderThanTall()
        {
            foreach (string name in new[] { "world_ToteBag", "world_Whetstone", "world_ClothStrips" })
            {
                Vector2Int s = Size(name);
                Assert.Greater(s.x, s.y, name + " is " + s.x + " x " + s.y);
            }
        }

        /// <summary>LEV-65: the flipbooks play on one card, so every frame of a flipbook has the same canvas (pivot at its
        /// centre) and the frames differ.</summary>
        [Test]
        public void Flipbooks_ShareOneCanvas()
        {
            foreach (string prefix in new[] { ItemCatalog.FlameFramePrefix, ItemCatalog.BlastFramePrefix })
            {
                Vector2Int first = Size(prefix + "0");
                int frames = 0;
                float last = -1f;
                bool changes = false;
                for (; System.IO.File.Exists(PartsDir + prefix + frames + ".png"); frames++)
                {
                    Assert.AreEqual(first, Size(prefix + frames), prefix + frames + " canvas");
                    int opaque = 0;
                    foreach (Color32 c in Pixels(prefix + frames)) if (c.a > 128) opaque++;
                    if (last >= 0f && opaque != last) changes = true;
                    last = opaque;
                }
                Assert.GreaterOrEqual(frames, 4, prefix + " flipbook");
                Assert.IsTrue(changes, prefix + " frames are all the same");
            }
        }
    }
}
#endif
