using UnityEngine;

namespace ClosingCrew
{
    public enum ItemKind { Product, Weapon, Armor }

    /// <summary>
    /// The Item Generator Pipeline's static source table: every item ID, product variant flavour, category, note and
    /// how-obtained line, and the sprite names the generator (Tools/ItemArt/generate_item_parts.py) draws for it.
    /// Stats are never copied here: they are read from the live <see cref="GameConfig"/> defs. This and
    /// <see cref="ItemDefinition"/> are the only places that map a def to an item ID (no name.Contains checks).
    /// </summary>
    public static class ItemCatalog
    {
        public const int VariantsPerProduct = 3;
        public const string VodkaFirebombId = "VodkaFirebomb";

        public class ProductEntry
        {
            public string baseId;
            public ProductDef def;
            public string category;
            public string[] flavours;     // variant 1..3
            public string[] variantNotes; // variant 1..3: what the art changes (stats never change)
            public string notes;
        }

        public class WeaponEntry
        {
            public string id;
            public WeaponDef def;         // null for the Vodka Firebomb (a thrown product, not a WeaponDef)
            public string type;
            public string howObtained;
            public string notes;
            public float gearAngle;       // hold angle of gear_<id> on the crew rig's Weapon bone
        }

        public class ArmorEntry
        {
            public string id;
            public ArmorDef def;
            public string howObtained;
            public string notes;
        }

        const string MeleeDrop = "Enemy loot drop (any enemy except Alien Shock Trooper)";

        public static readonly ProductEntry[] Products =
        {
            new ProductEntry { baseId = "CandyBar", def = GameConfig.CandyBar, category = "Food", notes = "",
                flavours = new[] { "Caramel Nougat", "Peanut Crunch", "Dark Cocoa" },
                variantNotes = new[] { "Caramel variant: wide gold band, caramel drip", "Peanut variant: chunky bar, wide red band, peanuts", "Dark cocoa variant: slim bar, wide cream band, cocoa bean" } },
            new ProductEntry { baseId = "BeefJerky", def = GameConfig.BeefJerky, category = "Food", notes = "",
                flavours = new[] { "Original", "Teriyaki", "Hot Pepper" },
                variantNotes = new[] { "Original variant: full kraft label, smoke", "Teriyaki variant: full orange label, sauce swoosh, sesame", "Hot pepper variant: full red label, chili and flame" } },
            new ProductEntry { baseId = "TeriyakiBowl", def = GameConfig.TeriyakiBowl, category = "Food", notes = "",
                flavours = new[] { "Chicken", "Beef", "Tofu" },
                variantNotes = new[] { "Chicken variant: gold sleeve, glazed chunks, green onion", "Beef variant: red sleeve, dark strips, sesame", "Tofu variant: green sleeve, tofu cubes, broccoli" } },
            new ProductEntry { baseId = "EnergyDrink", def = GameConfig.EnergyDrink, category = "Drink", notes = "",
                flavours = new[] { "Lime Surge", "Berry Blitz", "Citrus Volt" },
                variantNotes = new[] { "Lime variant: lime stripe and wedge", "Berry variant: purple stripe, berries", "Citrus variant: orange stripe, lightning bolt" } },
            new ProductEntry { baseId = "Lasagna", def = GameConfig.Lasagna, category = "Food", notes = "Biggest heal",
                flavours = new[] { "Classic Beef", "Four Cheese", "Spinach" },
                variantNotes = new[] { "Beef variant: dark brown panel, meat sauce layers", "Four cheese variant: yellow panel, cheese layers", "Spinach variant: green panel, green layers, leaf" } },
            new ProductEntry { baseId = "Vodka", def = GameConfig.Vodka, category = "Liquor",
                notes = "Tap the item key to drink; hold " + N(GameConfig.ThrowHoldTime) + " s to throw a firebomb (see WeaponStats.csv)",
                flavours = new[] { "Classic", "Citrus", "Pepper" },
                variantNotes = new[] { "Classic variant: blue label and cap", "Citrus variant: yellow label and cap, lemon slice", "Pepper variant: red label and cap, chili pods in the bottle" } },
            new ProductEntry { baseId = "Wine", def = GameConfig.Wine, category = "Liquor", notes = "",
                flavours = new[] { "Cabernet", "Merlot", "Pinot Noir" },
                variantNotes = new[] { "Cabernet variant: Bordeaux bottle, cream label, grapes", "Merlot variant: Bordeaux bottle, gold label and capsule", "Pinot noir variant: sloped Burgundy bottle, black label, cream capsule" } },
            new ProductEntry { baseId = "Beer", def = GameConfig.Beer, category = "Liquor", notes = "",
                flavours = new[] { "Lager", "Amber", "Stout" },
                variantNotes = new[] { "Lager variant: can", "Amber variant: long-neck amber bottle", "Stout variant: stubby dark bottle" } },
        };

        public static readonly WeaponEntry[] Weapons =
        {
            new WeaponEntry { id = "BoxCutter", def = GameConfig.BoxCutter, type = "Melee", howObtained = "Starting weapon (every crew member)", notes = "Fallback when no other weapon is held", gearAngle = -30f },
            new WeaponEntry { id = "BaseballBat", def = GameConfig.BaseballBat, type = "Melee", howObtained = MeleeDrop, notes = "Widest arc", gearAngle = -35f },
            new WeaponEntry { id = "Crowbar", def = GameConfig.Crowbar, type = "Melee", howObtained = MeleeDrop, notes = "", gearAngle = -35f },
            new WeaponEntry { id = "FireAxe", def = GameConfig.FireAxe, type = "Melee", howObtained = MeleeDrop, notes = "Highest damage per hit", gearAngle = -30f },
            new WeaponEntry { id = "ShockRifle", def = GameConfig.ShockRifle, type = "Ranged", howObtained = "Alien Shock Trooper loot drop", notes = "Fires a projectile; range = max travel distance", gearAngle = -75f },
            new WeaponEntry { id = VodkaFirebombId, def = null, type = "Thrown (fire area)",
                howObtained = "Vodka product (e.g. from an enemy loot drop); hold item key " + N(GameConfig.ThrowHoldTime) + " s to throw",
                notes = "Leaves a fire patch of radius " + N(GameConfig.FireRadius) + " for " + N(GameConfig.FireDuration) + " s; damage ticks every " + N(GameConfig.FireTick) + " s; tap to drink instead",
                gearAngle = -40f },   // LEV-43: tilted outward so the bottle stands clear of the forearm and fist
        };

        public static readonly ArmorEntry[] Armor =
        {
            new ArmorEntry { id = "SafetyVest", def = GameConfig.SafetyVest, notes = "Hi-vis vest over the shirt",
                howObtained = "Enemy loot drop (any enemy except Alien Shock Trooper; " + Mathf.RoundToInt(LootDrop.VestShare * 100f) + "% of armor drops)" },
            new ArmorEntry { id = "RiotArmor", def = GameConfig.RiotArmor, notes = "Black riot plates over the torso",
                howObtained = "Enemy loot drop (any enemy except Alien Shock Trooper; " + Mathf.RoundToInt((1f - LootDrop.VestShare) * 100f) + "% of armor drops)" },
            new ArmorEntry { id = "AlienPlating", def = GameConfig.AlienPlating, notes = "Teal segmented alien chest plate (its own gear sprite)",
                howObtained = "Alien Shock Trooper loot drop (every armor drop)" },
        };

        /// <summary>The flammable, throwable product the Vodka Firebomb is thrown from.</summary>
        public static ProductDef FirebombProduct { get { return GameConfig.Vodka; } }

        // ---------------------------------------------------------------- lookups

        public static ProductEntry Product(string baseId)
        {
            for (int i = 0; i < Products.Length; i++) if (Products[i].baseId == baseId) return Products[i];
            return null;
        }

        public static ProductEntry Product(ProductDef def)
        {
            if (def == null) return null;
            for (int i = 0; i < Products.Length; i++) if (Products[i].def == def) return Products[i];
            return null;
        }

        public static WeaponEntry Weapon(string id)
        {
            for (int i = 0; i < Weapons.Length; i++) if (Weapons[i].id == id) return Weapons[i];
            return null;
        }

        public static WeaponEntry Weapon(WeaponDef def)
        {
            if (def == null) return null;
            for (int i = 0; i < Weapons.Length; i++) if (Weapons[i].def == def) return Weapons[i];
            return null;
        }

        public static ArmorEntry ArmorEntryFor(string id)
        {
            for (int i = 0; i < Armor.Length; i++) if (Armor[i].id == id) return Armor[i];
            return null;
        }

        public static ArmorEntry ArmorEntryFor(ArmorDef def)
        {
            if (def == null) return null;
            for (int i = 0; i < Armor.Length; i++) if (Armor[i].def == def) return Armor[i];
            return null;
        }

        /// <summary>Base ID of a GameConfig def ("CandyBar"), or null if it is not in the catalog.</summary>
        public static string IdOf(ProductDef def) { ProductEntry e = Product(def); return e != null ? e.baseId : null; }
        public static string IdOf(WeaponDef def) { WeaponEntry e = Weapon(def); return e != null ? e.id : null; }
        public static string IdOf(ArmorDef def) { ArmorEntry e = ArmorEntryFor(def); return e != null ? e.id : null; }

        /// <summary>Item ID of a product variant ("CandyBar2"); variant is 1..3.</summary>
        public static string ProductId(ProductDef def, int variant)
        {
            string b = IdOf(def);
            return b != null && variant >= 1 && variant <= VariantsPerProduct ? b + variant : null;
        }

        /// <summary>Splits "CandyBar2" into ("CandyBar", 2). Weapons and armour give variant 0.</summary>
        public static bool TryParse(string id, out string baseId, out int variant, out ItemKind kind)
        {
            baseId = null; variant = 0; kind = ItemKind.Product;
            if (string.IsNullOrEmpty(id)) return false;
            if (Weapon(id) != null) { baseId = id; kind = ItemKind.Weapon; return true; }
            if (ArmorEntryFor(id) != null) { baseId = id; kind = ItemKind.Armor; return true; }
            char last = id[id.Length - 1];
            if (last < '1' || last > '0' + VariantsPerProduct) return false;
            string b = id.Substring(0, id.Length - 1);
            if (Product(b) == null) return false;
            baseId = b; variant = last - '0'; kind = ItemKind.Product;
            return true;
        }

        // ---------------------------------------------------------------- sprite names (Art/Items/Parts/parts.json)

        public static string WorldSprite(string id) { return "world_" + id; }
        public static string IconSprite(string id) { return "icon_" + id; }
        /// <summary>Crew-rig sprite; weapons and armour only.</summary>
        public static string GearSprite(string id) { return "gear_" + id; }
        public const string BasketSprite = "basket";
        /// <summary>World height of the basket handle's peak above the basket's base (its pivot). Mirrors
        /// generate_item_parts.py: BASKET_HANDLE 78 x (BASKET_WIDTH 120 / 100 drawing units) x 0.005 world units per art unit. The generator writes it to parts.json
        /// (basketHandleHeight); ItemPipelineTests.BasketHandleHeight_MatchesTheBasketArt fails if the two drift.</summary>
        public const float BasketHandleHeight = 0.468f;
        public const string BasketEmptySprite = "basket_empty";

        /// <summary>A number as the stats CSVs write it (invariant culture, no trailing zeros).</summary>
        public static string N(float v) { return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>"#RRGGBB" of a colour, the CSV and ItemDefinition.color format.</summary>
        public static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }
    }
}
