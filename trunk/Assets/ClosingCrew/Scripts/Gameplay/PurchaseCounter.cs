using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Crew members spend their own money here to buy products (one at a time). The money counts
    /// toward the day's current sales. Insufficient funds = negative audio/visual feedback.
    /// </summary>
    public class PurchaseCounter : MonoBehaviour
    {
        public static PurchaseCounter Instance;
        public const float Reach = 1.8f;
        public float radius = Reach;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        public bool InRange(Vector3 p) { return Art.FlatDistance(p, transform.position) <= radius; }

        /// <summary>The desk's entries in order (Q / next cycles through them): every product, an ammo box, today's
        /// weapon, today's armor, then HIRE CREW MEMBER.</summary>
        public static int Entries { get { return GameConfig.AllProducts.Length + 4; } }
        public static bool IsAmmoEntry(int shopIndex) { return shopIndex == GameConfig.AllProducts.Length; }
        public static bool IsWeaponEntry(int shopIndex) { return shopIndex == GameConfig.AllProducts.Length + 1; }
        public static bool IsArmorEntry(int shopIndex) { return shopIndex == GameConfig.AllProducts.Length + 2; }
        public static bool IsHireEntry(int shopIndex) { return shopIndex == HireEntry; }
        public static int AmmoEntry { get { return GameConfig.AllProducts.Length; } }
        public static int WeaponEntry { get { return GameConfig.AllProducts.Length + 1; } }
        public static int ArmorEntry { get { return GameConfig.AllProducts.Length + 2; } }
        public static int HireEntry { get { return GameConfig.AllProducts.Length + 3; } }

        /// <summary>The best tier the desk sells on a work day: common gear on days 1-2, uncommon from day 3, rare on days 4-5.</summary>
        public static int TierCap(int workDay) { return workDay <= 2 ? 0 : workDay == 3 ? 1 : 2; }

        /// <summary>Today's weapon: one of the weapons with a price, up to the day's tier (the same on every PC).</summary>
        public static WeaponDef WeaponOfTheDay(int workDay)
        {
            System.Collections.Generic.List<WeaponDef> list = new System.Collections.Generic.List<WeaponDef>();
            foreach (WeaponDef w in GameConfig.AllWeapons) if (w.price > 0 && w.tier <= TierCap(workDay)) list.Add(w);
            return list.Count == 0 ? GameConfig.BaseballBat : list[(workDay * 7 + 3) % list.Count];
        }

        /// <summary>Today's armor, picked the same way.</summary>
        public static ArmorDef ArmorOfTheDay(int workDay)
        {
            System.Collections.Generic.List<ArmorDef> list = new System.Collections.Generic.List<ArmorDef>();
            foreach (ArmorDef a in GameConfig.AllArmors) if (a.price > 0 && a.tier <= TierCap(workDay)) list.Add(a);
            return list.Count == 0 ? GameConfig.SafetyVest : list[(workDay * 5 + 1) % list.Count];
        }

        /// <summary>An ammo box: a box's worth for every ammo-firing weapon the crew member carries.</summary>
        public static bool CarriesAmmoWeapon(CrewMember crew)
        {
            for (int i = 0; i < crew.weapons.Count; i++) if (crew.weapons[i].ammo != AmmoKind.None) return true;
            return false;
        }

        bool Pay(CrewMember crew, int price, string what)
        {
            if (crew.money < price)
            {
                Sfx.Play(SfxId.Error);
                crew.FlashError("Not enough money for " + what + " ($" + price + ")");
                return false;
            }
            crew.money -= price;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.AddSales(price);
            Sfx.Play(SfxId.Cash);
            return true;
        }

        public void TryBuy(CrewMember crew)
        {
            GameManager g = GameManager.Instance;
            int day = g != null ? g.WorkDay : 1;
            if (IsHireEntry(crew.shopIndex))
            {
                if (g != null) g.TryHire(crew);
                return;
            }
            if (IsAmmoEntry(crew.shopIndex))
            {
                if (!CarriesAmmoWeapon(crew)) { Sfx.Play(SfxId.Error); crew.FlashError("No weapon that takes ammo"); return; }
                if (!Pay(crew, GameConfig.AmmoBoxPrice, "an ammo box")) return;
                System.Collections.Generic.HashSet<AmmoKind> kinds = new System.Collections.Generic.HashSet<AmmoKind>();
                foreach (WeaponDef w in crew.weapons) if (w.ammo != AmmoKind.None && kinds.Add(w.ammo)) crew.AddAmmo(w.ammo, GameConfig.AmmoPerBox[(int)w.ammo]);
                return;
            }
            if (IsWeaponEntry(crew.shopIndex))
            {
                WeaponDef w = WeaponOfTheDay(day);
                if (!Pay(crew, w.price, w.name)) return;
                if (!crew.weapons.Contains(w)) crew.weapons.Add(w);
                crew.weaponIndex = crew.weapons.IndexOf(w);
                if (w.ammo != AmmoKind.None) crew.AddAmmo(w.ammo, GameConfig.AmmoPerBox[(int)w.ammo]);
                crew.RefreshEquipment();
                GameManager.Post(crew.DisplayName + " bought a " + w.name + ".");
                return;
            }
            if (IsArmorEntry(crew.shopIndex))
            {
                ArmorDef a = ArmorOfTheDay(day);
                if (!Pay(crew, a.price, a.name)) return;
                if (crew.armor != null) LootDrop.Spawn(g != null ? g.WorldRoot : null, crew.transform.position + crew.Facing, LootKind.Armor, null, crew.armor, null);
                crew.armor = a;
                crew.RefreshEquipment();
                GameManager.Post(crew.DisplayName + " bought " + a.name + ".");
                return;
            }
            ProductDef p = GameConfig.AllProducts[Mathf.Clamp(crew.shopIndex, 0, GameConfig.AllProducts.Length - 1)];
            if (crew.money < p.price)
            {
                Sfx.Play(SfxId.Error);
                crew.FlashError("Not enough money for " + p.name + " ($" + p.price + ")");
                return;
            }
            crew.money -= p.price;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.AddSales(p.price);
            Sfx.Play(SfxId.Cash);
            crew.ReceiveProduct(p);
        }
    }
}
