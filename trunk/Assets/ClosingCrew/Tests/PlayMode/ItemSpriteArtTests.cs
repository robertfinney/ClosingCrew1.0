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
    }
}
#endif
