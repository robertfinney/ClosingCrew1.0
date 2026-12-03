using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    public enum LootKind { Weapon, Armor, Product, Ammo }

    /// <summary>
    /// Weapons, armor and items dropped by killed enemies (the only source of new gear per GDD rule 2).
    /// Press E (gamepad North) nearby to pick up / equip.
    /// </summary>
    public class LootDrop : MonoBehaviour
    {
        public static readonly List<LootDrop> All = new List<LootDrop>();

        /// <summary>Of an enemy's loot drops: products this share, weapons the next, armor the next, ammo boxes the rest.</summary>
        public const float ProductShare = 0.45f;
        public const float WeaponShare = 0.25f;
        public const float ArmorShare = 0.15f;
        /// <summary>Weapon and armor drops by tier: common (0) this often, uncommon (1) the next share, rare (2) the rest.
        /// Bosses always drop rare gear.</summary>
        public const float CommonShare = 0.7f, UncommonShare = 0.25f;
        /// <summary>Armor drops (not from aliens): a Safety Vest this often, else Riot Armor.</summary>
        public const float VestShare = 0.6f;
        public const float DespawnSeconds = 60f;
        public const float PickupReach = 1.8f;

        /// <summary>Alien Shock Troopers drop alien gear (Shock Rifle, Alien Plating) instead of the usual weapons and armor.</summary>
        public static bool DropsAlienGear(EnemyDef def) { return def == GameConfig.AlienTrooper; }

        /// <summary>Every weapon an enemy's weapon drop can be (aliens: the Shock Rifle only). Not the box cutter.</summary>
        public static WeaponDef[] WeaponDrops(EnemyDef def)
        {
            if (DropsAlienGear(def)) return AlienWeapons;
            List<WeaponDef> list = new List<WeaponDef>();
            foreach (WeaponDef w in GameConfig.AllWeapons) if (w != GameConfig.BoxCutter && w != GameConfig.ShockRifle && w.tier < GameConfig.MerchantTier) list.Add(w);
            return list.ToArray();
        }
        static readonly WeaponDef[] AlienWeapons = { GameConfig.ShockRifle };

        /// <summary>A rolled tier: rare for bosses, else common / uncommon / rare by the shares above.</summary>
        public static int RollTier(EnemyDef def)
        {
            if (def != null && def.boss != null) return 2;
            float r = Random.value;
            return r < CommonShare ? 0 : r < CommonShare + UncommonShare ? 1 : 2;
        }

        /// <summary>The chance that a tier is rolled for an enemy (bosses: rare only).</summary>
        public static float TierChance(EnemyDef def, int tier)
        {
            if (def != null && def.boss != null) return tier == 2 ? 1f : 0f;
            return tier == 0 ? CommonShare : tier == 1 ? UncommonShare : tier == 2 ? 1f - CommonShare - UncommonShare : 0f; // merchant-only gear never drops
        }

        /// <summary>Of an enemy's weapon drops, the share that are this weapon (mirrors <see cref="RollWeapon"/>; stats CSVs).</summary>
        public static float WeaponChance(EnemyDef def, WeaponDef w)
        {
            WeaponDef[] options = WeaponDrops(def);
            if (options.Length == 1) return options[0] == w ? 1f : 0f;
            int n = 0;
            foreach (WeaponDef o in options) if (o.tier == w.tier) n++;
            return n == 0 ? 0f : TierChance(def, w.tier) / n;
        }

        /// <summary>Of an enemy's armor drops, the share that are this armor (mirrors <see cref="RollArmor"/>).</summary>
        public static float ArmorChance(EnemyDef def, ArmorDef a)
        {
            if (DropsAlienGear(def)) return a == GameConfig.AlienPlating ? 1f : 0f;
            if (a == GameConfig.AlienPlating) return 0f;
            int n = 0;
            foreach (ArmorDef o in GameConfig.AllArmors) if (o != GameConfig.AlienPlating && o.tier == a.tier) n++;
            return n == 0 ? 0f : TierChance(def, a.tier) / n;
        }

        /// <summary>A random weapon of that tier from an enemy's drops.</summary>
        public static WeaponDef RollWeapon(EnemyDef def)
        {
            WeaponDef[] options = WeaponDrops(def);
            if (options.Length == 1) return options[0];
            int tier = RollTier(def);
            List<WeaponDef> of = new List<WeaponDef>();
            foreach (WeaponDef w in options) if (w.tier == tier) of.Add(w);
            if (of.Count == 0) of.AddRange(options);
            return of[Random.Range(0, of.Count)];
        }

        /// <summary>A random armor of a rolled tier (aliens: Alien Plating).</summary>
        public static ArmorDef RollArmor(EnemyDef def)
        {
            if (DropsAlienGear(def)) return GameConfig.AlienPlating;
            int tier = RollTier(def);
            List<ArmorDef> of = new List<ArmorDef>();
            foreach (ArmorDef a in GameConfig.AllArmors) if (a != GameConfig.AlienPlating && a.tier == tier && a.tier < GameConfig.MerchantTier) of.Add(a);
            if (of.Count == 0) return Random.value < VestShare ? GameConfig.SafetyVest : GameConfig.RiotArmor;
            return of[Random.Range(0, of.Count)];
        }

        /// <summary>A box of one kind of ammo on the ground: its ammo box sprite (LEV-65), else today's olive box.</summary>
        public static LootDrop SpawnAmmo(Transform parent, Vector3 position, AmmoKind kind)
        {
            kind = kind == AmmoKind.None ? AmmoKind.Pistol : kind;
            LootDrop l = Spawn(parent, position, LootKind.Ammo, null, null, null, 0, kind);
            l.ammoKind = kind;
            return l;
        }

        /// <summary>The ammo in a dropped ammo box.</summary>
        public AmmoKind ammoKind;

        public LootKind kind;
        public WeaponDef weapon;
        public ArmorDef armor;
        public ProductDef product;
        /// <summary>A product's cosmetic variant (1-3), kept through pickup and drop. 0 for weapons and armor.</summary>
        public byte variant;

        /// <summary>The item's world sprite, or null when the loot is drawn as today's primitive.</summary>
        public SpriteRenderer Sprite { get; private set; }

        /// <summary>The item's prefab (ItemDefinition.prefab) spawned under this loot: its rig, glow, Idle bob and Pickup
        /// clip. Null only before the Item Pipeline has built the prefabs.</summary>
        public ItemPickup Item { get; private set; }

        /// <summary>Fallback drawing only (no prefab): bobbed and, for the primitive, spun here.</summary>
        Transform visual;
        float despawnAt;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>The weak gold pulse for a crew member played on this PC: loot picked up, end-of-day pay (LEV-22).</summary>
        public static readonly Color GoldPulse = new Color(1f, 0.78f, 0.25f);

        /// <summary>Gold pulse when <paramref name="c"/> is played on this PC.</summary>
        public static void FeelGold(CrewMember c, float seconds)
        {
            if (c != null && Net.IsLocalSlot(c.slot)) PostFx.Hit(GoldPulse, 0.15f, seconds);
        }

        /// <summary>
        /// LAN client: the host removes picked-up loot, so the gold pulse plays here when the crew member nearest the
        /// loot (within pickup reach) is ours. Skipped for loot that timed out and while the world is torn down.
        /// </summary>
        void OnDestroy()
        {
            if (Net.Simulates || Time.time >= despawnAt - 1f) return;
            Transform parent = transform.parent;
            GameManager gm = GameManager.Instance;
            if (parent == null || !parent.gameObject.activeInHierarchy || gm == null || gm.WorldRoot == null) return;
            CrewMember best = null;
            float bestD = PickupReach;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive) continue;
                float d = Art.FlatDistance(c.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            FeelGold(best, 0.4f);
        }

        public string DisplayName
        {
            get
            {
                switch (kind)
                {
                    case LootKind.Weapon: return weapon != null ? weapon.name : "Weapon";
                    case LootKind.Armor: return armor != null ? armor.name : "Armor";
                    case LootKind.Ammo: return "Ammo: " + GameConfig.AmmoNames[(int)ammoKind];
                    default: return product != null ? product.name : "Item";
                }
            }
        }

        /// <param name="variant">A product's variant (1-3); 0 rolls one. Ignored for weapons and armor.</param>
        public static LootDrop Spawn(Transform parent, Vector3 position, LootKind kind, WeaponDef w, ArmorDef a, ProductDef p, int variant = 0)
        {
            return Spawn(parent, position, kind, w, a, p, variant, AmmoKind.None);
        }

        static LootDrop Spawn(Transform parent, Vector3 position, LootKind kind, WeaponDef w, ArmorDef a, ProductDef p, int variant, AmmoKind ammo)
        {
            position.y = 0f;
            GameObject go = Art.Empty("Loot", parent, position);
            LootDrop l = go.AddComponent<LootDrop>();
            l.kind = kind;
            l.weapon = w;
            l.armor = a;
            l.product = p;
            l.variant = kind == LootKind.Product ? (variant > 0 ? (byte)ItemSprites.Shown(variant) : ItemSprites.RollVariant()) : ItemSprites.NoVariant;
            l.despawnAt = Time.time + DespawnSeconds;

            // The item's prefab (Item Generator Pipeline): the single source of truth for how loot looks and animates.
            ItemDefinition def = kind == LootKind.Weapon ? ItemSprites.Def(w) : kind == LootKind.Armor ? ItemSprites.Def(a) : kind == LootKind.Ammo ? null : ItemSprites.Def(p, l.variant);
            if (def != null && def.prefab != null)
            {
                l.Item = Instantiate(def.prefab, go.transform);
                l.Item.name = "Item";
                l.Item.transform.localPosition = Vector3.zero;
                l.Item.transform.localRotation = Quaternion.identity;
                ItemVisual iv = l.Item.visual;
                if (iv != null) l.Sprite = iv.sprite;
                return l;
            }

            // Fallback (prefabs not built yet): a bare sprite card, or today's coloured box, over a gold disc.
            l.visual = Art.Empty("Visual", go.transform, position).transform;
            Sprite sprite = def != null ? def.worldSprite : kind == LootKind.Ammo ? ItemSprites.Ammo(ammo) : null;
            Color c = kind == LootKind.Weapon ? (w != null ? w.color : Color.white) : kind == LootKind.Armor ? (a != null ? a.color : Color.gray) : kind == LootKind.Ammo ? Color.gray : (p != null ? p.color : Color.white);
            if (sprite != null) l.Sprite = ItemSprites.Card("Item", l.visual, new Vector3(0f, SpriteLift, 0f), sprite, 0.1f);
            else if (kind == LootKind.Weapon) Art.Box("Item", l.visual, new Vector3(0f, 0.6f, 0f), new Vector3(0.15f, 0.15f, 0.9f), c, false);
            else if (kind == LootKind.Armor) Art.Box("Item", l.visual, new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 0.5f, 0.2f), c, false);
            else if (kind == LootKind.Ammo) Art.Box("Item", l.visual, new Vector3(0f, 0.25f, 0f), new Vector3(0.45f, 0.3f, 0.3f), new Color(0.35f, 0.4f, 0.2f), false);
            else Art.Box("Item", l.visual, new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 0.35f, 0.3f), c, false);
            Art.Prim(PrimitiveType.Cylinder, "Glow", l.visual, new Vector3(0f, 0.02f, 0f), new Vector3(0.9f, 0.01f, 0.9f), new Color(0.9f, 0.75f, 0.2f), false);
            return l;
        }

        /// <summary>Rolls an enemy loot drop.</summary>
        public static void Roll(Transform parent, Vector3 position, EnemyDef def, bool always = false)
        {
            if (!always && Random.value > def.lootChance * Difficulty.LootMult(Difficulty.Today)) return; // Bounty Night: twice the loot
            float r = Random.value;
            if (r < ProductShare)
            {
                Spawn(parent, position, LootKind.Product, null, null, GameConfig.AllProducts[Random.Range(0, GameConfig.AllProducts.Length)]);
            }
            else if (r < ProductShare + WeaponShare) Spawn(parent, position, LootKind.Weapon, RollWeapon(def), null, null);
            else if (r < ProductShare + WeaponShare + ArmorShare) Spawn(parent, position, LootKind.Armor, null, RollArmor(def), null);
            else SpawnAmmo(parent, position, (AmmoKind)Random.Range(1, GameConfig.AmmoKinds));
        }

        /// <summary>
        /// A crew member took the loot: it leaves <see cref="All"/> (and the host's next snapshot) now, and the item's
        /// prefab plays its Pickup clip on the spot, then removes itself (<see cref="ItemPickup.Collect"/>).
        /// </summary>
        public void Collect()
        {
            enabled = false;
            ReleaseItem();
            Destroy(gameObject);
        }

        /// <summary>LAN client: the host removed this loot. Unless it timed out, a crew member took it: play the Pickup clip.</summary>
        public void OnNetDespawn()
        {
            if (Time.time < despawnAt - 1f) ReleaseItem();
        }

        /// <summary>Hands the item's prefab to the world so its Pickup clip outlives this loot.</summary>
        void ReleaseItem()
        {
            if (Item == null || Item.Collected) return;
            Item.transform.SetParent(transform.parent, true);
            Item.Collect();
            Item = null;
        }

        /// <summary>Height of a sprite's bottom over the glow (it bobs 0.1 up and down around it).</summary>
        const float SpriteLift = 0.2f;

        void Update()
        {
            if (visual != null) // the fallback drawing (a prefab bobs with its own Idle clip)
            {
                // A flat sprite faces the camera, so only the primitive spins; both bob.
                if (Sprite == null) visual.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
                visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.1f, 0f);
            }
            if (Time.time >= despawnAt && Net.Simulates) Destroy(gameObject); // LAN client: the host despawns loot
        }
    }
}
