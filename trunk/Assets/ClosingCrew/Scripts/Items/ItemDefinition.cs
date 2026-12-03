using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// One item prefab's data (Item Generator Pipeline): its ID, every pipeline element from the stats CSVs and its
    /// sprites. Built by Closing Crew > Item Pipeline > Build All from <see cref="ItemCatalog"/> and GameConfig;
    /// <see cref="Validate"/> reports any field that has drifted from GameConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Item Definition", fileName = "ItemDefinition")]
    public class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Prefab name: product ID + variant (CandyBar2), or the weapon/armor ID (ShockRifle).")]
        public string id;
        [Tooltip("CSV ID without the variant (CandyBar).")]
        public string baseId;
        [Tooltip("1-3 for product variants, 0 for weapons and armor.")]
        public int variant;
        public ItemKind kind;
        public string displayName;
        public string flavour;

        [Header("Product (ProductStats.csv)")]
        public string category;
        public int price;
        public float heal;
        public float tempHp;
        public float tempHpDuration;
        [Tooltip("Fraction: 0.1 = +10% speed.")]
        public float speedBonus;
        public float speedBonusDuration;
        public bool liquor;
        public bool throwable;
        public bool flammable;

        [Header("Weapon (WeaponStats.csv)")]
        public string weaponType;
        public float damage;
        public float range;
        public float arc;
        public float cooldown;
        public float projectileSpeed;

        [Header("Armor (ArmorStats.csv)")]
        [Tooltip("Fraction: 0.4 = 40% less damage taken.")]
        public float damageReduction;
        [Tooltip("Body parts the armor (and its art) covers: GameConfig ArmorDef.covers.")]
        public ArmorCover covers;

        [Header("Shared")]
        [Tooltip("#RRGGBB from the stats CSV (a product variant only changes its art accents, not this).")]
        public string color;
        public string howObtained;
        [TextArea] public string notes;

        [Header("Sprites")]
        public Sprite worldSprite;
        public Sprite icon;
        [Tooltip("Crew-rig sprite (Weapon or Armor bone); weapons and armor only.")]
        public Sprite gearSprite;
        [Tooltip("Hold angle of the gear sprite on the Weapon bone.")]
        public float gearAngle;
        [Tooltip("Armor art per body part (gear_<ID>_<piece>: head, sleeve, forearm, thigh, ...), drawn on the crew rig by ArmorDress.")]
        public GearPiece[] pieces = new GearPiece[0];

        /// <summary>One armor sprite for a body part: its piece name (head, head_side, sleeve_L, thigh, ...) and sprite.</summary>
        [System.Serializable]
        public struct GearPiece
        {
            public string name;
            public Sprite sprite;
        }

        /// <summary>The armor's sprite for a piece ("thigh", "sleeve_L"), or null when it has none.</summary>
        public Sprite Piece(string name)
        {
            if (pieces == null) return null;
            for (int i = 0; i < pieces.Length; i++) if (pieces[i].name == name) return pieces[i].sprite;
            return null;
        }

        [Header("Prefab")]
        [Tooltip("The item's prefab (Prefabs/Items, Prefabs/Weapons or Prefabs/Armor): what LootDrop spawns. Set by Build All.")]
        public ItemPickup prefab;

        [System.NonSerialized] GearMount mount;
        [System.NonSerialized] bool mountLooked;

        void OnEnable() { mountLooked = false; }
        void OnValidate() { mountLooked = false; }

        /// <summary>The prefab's <see cref="GearMount"/> (weapons and armor), looked up once; null for products or without a prefab.</summary>
        public GearMount Mount
        {
            get
            {
                if (!mountLooked)
                {
                    mount = prefab != null ? prefab.GetComponent<GearMount>() : null;
                    mountLooked = true;
                }
                return mount;
            }
        }

        /// <summary>The live GameConfig product (for the Vodka Firebomb: the Vodka it is thrown from).</summary>
        public ProductDef Product
        {
            get
            {
                if (kind == ItemKind.Product) { ItemCatalog.ProductEntry e = ItemCatalog.Product(baseId); return e != null ? e.def : null; }
                return baseId == ItemCatalog.VodkaFirebombId ? ItemCatalog.FirebombProduct : null;
            }
        }

        /// <summary>The live GameConfig weapon; null for products, armor and the Vodka Firebomb.</summary>
        public WeaponDef Weapon
        {
            get
            {
                if (kind != ItemKind.Weapon) return null;
                ItemCatalog.WeaponEntry e = ItemCatalog.Weapon(baseId);
                return e != null ? e.def : null;
            }
        }

        public ArmorDef Armor
        {
            get
            {
                if (kind != ItemKind.Armor) return null;
                ItemCatalog.ArmorEntry e = ItemCatalog.ArmorEntryFor(baseId);
                return e != null ? e.def : null;
            }
        }

        public bool IsFirebomb { get { return kind == ItemKind.Weapon && baseId == ItemCatalog.VodkaFirebombId; } }

        /// <summary>Every field that differs from GameConfig, as "field: value (GameConfig expected)". Empty when in sync.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string b; int v; ItemKind k;
            if (!ItemCatalog.TryParse(id, out b, out v, out k)) errors.Add("id: '" + id + "' is not in ItemCatalog");
            else
            {
                if (b != baseId) errors.Add("baseId: " + baseId + " (id says " + b + ")");
                if (v != variant) errors.Add("variant: " + variant + " (id says " + v + ")");
                if (k != kind) errors.Add("kind: " + kind + " (id says " + k + ")");
            }

            switch (kind)
            {
                case ItemKind.Product:
                {
                    ProductDef p = Product;
                    if (p == null) { errors.Add("baseId: no GameConfig product '" + baseId + "'"); break; }
                    Check(errors, "price", price, p.price);
                    Check(errors, "heal", heal, p.heal);
                    Check(errors, "tempHp", tempHp, p.tempHealth);
                    Check(errors, "tempHpDuration", tempHpDuration, p.tempDuration);
                    Check(errors, "speedBonus", speedBonus, p.speedBonus);
                    Check(errors, "speedBonusDuration", speedBonusDuration, p.speedDuration);
                    Check(errors, "liquor", liquor, p.liquor);
                    Check(errors, "throwable", throwable, p.throwable);
                    Check(errors, "flammable", flammable, p.flammable);
                    CheckColor(errors, p.color);
                    break;
                }
                case ItemKind.Weapon:
                {
                    if (IsFirebomb)
                    {
                        ProductDef p = ItemCatalog.FirebombProduct;
                        Check(errors, "damage", damage, GameConfig.FireDamagePerSecond);
                        Check(errors, "range", range, GameConfig.ThrowRange);
                        Check(errors, "projectileSpeed", projectileSpeed, GameConfig.ThrowSpeed);
                        Check(errors, "throwable", throwable, p.throwable);
                        Check(errors, "flammable", flammable, p.flammable);
                        CheckColor(errors, p.color);
                        break;
                    }
                    WeaponDef w = Weapon;
                    if (w == null) { errors.Add("baseId: no GameConfig weapon '" + baseId + "'"); break; }
                    Check(errors, "damage", damage, w.damage);
                    Check(errors, "range", range, w.range);
                    Check(errors, "arc", arc, w.arc);
                    Check(errors, "cooldown", cooldown, w.cooldown);
                    Check(errors, "projectileSpeed", projectileSpeed, ProjectileSpeedOf(w));
                    if ((weaponType == "Ranged") != w.ranged) errors.Add("weaponType: " + weaponType + " (GameConfig ranged = " + w.ranged + ")");
                    CheckColor(errors, w.color);
                    break;
                }
                case ItemKind.Armor:
                {
                    ArmorDef a = Armor;
                    if (a == null) { errors.Add("baseId: no GameConfig armor '" + baseId + "'"); break; }
                    Check(errors, "damageReduction", damageReduction, a.reduction);
                    if (covers != a.covers) errors.Add("covers: " + covers + " (GameConfig " + a.covers + ")");
                    CheckColor(errors, a.color);
                    break;
                }
            }
            return errors;
        }

        /// <summary>A weapon's ProjectileSpeed column: its own speed, GameConfig.ProjectileSpeed when it has none, 0 for melee.</summary>
        public static float ProjectileSpeedOf(WeaponDef w)
        {
            if (w == null || !w.ranged) return 0f;
            return w.projectileSpeed > 0f ? w.projectileSpeed : GameConfig.ProjectileSpeed;
        }

        static void Check(List<string> errors, string field, float value, float expected)
        {
            if (Mathf.Abs(value - expected) > 0.0001f) errors.Add(field + ": " + ItemCatalog.N(value) + " (GameConfig " + ItemCatalog.N(expected) + ")");
        }

        static void Check(List<string> errors, string field, bool value, bool expected)
        {
            if (value != expected) errors.Add(field + ": " + value + " (GameConfig " + expected + ")");
        }

        void CheckColor(List<string> errors, Color expected)
        {
            Color c;
            if (string.IsNullOrEmpty(color) || !ColorUtility.TryParseHtmlString(color, out c))
            {
                errors.Add("color: '" + color + "' is not a #RRGGBB hex (GameConfig " + ItemCatalog.Hex(expected) + ")");
                return;
            }
            if (Mathf.Abs(c.r - expected.r) > 0.02f || Mathf.Abs(c.g - expected.g) > 0.02f || Mathf.Abs(c.b - expected.b) > 0.02f)
                errors.Add("color: " + color + " (GameConfig " + ItemCatalog.Hex(expected) + ")");
        }
    }
}
