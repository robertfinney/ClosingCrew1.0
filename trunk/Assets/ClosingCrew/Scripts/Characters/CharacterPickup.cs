using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    public enum PickupKind { Weapon, Armor, Item, Cart }

    /// <summary>
    /// Something a crew member picks up or equips with E: a weapon, armor, an item for the 1-3 slots,
    /// or a shopping cart to push (E again releases the cart).
    /// </summary>
    public class CharacterPickup : MonoBehaviour
    {
        public static readonly List<CharacterPickup> All = new List<CharacterPickup>();

        public PickupKind kind;
        public CharacterWeaponData weapon;
        public CharacterArmorData armor;
        public CharacterItemData item;
        public float radius = 1.5f;

        [System.NonSerialized] public CrewMemberInput holder;

        public bool Available { get { return isActiveAndEnabled && holder == null; } }

        public string Label
        {
            get
            {
                switch (kind)
                {
                    case PickupKind.Weapon: return weapon != null ? weapon.displayName : "Weapon";
                    case PickupKind.Armor: return armor != null ? armor.displayName : "Armor";
                    case PickupKind.Item: return item != null ? item.displayName : "Item";
                    default: return "Shopping Cart";
                }
            }
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Nearest available pickup within its radius of a position, or null.</summary>
        public static CharacterPickup Nearest(Vector3 position) { return Nearest(position, null); }

        /// <summary>Nearest available pickup that also passes the filter (null = any).</summary>
        public static CharacterPickup Nearest(Vector3 position, System.Predicate<CharacterPickup> filter)
        {
            CharacterPickup best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                CharacterPickup p = All[i];
                if (p == null || !p.Available || (filter != null && !filter(p))) continue;
                Vector3 d = p.transform.position - position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= p.radius && dist < bestD) { bestD = dist; best = p; }
            }
            return best;
        }

        /// <summary>Creates a dropped weapon/armor pickup in the world (used when swapping gear).</summary>
        public static CharacterPickup Drop(PickupKind kind, CharacterWeaponData w, CharacterArmorData a, Vector3 at)
        {
            GameObject go = new GameObject("Pickup " + (w != null ? w.displayName : a != null ? a.displayName : kind.ToString()));
            go.transform.position = at;
            CharacterPickup p = go.AddComponent<CharacterPickup>();
            p.kind = kind;
            p.weapon = w;
            p.armor = a;
            Sprite s = w != null ? w.sprite : a != null ? a.sprite : null;
            if (s != null)
            {
                GameObject vis = new GameObject("Sprite");
                vis.transform.SetParent(go.transform, false);
                vis.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                vis.AddComponent<SpriteRenderer>().sprite = s;
                vis.AddComponent<CharacterBillboard>();
            }
            return p;
        }
    }
}
