using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>One thing kept in a u-boat cart: a product (with its variant), a weapon or an armor.</summary>
    public struct StoredItem
    {
        public ProductDef product;
        public byte variant;
        public WeaponDef weapon;
        public ArmorDef armor;

        public bool IsEmpty { get { return product == null && weapon == null && armor == null; } }
        public string Name { get { return product != null ? product.name : weapon != null ? weapon.name : armor != null ? armor.name : ""; } }
        public Color Color { get { return product != null ? product.color : weapon != null ? weapon.color : armor != null ? armor.color : Color.gray; } }
        public static StoredItem Of(ProductDef p, byte variant = 0) { return new StoredItem { product = p, variant = variant }; }
        public static StoredItem Of(WeaponDef w) { return new StoredItem { weapon = w }; }
        public static StoredItem Of(ArmorDef a) { return new StoredItem { armor = a }; }

        public void Write(BinaryWriter w)
        {
            byte kind = (byte)(product != null ? 1 : weapon != null ? 2 : armor != null ? 3 : 0);
            w.Write(kind);
            w.Write(kind == 1 ? NetDefs.Product(product) : kind == 2 ? NetDefs.Weapon(weapon) : kind == 3 ? NetDefs.Armor(armor) : (byte)0);
            w.Write(variant);
        }

        public static StoredItem Read(BinaryReader r)
        {
            byte kind = r.ReadByte(), id = r.ReadByte(), v = r.ReadByte();
            switch (kind)
            {
                case 1: return new StoredItem { product = NetDefs.Product(id), variant = v };
                case 2: return new StoredItem { weapon = NetDefs.Weapon(id) };
                case 3: return new StoredItem { armor = NetDefs.Armor(id) };
            }
            return new StoredItem();
        }
    }

    /// <summary>What a u-boat cart action does (a LAN client sends it to the host in its input frame).</summary>
    public enum CartAction : byte { None, Take, Store, Craft }

    /// <summary>What a crew member stores from themselves: an item slot, the weapon in hand, or the armor worn.</summary>
    public enum StoreFrom : byte { Item0, Item1, Item2, Weapon, Armor }

    /// <summary>
    /// A u-boat cart in the back room (it replaces the map's decorative pallet boxes): a rack of grocery stock that
    /// holds up to <see cref="GameConfig.UBoatCapacity"/> products, weapons and armor. Crew store and take gear here and
    /// craft weapon upgrades from its stock (<see cref="Recipe"/>). Its contents last from work day to work day, and a
    /// fresh delivery of crafting stock arrives every morning.
    /// </summary>
    public class UBoatCart : MonoBehaviour
    {
        public static readonly List<UBoatCart> All = new List<UBoatCart>();
        public int index;
        public readonly List<StoredItem> items = new List<StoredItem>();

        void OnEnable() { All.Add(this); All.Sort((a, b) => a.index.CompareTo(b.index)); }
        void OnDisable() { All.Remove(this); }

        public bool InReach(Vector3 p) { return Art.FlatDistance(p, transform.position) <= GameConfig.UBoatReach; }
        public bool Full { get { return items.Count >= GameConfig.UBoatCapacity; } }

        /// <summary>The cart nearest a point within reach, or null.</summary>
        public static UBoatCart Near(Vector3 p)
        {
            UBoatCart best = null;
            float bestD = GameConfig.UBoatReach;
            foreach (UBoatCart c in All)
            {
                if (c == null) continue;
                float d = Art.FlatDistance(p, c.transform.position);
                if (d <= bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>How far the cart's sprite card slides toward the camera, so the cart draws over the floor it stands on.</summary>
        public const float CardDepth = 0.4f;

        public static UBoatCart Build(Transform parent, Vector3 at, float yaw, int index)
        {
            GameObject go = Art.Empty("U-Boat Cart " + (index + 1), parent, at);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            UBoatCart c = go.AddComponent<UBoatCart>();
            c.index = index;
            Color steel = new Color(0.55f, 0.57f, 0.6f), dark = new Color(0.2f, 0.2f, 0.22f);
            GameObject deck = Art.Box("Deck", go.transform, new Vector3(0f, 0.35f, 0f), new Vector3(1.6f, 0.08f, 0.7f), steel, true);
            // LEV-65: the Item Generator Pipeline's cart (prop_UBoatCart from its long side, prop_UBoatCart_end end-on,
            // whichever the camera sees more of). The deck keeps its collider, unseen, so physics and the NavMesh bake
            // are unchanged.
            Vector3 along = go.transform.right, viewRight = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            Sprite look = ItemSprites.UBoatCart(Mathf.Abs(Vector3.Dot(along, viewRight)) < 0.5f);
            if (look != null)
            {
                Renderer r = deck.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                ItemSprites.Card("Look", go.transform, Vector3.zero, look, CardDepth);
                return c;
            }
            // Fallback without the ItemLibrary: a steel deck on casters with two tall end frames and a few boxes of stock.
            Art.Box("EndA", go.transform, new Vector3(-0.78f, 0.95f, 0f), new Vector3(0.05f, 1.2f, 0.7f), steel, false);
            Art.Box("EndB", go.transform, new Vector3(0.78f, 0.95f, 0f), new Vector3(0.05f, 1.2f, 0.7f), steel, false);
            for (int i = 0; i < 4; i++)
                Art.Box("Caster", go.transform, new Vector3(i < 2 ? -0.65f : 0.65f, 0.1f, i % 2 == 0 ? -0.25f : 0.25f), new Vector3(0.12f, 0.18f, 0.12f), dark, false);
            Art.Box("Stock1", go.transform, new Vector3(-0.35f, 0.62f, 0f), new Vector3(0.6f, 0.45f, 0.5f), Art.Cardboard, false);
            Art.Box("Stock2", go.transform, new Vector3(0.35f, 0.58f, 0.05f), new Vector3(0.5f, 0.38f, 0.45f), Art.Cardboard * 0.9f, false);
            return c;
        }

        /// <summary>Puts something in the cart; false when it is full.</summary>
        public bool Add(StoredItem s)
        {
            if (s.IsEmpty || Full) return false;
            items.Add(s);
            return true;
        }

        /// <summary>The morning delivery: this cart's list (by its index), as much as fits.</summary>
        public void Deliver()
        {
            ProductDef[] list = GameConfig.UBoatDeliveries[index % GameConfig.UBoatDeliveries.Length];
            foreach (ProductDef p in list) if (!Add(StoredItem.Of(p, ItemSprites.RollVariant()))) break;
        }

        /// <summary>Host: a crew member takes item i (a product into a free slot, a weapon into their hands, armor onto
        /// them, dropping what they wore).</summary>
        public bool Take(CrewMember c, int i)
        {
            if (c == null || i < 0 || i >= items.Count || !InReach(c.transform.position)) return false;
            StoredItem s = items[i];
            if (s.product != null)
            {
                int slot = c.FreeItemSlot();
                if (slot < 0) { c.FlashError("Item slots full"); Sfx.Play(SfxId.Error); return false; }
                c.items[slot] = s.product;
                c.itemVariants[slot] = (byte)ItemSprites.Shown(s.variant);
            }
            else if (s.weapon != null)
            {
                if (!c.weapons.Contains(s.weapon)) c.weapons.Add(s.weapon);
                c.weaponIndex = c.weapons.IndexOf(s.weapon);
            }
            else if (s.armor != null)
            {
                ArmorDef worn = c.armor;
                c.armor = s.armor;
                items.RemoveAt(i);
                if (worn != null) items.Insert(Mathf.Min(i, items.Count), StoredItem.Of(worn)); // swap the worn armor in
                c.RefreshEquipment();
                Sfx.Play(SfxId.Pickup, 0.6f);
                return true;
            }
            items.RemoveAt(i);
            c.RefreshEquipment();
            Sfx.Play(SfxId.Pickup, 0.6f);
            return true;
        }

        /// <summary>Host: a crew member stores an item slot, the weapon in hand (never the box cutter) or their armor.</summary>
        public bool Store(CrewMember c, StoreFrom from)
        {
            if (c == null || !InReach(c.transform.position)) return false;
            if (Full) { c.FlashError("This u-boat cart is full"); Sfx.Play(SfxId.Error); return false; }
            switch (from)
            {
                case StoreFrom.Item0: case StoreFrom.Item1: case StoreFrom.Item2:
                    int i = (int)from;
                    if (c.items[i] == null) return false;
                    Add(StoredItem.Of(c.items[i], c.itemVariants[i]));
                    c.items[i] = null;
                    c.itemVariants[i] = ItemSprites.NoVariant;
                    break;
                case StoreFrom.Weapon:
                    WeaponDef w = c.CurrentWeapon;
                    if (w == GameConfig.BoxCutter || !c.weapons.Contains(w)) { c.FlashError("Keep your box cutter"); return false; }
                    Add(StoredItem.Of(w));
                    c.weapons.Remove(w);
                    c.weaponIndex = Mathf.Clamp(c.weaponIndex, 0, Mathf.Max(0, c.weapons.Count - 1));
                    break;
                case StoreFrom.Armor:
                    if (c.armor == null) return false;
                    Add(StoredItem.Of(c.armor));
                    c.armor = null;
                    break;
            }
            c.RefreshEquipment();
            Sfx.Play(SfxId.Pickup, 0.5f);
            return true;
        }

        /// <summary>Takes one of a product from the cart; false if it has none.</summary>
        public bool TakeProduct(ProductDef p)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].product == p) { items.RemoveAt(i); return true; }
            return false;
        }

        public int Count(ProductDef p)
        {
            int n = 0;
            for (int i = 0; i < items.Count; i++) if (items[i].product == p) n++;
            return n;
        }

        // ---------------------------------------------------------------- LAN (in the host's snapshot globals)

        public static void WriteAll(BinaryWriter w)
        {
            w.Write((byte)All.Count);
            foreach (UBoatCart c in All)
            {
                w.Write((byte)c.index);
                w.Write((byte)c.items.Count);
                foreach (StoredItem s in c.items) s.Write(w);
            }
        }

        public static void ReadAll(BinaryReader r)
        {
            int n = r.ReadByte();
            for (int k = 0; k < n; k++)
            {
                int idx = r.ReadByte(), count = r.ReadByte();
                UBoatCart c = All.Find(x => x != null && x.index == idx);
                if (c != null) c.items.Clear();
                for (int i = 0; i < count; i++)
                {
                    StoredItem s = StoredItem.Read(r);
                    if (c != null && !s.IsEmpty) c.items.Add(s);
                }
            }
        }
    }

    /// <summary>
    /// A u-boat cart recipe: products used up (from the crew member's item slots first, then the cart), a weapon the
    /// crew member must carry (replaced by the result), and what comes out. Crafting takes a few seconds standing at the
    /// cart.
    /// </summary>
    public class Recipe
    {
        public string label;
        public ProductDef[] uses = new ProductDef[0];
        public WeaponDef upgrades;      // the weapon it changes (must be carried)
        public WeaponDef makesWeapon;
        public ProductDef makes;
        public int makesCount = 1;
        public bool tapesArmor;         // duct tape on the armor worn
        public float seconds = 3f;

        public static readonly Recipe[] All =
        {
            new Recipe { label = "Cut a tote bag into cloth strips", uses = new[] { GameConfig.ToteBag }, makes = GameConfig.ClothStrips, makesCount = 2, seconds = 2.5f },
            new Recipe { label = "Molotov cocktail (vodka + cloth strips)", uses = new[] { GameConfig.Vodka, GameConfig.ClothStrips }, makes = GameConfig.Molotov, seconds = 3f },
            new Recipe { label = "Sharpen the fire axe (whetstone)", uses = new[] { GameConfig.Whetstone }, upgrades = GameConfig.FireAxe, makesWeapon = GameConfig.SharpenedFireAxe, seconds = 4f },
            new Recipe { label = "Sharpen the crowbar (whetstone)", uses = new[] { GameConfig.Whetstone }, upgrades = GameConfig.Crowbar, makesWeapon = GameConfig.SharpenedCrowbar, seconds = 4f },
            new Recipe { label = "Razor blades on the baseball bat", uses = new[] { GameConfig.RazorBlades }, upgrades = GameConfig.BaseballBat, makesWeapon = GameConfig.RazorBat, seconds = 4f },
            new Recipe { label = "Barbed wire on the baseball bat", uses = new[] { GameConfig.BarbedWire }, upgrades = GameConfig.BaseballBat, makesWeapon = GameConfig.BarbedWireBat, seconds = 4f },
            new Recipe { label = "Tape up your armor (duct tape: +10% protection)", uses = new[] { GameConfig.DuctTape }, tapesArmor = true, seconds = 3f },
        };

        /// <summary>Why it can't be made right now ("" when it can).</summary>
        public string Missing(CrewMember c, UBoatCart cart)
        {
            if (upgrades != null && !c.weapons.Contains(upgrades)) return "needs a " + upgrades.name;
            if (tapesArmor && c.armor == null) return "wear armor first";
            if (tapesArmor && c.TapedArmor == c.armor) return "already taped";
            Dictionary<ProductDef, int> need = new Dictionary<ProductDef, int>();
            foreach (ProductDef p in uses) need[p] = need.ContainsKey(p) ? need[p] + 1 : 1;
            foreach (KeyValuePair<ProductDef, int> kv in need)
            {
                int have = cart != null ? cart.Count(kv.Key) : 0;
                for (int i = 0; i < c.items.Length; i++) if (c.items[i] == kv.Key) have++;
                if (have < kv.Value) return "needs " + kv.Key.name;
            }
            if (makes != null && cart == null && c.FreeItemSlot() < 0) return "no room";
            return "";
        }

        /// <summary>Host: uses up the ingredients and gives the result (into a free slot, else into the cart).</summary>
        public bool Apply(CrewMember c, UBoatCart cart)
        {
            if (Missing(c, cart).Length > 0) return false;
            foreach (ProductDef p in uses)
            {
                bool used = false;
                for (int i = 0; i < c.items.Length && !used; i++)
                    if (c.items[i] == p) { c.items[i] = null; c.itemVariants[i] = ItemSprites.NoVariant; used = true; }
                if (!used && cart != null) cart.TakeProduct(p);
            }
            if (makesWeapon != null)
            {
                int i = c.weapons.IndexOf(upgrades);
                if (i >= 0) c.weapons[i] = makesWeapon;
                else c.weapons.Add(makesWeapon);
                c.weaponIndex = c.weapons.IndexOf(makesWeapon);
            }
            if (makes != null)
                for (int n = 0; n < makesCount; n++)
                {
                    int slot = c.FreeItemSlot();
                    if (slot >= 0) { c.items[slot] = makes; c.itemVariants[slot] = ItemSprites.RollVariant(); }
                    else if (cart != null) cart.Add(StoredItem.Of(makes, ItemSprites.RollVariant()));
                }
            if (tapesArmor) c.TapedArmor = c.armor;
            c.RefreshEquipment();
            Sfx.Play(SfxId.Complete, 0.7f);
            GameManager.Post(c.DisplayName + " made " + (makesWeapon != null ? "a " + makesWeapon.name : makes != null ? (makesCount > 1 ? makesCount + " " + makes.name : "a " + makes.name) : "taped-up armor") + ".");
            return true;
        }
    }

    /// <summary>A dropped banana peel: the first enemy to step on it slips and falls over for a couple of seconds.</summary>
    public class BananaTrap : MonoBehaviour
    {
        public static readonly List<BananaTrap> All = new List<BananaTrap>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static BananaTrap Drop(Transform parent, Vector3 at)
        {
            at.y = 0f;
            GameObject go = Art.Empty("Banana Peel", parent, at);
            Color peel = new Color(0.95f, 0.85f, 0.25f);
            for (int i = 0; i < 3; i++)
            {
                GameObject flap = Art.Box("Peel", go.transform, Vector3.zero, new Vector3(0.12f, 0.03f, 0.32f), peel, false);
                flap.transform.localPosition = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0.03f, 0.13f);
                flap.transform.localRotation = Quaternion.Euler(0f, i * 120f, 0f);
            }
            return go.AddComponent<BananaTrap>();
        }

        void Update()
        {
            if (!Net.Simulates) return; // the host trips enemies; clients see the peel go
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || !e.IsAlive || e.Slipping) continue;
                if (Art.FlatDistance(e.transform.position, transform.position) <= GameConfig.BananaTrapRadius + (e.IsBoss ? 0.8f : 0f))
                {
                    e.Slip(e.IsBoss ? GameConfig.BananaSlipSeconds * 0.5f : GameConfig.BananaSlipSeconds);
                    Sfx.Play(SfxId.Splat, 0.5f);
                    GameManager.Post(e.def.name + " slipped on a banana peel!");
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}
