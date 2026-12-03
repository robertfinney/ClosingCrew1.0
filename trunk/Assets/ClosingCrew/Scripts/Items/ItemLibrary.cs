using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Every <see cref="ItemDefinition"/> the Item Generator Pipeline built (Resources/ItemLibrary).
    /// All static lookups return null (or an empty array) when the library, the item or its sprite is missing,
    /// so the game keeps running before the pipeline has built the assets.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Item Library", fileName = "ItemLibrary")]
    public class ItemLibrary : ScriptableObject
    {
        public const string ResourcePath = "ItemLibrary";

        public ItemDefinition[] items = new ItemDefinition[0];

        [Header("Customer basket (Art/Items/Parts basket, basket_empty)")]
        public Sprite basket;
        public Sprite basketEmpty;

        [Header("LEV-65: ammo boxes, projectiles, effects and props (Art/Items/Parts)")]
        [Tooltip("world_Ammo<Kind>, indexed by AmmoKind (None stays empty).")]
        public Sprite[] ammoWorld = new Sprite[0];
        [Tooltip("icon_Ammo<Kind>, indexed by AmmoKind (None stays empty).")]
        public Sprite[] ammoIcons = new Sprite[0];
        [Tooltip("proj_<Style>, indexed by ProjectileStyle (the Shock Rifle's bolt is drawn by Vfx).")]
        public Sprite[] projectiles = new Sprite[0];
        [Tooltip("fx_smoke: the rocket's trail puff.")]
        public Sprite smoke;
        [Tooltip("fx_flame_0..: the flamethrower burst flipbook.")]
        public Sprite[] flameFrames = new Sprite[0];
        [Tooltip("fx_blast_0..: the explosion flash flipbook (rockets, rotten avocados).")]
        public Sprite[] blastFrames = new Sprite[0];
        [Tooltip("prop_UBoatCart (long side), prop_UBoatCart_end (end-on) and prop_Caravan.")]
        public Sprite uboatCart, uboatCartEnd, caravan;

        static ItemLibrary instance;
        static bool loaded;
        Dictionary<string, ItemDefinition> byId;

        static readonly ItemDefinition[] None = new ItemDefinition[0];

        /// <summary>The library in Resources, or null if it has not been built.</summary>
        public static ItemLibrary Load()
        {
            if (!loaded || (instance == null && Application.isEditor && !Application.isPlaying))
            {
                instance = Resources.Load<ItemLibrary>(ResourcePath);
                loaded = true;
            }
            return instance;
        }

        /// <summary>Drops the cached library so the next lookup loads it again (the builder calls this after a build).</summary>
        public static void Reload()
        {
            loaded = false;
            instance = null;
        }

        void OnEnable() { byId = null; }
        void OnValidate() { byId = null; }

        /// <summary>This library's definition for an item ID, or null.</summary>
        public ItemDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id) || items == null) return null;
            if (byId == null)
            {
                byId = new Dictionary<string, ItemDefinition>();
                for (int i = 0; i < items.Length; i++)
                    if (items[i] != null && !string.IsNullOrEmpty(items[i].id)) byId[items[i].id] = items[i];
            }
            ItemDefinition d;
            return byId.TryGetValue(id, out d) && d != null ? d : null;
        }

        // ---------------------------------------------------------------- static lookups

        public static ItemDefinition Get(string id)
        {
            ItemLibrary lib = Load();
            return lib != null ? lib.Find(id) : null;
        }

        /// <summary>The product's variants in order (1..3); missing variants are skipped.</summary>
        public static ItemDefinition[] Variants(ProductDef product)
        {
            string b = ItemCatalog.IdOf(product);
            if (b == null || Load() == null) return None;
            var list = new List<ItemDefinition>();
            for (int v = 1; v <= ItemCatalog.VariantsPerProduct; v++)
            {
                ItemDefinition d = Get(b + v);
                if (d != null) list.Add(d);
            }
            return list.ToArray();
        }

        public static ItemDefinition For(ProductDef product, int variant) { return Get(ItemCatalog.ProductId(product, variant)); }
        public static ItemDefinition For(WeaponDef weapon) { return Get(ItemCatalog.IdOf(weapon)); }
        public static ItemDefinition For(ArmorDef armor) { return Get(ItemCatalog.IdOf(armor)); }

        public static Sprite Icon(string id) { return IconOf(Get(id)); }
        public static Sprite Icon(ProductDef product, int variant) { return IconOf(For(product, variant)); }
        public static Sprite Icon(WeaponDef weapon) { return IconOf(For(weapon)); }
        public static Sprite Icon(ArmorDef armor) { return IconOf(For(armor)); }

        static Sprite IconOf(ItemDefinition d) { return d != null ? d.icon : null; }

        /// <summary>The customer's hand basket (full, or the empty one), or null.</summary>
        public static Sprite Basket(bool empty)
        {
            ItemLibrary lib = Load();
            return lib == null ? null : empty ? lib.basketEmpty : lib.basket;
        }
    }
}
