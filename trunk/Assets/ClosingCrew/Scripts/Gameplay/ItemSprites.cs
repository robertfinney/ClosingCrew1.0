using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The game's view of the Item Generator Pipeline's sprites (Batch 3, game integration): world sprites for loot and
    /// shelves, UI icons for the HUD and the service desk, the crew-rig gear sprites and the customer's basket, plus the
    /// product variant roll. Every lookup returns null when the ItemLibrary, the item or its sprite is missing, so each
    /// caller keeps today's primitive drawing as its fallback. Lookups are cached per library and never allocate, so
    /// OnGUI can call them every frame.
    /// </summary>
    public static class ItemSprites
    {
        /// <summary>A unit that never had a variant rolled (e.g. set directly by a test): shown as variant 1.</summary>
        public const byte NoVariant = 0;

        /// <summary>A product unit's cosmetic variant, 1..3. Stats never depend on it.</summary>
        public static byte RollVariant() { return (byte)Random.Range(1, ItemCatalog.VariantsPerProduct + 1); }

        /// <summary>The variant a unit shows: 0 (not rolled) and anything out of range fall back to 1..3.</summary>
        public static int Shown(int variant) { return Mathf.Clamp(variant, 1, ItemCatalog.VariantsPerProduct); }

        // ---------------------------------------------------------------- definitions (cached)

        static ItemLibrary cachedFor;
        static readonly Dictionary<ProductDef, ItemDefinition[]> products = new Dictionary<ProductDef, ItemDefinition[]>();
        static readonly Dictionary<WeaponDef, ItemDefinition> weapons = new Dictionary<WeaponDef, ItemDefinition>();
        static readonly Dictionary<ArmorDef, ItemDefinition> armors = new Dictionary<ArmorDef, ItemDefinition>();
        static ItemDefinition firebomb;
        static bool firebombLooked;

        /// <summary>The library, dropping the caches when it was (re)built or went away.</summary>
        static ItemLibrary Library()
        {
            ItemLibrary lib = ItemLibrary.Load();
            if (lib != cachedFor)
            {
                cachedFor = lib;
                products.Clear();
                weapons.Clear();
                armors.Clear();
                firebomb = null;
                firebombLooked = false;
            }
            return lib;
        }

        public static ItemDefinition Def(ProductDef p, int variant)
        {
            if (p == null || Library() == null) return null;
            ItemDefinition[] v;
            if (!products.TryGetValue(p, out v))
            {
                v = new ItemDefinition[ItemCatalog.VariantsPerProduct];
                for (int i = 0; i < v.Length; i++) v[i] = ItemLibrary.For(p, i + 1);
                products[p] = v;
            }
            return v[Shown(variant) - 1];
        }

        public static ItemDefinition Def(WeaponDef w)
        {
            if (w == null || Library() == null) return null;
            ItemDefinition d;
            if (!weapons.TryGetValue(w, out d)) weapons[w] = d = ItemLibrary.For(w);
            return d;
        }

        public static ItemDefinition Def(ArmorDef a)
        {
            if (a == null || Library() == null) return null;
            ItemDefinition d;
            if (!armors.TryGetValue(a, out d)) armors[a] = d = ItemLibrary.For(a);
            return d;
        }

        /// <summary>The Vodka Firebomb (the lit-rag bottle a charging Vodka throw shows).</summary>
        public static ItemDefinition Firebomb
        {
            get
            {
                if (Library() == null) return null;
                if (!firebombLooked) { firebomb = ItemLibrary.Get(ItemCatalog.VodkaFirebombId); firebombLooked = true; }
                return firebomb;
            }
        }

        // ---------------------------------------------------------------- sprites

        public static Sprite World(ProductDef p, int variant) { ItemDefinition d = Def(p, variant); return d != null ? d.worldSprite : null; }
        public static Sprite World(WeaponDef w) { ItemDefinition d = Def(w); return d != null ? d.worldSprite : null; }
        public static Sprite World(ArmorDef a) { ItemDefinition d = Def(a); return d != null ? d.worldSprite : null; }

        public static Sprite Icon(ProductDef p, int variant) { ItemDefinition d = Def(p, variant); return d != null ? d.icon : null; }
        public static Sprite Icon(WeaponDef w) { ItemDefinition d = Def(w); return d != null ? d.icon : null; }
        public static Sprite Icon(ArmorDef a) { ItemDefinition d = Def(a); return d != null ? d.icon : null; }
        public static Sprite FirebombIcon { get { ItemDefinition d = Firebomb; return d != null ? d.icon : null; } }

        /// <summary>A weapon's crew-rig sprite and hold angle on the Weapon bone. False when it has none.</summary>
        public static bool Gear(WeaponDef w, out Sprite sprite, out float angle)
        {
            return GearOf(Def(w), out sprite, out angle);
        }

        /// <summary>The firebomb bottle on the Weapon bone, shown while a Vodka throw charges.</summary>
        public static bool FirebombGear(out Sprite sprite, out float angle) { return GearOf(Firebomb, out sprite, out angle); }

        public static Sprite Gear(ArmorDef a)
        {
            Sprite s;
            float angle;
            GearOf(Def(a), out s, out angle);
            return s;
        }

        /// <summary>The gear as the item's prefab mounts it (its <see cref="GearMount"/>, so prefab edits reach the crew
        /// rig); the definition's sprite and angle when there is no prefab.</summary>
        static bool GearOf(ItemDefinition d, out Sprite sprite, out float angle)
        {
            GearMount m = d != null ? d.Mount : null;
            if (m != null && m.gearSprite != null)
            {
                sprite = m.gearSprite;
                angle = m.slot == GearSlot.Weapon ? m.holdAngle : 0f;
                return true;
            }
            sprite = d != null ? d.gearSprite : null;
            angle = d != null ? d.gearAngle : 0f;
            return sprite != null;
        }

        /// <summary>The customer's hand basket; the empty one when nothing is in it yet. Null without the library.</summary>
        public static Sprite Basket(bool empty)
        {
            Sprite s = ItemLibrary.Basket(empty);
            return s != null || !empty ? s : ItemLibrary.Basket(false);
        }

        // ---------------------------------------------------------------- LEV-65: ammo, projectiles, effects, props

        static Sprite At(Sprite[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : null; }

        /// <summary>An ammo kind's box: its world sprite (loot) or its icon. Null for None or without the library.</summary>
        public static Sprite Ammo(AmmoKind k, bool icon = false)
        {
            ItemLibrary lib = Library();
            return lib == null ? null : At(icon ? lib.ammoIcons : lib.ammoWorld, (int)k);
        }

        /// <summary>A projectile's sprite (pointing along +x); null for the Shock Rifle's bolt or without the library.</summary>
        public static Sprite ProjectileSprite(ProjectileStyle s)
        {
            ItemLibrary lib = Library();
            return lib == null ? null : At(lib.projectiles, (int)s);
        }

        public static Sprite Smoke { get { ItemLibrary lib = Library(); return lib != null ? lib.smoke : null; } }

        static readonly Sprite[] NoFrames = new Sprite[0];

        /// <summary>The flamethrower burst flipbook (empty without the library).</summary>
        public static Sprite[] FlameFrames { get { ItemLibrary lib = Library(); return lib != null && lib.flameFrames != null ? lib.flameFrames : NoFrames; } }

        /// <summary>The explosion flash flipbook (empty without the library).</summary>
        public static Sprite[] BlastFrames { get { ItemLibrary lib = Library(); return lib != null && lib.blastFrames != null ? lib.blastFrames : NoFrames; } }

        /// <summary>The u-boat cart seen from its long side, or end-on.</summary>
        public static Sprite UBoatCart(bool endOn)
        {
            ItemLibrary lib = Library();
            if (lib == null) return null;
            return endOn && lib.uboatCartEnd != null ? lib.uboatCartEnd : lib.uboatCart;
        }

        public static Sprite Caravan { get { ItemLibrary lib = Library(); return lib != null ? lib.caravan : null; } }

        // ---------------------------------------------------------------- drawing

        /// <summary>A billboarded world sprite under <paramref name="parent"/>, its bottom-centre pivot at localPos.</summary>
        public static SpriteRenderer Card(string name, Transform parent, Vector3 localPos, Sprite sprite, float depthBias = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            ItemCard card = go.AddComponent<ItemCard>();
            card.depthBias = depthBias;
            card.Place();
            return r;
        }

        /// <summary>
        /// Draws a sprite into a GUI rect (OnGUI), kept square in the middle of the rect, through the sprite's rect UVs
        /// so atlas-packed sprites work too. False (nothing drawn) when the sprite is missing.
        /// </summary>
        public static bool DrawIcon(Rect r, Sprite s)
        {
            if (s == null || s.texture == null) return false;
            Texture2D t = s.texture;
            Rect tr = s.textureRect;
            Rect uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            float aspect = tr.height > 0f ? tr.width / tr.height : 1f;
            Rect fit = r;
            if (aspect > r.width / r.height) { fit.height = r.width / aspect; fit.y += (r.height - fit.height) * 0.5f; }
            else { fit.width = r.height * aspect; fit.x += (r.width - fit.width) * 0.5f; }
            GUI.DrawTextureWithTexCoords(fit, t, uv, true);
            return true;
        }

        /// <summary>Back-light alpha behind a UI icon: the slot fill is nearly the ink rim, so a soft glow in the item's
        /// loot-glow colour gives every icon an edge, as the ground glow does on the lot (N1).</summary>
        public const float BacklightAlpha = 0.25f;
        /// <summary>Back-light alpha for <see cref="ItemVisual.IsDark"/> items (Wine, Riot Armor, Crowbar), whose icons
        /// otherwise vanish into the slot.</summary>
        public const float DarkBacklightAlpha = 0.5f;
        /// <summary>The back-light's size relative to the icon rect.</summary>
        public const float BacklightScale = 1.35f;

        /// <summary>An item's UI back-light colour: its loot-glow colour at <see cref="BacklightAlpha"/>, or
        /// <see cref="DarkBacklightAlpha"/> for dark items.</summary>
        public static Color BacklightColor(ItemDefinition d)
        {
            Color c = ItemVisual.GlowColor(d);
            c.a = ItemVisual.IsDark(d) ? DarkBacklightAlpha : BacklightAlpha;
            return c;
        }

        /// <summary>The soft back-light behind an icon rect (draw it before the icon). Nothing without an icon.</summary>
        public static void Backlight(Rect r, ItemDefinition d)
        {
            if (d == null || d.icon == null) return;
            float w = r.width * BacklightScale, h = r.height * BacklightScale;
            UiSkin.Glow(new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h), BacklightColor(d));
        }

        /// <summary>An item's icon over its back-light. False (nothing drawn) when the item or its icon is missing.</summary>
        public static bool DrawIcon(Rect r, ItemDefinition d)
        {
            if (d == null || d.icon == null) return false;
            Backlight(r, d);
            return DrawIcon(r, d.icon);
        }
    }
}
