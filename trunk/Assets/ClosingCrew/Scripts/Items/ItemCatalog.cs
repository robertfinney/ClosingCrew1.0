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
            /// <summary>A crafting or merchant item with one look (ID = its ProductDef.id, no variant number).</summary>
            public bool single;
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
            /// <summary>The helmet covers the whole face (visor, gas mask, closed helm): the rig hides the eyes and facial hair.</summary>
            public bool hidesFace;
            /// <summary>Gear Revision D6: torso armor whose shoulder pads sit over the crew's own sleeves (Football Gear).
            /// Its "sleeve" piece dresses the Sleeve slots although the armor does not cover the arms, so the pads take
            /// the sleeves' per-view layering instead of drawing under them. Visual only: ArmorDef.covers is unchanged.</summary>
            public bool shoulderPads;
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

            // LEV-65: the weapons added with limited ammo, crafting and the merchant caravan (GameConfig.AllWeapons order).
            W(GameConfig.Axe, "Wood-handled felling axe", -30f),
            W(GameConfig.Gladius, "Short Roman sword", -30f),
            W(GameConfig.Katana, "Curved blade, round guard, wrapped hilt", -30f),
            W(GameConfig.Morningstar, "Spiked iron ball on a wooden handle", -35f),
            W(GameConfig.Warhammer, "Heavy hammer head with a back spike", -30f),
            W(GameConfig.GreatAxe, "Huge two-handed axe", -30f),
            W(GameConfig.Glaive, "Polearm: curved blade on a long pole (longest reach)", -25f),
            W(GameConfig.Pistol9mm, "Semi-auto pistol (9mm rounds)", -80f),
            W(GameConfig.SubmachineGun, "Stick magazine, stubby stock (9mm rounds)", -78f),
            W(GameConfig.ScopedRifle, "Bolt-action rifle with a big scope (zooms the camera out)", -75f),
            W(GameConfig.DoubleBarrelShotgun, "Side-by-side barrels, wooden stock (shells)", -75f),
            W(GameConfig.CombatShotgun, "Black pump shotgun (shells)", -75f),
            W(GameConfig.RocketLauncher, "Olive shoulder tube, warhead in the muzzle (rockets)", -75f),
            W(GameConfig.Flamethrower, "Fuel tank and nozzle with a pilot flame (fuel)", -75f),
            W(GameConfig.Crossbow, "Wooden stock, bow across, bolt loaded (bolts)", -80f),
            W(GameConfig.CompositeBow, "Recurve bow with horn tips (arrows)", 180f),   // Gear Revision D1: carried upright at the side, limbs clear of the body
            W(GameConfig.ThrowingKnives, "A fanned bundle of throwing knives", -30f),
            W(GameConfig.RottenAvocados, "A bruised, oozing avocado (bursts on impact)", -40f),
            W(GameConfig.SharpenedFireAxe, "The fire axe with a bright honed edge", -30f),
            W(GameConfig.SharpenedCrowbar, "The crowbar with a ground, sharpened claw", -35f),
            W(GameConfig.RazorBat, "The baseball bat with razor blades taped into the barrel", -35f),
            W(GameConfig.BarbedWireBat, "The baseball bat wrapped in barbed wire", -35f),
            W(GameConfig.Chainsaw, "Orange chainsaw, bar and chain pointing forward", -60f),
            W(GameConfig.Machete, "Long wide blade, black handle", -30f),
            W(GameConfig.NailGun, "Yellow pneumatic nail gun with a nail strip (9mm rounds)", -80f),
            W(GameConfig.HarpoonGun, "Speargun with a barbed harpoon loaded (bolts)", -75f),
        };

        /// <summary>A GameConfig weapon's catalog entry: its type from ranged, how it is obtained from its tier and price.</summary>
        static WeaponEntry W(WeaponDef w, string notes, float gearAngle)
        {
            return new WeaponEntry { id = w.id, def = w, type = w.ranged ? "Ranged" : "Melee", howObtained = Obtained(w.tier, w.price, IsCrafted(w)), notes = notes, gearAngle = gearAngle };
        }

        static bool IsCrafted(WeaponDef w)
        {
            return w == GameConfig.SharpenedFireAxe || w == GameConfig.SharpenedCrowbar || w == GameConfig.RazorBat || w == GameConfig.BarbedWireBat;
        }

        /// <summary>Loot tier names. A property, not a static array: <see cref="Weapons"/> (declared above) calls
        /// <see cref="Obtained"/> while the type initializes, before later static fields are set.</summary>
        static string[] TierNames { get { return new[] { "common", "uncommon", "rare" }; } }

        /// <summary>How a tiered weapon or armor is obtained (loot tier, service desk, merchant caravan, crafting).</summary>
        static string Obtained(int tier, int price, bool crafted)
        {
            if (tier >= GameConfig.MerchantTier) return "Merchant caravan only ($" + price + ")";
            string loot = "Enemy loot drop (" + TierNames[Mathf.Clamp(tier, 0, 2)] + ")";
            if (crafted) return "Crafted at a u-boat cart; " + loot;
            return price > 0 ? loot + "; service desk ($" + price + ")" : loot;
        }

        public static readonly ArmorEntry[] Armor =
        {
            new ArmorEntry { id = "SafetyVest", def = GameConfig.SafetyVest, notes = "Hi-vis vest over the shirt",
                howObtained = "Enemy loot drop (any enemy except Alien Shock Trooper; " + Mathf.RoundToInt(LootDrop.VestShare * 100f) + "% of armor drops)" },
            new ArmorEntry { id = "RiotArmor", def = GameConfig.RiotArmor, notes = "Black riot plates over the torso",
                howObtained = "Enemy loot drop (any enemy except Alien Shock Trooper; " + Mathf.RoundToInt((1f - LootDrop.VestShare) * 100f) + "% of armor drops)" },
            new ArmorEntry { id = "AlienPlating", def = GameConfig.AlienPlating, notes = "Teal segmented alien chest plate (its own gear sprite)",
                howObtained = "Alien Shock Trooper loot drop (every armor drop)" },

            // LEV-65: the armors added with tiered loot and the merchant caravan; their art covers ArmorDef.covers.
            A(GameConfig.MotorcycleHelmet, "Full-face motorcycle helmet with a dark visor", true),
            A(GameConfig.BulletproofVest, "Olive soft-armour vest with a plate panel", false),
            A(GameConfig.MotorcycleLeatherSuit, "Black biker leathers with shoulder and knee armour, gloves", false),
            A(GameConfig.FootballGear, "Shoulder pads (no jersey) and a helmet with a facemask", false, true),
            A(GameConfig.Breastplate, "Polished steel cuirass", false),
            A(GameConfig.RoadWarrior, "Asymmetric leather: one spiked pauldron, straps and scrap plates", false),
            A(GameConfig.TacticalBodyArmor, "Plate carrier, arm and leg guards, gas mask and combat helmet", true),
            A(GameConfig.FullPlate, "Full plate armour and a closed helm (slows its wearer)", true),
            A(GameConfig.KevlarTrenchCoat, "Long kevlar-lined trench coat", false),
            A(GameConfig.HazmatSuit, "Yellow hazmat suit, hood and visor, black gloves and boots", true),
        };

        static ArmorEntry A(ArmorDef a, string notes, bool hidesFace, bool shoulderPads = false)
        {
            return new ArmorEntry { id = a.id, def = a, notes = notes, hidesFace = hidesFace, shoulderPads = shoulderPads, howObtained = Obtained(a.tier, a.price, false) };
        }

        /// <summary>
        /// LEV-65: the crafting and merchant items (GameConfig.CraftItems, MerchantItems). Each has one look, so its item
        /// ID is its ProductDef.id with no variant number, and every variant number of it shows that one look. The shelf
        /// products (<see cref="Products"/>) keep their three variants.
        /// </summary>
        public static readonly ProductEntry[] Items =
        {
            I(GameConfig.ToteBag, "Crafting", "Canvas tote bag with a store logo"),
            I(GameConfig.ClothStrips, "Crafting", "Bundle of torn cloth strips"),
            I(GameConfig.Whetstone, "Crafting", "Two-tone sharpening stone on a wooden base"),
            I(GameConfig.RazorBlades, "Crafting", "Pack of razor blades"),
            I(GameConfig.BarbedWire, "Crafting", "Coil of barbed wire"),
            I(GameConfig.DuctTape, "Crafting", "Roll of silver duct tape"),
            I(GameConfig.Molotov, "Thrown", "Vodka bottle with a burning cloth wick"),
            I(GameConfig.Banana, "Food", "Ripe banana (leaves its peel)"),
            I(GameConfig.BananaPeel, "Trap", "Splayed banana peel"),
            I(GameConfig.AdrenalineShot, "Medical", "Red auto-injector"),
            I(GameConfig.MedKit, "Medical", "White first-aid box with a red cross"),
            I(GameConfig.NapalmJar, "Thrown", "Mason jar of orange gel"),
        };

        static ProductEntry I(ProductDef p, string category, string art)
        {
            return new ProductEntry { baseId = p.id, def = p, category = category, single = true, notes = "", flavours = new[] { "" }, variantNotes = new[] { art } };
        }

        /// <summary>The flammable, throwable product the Vodka Firebomb is thrown from.</summary>
        public static ProductDef FirebombProduct { get { return GameConfig.Vodka; } }

        // ---------------------------------------------------------------- lookups

        /// <summary>A shelf product or a single-variant item by its base ID.</summary>
        public static ProductEntry Product(string baseId)
        {
            for (int i = 0; i < Products.Length; i++) if (Products[i].baseId == baseId) return Products[i];
            for (int i = 0; i < Items.Length; i++) if (Items[i].baseId == baseId) return Items[i];
            return null;
        }

        /// <summary>A shelf product's or a single-variant item's entry.</summary>
        public static ProductEntry Product(ProductDef def)
        {
            if (def == null) return null;
            for (int i = 0; i < Products.Length; i++) if (Products[i].def == def) return Products[i];
            for (int i = 0; i < Items.Length; i++) if (Items[i].def == def) return Items[i];
            return null;
        }

        /// <summary>How many looks a product has: 3 for a shelf product, 1 for a crafting or merchant item.</summary>
        public static int VariantsOf(ProductEntry e) { return e != null && e.single ? 1 : VariantsPerProduct; }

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

        /// <summary>Item ID of a product variant ("CandyBar2"); variant is 1..3. A single-variant item's ID is its base
        /// ID ("ToteBag") for every variant number.</summary>
        public static string ProductId(ProductDef def, int variant)
        {
            ProductEntry e = Product(def);
            if (e == null) return null;
            if (e.single) return e.baseId;
            return variant >= 1 && variant <= VariantsPerProduct ? e.baseId + variant : null;
        }

        /// <summary>Splits "CandyBar2" into ("CandyBar", 2). Weapons and armour give variant 0, single-variant items 1.</summary>
        public static bool TryParse(string id, out string baseId, out int variant, out ItemKind kind)
        {
            baseId = null; variant = 0; kind = ItemKind.Product;
            if (string.IsNullOrEmpty(id)) return false;
            if (Weapon(id) != null) { baseId = id; kind = ItemKind.Weapon; return true; }
            if (ArmorEntryFor(id) != null) { baseId = id; kind = ItemKind.Armor; return true; }
            for (int i = 0; i < Items.Length; i++)
                if (Items[i].baseId == id) { baseId = id; variant = 1; kind = ItemKind.Product; return true; }
            char last = id[id.Length - 1];
            if (last < '1' || last > '0' + VariantsPerProduct) return false;
            string b = id.Substring(0, id.Length - 1);
            ProductEntry pe = Product(b);
            if (pe == null || pe.single) return false;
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

        /// <summary>An armor's art for one body part (gear_&lt;ID&gt;_&lt;piece&gt;, see <see cref="ArmorDress"/>).</summary>
        public static string PieceSprite(string id, string piece) { return "gear_" + id + "_" + piece; }

        /// <summary>The ammo box of an ammo kind: its sprite ID ("AmmoShells": world_AmmoShells, icon_AmmoShells), or null.</summary>
        public static string AmmoId(AmmoKind k) { return k == AmmoKind.None ? null : "Ammo" + k; }

        /// <summary>A projectile's sprite (proj_&lt;Style&gt;, pointing along +x); null for the Shock Rifle's bolt (Vfx draws it).</summary>
        public static string ProjectileSprite(ProjectileStyle s) { return s == ProjectileStyle.Shock ? null : "proj_" + s; }

        /// <summary>The rocket's smoke puff, and the flamethrower burst and explosion flipbook frames (fx_flame_0, ...).</summary>
        public const string SmokeSprite = "fx_smoke", FlameFramePrefix = "fx_flame_", BlastFramePrefix = "fx_blast_";

        /// <summary>The props: the u-boat cart from its long side and end-on, and the merchant caravan.</summary>
        public const string UBoatCartSprite = "prop_UBoatCart", UBoatCartEndSprite = "prop_UBoatCart_end", CaravanSprite = "prop_Caravan";

        /// <summary>A number as the stats CSVs write it (invariant culture, no trailing zeros).</summary>
        public static string N(float v) { return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>"#RRGGBB" of a colour, the CSV and ItemDefinition.color format.</summary>
        public static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }
    }
}
