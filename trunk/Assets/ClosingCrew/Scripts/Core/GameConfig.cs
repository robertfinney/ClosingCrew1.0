using UnityEngine;

namespace ClosingCrew
{
    public enum Team { Crew, Customer, Enemy, Neutral }

    public enum GameState { MainMenu, CharacterCreator, HowToPlay, Huddle, Playing, Victory, Defeat, Multiplayer, Options, Roster }

    public enum DayPhase { Daytime, Nighttime, Closing }

    public enum NightEvent { PanickedMob, AlienInvasion, Mist, ZombieOutbreak, Tornado, RivalStore, HellOnEarth, GiantWorms, RobotUprising, BossFight, MerchantCaravan }

    /// <summary>What a hired NPC crew member is told to do (click them for the menu).</summary>
    public enum StaffCommand : byte { Work, Attack, Follow, Hold }

    /// <summary>The five work-day-3 bosses (one is rolled each run).</summary>
    public enum BossKind { TentacleBeast, Worm, Werewolf, Bigfoot, Lizard }

    /// <summary>Where a boss's charged heavy attack lands: a ring around itself, a circle where its target stood when
    /// the charge began (a leap or an eruption), or a cone in front of it (a breath).</summary>
    public enum BossHeavyShape { AroundSelf, AtTarget, Cone }

    /// <summary>
    /// A boss's fight: a regular attack, a charged heavy attack telegraphed on the ground, and the windows when it is
    /// open to punishment (the stun after a heavy attack takes extra damage; the short recovery after each regular
    /// attack leaves it standing still).
    /// </summary>
    public class BossDef
    {
        public BossKind kind;
        /// <summary>Shown on the boss health bar and in the event banner ("BOSS: BIGFOOT").</summary>
        public string title;
        public string attackName, heavyName;
        /// <summary>Regular attack reach from the boss's centre (its body is huge).</summary>
        public float reach;
        /// <summary>Seconds it stays planted after each regular attack (a short opening).</summary>
        public float recoverTime;
        public BossHeavyShape heavyShape;
        public float heavyDamage;
        /// <summary>Circle radius (AroundSelf, AtTarget) or cone length (Cone).</summary>
        public float heavyRadius;
        /// <summary>Cone width in degrees (Cone only).</summary>
        public float coneAngle;
        /// <summary>How far away a target can be for the heavy attack to start (AtTarget: leap / eruption range).</summary>
        public float heavyRange;
        public float heavyChargeTime, heavyCooldown;
        /// <summary>Store damage when the heavy attack lands on the store walls.</summary>
        public float heavyStoreDamage;
        /// <summary>The stun after a heavy attack: seconds, and the damage multiplier while it lasts.</summary>
        public float stunTime, vulnerableMultiplier;
        /// <summary>Health per extra crew member, as a fraction of the base (1 player: base; 4 players: base x 2.5 at 0.5).</summary>
        public float healthPerExtraCrew;
        /// <summary>Scale of the stand-in body (an existing enemy prefab) until the Enemy Generator Pipeline's boss prefab
        /// exists; a generated boss prefab is built at size and is never scaled.</summary>
        public float standInScale;
        public SfxId roar;
    }

    public class ProductDef
    {
        public string name;
        public int price;
        public float heal;
        public float tempHealth;
        public float tempDuration;
        public float speedBonus;
        public float speedDuration;
        public bool liquor;
        /// <summary>Hold the item key to throw it instead of drinking it (GDD target "Self or throwable").</summary>
        public bool throwable;
        /// <summary>A thrown bottle bursts into a fire patch.</summary>
        public bool flammable;
        public Color color;
        /// <summary>Item Generator Pipeline id of a crafting item (icon_&lt;id&gt;); products on the shelves use the catalog.</summary>
        public string id;
        /// <summary>Only for crafting at a u-boat cart: its item key does nothing.</summary>
        public bool ingredient;
        /// <summary>A throwable that can't be drunk: a tap throws it too (the Molotov).</summary>
        public bool throwOnly;
        /// <summary>Fire patch size and length when it bursts (1 = a thrown Vodka bottle).</summary>
        public float fireScale = 1f;
        /// <summary>Eating it leaves this in the slot (a banana leaves its peel).</summary>
        public ProductDef leaves;
        /// <summary>Its item key drops a slip trap in front of the crew member (a banana peel).</summary>
        public bool trap;

        public string EffectText
        {
            get
            {
                string s = "";
                if (heal > 0) s += "+" + heal + " HP ";
                if (tempHealth > 0) s += "+" + tempHealth + " temp HP (" + tempDuration + "s) ";
                if (speedBonus > 0) s += "+" + Mathf.RoundToInt(speedBonus * 100f) + "% speed (" + speedDuration + "s)";
                return s.Trim();
            }
        }

        /// <summary>The service desk line: the effect, plus how a flammable product can be thrown.</summary>
        public string ShopText
        {
            get
            {
                if (ingredient) return "Crafting ingredient (u-boat carts in the back room)";
                if (trap) return "Drops a slip trap: enemies fall over";
                return EffectText + (flammable ? ". Flammable" : "") + (throwable ? (throwOnly ? " - throw it" : " - hold its item key to throw it") : "");
            }
        }
    }

    /// <summary>How a weapon attacks: a melee swing, bullets / pellets, arrows and bolts, thrown knives and avocados,
    /// a short flame cone, or an exploding rocket.</summary>
    public enum WeaponClass : byte { Melee, Gun, Bow, Thrown, Flame, Launcher }

    /// <summary>Ammo, shared by every weapon that fires it (the 9 mm pistol and the SMG both use 9 mm rounds).</summary>
    public enum AmmoKind : byte { None, Pistol, Rifle, Shells, Rockets, Fuel, Arrows, Bolts, Knives, Avocados }

    /// <summary>The parts of the body an armor covers (its gear art covers those parts too).</summary>
    [System.Flags] public enum ArmorCover : byte { Torso = 1, Arms = 2, Legs = 4, Head = 8 }

    public class WeaponDef
    {
        /// <summary>Item Generator Pipeline id (ItemCatalog / art: icon_&lt;id&gt;, world_&lt;id&gt;, gear_&lt;id&gt;).</summary>
        public string id;
        public string name;
        public float damage;
        public float range;
        public float arc;
        public float cooldown;
        public bool ranged;
        public Color color;
        public WeaponClass cls;
        /// <summary>None: needs no ammo (melee, the Shock Rifle).</summary>
        public AmmoKind ammo;
        /// <summary>Projectiles per shot (shotguns) and their spread in degrees.</summary>
        public int pellets = 1;
        public float spread;
        /// <summary>0: <see cref="GameConfig.ProjectileSpeed"/>.</summary>
        public float projectileSpeed;
        /// <summary>Rockets and rotten avocados burst on impact: damage to every enemy in the radius.</summary>
        public float explodeRadius, explodeDamage;
        /// <summary>The scoped rifle lets the camera zoom further out (multiplies the widest zoom).</summary>
        public float zoomBonus = 1f;
        /// <summary>0 common, 1 uncommon, 2 rare: loot odds and the service desk's daily pick.</summary>
        public int tier;
        /// <summary>Service desk price (0: never sold).</summary>
        public int price;
        public SfxId sound = SfxId.Swing;
    }

    public class ArmorDef
    {
        public string id;
        public string name;
        public float reduction;
        public Color color;
        public ArmorCover covers = ArmorCover.Torso;
        /// <summary>Heavy armor slows its wearer (full plate).</summary>
        public float speedMultiplier = 1f;
        public int tier;
        public int price;
    }

    /// <summary>A store shelf: its name and the products customers take from it.</summary>
    public class ShelfDef
    {
        public string name;
        public ProductDef[] products;
    }

    public class EnemyDef
    {
        public string name;
        public float health;
        public float speed;
        public float damage;
        public float attackInterval;
        public float storeDamage;
        public int xp;
        public float aggroRange;
        public float lootChance;
        public float scale;
        public Color color;
        /// <summary>Set on the five boss definitions (null for every other enemy).</summary>
        public BossDef boss;
        /// <summary>Goes for customers before crew (crew are otherwise preferred slightly).</summary>
        public bool preferCustomers;
    }

    /// <summary>
    /// All tuning numbers live here. Values in comments quote the GDD (Closing Crew Final GDD v1.4).
    /// </summary>
    public static class GameConfig
    {
        // Work day: 2 min daytime + 4 min nighttime, closing = last two minutes of nighttime. 6 min total.
        public const float DaytimeLength = 120f;
        public const float ClosingStart = 240f;
        public const float WorkDayLength = 360f;
        public const float TruckArrival = 3f;
        public const float StartCountdown = 3f;    // START WORK DAY counts 3, 2, 1 with the crew held still, then "Go!"
        public const float GoDisplaySeconds = 1f;  // how long "Go!" stays up once play has started
        public const float EndScreenSeconds = 10f;
        public const float LightingBlendSeconds = 6f; // day -> night -> closing: sun, sky, ambient, grade and street lights fade over this

        // Work days: a run is five work days. Winning one moves on to the next day's team huddle; losing starts again at day 1.
        public const int WorkDayCount = 10;
        public const float DayFadeOutSeconds = 0.9f;  // PROCEED / timer: the screen fades to black over this...
        public const float DayFadeInSeconds = 1.6f;   // ...the next day's huddle is built behind it, then it fades back in
        public const float DawnBlendSeconds = 4f;     // closing -> day: sun, sky, ambient, grade and street lights fade over this

        // Economy
        /// <summary>Work day 1's sales goal; every later work day adds <see cref="SalesGoalStep"/>.</summary>
        public const int SalesGoalFirstDay = 100;
        public const int SalesGoalStep = 50;
        /// <summary>The sales goal of work day <paramref name="day"/> (1-based): $100, $150, $200...</summary>
        public static int SalesGoalFor(int day) { return SalesGoalFirstDay + SalesGoalStep * Mathf.Max(0, day - 1); }
        public const int SalaryPerDay = 40;
        public const int MaxMoney = 99999;
        public const float StoreMaxHealth = 10000f;
        /// <summary>Store health each closing checklist task restores the first time it is completed in a work day.</summary>
        public const float ChecklistTaskStoreRepair = 1000f;

        // Store loop
        public const int PalletCount = 3;
        public const int BoxesPerPallet = 2;
        public const int UnitsPerBox = 6;
        public const int ContainerCapacity = 12; // two open boxes fill a container
        public const int MaxCustomers = 8;
        public const float FirstCustomerDelay = 4f;
        public const float CustomerSpawnIntervalMin = 4f, CustomerSpawnIntervalMax = 7f; // until closing starts
        public const int CartCount = 3;          // stray carts at fixed spots in front of the store
        public const int ExtraLotCarts = 2;      // more stray carts at random free spots in the parking lot
        public const int CartsToCollect = 3;     // Collect Carts is done once this many are in a corral (of 5)
        public const int ExpiredProductPool = 5; // Share Expired Products gives one of the first this many AllProducts (no liquor)

        // Crew task times (seconds of standing at the task)
        public const float ShelfUnloadTime = 3f;      // per open box
        public const float ExpiredProductsTime = 2f;
        public const float BalerTime = 3f;
        public const float MopTime = 3f;              // closing
        public const float BathroomTime = 4f;         // closing
        public const float FaceProductsTime = 2f;     // closing, one per shelf

        // Crew task reach (how close a crew member stands to work the task)
        public const float ShelfTaskRadius = 2.2f;
        public const float ExpiredProductsRadius = 1.3f;
        public const float CheckoutRadius = 1.3f;
        public const float BalerRadius = 1.6f;
        public const float MopRadius = 1.4f;
        public const float BathroomRadius = 1.3f;
        public const float FaceProductsRadius = 1.3f;
        public const float CarryPickupReach = 1.1f;   // boxes and flattened cardboard are picked up this close
        public const int CardboardCarryMax = 3;       // sheets a crew member carries
        public const float BalerDepositExtra = 0.5f;  // carried cardboard drops into the baler within its radius plus this
        public const float CartGrabReach = 2f;

        // Crew
        public const float CrewBaseHealth = 10f;
        public const float CrewBaseSpeed = 5f;
        public const float CrewSprintSpeed = 8f;          // fast walk (Left Shift) at base speed; scales with level-ups
        public const float CrewMaxStamina = 100f;
        public const float StaminaDrainPerSecond = 20f;   // 5 seconds of fast walking from full
        public const float StaminaRecoverPerSecond = 10f; // while not fast walking
        public const float StaminaFadeSeconds = 1f;       // the full bar fades out over this long
        public const float DodgeStaminaCost = 30f;        // per dodge; no dodge without enough stamina
        public const int MaxPlayers = 4;
        public const int CrewItemSlots = 3;
        public const float DodgeDuration = 0.2f;          // invulnerable for the whole dodge
        public const float DodgeCooldown = 0.8f;
        public const float DodgeSpeedMultiplier = 3f;     // times the current move speed
        public const float LevelUpHealth = 2f;            // +max health (and healed by it) per level
        public const float LevelUpSpeed = 0.25f;          // +base move speed per level
        /// <summary>XP needed to go from this level to the next.</summary>
        public static int XpToNext(int level) { return 3 + level * 3; }

        // Night event spawn counts (min and max, both inclusive)
        public const int MobMin = 15, MobMax = 30;
        public const int ZombieMin = 20, ZombieMax = 40;
        public const int RivalMin = 10, RivalMax = 20;
        public const int RivalVans = 2;                   // the rivals split evenly between the vans
        public const int BeastMin = 5, BeastMax = 10;
        public const int AlienTrooperMin = 6, AlienTrooperMax = 12;
        public const int DemonMin = 2, DemonMax = 5;
        public const int HellPortalsMax = 3;              // demons split into 1..this many portal groups
        public const int WormMin = 10, WormMax = 20;
        public const int WormHolesMax = 3;                // giant worms split into 1..this many holes in the ground
        public const int RobotMin = 5, RobotMax = 10;

        // LAN multiplayer (GDD Technical Strategy: listen server on Unity Netcode for GameObjects)
        public const ushort NetGamePort = 7777;
        public const int NetDiscoveryPort = 47777;
        public const float NetOnlineBrowseInterval = 5f;   // BROWSE ONLINE GAMES asks the Lobby service this often
        public const float NetOnlinePropertyInterval = 5f; // an online host updates its lobby's player count / open flag at most this often
        public const int NetProtocolVersion = 10; // 10: crafting carts, merchant caravan, elites, mutators; 9: hired NPC crew (staff in the roster and snapshot, staff commands in the input frame); 8: work-day-3 bosses (boss phase, heavy-attack telegraph) and the hotbar item swap; 7: work day number, day-transition curtain, Giant Worms (worm holes) and Robot Uprising; 2: sprint input + crew stamina; 3: Hell on Earth (demons, hell portals); 4: crew swing count; 5: product variant bytes (crew items, customer baskets, loot, shelf units); 6: shelf units only when changed (D8/I11)
        public const float NetBeaconInterval = 1f;   // the host announces its lobby once a second
        public const float NetBeaconTimeout = 3.5f;  // a lobby leaves the browse list after this long without a beacon
        public const int NetConnectTimeoutMs = 1000;
        public const int NetConnectAttempts = 5;     // give up joining after about 5 seconds
        public const int NetMaxNameLength = 24;
        public const float NetSnapshotRate = 20f;   // host -> client game state, per second
        public const int NetShelfRefreshSnapshots = 20; // each shelf's units are resent at least this often (snapshots), changed or not
        public const int NetMaxPasswordLength = 24;

        public const float ProjectileSpeed = 20f;         // ranged weapon shots (Shock Rifle)

        // Throwing flammable products (GDD Products: Vodka "Flammable", "Self or throwable").
        // Tap the item key to drink; hold it this long to throw at the aim point instead.
        public const float ThrowHoldTime = 0.35f;
        public const float ThrowRange = 9f;
        public const float ThrowMinRange = 2f;
        public const float ThrowSpeed = 14f;
        public const float ThrowArcHeight = 1.5f;
        public const float FireRadius = 2.2f;
        public const float FireDuration = 6f;
        public const float FireDamagePerSecond = 1.2f; // 6 s of fire is 7.2 damage: enough for any one enemy that stays in it
        public const float FireTick = 0.5f;

        public static readonly ProductDef CandyBar = new ProductDef { name = "Candy Bar", price = 2, heal = 1, speedBonus = 0.10f, speedDuration = 60, color = new Color(0.55f, 0.27f, 0.12f) };
        public static readonly ProductDef BeefJerky = new ProductDef { name = "Beef Jerky", price = 2, heal = 1, color = new Color(0.45f, 0.2f, 0.12f) };
        public static readonly ProductDef TeriyakiBowl = new ProductDef { name = "Teriyaki Bowl", price = 6, heal = 3, color = new Color(0.75f, 0.45f, 0.15f) };
        public static readonly ProductDef EnergyDrink = new ProductDef { name = "Energy Drink", price = 4, heal = 1, speedBonus = 0.20f, speedDuration = 60, color = new Color(0.2f, 0.7f, 0.3f) };
        public static readonly ProductDef Lasagna = new ProductDef { name = "Lasagna", price = 10, heal = 5, color = new Color(0.7f, 0.2f, 0.12f) };
        public static readonly ProductDef Vodka = new ProductDef { name = "Vodka", price = 15, tempHealth = 10, tempDuration = 120, liquor = true, throwable = true, flammable = true, color = new Color(0.8f, 0.85f, 0.9f) };
        public static readonly ProductDef Wine = new ProductDef { name = "Wine", price = 10, tempHealth = 5, tempDuration = 60, liquor = true, color = new Color(0.45f, 0.05f, 0.12f) };
        public static readonly ProductDef Beer = new ProductDef { name = "Beer", price = 8, tempHealth = 4, tempDuration = 30, liquor = true, color = new Color(0.85f, 0.6f, 0.1f) };

        public static readonly ProductDef[] AllProducts = { CandyBar, BeefJerky, TeriyakiBowl, EnergyDrink, Lasagna, Vodka, Wine, Beer };

        // Crafting items (the back room's u-boat carts; never on the shelves). Item Generator Pipeline art: icon_<id>.
        public static readonly ProductDef ToteBag = new ProductDef { id = "ToteBag", name = "Tote Bag", ingredient = true, color = new Color(0.75f, 0.68f, 0.5f) };
        public static readonly ProductDef ClothStrips = new ProductDef { id = "ClothStrips", name = "Cloth Strips", ingredient = true, color = new Color(0.85f, 0.8f, 0.65f) };
        public static readonly ProductDef Whetstone = new ProductDef { id = "Whetstone", name = "Whetstone", ingredient = true, color = new Color(0.45f, 0.45f, 0.5f) };
        public static readonly ProductDef RazorBlades = new ProductDef { id = "RazorBlades", name = "Razor Blades", ingredient = true, color = new Color(0.8f, 0.82f, 0.86f) };
        public static readonly ProductDef BarbedWire = new ProductDef { id = "BarbedWire", name = "Barbed Wire", ingredient = true, color = new Color(0.5f, 0.45f, 0.4f) };
        public static readonly ProductDef DuctTape = new ProductDef { id = "DuctTape", name = "Duct Tape", ingredient = true, color = new Color(0.6f, 0.62f, 0.65f) };
        public static readonly ProductDef Molotov = new ProductDef { id = "Molotov", name = "Molotov Cocktail", throwable = true, throwOnly = true, flammable = true, fireScale = 1.6f, color = new Color(0.85f, 0.5f, 0.2f) };
        public static readonly ProductDef BananaPeel = new ProductDef { id = "BananaPeel", name = "Banana Peel", trap = true, color = new Color(0.95f, 0.85f, 0.25f) };
        public static readonly ProductDef Banana = new ProductDef { id = "Banana", name = "Banana", heal = 1.5f, leaves = BananaPeel, color = new Color(1f, 0.88f, 0.3f) };
        public static readonly ProductDef[] CraftItems = { ToteBag, ClothStrips, Whetstone, RazorBlades, BarbedWire, DuctTape, Molotov, Banana, BananaPeel };
        // Merchant-only items.
        public static readonly ProductDef AdrenalineShot = new ProductDef { id = "AdrenalineShot", name = "Adrenaline Shot", price = 25, heal = 3f, speedBonus = 0.6f, speedDuration = 20f, color = new Color(0.9f, 0.2f, 0.3f) };
        public static readonly ProductDef MedKit = new ProductDef { id = "MedKit", name = "Med Kit", price = 35, heal = 10f, color = new Color(0.95f, 0.95f, 0.95f) };
        public static readonly ProductDef NapalmJar = new ProductDef { id = "NapalmJar", name = "Napalm Jar", price = 30, throwable = true, throwOnly = true, flammable = true, fireScale = 2.2f, color = new Color(0.95f, 0.45f, 0.1f) };
        public static readonly ProductDef[] MerchantItems = { AdrenalineShot, MedKit, NapalmJar };
        /// <summary>Every item a slot can hold, for the network (append only): the shelf products, then the crafting items.</summary>
        public static readonly ProductDef[] AllItems = { CandyBar, BeefJerky, TeriyakiBowl, EnergyDrink, Lasagna, Vodka, Wine, Beer,
                                                         ToteBag, ClothStrips, Whetstone, RazorBlades, BarbedWire, DuctTape, Molotov, Banana, BananaPeel,
                                                         AdrenalineShot, MedKit, NapalmJar };

        // U-boat carts (the back room): storage and crafting.
        public const int UBoatCapacity = 12;
        public const float UBoatReach = 2f;
        /// <summary>Taped-up armor blocks this much more damage (until the armor is changed).</summary>
        public const float DuctTapeBonus = 0.1f;
        public const float BananaSlipSeconds = 2f;
        public const float BananaTrapRadius = 0.7f;
        /// <summary>What every cart gets each morning (up to its capacity): a cart in the delivery order below.</summary>
        public static readonly ProductDef[][] UBoatDeliveries =
        {
            new[] { ToteBag, ToteBag, Vodka, Banana, Banana },
            new[] { Whetstone, RazorBlades, BarbedWire, DuctTape },
            new[] { ToteBag, Vodka, Banana, DuctTape },
        };

        public static readonly ShelfDef SnacksShelf = new ShelfDef { name = "Snacks Aisle", products = new[] { CandyBar, BeefJerky } };
        public static readonly ShelfDef DeliShelf = new ShelfDef { name = "Deli & Drinks", products = new[] { TeriyakiBowl, Lasagna, EnergyDrink } };
        public static readonly ShelfDef LiquorShelf = new ShelfDef { name = "Liquor Aisle", products = new[] { Vodka, Wine, Beer } };

        public static readonly WeaponDef BoxCutter = new WeaponDef { id = "BoxCutter", name = "Box Cutter", damage = 1f, range = 1.7f, arc = 110f, cooldown = 0.3f, color = new Color(0.8f, 0.6f, 0.1f) };
        public static readonly WeaponDef BaseballBat = new WeaponDef { id = "BaseballBat", tier = 0, price = 15, name = "Baseball Bat", damage = 2f, range = 2.1f, arc = 140f, cooldown = 0.45f, color = new Color(0.6f, 0.4f, 0.2f) };
        public static readonly WeaponDef Crowbar = new WeaponDef { id = "Crowbar", tier = 0, price = 18, name = "Crowbar", damage = 2.5f, range = 1.9f, arc = 110f, cooldown = 0.45f, color = new Color(0.6f, 0.1f, 0.1f) };
        public static readonly WeaponDef FireAxe = new WeaponDef { id = "FireAxe", tier = 1, price = 30, name = "Fire Axe", damage = 4f, range = 2.2f, arc = 120f, cooldown = 0.75f, color = new Color(0.75f, 0.1f, 0.05f) };
        public static readonly WeaponDef ShockRifle = new WeaponDef { id = "ShockRifle", cls = WeaponClass.Gun, tier = 2, sound = SfxId.Shot, name = "Shock Rifle", damage = 2f, range = 14f, arc = 0f, cooldown = 0.35f, ranged = true, color = new Color(0.2f, 0.9f, 0.6f) };

        public static readonly WeaponDef[] MeleeDrops = { BaseballBat, Crowbar, FireAxe };

        // New weapons (Item Generator Pipeline: art per id). Melee: damage per hit, reach, swing arc, seconds between swings.
        public static readonly WeaponDef Axe = new WeaponDef { id = "Axe", name = "Axe", damage = 3f, range = 1.9f, arc = 110f, cooldown = 0.55f, tier = 0, price = 25, color = new Color(0.55f, 0.35f, 0.2f) };
        public static readonly WeaponDef Gladius = new WeaponDef { id = "Gladius", name = "Gladius", damage = 2.5f, range = 1.8f, arc = 100f, cooldown = 0.35f, tier = 0, price = 30, color = new Color(0.75f, 0.7f, 0.55f) };
        public static readonly WeaponDef Katana = new WeaponDef { id = "Katana", name = "Katana", damage = 3.5f, range = 2.2f, arc = 130f, cooldown = 0.4f, tier = 1, price = 45, color = new Color(0.8f, 0.82f, 0.88f) };
        public static readonly WeaponDef Morningstar = new WeaponDef { id = "Morningstar", name = "Morningstar", damage = 4f, range = 2.1f, arc = 140f, cooldown = 0.7f, tier = 1, price = 50, color = new Color(0.45f, 0.45f, 0.5f) };
        public static readonly WeaponDef Warhammer = new WeaponDef { id = "Warhammer", name = "Warhammer", damage = 5.5f, range = 2f, arc = 120f, cooldown = 0.95f, tier = 2, price = 65, color = new Color(0.4f, 0.4f, 0.45f) };
        public static readonly WeaponDef GreatAxe = new WeaponDef { id = "GreatAxe", name = "Great Axe", damage = 6f, range = 2.4f, arc = 150f, cooldown = 1.1f, tier = 2, price = 70, color = new Color(0.6f, 0.15f, 0.1f) };
        public static readonly WeaponDef Glaive = new WeaponDef { id = "Glaive", name = "Glaive", damage = 4f, range = 3f, arc = 90f, cooldown = 0.7f, tier = 2, price = 60, color = new Color(0.7f, 0.7f, 0.6f) };
        // Ranged: damage per projectile, range = how far it flies.
        public static readonly WeaponDef Pistol9mm = new WeaponDef { id = "Pistol9mm", name = "9mm Pistol", ranged = true, cls = WeaponClass.Gun, ammo = AmmoKind.Pistol, damage = 2f, range = 14f, cooldown = 0.3f, projectileSpeed = 34f, tier = 0, price = 30, sound = SfxId.GunPistol, color = new Color(0.2f, 0.2f, 0.22f) };
        public static readonly WeaponDef SubmachineGun = new WeaponDef { id = "SubmachineGun", name = "Submachine Gun", ranged = true, cls = WeaponClass.Gun, ammo = AmmoKind.Pistol, damage = 1.1f, range = 12f, cooldown = 0.09f, spread = 7f, projectileSpeed = 34f, tier = 1, price = 55, sound = SfxId.GunSmg, color = new Color(0.15f, 0.15f, 0.17f) };
        public static readonly WeaponDef ScopedRifle = new WeaponDef { id = "ScopedRifle", name = "Scoped Rifle", ranged = true, cls = WeaponClass.Gun, ammo = AmmoKind.Rifle, damage = 7f, range = 30f, cooldown = 1.1f, projectileSpeed = 50f, zoomBonus = 1.5f, tier = 2, price = 70, sound = SfxId.GunRifle, color = new Color(0.35f, 0.28f, 0.18f) };
        public static readonly WeaponDef DoubleBarrelShotgun = new WeaponDef { id = "DoubleBarrelShotgun", name = "Double-Barreled Shotgun", ranged = true, cls = WeaponClass.Gun, ammo = AmmoKind.Shells, pellets = 8, damage = 1.2f, range = 8f, spread = 30f, cooldown = 0.9f, projectileSpeed = 30f, tier = 1, price = 50, sound = SfxId.GunShotgun, color = new Color(0.4f, 0.25f, 0.15f) };
        public static readonly WeaponDef CombatShotgun = new WeaponDef { id = "CombatShotgun", name = "Combat Shotgun", ranged = true, cls = WeaponClass.Gun, ammo = AmmoKind.Shells, pellets = 6, damage = 1.1f, range = 9f, spread = 20f, cooldown = 0.5f, projectileSpeed = 30f, tier = 2, price = 65, sound = SfxId.GunShotgun, color = new Color(0.12f, 0.12f, 0.14f) };
        public static readonly WeaponDef RocketLauncher = new WeaponDef { id = "RocketLauncher", name = "Rocket Launcher", ranged = true, cls = WeaponClass.Launcher, ammo = AmmoKind.Rockets, damage = 4f, explodeRadius = 3.5f, explodeDamage = 8f, range = 22f, cooldown = 1.6f, projectileSpeed = 16f, tier = 2, price = 90, sound = SfxId.RocketLaunch, color = new Color(0.3f, 0.38f, 0.22f) };
        public static readonly WeaponDef Flamethrower = new WeaponDef { id = "Flamethrower", name = "Flamethrower", ranged = true, cls = WeaponClass.Flame, ammo = AmmoKind.Fuel, damage = 0.7f, range = 4.5f, arc = 40f, cooldown = 0.1f, tier = 2, price = 80, sound = SfxId.Flame, color = new Color(0.75f, 0.2f, 0.1f) };
        public static readonly WeaponDef Crossbow = new WeaponDef { id = "Crossbow", name = "Crossbow", ranged = true, cls = WeaponClass.Bow, ammo = AmmoKind.Bolts, damage = 5f, range = 22f, cooldown = 1f, projectileSpeed = 32f, tier = 1, price = 45, sound = SfxId.BowRelease, color = new Color(0.45f, 0.3f, 0.15f) };
        public static readonly WeaponDef CompositeBow = new WeaponDef { id = "CompositeBow", name = "Composite Bow", ranged = true, cls = WeaponClass.Bow, ammo = AmmoKind.Arrows, damage = 3f, range = 20f, cooldown = 0.55f, projectileSpeed = 26f, tier = 0, price = 35, sound = SfxId.BowRelease, color = new Color(0.5f, 0.32f, 0.18f) };
        public static readonly WeaponDef ThrowingKnives = new WeaponDef { id = "ThrowingKnives", name = "Throwing Knives", ranged = true, cls = WeaponClass.Thrown, ammo = AmmoKind.Knives, damage = 2.5f, range = 10f, cooldown = 0.35f, projectileSpeed = 20f, tier = 0, price = 20, sound = SfxId.Swing, color = new Color(0.7f, 0.72f, 0.75f) };
        public static readonly WeaponDef RottenAvocados = new WeaponDef { id = "RottenAvocados", name = "Rotten Avocados", ranged = true, cls = WeaponClass.Thrown, ammo = AmmoKind.Avocados, damage = 1f, explodeRadius = 2.2f, explodeDamage = 3f, range = 10f, cooldown = 0.6f, projectileSpeed = 14f, tier = 0, price = 15, sound = SfxId.Swing, color = new Color(0.3f, 0.4f, 0.12f) };

        // Crafted weapons (no price: made at a u-boat cart, also found as rare loot).
        public static readonly WeaponDef SharpenedFireAxe = new WeaponDef { id = "SharpenedFireAxe", name = "Sharpened Fire Axe", damage = 5.5f, range = 2.2f, arc = 120f, cooldown = 0.75f, tier = 2, color = new Color(0.85f, 0.15f, 0.05f) };
        public static readonly WeaponDef SharpenedCrowbar = new WeaponDef { id = "SharpenedCrowbar", name = "Sharpened Crowbar", damage = 3.5f, range = 1.9f, arc = 110f, cooldown = 0.45f, tier = 1, color = new Color(0.7f, 0.12f, 0.12f) };
        public static readonly WeaponDef RazorBat = new WeaponDef { id = "RazorBat", name = "Razor Bat", damage = 3f, range = 2.1f, arc = 140f, cooldown = 0.45f, tier = 1, color = new Color(0.65f, 0.45f, 0.25f) };
        public static readonly WeaponDef BarbedWireBat = new WeaponDef { id = "BarbedWireBat", name = "Barbed Wire Bat", damage = 3.3f, range = 2.1f, arc = 150f, cooldown = 0.5f, tier = 1, color = new Color(0.55f, 0.4f, 0.25f) };

        // Merchant-only weapons (tier 3: never dropped, never at the service desk).
        public const int MerchantTier = 3;
        public static readonly WeaponDef Chainsaw = new WeaponDef { id = "Chainsaw", name = "Chainsaw", damage = 1.2f, range = 2f, arc = 70f, cooldown = 0.08f, tier = MerchantTier, price = 110, sound = SfxId.Swing, color = new Color(0.9f, 0.55f, 0.1f) };
        public static readonly WeaponDef Machete = new WeaponDef { id = "Machete", name = "Machete", damage = 3.8f, range = 2f, arc = 120f, cooldown = 0.4f, tier = MerchantTier, price = 60, color = new Color(0.7f, 0.72f, 0.7f) };
        public static readonly WeaponDef NailGun = new WeaponDef { id = "NailGun", name = "Nail Gun", ranged = true, cls = WeaponClass.Gun, ammo = AmmoKind.Pistol, damage = 1.6f, range = 12f, cooldown = 0.15f, spread = 4f, projectileSpeed = 30f, tier = MerchantTier, price = 75, sound = SfxId.GunPistol, color = new Color(0.95f, 0.75f, 0.1f) };
        public static readonly WeaponDef HarpoonGun = new WeaponDef { id = "HarpoonGun", name = "Harpoon Gun", ranged = true, cls = WeaponClass.Bow, ammo = AmmoKind.Bolts, damage = 9f, range = 18f, cooldown = 1.6f, projectileSpeed = 24f, tier = MerchantTier, price = 95, sound = SfxId.BowRelease, color = new Color(0.25f, 0.4f, 0.5f) };

        /// <summary>Every weapon, for the loot tables, the service desk and the network (append only).</summary>
        public static readonly WeaponDef[] AllWeapons =
        {
            BoxCutter, BaseballBat, Crowbar, FireAxe, ShockRifle,
            Axe, Gladius, Katana, Morningstar, Warhammer, GreatAxe, Glaive,
            Pistol9mm, SubmachineGun, ScopedRifle, DoubleBarrelShotgun, CombatShotgun, RocketLauncher, Flamethrower, Crossbow, CompositeBow, ThrowingKnives, RottenAvocados,
            SharpenedFireAxe, SharpenedCrowbar, RazorBat, BarbedWireBat,
            Chainsaw, Machete, NailGun, HarpoonGun,
        };

        // Ammo, by AmmoKind: names, the most a crew member carries, a box's worth (desk, loot, a new gun's load).
        public static readonly string[] AmmoNames = { "", "9mm rounds", "rifle rounds", "shells", "rockets", "fuel", "arrows", "bolts", "throwing knives", "rotten avocados" };
        public static readonly int[] AmmoMax = { 0, 120, 30, 36, 6, 200, 40, 24, 16, 12 };
        public static readonly int[] AmmoPerBox = { 0, 30, 8, 12, 2, 60, 15, 8, 6, 4 };
        public const int AmmoKinds = 10;
        /// <summary>Service desk: a box for every ranged weapon you carry.</summary>
        public const int AmmoBoxPrice = 8;

        public static readonly ArmorDef SafetyVest = new ArmorDef { id = "SafetyVest", tier = 0, price = 15, name = "Safety Vest", reduction = 0.2f, color = new Color(0.9f, 0.5f, 0.1f) };
        public static readonly ArmorDef RiotArmor = new ArmorDef { id = "RiotArmor", tier = 1, price = 45, name = "Riot Armor", reduction = 0.4f, color = new Color(0.15f, 0.15f, 0.2f) };
        // New armor (Item Generator Pipeline): damage reduction and the body parts its art covers.
        public static readonly ArmorDef MotorcycleHelmet = new ArmorDef { id = "MotorcycleHelmet", name = "Motorcycle Helmet", reduction = 0.15f, covers = ArmorCover.Head, tier = 0, price = 20, color = new Color(0.15f, 0.15f, 0.2f) };
        public static readonly ArmorDef BulletproofVest = new ArmorDef { id = "BulletproofVest", name = "Bulletproof Vest", reduction = 0.3f, covers = ArmorCover.Torso, tier = 0, price = 35, color = new Color(0.2f, 0.25f, 0.2f) };
        public static readonly ArmorDef MotorcycleLeatherSuit = new ArmorDef { id = "MotorcycleLeatherSuit", name = "Motorcycle Leather Suit", reduction = 0.3f, covers = ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs, tier = 0, price = 40, color = new Color(0.1f, 0.1f, 0.1f) };
        public static readonly ArmorDef FootballGear = new ArmorDef { id = "FootballGear", name = "Football Gear", reduction = 0.3f, covers = ArmorCover.Torso | ArmorCover.Head, tier = 1, price = 40, color = new Color(0.85f, 0.85f, 0.8f) };
        public static readonly ArmorDef Breastplate = new ArmorDef { id = "Breastplate", name = "Breastplate", reduction = 0.35f, covers = ArmorCover.Torso, tier = 1, price = 45, color = new Color(0.65f, 0.65f, 0.7f) };
        public static readonly ArmorDef RoadWarrior = new ArmorDef { id = "RoadWarrior", name = "Road Warrior", reduction = 0.4f, covers = ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs, tier = 1, price = 55, color = new Color(0.4f, 0.25f, 0.15f) };
        public static readonly ArmorDef TacticalBodyArmor = new ArmorDef { id = "TacticalBodyArmor", name = "Tactical Body Armor", reduction = 0.55f, covers = ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs | ArmorCover.Head, tier = 2, price = 85, color = new Color(0.25f, 0.28f, 0.2f) };
        public static readonly ArmorDef FullPlate = new ArmorDef { id = "FullPlate", name = "Full Plate", reduction = 0.65f, covers = ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs | ArmorCover.Head, speedMultiplier = 0.85f, tier = 2, price = 95, color = new Color(0.7f, 0.72f, 0.78f) };
        public static readonly ArmorDef AlienPlating = new ArmorDef { id = "AlienPlating", tier = 2, name = "Alien Plating", reduction = 0.5f, color = new Color(0.3f, 0.8f, 0.7f) };
        /// <summary>Every armor, for the loot tables, the service desk and the network (append only).</summary>
        // Merchant-only armor.
        public static readonly ArmorDef KevlarTrenchCoat = new ArmorDef { id = "KevlarTrenchCoat", name = "Kevlar Trench Coat", reduction = 0.45f, covers = ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs, tier = 3, price = 90, color = new Color(0.25f, 0.2f, 0.15f) };
        public static readonly ArmorDef HazmatSuit = new ArmorDef { id = "HazmatSuit", name = "Hazmat Suit", reduction = 0.35f, covers = ArmorCover.Torso | ArmorCover.Arms | ArmorCover.Legs | ArmorCover.Head, tier = 3, price = 70, color = new Color(0.9f, 0.8f, 0.15f) };
        public static readonly ArmorDef[] AllArmors = { SafetyVest, RiotArmor, AlienPlating, MotorcycleHelmet, BulletproofVest, MotorcycleLeatherSuit, FootballGear, Breastplate, RoadWarrior, TacticalBodyArmor, FullPlate,
                                                        KevlarTrenchCoat, HazmatSuit };

        public static readonly EnemyDef Protester = new EnemyDef { name = "Angry Protester", health = 3, speed = 3.2f, damage = 1, attackInterval = 1.2f, storeDamage = 3, xp = 1, aggroRange = 9, lootChance = 0.25f, scale = 1f, color = new Color(0.55f, 0.35f, 0.25f) };
        public static readonly EnemyDef AlienTrooper = new EnemyDef { name = "Alien Shock Trooper", health = 5, speed = 3.6f, damage = 2, attackInterval = 1.4f, storeDamage = 6, xp = 3, aggroRange = 14, lootChance = 0.5f, scale = 1.1f, color = new Color(0.25f, 0.75f, 0.35f) };
        public static readonly EnemyDef TentacleBeast = new EnemyDef { name = "Tentacle Flesh Beast", health = 6, speed = 4.2f, damage = 2, attackInterval = 1.1f, storeDamage = 5, xp = 4, aggroRange = 14, lootChance = 0.6f, scale = 1.3f, color = new Color(0.45f, 0.15f, 0.35f), preferCustomers = true };
        public static readonly EnemyDef Zombie = new EnemyDef { name = "Frenzied Zombie", health = 2, speed = 2.8f, damage = 1, attackInterval = 1.2f, storeDamage = 3, xp = 1, aggroRange = 10, lootChance = 0.2f, scale = 1f, color = new Color(0.35f, 0.45f, 0.3f) };
        /// <summary>Hell on Earth demons: tough and hard-hitting, they hunt every crew member and customer on the map
        /// (long aggro range) and never bother with the store walls.</summary>
        public static readonly EnemyDef Demon = new EnemyDef { name = "Hellspawn Demon", health = 8, speed = 3.6f, damage = 2, attackInterval = 1.3f, storeDamage = 0, xp = 4, aggroRange = 80, lootChance = 0.5f, scale = 1.15f, color = new Color(0.6f, 0.1f, 0.06f) };
        /// <summary>Giant Worms: burst out of holes in the ground in numbers, hunt nearby crew and customers, otherwise
        /// gnaw at the store walls.</summary>
        public static readonly EnemyDef GiantWorm = new EnemyDef { name = "Giant Worm", health = 4, speed = 3f, damage = 1, attackInterval = 1.2f, storeDamage = 4, xp = 2, aggroRange = 10, lootChance = 0.3f, scale = 1.2f, color = new Color(0.55f, 0.36f, 0.3f) };
        /// <summary>Robot Uprising (work days 4 on): a tough, hard-hitting regiment that marches on the store.</summary>
        public static readonly EnemyDef SyntheticRobot = new EnemyDef { name = "Synthetic Robot", health = 10, speed = 3.4f, damage = 3, attackInterval = 1.5f, storeDamage = 8, xp = 5, aggroRange = 16, lootChance = 0.6f, scale = 1.15f, color = new Color(0.55f, 0.6f, 0.65f) };
        public static readonly EnemyDef RivalCrew = new EnemyDef { name = "Rival Store Crew", health = 4, speed = 3.8f, damage = 1, attackInterval = 1.0f, storeDamage = 4, xp = 2, aggroRange = 12, lootChance = 0.4f, scale = 1f, color = new Color(0.1f, 0.25f, 0.55f) };

        // Hired NPC crew ("staff"): bought at the service desk with the player's own salary money.
        /// <summary>Staff use crew slots from here up, so they never collide with the players' slots (0-3) or save data.</summary>
        public const int StaffSlotBase = 8;
        /// <summary>The first hire costs a full day's salary, so it can be afforded at the start of work day 2.</summary>
        public const int HireCostFirst = SalaryPerDay;
        /// <summary>Each crew member already on staff makes the next hire this much dearer.</summary>
        public const int HireCostStep = 20;
        /// <summary>Each work day after the first adds this to every hire.</summary>
        public const int HireCostPerDay = 5;
        public static int HireCost(int staffCount, int workDay = 1) { return HireCostFirst + HireCostStep * Mathf.Max(0, staffCount) + HireCostPerDay * Mathf.Max(0, workDay - 1); }
        /// <summary>A working or following staff member goes for enemies this close to them.</summary>
        public const float StaffEngageRange = 7f;
        /// <summary>A follower stops chasing an enemy that is this far from the leader.</summary>
        public const float StaffLeashRange = 12f;
        /// <summary>Gap between followers in the retinue behind the leader.</summary>
        public const float StaffFollowSpacing = 1.5f;
        /// <summary>A staff member drinks a healing item below this share of their health.</summary>
        public const float StaffHealBelow = 0.35f;
        public static readonly string[] StaffFirstNames =
        {
            "Maria", "Dev", "Tasha", "Marcus", "Priya", "Jamal", "Rosa", "Tyler", "Keiko", "Omar", "Brenda", "Luis", "Ayesha", "Cody",
            "Imani", "Gus", "Nadia", "Rick", "Mei", "Darnell", "Ines", "Walt", "Fatima", "Hector", "Lena", "Ezra", "Tamsin", "Raj",
            "Bea", "Sven", "Yolanda", "Kofi", "Gwen", "Paolo", "Hana", "Dmitri", "June", "Andre", "Sofia", "Earl", "Zara", "Theo",
            "Carmen", "Bo", "Leilani", "Victor", "Nell", "Kwame", "Ruth", "Javier", "Ana", "Floyd", "Suki", "Mateo", "Olga", "Reggie",
        };

        // Bosses (work day 3's night). Crew have 10 health: a regular hit takes a quarter, a heavy attack most of it.
        public const int BossWorkDay = 3;
        /// <summary>Seconds into the boss night before the boss arrives (after the opening events).</summary>
        public const float BossArrivalDelay = 15f;
        public const int BossLootDrops = 3;

        public static readonly EnemyDef BossTentacleBeast = new EnemyDef { name = "Colossal Tentacle Beast", health = 120, speed = 2.6f, damage = 2.5f, attackInterval = 1.6f, storeDamage = 12, xp = 30, aggroRange = 30, lootChance = 1f, scale = 1f, color = new Color(0.45f, 0.15f, 0.35f), preferCustomers = true,
            boss = new BossDef { kind = BossKind.TentacleBeast, title = "Colossal Tentacle Beast", attackName = "tentacle lash", heavyName = "tentacle storm", reach = 3.6f, recoverTime = 0.8f,
                heavyShape = BossHeavyShape.AroundSelf, heavyDamage = 6f, heavyRadius = 5.5f, heavyRange = 4.5f, heavyChargeTime = 1.8f, heavyCooldown = 9f, heavyStoreDamage = 40f,
                stunTime = 4f, vulnerableMultiplier = 2f, healthPerExtraCrew = 0.5f, standInScale = 2.6f, roar = SfxId.RoarTentacleBeast } };
        public static readonly EnemyDef BossWorm = new EnemyDef { name = "Colossal Worm", health = 110, speed = 3f, damage = 2.5f, attackInterval = 1.5f, storeDamage = 12, xp = 30, aggroRange = 30, lootChance = 1f, scale = 1f, color = new Color(0.55f, 0.36f, 0.3f),
            boss = new BossDef { kind = BossKind.Worm, title = "Colossal Worm", attackName = "lunging bite", heavyName = "eruption", reach = 3.2f, recoverTime = 0.8f,
                heavyShape = BossHeavyShape.AtTarget, heavyDamage = 7f, heavyRadius = 3.5f, heavyRange = 14f, heavyChargeTime = 2f, heavyCooldown = 9f, heavyStoreDamage = 40f,
                stunTime = 4f, vulnerableMultiplier = 2f, healthPerExtraCrew = 0.5f, standInScale = 2.6f, roar = SfxId.RoarWorm } };
        public static readonly EnemyDef BossWerewolf = new EnemyDef { name = "Giant Werewolf", health = 100, speed = 4.4f, damage = 2.5f, attackInterval = 1.1f, storeDamage = 10, xp = 30, aggroRange = 30, lootChance = 1f, scale = 1f, color = new Color(0.35f, 0.3f, 0.28f),
            boss = new BossDef { kind = BossKind.Werewolf, title = "Giant Werewolf", attackName = "claw swipe", heavyName = "pounce", reach = 2.8f, recoverTime = 0.6f,
                heavyShape = BossHeavyShape.AtTarget, heavyDamage = 6f, heavyRadius = 3f, heavyRange = 12f, heavyChargeTime = 1.4f, heavyCooldown = 7f, heavyStoreDamage = 30f,
                stunTime = 3.5f, vulnerableMultiplier = 2f, healthPerExtraCrew = 0.5f, standInScale = 2.4f, roar = SfxId.RoarWerewolf } };
        public static readonly EnemyDef BossBigfoot = new EnemyDef { name = "Bigfoot", health = 140, speed = 3.4f, damage = 3f, attackInterval = 1.5f, storeDamage = 14, xp = 30, aggroRange = 30, lootChance = 1f, scale = 1f, color = new Color(0.4f, 0.27f, 0.17f),
            boss = new BossDef { kind = BossKind.Bigfoot, title = "Bigfoot", attackName = "haymaker", heavyName = "ground pound", reach = 3f, recoverTime = 0.8f,
                heavyShape = BossHeavyShape.AroundSelf, heavyDamage = 7f, heavyRadius = 5f, heavyRange = 4f, heavyChargeTime = 1.6f, heavyCooldown = 8f, heavyStoreDamage = 45f,
                stunTime = 4f, vulnerableMultiplier = 2f, healthPerExtraCrew = 0.5f, standInScale = 2.6f, roar = SfxId.RoarBigfoot } };
        public static readonly EnemyDef BossLizard = new EnemyDef { name = "Titan Lizard", health = 150, speed = 2.8f, damage = 3f, attackInterval = 1.7f, storeDamage = 16, xp = 30, aggroRange = 30, lootChance = 1f, scale = 1f, color = new Color(0.384f, 0.384f, 0.22f),
            boss = new BossDef { kind = BossKind.Lizard, title = "Titan Lizard", attackName = "tail sweep", heavyName = "burning spit", reach = 3.6f, recoverTime = 0.9f,
                heavyShape = BossHeavyShape.Cone, heavyDamage = 8f, heavyRadius = 10f, coneAngle = 50f, heavyRange = 9f, heavyChargeTime = 2.2f, heavyCooldown = 10f, heavyStoreDamage = 50f,
                stunTime = 4.5f, vulnerableMultiplier = 2f, healthPerExtraCrew = 0.5f, standInScale = 2.8f, roar = SfxId.RoarLizard } };
        /// <summary>Indexed by <see cref="BossKind"/>.</summary>
        public static readonly EnemyDef[] Bosses = { BossTentacleBeast, BossWorm, BossWerewolf, BossBigfoot, BossLizard };
        public static EnemyDef Boss(BossKind k) { return Bosses[(int)k]; }

        /// <summary>Events the director starts on a schedule, never as a random pick (the work-day-3 boss).</summary>
        public static bool IsScriptedEvent(NightEvent e) { return e == NightEvent.BossFight || e == NightEvent.MerchantCaravan; }

        // The merchant caravan (a daytime event, work days 4 on): merchant-only gear, paid from each player's own money.
        public const int MerchantFirstDay = 4;
        /// <summary>The chance the caravan comes on an eligible work day.</summary>
        public const float MerchantChance = 0.6f;
        /// <summary>Seconds into the daytime it can arrive (it leaves at nightfall).</summary>
        public const float MerchantArriveMin = 20f, MerchantArriveMax = 50f;
        public const int MerchantOffers = 6;
        public const float MerchantReach = 2.5f;
        /// <summary>Rare everyday gear the merchant sometimes carries costs this much more than at the service desk.</summary>
        public const float MerchantMarkup = 1.5f;

        public static string EventName(NightEvent e)
        {
            switch (e)
            {
                case NightEvent.PanickedMob: return "Panicked mob rushing the store";
                case NightEvent.AlienInvasion: return "Alien invasion";
                case NightEvent.Mist: return "The mist envelopes everything outside";
                case NightEvent.ZombieOutbreak: return "Zombie outbreak";
                case NightEvent.Tornado: return "Tornado";
                case NightEvent.RivalStore: return "Fight with other grocery store";
                case NightEvent.HellOnEarth: return "Hell on Earth";
                case NightEvent.GiantWorms: return "Giant Worms";
                case NightEvent.RobotUprising: return "Robot Uprising";
                case NightEvent.BossFight: return "Boss fight";
                case NightEvent.MerchantCaravan: return "Merchant caravan";
            }
            return e.ToString();
        }

        /// <summary>Short banner title for the top-centre event banner (Style Guide Agent item h).</summary>
        public static string EventTitle(NightEvent e)
        {
            switch (e)
            {
                case NightEvent.PanickedMob: return "PANICKED MOB";
                case NightEvent.AlienInvasion: return "ALIEN INVASION";
                case NightEvent.Mist: return "THE MIST";
                case NightEvent.ZombieOutbreak: return "ZOMBIE OUTBREAK";
                case NightEvent.Tornado: return "EF4 TORNADO";
                case NightEvent.RivalStore: return "GROCERY WAR";
                case NightEvent.HellOnEarth: return "HELL ON EARTH";
                case NightEvent.GiantWorms: return "GIANT WORMS";
                case NightEvent.RobotUprising: return "ROBOT UPRISING";
                case NightEvent.MerchantCaravan: return "MERCHANT CARAVAN";
                case NightEvent.BossFight:
                    EnemyDef boss = Enemy.CurrentBossDef;
                    return boss != null ? Enemy.BossBannerTitle(boss) : "BOSS FIGHT";
            }
            return e.ToString().ToUpperInvariant();
        }

        /// <summary>
        /// The flavour line shown in quotation marks above the hotbar while an event runs (Style Guide Agent item i).
        /// Each event has its own narrative voice; the mist line is the one the Studio Director wrote.
        /// </summary>
        public static string EventDescription(NightEvent e)
        {
            switch (e)
            {
                case NightEvent.PanickedMob: return "“They heard we still had bread. Now the whole town wants in, and nobody's waiting in line...”";
                case NightEvent.AlienInvasion: return "“Lights over the parking lot. Whatever they came shopping for, it isn't groceries...”";
                case NightEvent.Mist: return "“The fog has teeth tonight. Keep the doors closed...”";
                case NightEvent.ZombieOutbreak: return "“The regulars are back, and they're hungrier than ever. Check every face before you ring them up...”";
                case NightEvent.Tornado: return "“The sky's gone green and the sirens won't stop. Grab something heavy and hold on...”";
                case NightEvent.RivalStore: return "“Value Barn's night shift rolled up in vans. This town only needs one grocery store...”";
                case NightEvent.HellOnEarth: return "“A portal to hell opens and demons spill forth...”";
                case NightEvent.GiantWorms: return "“Creeping out of the ground, ancient giant worms hunger for human flesh...”";
                case NightEvent.RobotUprising: return "“A regimented robotic army appears on the horizon. The time of humanity has come to an end...”";
                case NightEvent.BossFight: return "“Something enormous is coming for the store. The ground shakes with every step it takes...”";
                case NightEvent.MerchantCaravan: return "“A painted caravan rattles into the parking lot. Its owner swears every blade is one of a kind...”";
            }
            return "";
        }

        /// <summary>The work days (1-<see cref="WorkDayCount"/>, both inclusive) a night event can happen on
        /// (NightEventStats.csv, Work Day column).</summary>
        public static void EventWorkDays(NightEvent e, out int first, out int last)
        {
            switch (e)
            {
                case NightEvent.AlienInvasion:
                case NightEvent.Mist:
                case NightEvent.HellOnEarth: first = 2; last = WorkDayCount; return;
                case NightEvent.RobotUprising: first = 4; last = WorkDayCount; return;
                case NightEvent.BossFight: first = BossWorkDay; last = WorkDayCount; return; // boss nights: days 3, 6, 9 and 10 (Difficulty.BossesOn)
                case NightEvent.MerchantCaravan: first = MerchantFirstDay; last = WorkDayCount; return;
                default: first = 1; last = 3; return; // panicked mob, zombies, tornado, rival store, giant worms
            }
        }

        /// <summary>True if the event can happen on this work day.</summary>
        public static bool EventOnDay(NightEvent e, int workDay)
        {
            int first, last;
            EventWorkDays(e, out first, out last);
            return workDay >= first && workDay <= last;
        }

        public static bool CanHit(Team attacker, Team target)
        {
            switch (attacker)
            {
                case Team.Crew: return target == Team.Enemy || target == Team.Neutral;
                case Team.Enemy: return target == Team.Crew || target == Team.Customer;
            }
            return false;
        }
    }
}
