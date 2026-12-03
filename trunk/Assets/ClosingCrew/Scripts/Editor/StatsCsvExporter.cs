using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Rewrites the stats CSVs in the repo's Documentation folder (next to trunk/) from the live definitions in
    /// <see cref="GameConfig"/>: every static EnemyDef, WeaponDef, ArmorDef and ProductDef field becomes a row (found by
    /// reflection, so new definitions show up without touching this file), plus the crew level-progression table and
    /// one row per <see cref="NightEvent"/> (its numbers come from the event classes' constants).
    /// The descriptive columns (events, behaviour, how to get an item, notes) come from the tables below; a new
    /// definition gets blank cells there until it is added.
    /// Batch mode: Unity.exe -batchmode -quit -projectPath trunk -executeMethod ClosingCrew.EditorTools.StatsCsvExporter.ExportAll
    /// </summary>
    public static class StatsCsvExporter
    {
        /// <summary>Crew levels listed in CrewStats.csv (there is no level cap).</summary>
        public const int CrewLevelsListed = 10;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [MenuItem("Closing Crew/Export Stats CSVs", false, 60)]
        public static void ExportMenu()
        {
            string dir = ExportAll();
            EditorUtility.RevealInFinder(Path.Combine(dir, "EnemyStats.csv"));
        }

        /// <summary>Writes all ten CSVs and returns the Documentation folder.</summary>
        public static string ExportAll()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Documentation"));
            Directory.CreateDirectory(dir);
            Write(dir, "EnemyStats.csv", Enemies());
            Write(dir, "WeaponStats.csv", Weapons());
            Write(dir, "ArmorStats.csv", Armor());
            Write(dir, "ProductStats.csv", Products());
            Write(dir, "CrewStats.csv", Crew());
            Write(dir, "NightEventStats.csv", NightEvents());
            Write(dir, "CustomerStats.csv", Customers());
            Write(dir, "StoreStats.csv", Store());
            Write(dir, "LootStats.csv", Loot());
            Write(dir, "TaskStats.csv", Tasks());
            Debug.Log("Stats CSVs written to " + dir);
            return dir;
        }

        // ---------------------------------------------------------------- enemies

        class EnemyNotes { public string evt, count, behavior; }

        const string Hunter = "Hunts nearby crew/customers; otherwise attacks store walls";

        static Dictionary<string, EnemyNotes> EnemyInfo()
        {
            return new Dictionary<string, EnemyNotes>
            {
                { "Protester", new EnemyNotes { evt = "Panicked Mob", count = Range(GameConfig.MobMin, GameConfig.MobMax), behavior = Hunter } },
                { "RivalCrew", new EnemyNotes { evt = "Rival Store", count = Range(GameConfig.RivalMin, GameConfig.RivalMax) + " (" + GameConfig.RivalVans + " vans)", behavior = Hunter } },
                { "Zombie", new EnemyNotes { evt = "Zombie Outbreak", count = Range(GameConfig.ZombieMin, GameConfig.ZombieMax), behavior = Hunter } },
                { "AlienTrooper", new EnemyNotes { evt = "Alien Invasion", count = Range(GameConfig.AlienTrooperMin, GameConfig.AlienTrooperMax) + " (dropped by ship)", behavior = Hunter } },
                { "TentacleBeast", new EnemyNotes { evt = "Mist", count = Range(GameConfig.BeastMin, GameConfig.BeastMax), behavior = "Hunts customers first, then crew; otherwise attacks the store walls" } },
                { "Demon", new EnemyNotes { evt = "Hell on Earth", count = Range(GameConfig.DemonMin, GameConfig.DemonMax) + " (1-" + GameConfig.HellPortalsMax + " portals)", behavior = "Hunts every crew member/customer on the map; never attacks store" } },
                { "GiantWorm", new EnemyNotes { evt = "Giant Worms", count = Range(GameConfig.WormMin, GameConfig.WormMax) + " (1-" + GameConfig.WormHolesMax + " holes)", behavior = Hunter } },
                { "SyntheticRobot", new EnemyNotes { evt = "Robot Uprising", count = Range(GameConfig.RobotMin, GameConfig.RobotMax), behavior = Hunter } },
                { "BossTentacleBeast", BossNotes(GameConfig.BossTentacleBeast) },
                { "BossWorm", BossNotes(GameConfig.BossWorm) },
                { "BossWerewolf", BossNotes(GameConfig.BossWerewolf) },
                { "BossBigfoot", BossNotes(GameConfig.BossBigfoot) },
                { "BossLizard", BossNotes(GameConfig.BossLizard) },
            };
        }

        static EnemyNotes BossNotes(EnemyDef d)
        {
            BossDef b = d.boss;
            string zone = b.heavyShape == BossHeavyShape.Cone ? N(b.heavyRadius) + "-long " + N(b.coneAngle) + " deg cone"
                        : b.heavyShape == BossHeavyShape.AtTarget ? "radius " + N(b.heavyRadius) + " where its target stood (range " + N(b.heavyRange) + ")"
                        : "radius " + N(b.heavyRadius) + " around itself";
            return new EnemyNotes
            {
                evt = "Boss fight (work day " + GameConfig.BossWorkDay + ")",
                count = "1 (1 of 5 rolled)",
                behavior = "Boss: " + b.attackName + " (reach " + N(b.reach) + ", then planted " + N(b.recoverTime) + " s); " + b.heavyName + " charges " + N(b.heavyChargeTime)
                    + " s, " + N(b.heavyDamage) + " damage in a " + zone + ", every " + N(b.heavyCooldown) + " s; then stunned " + N(b.stunTime) + " s taking x" + N(b.vulnerableMultiplier)
                    + " damage; health +" + F(b.healthPerExtraCrew * 100f, "0") + "% per extra crew member",
            };
        }

        static List<string[]> Enemies()
        {
            Dictionary<string, EnemyNotes> info = EnemyInfo();
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            var rows = new List<string[]>();
            rows.Add(new[] { "Enemy ID", "Name", "Night Event", "Spawn Count", "Behavior", "Health", "Move Speed", "Damage", "Attack Interval (s)", "Damage per Second", "Store Damage per Hit", "XP", "Aggro Range", "Loot Chance", "Scale", "Color (hex)", "Prefab Variants", "Random Look per Spawn" });
            foreach (KeyValuePair<string, EnemyDef> d in Defs<EnemyDef>())
            {
                EnemyDef e = d.Value;
                EnemyNotes n;
                info.TryGetValue(d.Key, out n);
                GameObject[] prefabs = set != null ? set.For(e) : null;
                rows.Add(new[]
                {
                    d.Key, e.name, n != null ? n.evt : "", n != null ? n.count : "", n != null ? n.behavior : "",
                    N(e.health), N(e.speed), N(e.damage), F(e.attackInterval, "0.##"), F(e.attackInterval > 0f ? e.damage / e.attackInterval : 0f, "0.##"), // no trailing zeros (Studio Director, e3bdba84)
                    N(e.storeDamage), e.xp.ToString(Inv), N(e.aggroRange), F(e.lootChance, "0.##"), N(e.scale), Hex(e.color),
                    (prefabs != null ? prefabs.Length : 0).ToString(Inv), YesNo(EnemyPrefabSet.RandomizesLook(e)),
                });
            }
            return rows;
        }

        // ---------------------------------------------------------------- weapons

        static List<string[]> Weapons()
        {
            const string meleeDrop = "Enemy loot drop (any enemy except Alien Shock Trooper)";
            var notes = new Dictionary<string, string>
            {
                { "BoxCutter", "Fallback when no other weapon is held" },
                { "ShockRifle", "Fires a projectile; range = max travel distance" },
            };
            var rows = new List<string[]>();
            rows.Add(new[] { "Weapon ID", "Name", "Type", "Damage per Hit", "Range", "Swing Arc (deg)", "Cooldown (s)", "Damage per Second", "Projectile Speed", "Color (hex)", "How Obtained", "Notes" });
            List<KeyValuePair<string, WeaponDef>> defs = Defs<WeaponDef>();
            // Superlatives among the melee weapons, as in the hand-written notes.
            WeaponDef widest = null, hardest = null;
            foreach (KeyValuePair<string, WeaponDef> d in defs)
            {
                if (d.Value.ranged) continue;
                if (widest == null || d.Value.arc > widest.arc) widest = d.Value;
                if (hardest == null || d.Value.damage > hardest.damage) hardest = d.Value;
            }
            foreach (KeyValuePair<string, WeaponDef> d in defs)
            {
                WeaponDef w = d.Value;
                string how = w == GameConfig.BoxCutter ? "Starting weapon (every crew member)"
                    : w == GameConfig.ShockRifle ? "Alien Shock Trooper loot drop"
                    : System.Array.IndexOf(GameConfig.MeleeDrops, w) >= 0 ? meleeDrop : "";
                string note;
                notes.TryGetValue(d.Key, out note);
                if (string.IsNullOrEmpty(note)) note = w == hardest ? "Highest damage per hit" : w == widest ? "Widest arc" : "";
                rows.Add(new[]
                {
                    d.Key, w.name, w.ranged ? "Ranged" : "Melee", N(w.damage), N(w.range), N(w.arc), N(w.cooldown),
                    F(w.cooldown > 0f ? w.damage / w.cooldown : 0f, "0.00"), w.ranged ? N(GameConfig.ProjectileSpeed) : "",
                    Hex(w.color), how, note,
                });
            }
            // Thrown flammable products (Vodka) work as a weapon though they are products.
            foreach (KeyValuePair<string, ProductDef> d in Defs<ProductDef>())
            {
                ProductDef p = d.Value;
                if (!p.throwable || !p.flammable) continue;
                rows.Add(new[]
                {
                    d.Key + "Firebomb", p.name + " (thrown)", "Thrown (fire area)",
                    N(GameConfig.FireDamagePerSecond) + " per second (" + N(GameConfig.FireDamagePerSecond * GameConfig.FireDuration) + " total over " + N(GameConfig.FireDuration) + " s)",
                    N(GameConfig.ThrowMinRange) + "-" + N(GameConfig.ThrowRange) + " (throw distance)", "", "", N(GameConfig.FireDamagePerSecond), N(GameConfig.ThrowSpeed),
                    Hex(p.color), p.name + " product (e.g. from an enemy loot drop); hold item key " + N(GameConfig.ThrowHoldTime) + " s to throw",
                    "Leaves a fire patch of radius " + N(GameConfig.FireRadius) + " for " + N(GameConfig.FireDuration) + " s; damage ticks every " + N(GameConfig.FireTick) + " s; tap to drink instead",
                });
            }
            return rows;
        }

        // ---------------------------------------------------------------- armor

        static List<string[]> Armor()
        {
            // LootDrop.Roll: aliens always drop Alien Plating; other enemies a vest 60% of the time, else riot armor.
            var how = new Dictionary<string, string>
            {
                { "SafetyVest", "Enemy loot drop (common tier); service desk armor of the day" },
                { "RiotArmor", "Enemy loot drop (uncommon tier); service desk armor of the day" },
                { "AlienPlating", "Alien Shock Trooper loot drop (every armor drop)" },
            };
            var rows = new List<string[]>();
            rows.Add(new[] { "Armor ID", "Name", "Damage Reduction", "Damage Taken", "Hit from 1-Damage Enemy", "Hit from 2-Damage Enemy", "Color (hex)", "How Obtained", "Notes" });
            foreach (KeyValuePair<string, ArmorDef> d in Defs<ArmorDef>())
            {
                ArmorDef a = d.Value;
                float taken = 1f - Mathf.Clamp01(a.reduction);
                string h;
                how.TryGetValue(d.Key, out h);
                // Every armor has its own gear sprite on the crew body (Item Pipeline gear_<ID>, CrewBody.ApplyGear).
                bool vest = a.name.Contains("Vest");
                string note = vest ? "Uses the vest model on the crew body"
                    : d.Key == "RiotArmor" ? "Uses the riot armor model on the crew body"
                    : "Uses its own teal alien plate model on the crew body";
                rows.Add(new[] { d.Key, a.name, Pct(a.reduction), Pct(taken), F(taken, "0.0#"), F(2f * taken, "0.0#"), Hex(a.color), h ?? "", note });
            }
            return rows;
        }

        // ---------------------------------------------------------------- products

        static List<string[]> Products()
        {
            var rows = new List<string[]>();
            rows.Add(new[] { "Product ID", "Name", "Category", "Price ($)", "Heal (HP)", "Temp HP", "Temp HP Duration (s)", "Speed Bonus", "Speed Bonus Duration (s)", "Liquor (ID check)", "Throwable", "Flammable", "Color (hex)", "Notes" });
            List<KeyValuePair<string, ProductDef>> defs = Defs<ProductDef>();
            ProductDef biggestHeal = null;
            foreach (KeyValuePair<string, ProductDef> d in defs) if (biggestHeal == null || d.Value.heal > biggestHeal.heal) biggestHeal = d.Value;
            foreach (KeyValuePair<string, ProductDef> d in defs)
            {
                ProductDef p = d.Value;
                string category = p.liquor ? "Liquor" : p.name.Contains("Drink") ? "Drink" : "Food";
                string note = p.throwable
                    ? "Tap the item key to drink; hold " + N(GameConfig.ThrowHoldTime) + " s to throw" + (p.flammable ? " a firebomb (see WeaponStats.csv)" : "")
                    : p == biggestHeal ? "Biggest heal" : "";
                rows.Add(new[]
                {
                    d.Key, p.name, category, p.price.ToString(Inv), N(p.heal), N(p.tempHealth), N(p.tempDuration), Pct(p.speedBonus), N(p.speedDuration),
                    YesNo(p.liquor), YesNo(p.throwable), YesNo(p.flammable), Hex(p.color), note,
                });
            }
            return rows;
        }

        // ---------------------------------------------------------------- crew

        static List<string[]> Crew()
        {
            var rows = new List<string[]>();
            rows.Add(new[] { "Level", "XP to Next Level", "Total XP to Reach", "Max Health", "Walk Speed", "Fast Walk Speed", "Dodge Distance", "Dodge Duration (s)", "Dodge Cooldown (s)", "Dodge Stamina Cost", "Max Stamina", "Stamina Drain per Second (fast walk)", "Stamina Recovery per Second", "Item Slots", "Starting Weapon", "Starting Armor", "Salary per Day ($)" });
            int total = 0;
            for (int level = 1; level <= CrewLevelsListed; level++)
            {
                float health = GameConfig.CrewBaseHealth + GameConfig.LevelUpHealth * (level - 1);
                float walk = GameConfig.CrewBaseSpeed + GameConfig.LevelUpSpeed * (level - 1);
                float sprint = walk * GameConfig.CrewSprintSpeed / GameConfig.CrewBaseSpeed;
                float dodge = walk * GameConfig.DodgeSpeedMultiplier * GameConfig.DodgeDuration;
                rows.Add(new[]
                {
                    level.ToString(Inv), GameConfig.XpToNext(level).ToString(Inv), total.ToString(Inv), N(health),
                    F(walk, "0.00"), F(sprint, "0.00"), F(dodge, "0.00"), N(GameConfig.DodgeDuration), N(GameConfig.DodgeCooldown),
                    N(GameConfig.DodgeStaminaCost), N(GameConfig.CrewMaxStamina), N(GameConfig.StaminaDrainPerSecond), N(GameConfig.StaminaRecoverPerSecond),
                    GameConfig.CrewItemSlots.ToString(Inv), GameConfig.BoxCutter.name, "None", GameConfig.SalaryPerDay.ToString(Inv),
                });
                total += GameConfig.XpToNext(level);
            }
            return rows;
        }

        // ---------------------------------------------------------------- night events

        static List<string[]> NightEvents()
        {
            string scheduling = "Random pick: " + Range(EventDirector.OpeningEventsMin, EventDirector.OpeningEventsMax) + " when night falls, +1 more "
                + N(EventDirector.EscalationDelay) + " s into the night; never the same event twice a night; at most " + EventDirector.MaxEnemies + " enemies alive at once";
            string mapEdge = " s at a map-edge point (a new point every " + EventDirector.HordeEdgeGroup + ")";
            var rows = new List<string[]>();
            rows.Add(new[] { "Event ID", "Name", "Banner Title", "Enemies", "Enemy Count", "Spawn Pacing", "Hazard", "Work Day", "Duration", "Other Effects", "Scheduling", "Flavor Text" });
            foreach (NightEvent e in System.Enum.GetValues(typeof(NightEvent)))
            {
                string enemies = "None", count = "", pacing = "", hazard = "", duration = "Rest of the night", other = "";
                switch (e)
                {
                    case NightEvent.PanickedMob:
                        enemies = GameConfig.Protester.name;
                        count = Range(GameConfig.MobMin, GameConfig.MobMax);
                        pacing = "One every " + N(EventDirector.MobSpawnInterval) + mapEdge;
                        break;
                    case NightEvent.ZombieOutbreak:
                        enemies = GameConfig.Zombie.name;
                        count = Range(GameConfig.ZombieMin, GameConfig.ZombieMax);
                        pacing = "One every " + N(EventDirector.ZombieSpawnInterval) + mapEdge;
                        break;
                    case NightEvent.RivalStore:
                        enemies = GameConfig.RivalCrew.name;
                        count = Range(GameConfig.RivalMin, GameConfig.RivalMax) + " (" + GameConfig.RivalVans + " vans)";
                        pacing = "Vans arrive one after another; one rival every " + N(EventDirector.RivalSpawnInterval) + " s beside the van";
                        other = "Rival vans park near the map edge";
                        break;
                    case NightEvent.Mist:
                        enemies = GameConfig.TentacleBeast.name;
                        count = Range(GameConfig.BeastMin, GameConfig.BeastMax);
                        pacing = "All at once at ambush points outside the store";
                        other = "Fog fades in over " + N(MistVolume.FadeInSeconds) + " s and clears within " + N(MistVolume.RevealRadius) + " of each local player; beasts come out of it hunting";
                        break;
                    case NightEvent.AlienInvasion:
                        enemies = GameConfig.AlienTrooper.name;
                        count = Range(GameConfig.AlienTrooperMin, GameConfig.AlienTrooperMax);
                        pacing = "Ship drops 1-" + AlienShip.MaxTroopersPerDrop + " troopers after " + N(AlienShip.FirstDropDelay) + " s, then every " + N(AlienShip.DropInterval) + " s";
                        hazard = "Tractor beam (radius " + N(AlienShip.BeamRadius) + ") abducts customers under the ship";
                        duration = "Ship leaves " + N(AlienShip.LingerAfterDrops) + " s after its last drop; troopers stay";
                        other = "Ship flies between random waypoints at speed " + N(AlienShip.FlySpeed);
                        break;
                    case NightEvent.Tornado:
                        hazard = N(Tornado.TickDamage) + " damage every " + N(Tornado.TickInterval) + " s to everyone within radius " + N(Tornado.Radius)
                            + " (crew, customers and enemies); " + N(Tornado.StoreDamagePerSecond) + " store damage per second while over the store";
                        duration = N(Tornado.Lifetime) + " s, then it leaves the map";
                        other = "Moves between random waypoints at speed " + N(Tornado.Speed);
                        break;
                    case NightEvent.HellOnEarth:
                        enemies = GameConfig.Demon.name;
                        count = Range(GameConfig.DemonMin, GameConfig.DemonMax) + " (1-" + GameConfig.HellPortalsMax + " portals)";
                        pacing = "Portals open " + N(EventDirector.PortalGapMin) + "-" + N(EventDirector.PortalGapMax) + " s apart; each opens over "
                            + N(HellPortal.OpenTime) + " s and releases a demon every " + N(HellPortal.SpawnInterval) + " s";
                        duration = "Each portal closes " + N(HellPortal.LingerTime) + " s after its last demon (closing takes " + N(HellPortal.CloseTime) + " s); demons stay";
                        other = "Fiery portals of radius " + N(HellPortal.Radius) + " in the ground outside the store";
                        break;
                    case NightEvent.GiantWorms:
                        enemies = GameConfig.GiantWorm.name;
                        count = Range(GameConfig.WormMin, GameConfig.WormMax);
                        pacing = "Holes open in the ground " + N(EventDirector.WormHoleGapMin) + "-" + N(EventDirector.WormHoleGapMax) + " s apart; each opens over "
                            + N(WormHole.OpenTime) + " s and releases a giant worm every " + N(WormHole.SpawnInterval) + " s";
                        duration = "Each hole in the earth closes " + N(WormHole.LingerTime) + " s after its last giant worm (closing takes " + N(WormHole.CloseTime) + " s); giant worms stay";
                        break;
                    case NightEvent.RobotUprising:
                        enemies = GameConfig.SyntheticRobot.name;
                        count = Range(GameConfig.RobotMin, GameConfig.RobotMax);
                        pacing = "All at once at ambush points outside the store";
                        break;
                    case NightEvent.MerchantCaravan:
                        count = GameConfig.MerchantOffers + " offers";
                        pacing = "Daytime: arrives " + N(GameConfig.MerchantArriveMin) + "-" + N(GameConfig.MerchantArriveMax) + " s into the day (" + Pct(GameConfig.MerchantChance) + " of eligible days)";
                        duration = "Until nightfall";
                        other = "A caravan in the parking lot sells merchant-only weapons, armor and items (and rare gear at x" + N(GameConfig.MerchantMarkup) + "); paid from each player's own money";
                        break;
                    case NightEvent.BossFight:
                        List<string> names = new List<string>();
                        foreach (EnemyDef b in GameConfig.Bosses) names.Add(b.name);
                        enemies = string.Join(" / ", names);
                        count = "1 (rolled at random)";
                        pacing = "Walks in from a map-edge point " + N(GameConfig.BossArrivalDelay) + " s into the night";
                        other = "Its own roar plays with the alarm; health bar under the banner; drops " + GameConfig.BossLootDrops + " loot";
                        break;
                }
                int firstDay, lastDay;
                GameConfig.EventWorkDays(e, out firstDay, out lastDay);
                string when = e == NightEvent.BossFight ? "Every work day " + GameConfig.BossWorkDay + " night, " + N(GameConfig.BossArrivalDelay) + " s in (not a random pick)"
                            : e == NightEvent.MerchantCaravan ? "Daytime, work days " + GameConfig.MerchantFirstDay + "-" + GameConfig.WorkDayCount + " (not a random pick)" : scheduling;
                rows.Add(new[] { e.ToString(), GameConfig.EventName(e), GameConfig.EventTitle(e), enemies, count, pacing, hazard, Range(firstDay, lastDay), duration, other, when, GameConfig.EventDescription(e) });
            }
            return rows;
        }

        // ---------------------------------------------------------------- customers

        /// <summary>There is one kind of customer, so this is a stat / value table rather than one row per type.</summary>
        static List<string[]> Customers()
        {
            var rows = new List<string[]>();
            rows.Add(new[] { "Stat", "Value", "Unit", "Notes" });
            rows.Add(new[] { "Health", N(Customer.MaxHealth), "HP", "Enemies attack customers (they prefer crew); crew attacks can't hit them; the tornado can" });
            rows.Add(new[] { "Move Speed", N(Customer.SpeedMin) + "-" + N(Customer.SpeedMax), "units/s", "Rolled per customer" });
            rows.Add(new[] { "Max Customers at Once", GameConfig.MaxCustomers.ToString(Inv), "customers", "" });
            rows.Add(new[] { "First Customer", N(GameConfig.FirstCustomerDelay), "s", "After the work day starts" });
            rows.Add(new[] { "Spawn Interval", N(GameConfig.CustomerSpawnIntervalMin) + "-" + N(GameConfig.CustomerSpawnIntervalMax), "s", "Day and night; no new customers once closing starts" });
            rows.Add(new[] { "Shelves Visited", Range(Customer.ShelvesMin, Customer.ShelvesMax), "shelves", "Per trip" });
            rows.Add(new[] { "Picking Time", N(Customer.PickTime), "s", "At each shelf" });
            rows.Add(new[] { "Items Taken per Shelf", Range(Customer.ItemsPerShelfMin, Customer.ItemsPerShelfMax), "items", "Fewer if the shelf runs out" });
            rows.Add(new[] { "Help Request Chance", Pct(Customer.HelpChance), "", "When a shelf they reach is empty; starts an Assist Customer task" });
            rows.Add(new[] { "Help Wait", N(Customer.HelpWait), "s", "Then they give up and check out with what they have" });
            rows.Add(new[] { "Assist Time", N(AssistTask.AssistTime), "s", "Crew task; adds one random product to the basket" });
            rows.Add(new[] { "Max Empty Shelves", Customer.MaxEmptyShelves.ToString(Inv), "shelves", "They stop shopping after this many empty shelves" });
            rows.Add(new[] { "Checkout Time", N(CheckoutLane.CheckoutTime), "s", "Crew task at a register; customers queue at the shortest lane" });
            rows.Add(new[] { "Checkout Time with Liquor", N(CheckoutLane.LiquorCheckoutTime), "s", "ID check for liquor products (ProductStats.csv)" });
            rows.Add(new[] { "Payment", "Basket total", "$", "Sum of product prices (ProductStats.csv); counts toward the day's sales goal" });
            rows.Add(new[] { "Leaves Empty-Handed", "No items", "", "A customer with an empty basket walks out without paying" });
            rows.Add(new[] { "Closing Behavior", "Stop shopping", "", "When closing starts they head straight to checkout" });
            rows.Add(new[] { "Alien Abduction", "Radius " + N(AlienShip.BeamRadius), "units", "The alien ship's tractor beam takes customers (and their basket) away" });
            return rows;
        }

        // ---------------------------------------------------------------- store and shelves

        /// <summary>One stat / value table for the store: building, day, economy, delivery, shelves, carts, tasks, closing.</summary>
        static List<string[]> Store()
        {
            var rows = new List<string[]>();
            rows.Add(new[] { "Category", "Stat", "Value", "Unit", "Notes" });
            System.Action<string, string, string, string, string> add = (c, s, v, u, n) => rows.Add(new[] { c, s, v, u, n });

            // Building
            add("Store Building", "Max Health", N(GameConfig.StoreMaxHealth), "HP", "Enemies hit it when no crew or customer is in range (see EnemyStats.csv); the tornado too");
            add("Store Building", "Damage States", StoreStructure.DamageStates.ToString(Inv), "states", "One every " + N(StoreStructure.HealthPerState) + " HP lost; walls scorch and crack; at 0 HP the store collapses");
            add("Store Building", "Repair", "Sales surplus", "HP", "On a won day that met the sales goal, every $ over the goal repairs 1 HP and goes to store funds");

            // Work day
            add("Work Day", "Work Day Length", N(GameConfig.WorkDayLength), "s", "Start countdown " + N(GameConfig.StartCountdown) + " s before the clock runs");
            add("Work Day", "Daytime", "0-" + N(GameConfig.DaytimeLength), "s", "Customers shop; the truck delivers");
            add("Work Day", "Nighttime", N(GameConfig.DaytimeLength) + "-" + N(GameConfig.ClosingStart), "s", "Night events start (see NightEventStats.csv)");
            add("Work Day", "Closing", N(GameConfig.ClosingStart) + "-" + N(GameConfig.WorkDayLength), "s", "Closing tasks appear; no new customers");
            add("Work Day", "Work Days per Run", GameConfig.WorkDayCount.ToString(Inv), "days", "Winning a day moves to the next day's team huddle (every task reset; store damage, crew levels and gear carry over); losing restarts at day 1");
            add("Work Day", "Day Transition", N(GameConfig.DayFadeOutSeconds) + " + " + N(GameConfig.DayFadeInSeconds), "s", "Fade to black, then fade in while the lighting blends from closing to day over " + N(GameConfig.DawnBlendSeconds) + " s");

            // Economy
            add("Economy", "Sales Goal", GameConfig.SalesGoalFirstDay.ToString(Inv), "$", "Work day 1; +$" + GameConfig.SalesGoalStep + " each later work day. Customer checkouts and crew purchases count");
            add("Economy", "Salary per Day", GameConfig.SalaryPerDay.ToString(Inv), "$", "To each crew member alive at the end of a won day");
            add("Economy", "Max Money", GameConfig.MaxMoney.ToString(Inv), "$", "Per crew member");

            // Delivery and stocking
            int units = GameConfig.PalletCount * GameConfig.BoxesPerPallet * GameConfig.UnitsPerBox;
            add("Delivery & Stocking", "Truck Arrival", N(GameConfig.TruckArrival), "s", "Into the work day; drives at speed " + N(Truck.Speed));
            add("Delivery & Stocking", "Pallets per Truck", GameConfig.PalletCount.ToString(Inv), "pallets", "");
            add("Delivery & Stocking", "Hits to Break a Pallet", ProductPallet.HitsToBreak.ToString(Inv), "hits", "Any crew weapon");
            add("Delivery & Stocking", "Boxes per Pallet", GameConfig.BoxesPerPallet.ToString(Inv), "boxes", "");
            add("Delivery & Stocking", "Units per Box", GameConfig.UnitsPerBox.ToString(Inv), "units", "");
            add("Delivery & Stocking", "Units per Delivery", units.ToString(Inv), "units", "Pallets x boxes x units");
            add("Delivery & Stocking", "Box Handling", "Stage, hit, unload, hit", "", "Place a box on a shelf, hit it to open, stand at the shelf to unload, hit the empty box to flatten it into cardboard");

            // Shelves
            add("Shelves", "Shelf Capacity", GameConfig.ContainerCapacity.ToString(Inv), "units", (GameConfig.ContainerCapacity / GameConfig.UnitsPerBox) + " boxes fill a shelf; customers take a random product from its list");
            add("Shelves", "Box Slots per Shelf", "2", "boxes", "Staging spots beside each shelf");
            foreach (KeyValuePair<string, ShelfDef> d in Defs<ShelfDef>())
            {
                var names = new List<string>();
                foreach (ProductDef p in d.Value.products) names.Add(p.name);
                add("Shelves", d.Value.name, string.Join(", ", names.ToArray()), "products", "");
            }

            // Carts
            add("Carts", "Stray Carts", (GameConfig.CartCount + GameConfig.ExtraLotCarts).ToString(Inv), "carts", GameConfig.CartCount + " in front of the store + " + GameConfig.ExtraLotCarts + " at random spots in the lot");
            add("Carts", "Carts to Collect", GameConfig.CartsToCollect.ToString(Inv), "carts", "Pushed into any corral (radius " + N(ShoppingCart.CorralRadius) + ")");
            add("Carts", "Box Capacity", ShoppingCart.Capacity.ToString(Inv), "boxes", "Load from within " + N(ShoppingCart.LoadRadius));
            add("Carts", "Cardboard Capacity", ShoppingCart.CardboardCapacity.ToString(Inv), "sheets", "Lower shelf; flattened boxes within " + N(ShoppingCart.CardboardReach) + " land on it");
            add("Carts", "Push Speed", "-10%", "", "Crew move speed while pushing a cart (also while carrying a box)");

            // Crew tasks
            add("Crew Tasks", "Unload Box onto Shelf", N(GameConfig.ShelfUnloadTime), "s", "Per open box: +" + GameConfig.UnitsPerBox + " units");
            add("Crew Tasks", "Checkout Customer", N(CheckoutLane.CheckoutTime) + " / " + N(CheckoutLane.LiquorCheckoutTime), "s", "Second time with liquor (ID check); see CustomerStats.csv");
            add("Crew Tasks", "Assist Customer", N(AssistTask.AssistTime), "s", "When a customer asks for help");
            var pool = new List<string>();
            for (int i = 0; i < GameConfig.ExpiredProductPool && i < GameConfig.AllProducts.Length; i++) pool.Add(GameConfig.AllProducts[i].name);
            add("Crew Tasks", "Share Expired Products", N(GameConfig.ExpiredProductsTime), "s", "Any time; gives the crew member a free random " + string.Join(" / ", pool.ToArray()));
            add("Crew Tasks", "Bale Cardboard", N(GameConfig.BalerTime), "s", "Bales all the cardboard dropped at the baler");
            add("Crew Tasks", "Mop Floor", N(GameConfig.MopTime), "s", "Closing; one per spill");
            add("Crew Tasks", "Clean Bathroom", N(GameConfig.BathroomTime), "s", "Closing; one per restroom");
            add("Crew Tasks", "Face Products", N(GameConfig.FaceProductsTime), "s", "Closing; one per shelf");
            add("Crew Tasks", "Buy Product", "Instant", "", "At the service desk with the crew member's own money; counts toward sales");

            // Closing checklist and outcomes
            add("Closing Checklist", "Items", "8", "items", "Break down product pallets; Unload products onto shelves; Flatten & bale cardboard; Collect carts; Checkout customers; Mop floors; Clean bathrooms; Face products");
            add("Outcome", "Win", "Checklist complete", "", "During closing (before " + N(GameConfig.WorkDayLength) + " s); after work day " + GameConfig.WorkDayCount + " the run is won");
            add("Outcome", "Lose", "Any of", "", "All crew dead; store destroyed; work day ends before the store is closed");
            return rows;
        }

        // ---------------------------------------------------------------- loot

        /// <summary>One row per enemy and item it can drop, with the chance per kill (mirrors LootDrop.Roll).</summary>
        static List<string[]> Loot()
        {
            string productRule = "Goes in a free item slot (" + GameConfig.CrewItemSlots + "); with every slot full it swaps with the last slot used, which drops; see ProductStats.csv";
            string weaponRule = "Added to the crew member's weapons and equipped; see WeaponStats.csv";
            string armorRule = "Replaces worn armor (the old one is dropped); see ArmorStats.csv";
            string common = "; pick up within " + N(LootDrop.PickupReach) + "; despawns after " + N(LootDrop.DespawnSeconds) + " s";
            float armorShare = LootDrop.ArmorShare;
            float ammoShare = 1f - LootDrop.ProductShare - LootDrop.WeaponShare - LootDrop.ArmorShare;
            string ammoRule = "A box's worth of one ammo kind, up to the carry limit; see WeaponStats.csv";

            var rows = new List<string[]>();
            rows.Add(new[] { "Enemy ID", "Enemy", "Enemy Loot Chance", "Drop Kind", "Kind Share", "Item", "Item Share within Kind", "Chance per Kill", "Notes" });
            foreach (KeyValuePair<string, EnemyDef> d in Defs<EnemyDef>())
            {
                EnemyDef e = d.Value;
                System.Action<string, float, string, float, string> add = (kind, kindShare, item, itemShare, rule) =>
                    rows.Add(new[] { d.Key, e.name, Pct(e.lootChance), kind, Pct(kindShare), item, Pct1(itemShare), Pct1(e.lootChance * kindShare * itemShare), rule + common });

                ProductDef[] products = GameConfig.AllProducts;
                foreach (ProductDef p in products) add("Product", LootDrop.ProductShare, p.name, 1f / products.Length, productRule);

                foreach (WeaponDef w in LootDrop.WeaponDrops(e))
                {
                    float share = LootDrop.WeaponChance(e, w);
                    if (share > 0f) add("Weapon", LootDrop.WeaponShare, w.name, share, weaponRule + (w.ammo != AmmoKind.None ? "; comes with a box of " + GameConfig.AmmoNames[(int)w.ammo] : ""));
                }
                foreach (ArmorDef a in GameConfig.AllArmors)
                {
                    float share = LootDrop.ArmorChance(e, a);
                    if (share > 0f) add("Armor", armorShare, a.name, share, armorRule);
                }
                for (int k = 1; k < GameConfig.AmmoKinds; k++) add("Ammo", ammoShare, GameConfig.AmmoNames[k], 1f / (GameConfig.AmmoKinds - 1), ammoRule);
            }
            return rows;
        }

        /// <summary>A percentage with up to two decimals (33.33%, 1.56%, 25%).</summary>
        static string Pct1(float v) { return (v * 100f).ToString("0.##", Inv) + "%"; }

        // ---------------------------------------------------------------- tasks

        /// <summary>
        /// One row per crew task, in the order a day plays them. "Stand" tasks fill while a crew member stands within
        /// reach (no button; one task at a time, and two crew on one task fill it twice as fast); "Hit" tasks take
        /// weapon hits; "Interact" uses the interact key.
        /// </summary>
        static List<string[]> Tasks()
        {
            int shelves = Defs<ShelfDef>().Count;
            int boxes = GameConfig.PalletCount * GameConfig.BoxesPerPallet;
            var rows = new List<string[]>();
            rows.Add(new[] { "Task ID", "Task", "How", "Time (s)", "Reach", "Repeatable", "Available", "Count per Day", "Result", "Closing Checklist Item" });
            System.Action<string, string, string, string, string, string, string, string, string, string> add =
                (id, task, how, time, reach, rep, when, count, result, item) => rows.Add(new[] { id, task, how, time, reach, rep, when, count, result, item });

            add("pallet", "Break down pallet", "Hit " + ProductPallet.HitsToBreak + " times", "", "Weapon range", "No",
                "Once the truck drops the pallets (" + N(GameConfig.TruckArrival) + " s in)", GameConfig.PalletCount.ToString(Inv),
                GameConfig.BoxesPerPallet + " product boxes", "Break down product pallets");
            add("carry", "Carry box", "Walk over it", "", N(GameConfig.CarryPickupReach), "",
                "After a pallet breaks", boxes.ToString(Inv),
                "Carried (move speed -10%), or loaded onto a cart (" + ShoppingCart.Capacity + " boxes)", "");
            add("stage", "Place and open box", "Carry to a shelf, then hit once", "", "Weapon range", "",
                "Shelf has a free box slot and room for the box", boxes.ToString(Inv), "Opened box on the shelf", "");
            add("container", "Unload box onto shelf", "Stand", N(GameConfig.ShelfUnloadTime), N(GameConfig.ShelfTaskRadius), "Yes",
                "Shelf has an open box and is not full", "1 per shelf (" + shelves + ")",
                "+" + GameConfig.UnitsPerBox + " units (shelf holds " + GameConfig.ContainerCapacity + ")", "Unload products onto shelves");
            add("flatten", "Flatten empty box", "Hit once", "", "Weapon range", "",
                "Box is empty", boxes.ToString(Inv),
                "Cardboard sheet: onto a cart within " + N(ShoppingCart.CardboardReach) + " (holds " + ShoppingCart.CardboardCapacity + "), else the floor", "");
            add("cardboard", "Carry cardboard", "Walk over it", "", N(GameConfig.CarryPickupReach), "",
                "Hands free (no box)", "", "Up to " + GameConfig.CardboardCarryMax + " sheets; dropped into the baler within " + N(GameConfig.BalerRadius + GameConfig.BalerDepositExtra), "");
            add("baler", "Bale cardboard", "Stand", N(GameConfig.BalerTime), N(GameConfig.BalerRadius), "Yes",
                "Cardboard is waiting in the baler", "", "1 bale from all the cardboard waiting", "Flatten & bale cardboard");
            add("carts", "Collect carts", "Interact to grab, push into a corral", "", N(GameConfig.CartGrabReach), "",
                "Any time", GameConfig.CartsToCollect + " of " + (GameConfig.CartCount + GameConfig.ExtraLotCarts),
                "Parked in a corral (radius " + N(ShoppingCart.CorralRadius) + ")", "Collect carts");
            add("checkout", "Checkout customer", "Stand at a register", N(CheckoutLane.CheckoutTime) + " / " + N(CheckoutLane.LiquorCheckoutTime), N(GameConfig.CheckoutRadius), "Yes",
                "A customer is first in the lane's queue (second time: liquor ID check)", "1 per register on the map",
                "Basket total added to sales", "Checkout customers");
            add("assist", "Assist customer", "Stand", N(AssistTask.AssistTime), N(AssistTask.AssistRadius), "No",
                "A customer found an empty shelf and asked for help (" + Pct(Customer.HelpChance) + " chance; waits " + N(Customer.HelpWait) + " s)", "",
                "Customer gets a random product and heads to checkout", "");
            add("expired", "Share expired products", "Stand", N(GameConfig.ExpiredProductsTime), N(GameConfig.ExpiredProductsRadius), "No",
                "Any time", "2 (beside the first two shelves)",
                "Free random product for the crew member (no liquor; used at once if slots are full)", "");
            add("buy", "Buy product", "Interact at the service desk (the shop key cycles the product)", "Instant", N(PurchaseCounter.Reach), "Yes",
                "Any time; costs the product's price from the crew member's money", "",
                "Product to a free item slot (used at once if slots are full); price added to sales", "");
            add("mop", "Mop floor", "Stand", N(GameConfig.MopTime), N(GameConfig.MopRadius), "No",
                "Closing", "1 per spill (3 on the generated maps)", "Spill cleaned", "Mop floors");
            add("bathroom", "Clean bathroom", "Stand", N(GameConfig.BathroomTime), N(GameConfig.BathroomRadius), "No",
                "Closing", "1 per restroom on the map", "Restroom cleaned", "Clean bathrooms");
            add("face", "Face products", "Stand", N(GameConfig.FaceProductsTime), N(GameConfig.FaceProductsRadius), "No",
                "Closing", "1 per shelf (" + shelves + ")", "Shelf faced", "Face products");
            return rows;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>The static fields of type T on GameConfig, in declaration order, keyed by field name.</summary>
        static List<KeyValuePair<string, T>> Defs<T>() where T : class
        {
            var list = new List<KeyValuePair<string, T>>();
            FieldInfo[] fields = typeof(GameConfig).GetFields(BindingFlags.Public | BindingFlags.Static);
            System.Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            foreach (FieldInfo f in fields)
                if (f.FieldType == typeof(T))
                {
                    T value = f.GetValue(null) as T;
                    if (value != null) list.Add(new KeyValuePair<string, T>(f.Name, value));
                }
            return list;
        }

        static void Write(string dir, string file, List<string[]> rows)
        {
            var sb = new StringBuilder();
            foreach (string[] row in rows)
            {
                for (int i = 0; i < row.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(Escape(row[i]));
                }
                sb.Append('\n');
            }
            File.WriteAllText(Path.Combine(dir, file), sb.ToString(), new UTF8Encoding(true)); // BOM: Excel reads the curly quotes right
        }

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        static string N(float v) { return v.ToString("0.##", Inv); }
        static string F(float v, string format) { return v.ToString(format, Inv); }
        static string Pct(float v) { return Mathf.RoundToInt(v * 100f).ToString(Inv) + "%"; }
        static string YesNo(bool b) { return b ? "Yes" : "No"; }
        static string Range(int min, int max) { return min.ToString(Inv) + "-" + max.ToString(Inv); }
        static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }
    }
}
