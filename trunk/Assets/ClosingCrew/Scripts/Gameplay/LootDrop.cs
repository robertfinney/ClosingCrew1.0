using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    public enum LootKind { Weapon, Armor, Product }

    /// <summary>
    /// Weapons, armor and items dropped by killed enemies (the only source of new gear per GDD rule 2).
    /// Press E (gamepad North) nearby to pick up / equip.
    /// </summary>
    public class LootDrop : MonoBehaviour
    {
        public static readonly List<LootDrop> All = new List<LootDrop>();

        /// <summary>Of an enemy's loot drops: products this share, weapons the next share, armor the rest.</summary>
        public const float ProductShare = 0.5f;
        public const float WeaponShare = 0.3f;
        /// <summary>Armor drops (not from aliens): a Safety Vest this often, else Riot Armor.</summary>
        public const float VestShare = 0.6f;
        public const float DespawnSeconds = 60f;
        public const float PickupReach = 1.8f;

        /// <summary>Alien Shock Troopers drop alien gear (Shock Rifle, Alien Plating) instead of the usual weapons and armor.</summary>
        public static bool DropsAlienGear(EnemyDef def) { return def == GameConfig.AlienTrooper; }

        /// <summary>The weapons an enemy's weapon drop picks from (evenly).</summary>
        public static WeaponDef[] WeaponDrops(EnemyDef def) { return DropsAlienGear(def) ? AlienWeapons : GameConfig.MeleeDrops; }
        static readonly WeaponDef[] AlienWeapons = { GameConfig.ShockRifle };

        public LootKind kind;
        public WeaponDef weapon;
        public ArmorDef armor;
        public ProductDef product;
        /// <summary>A product's cosmetic variant (1-3), kept through pickup and drop. 0 for weapons and armor.</summary>
        public byte variant;

        /// <summary>The item's world sprite, or null when the loot is drawn as today's primitive.</summary>
        public SpriteRenderer Sprite { get; private set; }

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
                    default: return product != null ? product.name : "Item";
                }
            }
        }

        /// <param name="variant">A product's variant (1-3); 0 rolls one. Ignored for weapons and armor.</param>
        public static LootDrop Spawn(Transform parent, Vector3 position, LootKind kind, WeaponDef w, ArmorDef a, ProductDef p, int variant = 0)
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
            l.visual = Art.Empty("Visual", go.transform, position).transform;
            // The item's world sprite (Item Generator Pipeline); without it, today's coloured box.
            Sprite sprite = kind == LootKind.Weapon ? ItemSprites.World(w) : kind == LootKind.Armor ? ItemSprites.World(a) : ItemSprites.World(p, l.variant);
            Color c = kind == LootKind.Weapon ? (w != null ? w.color : Color.white) : kind == LootKind.Armor ? (a != null ? a.color : Color.gray) : (p != null ? p.color : Color.white);
            if (sprite != null) l.Sprite = ItemSprites.Card("Item", l.visual, new Vector3(0f, SpriteLift, 0f), sprite, 0.1f);
            else if (kind == LootKind.Weapon) Art.Box("Item", l.visual, new Vector3(0f, 0.6f, 0f), new Vector3(0.15f, 0.15f, 0.9f), c, false);
            else if (kind == LootKind.Armor) Art.Box("Item", l.visual, new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 0.5f, 0.2f), c, false);
            else Art.Box("Item", l.visual, new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 0.35f, 0.3f), c, false);
            Art.Prim(PrimitiveType.Cylinder, "Glow", l.visual, new Vector3(0f, 0.02f, 0f), new Vector3(0.9f, 0.01f, 0.9f), new Color(0.9f, 0.75f, 0.2f), false);
            return l;
        }

        /// <summary>Rolls an enemy loot drop.</summary>
        public static void Roll(Transform parent, Vector3 position, EnemyDef def)
        {
            if (Random.value > def.lootChance) return;
            float r = Random.value;
            if (r < ProductShare)
            {
                Spawn(parent, position, LootKind.Product, null, null, GameConfig.AllProducts[Random.Range(0, GameConfig.AllProducts.Length)]);
            }
            else if (r < ProductShare + WeaponShare)
            {
                WeaponDef[] options = WeaponDrops(def);
                WeaponDef w = options.Length == 1 ? options[0] : options[Random.Range(0, options.Length)];
                Spawn(parent, position, LootKind.Weapon, w, null, null);
            }
            else
            {
                ArmorDef a = DropsAlienGear(def) ? GameConfig.AlienPlating : (Random.value < VestShare ? GameConfig.SafetyVest : GameConfig.RiotArmor);
                Spawn(parent, position, LootKind.Armor, null, a, null);
            }
        }

        /// <summary>Height of a sprite's bottom over the glow (it bobs 0.1 up and down around it).</summary>
        const float SpriteLift = 0.2f;

        void Update()
        {
            if (visual != null)
            {
                // A flat sprite faces the camera, so only the primitive spins; both bob.
                if (Sprite == null) visual.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
                visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.1f, 0f);
            }
            if (Time.time >= despawnAt && Net.Simulates) Destroy(gameObject); // LAN client: the host despawns loot
        }
    }
}
