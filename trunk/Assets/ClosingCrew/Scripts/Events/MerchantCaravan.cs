using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The merchant caravan (a daytime event from work day 4 on): a painted wagon and stall in the parking lot that sells
    /// merchant-only weapons, armor and items, plus the odd piece of rare everyday gear at a markup. Each offer sells
    /// once. Crew pay from their own money (their salary), exactly like the service desk: Q / next shows the next offer,
    /// E / interact buys it. It drives off at nightfall.
    /// </summary>
    public class MerchantCaravan : MonoBehaviour
    {
        public static readonly List<MerchantCaravan> All = new List<MerchantCaravan>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public class Offer
        {
            public StoredItem item;
            public int price;
            public bool sold;
        }

        public readonly List<Offer> offers = new List<Offer>();
        Transform stall;

        /// <summary>Where crew stand to trade: in front of the stall.</summary>
        public Vector3 StallPoint { get { return stall != null ? stall.position : transform.position; } }
        public bool InReach(Vector3 p) { return Art.FlatDistance(p, StallPoint) <= GameConfig.MerchantReach; }

        public static MerchantCaravan Near(Vector3 p)
        {
            foreach (MerchantCaravan m in All) if (m != null && m.InReach(p)) return m;
            return null;
        }

        public int OffersLeft { get { int n = 0; foreach (Offer o in offers) if (!o.sold) n++; return n; } }

        /// <summary>Host: a caravan with freshly rolled stock. LAN clients spawn it from the host's offers.</summary>
        public static MerchantCaravan Spawn(Transform parent, Vector3 at, System.Random rng)
        {
            MerchantCaravan m = Build(parent, at);
            if (rng != null) m.RollOffers(rng);
            return m;
        }

        /// <summary>Local z of the counter's front edge, where the caravan sprite's pivot stands (the stall is at -1.4).</summary>
        public const float CounterFront = -0.6f;

        static MerchantCaravan Build(Transform parent, Vector3 at)
        {
            at.y = 0f;
            GameObject go = Art.Empty("Merchant Caravan", parent, at);
            MerchantCaravan m = go.AddComponent<MerchantCaravan>();
            m.stall = Art.Empty("Stall", go.transform, at + new Vector3(0f, 0f, -1.4f)).transform;
            Color red = new Color(0.6f, 0.12f, 0.1f), gold = new Color(0.85f, 0.65f, 0.2f), wood = new Color(0.45f, 0.3f, 0.18f);
            GameObject wagon = Art.Box("Wagon", go.transform, new Vector3(0f, 1.2f, 1.2f), new Vector3(3.2f, 2f, 1.8f), red, true);
            // LEV-65: the Item Generator Pipeline's caravan (prop_Caravan: the painted wagon, the awning over a counter of
            // crates, lanterns). Its pivot is the counter's front edge, so the card stands there and the stall point
            // stays in front of the counter. The wagon and counter keep their colliders, unseen.
            Sprite look = ItemSprites.Caravan;
            if (look != null)
            {
                GameObject counter = Art.Box("Counter", go.transform, new Vector3(0f, 0.5f, -0.3f), new Vector3(2.4f, 1f, 0.6f), wood, true);
                foreach (GameObject b in new[] { wagon, counter })
                {
                    Renderer r = b.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                }
                ItemSprites.Card("Look", go.transform, new Vector3(0f, 0f, CounterFront), look, 0.3f);
                return m;
            }
            // Fallback without the ItemLibrary: a painted wagon, an awning over a counter of crates, lanterns.
            Art.Box("Trim", go.transform, new Vector3(0f, 2.25f, 1.2f), new Vector3(3.3f, 0.15f, 1.9f), gold, false);
            for (int i = 0; i < 4; i++)
                Art.Prim(PrimitiveType.Cylinder, "Wheel", go.transform, new Vector3(i < 2 ? -1.2f : 1.2f, 0.45f, i % 2 == 0 ? 0.3f : 2.1f), new Vector3(0.9f, 0.06f, 0.9f), wood, false)
                   .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Art.Box("Counter", go.transform, new Vector3(0f, 0.5f, -0.3f), new Vector3(2.4f, 1f, 0.6f), wood, true);
            Art.Box("Awning", go.transform, new Vector3(0f, 2.1f, -0.4f), new Vector3(2.8f, 0.08f, 1.2f), gold, false);
            Art.Box("CrateA", go.transform, new Vector3(-0.7f, 1.15f, -0.3f), new Vector3(0.5f, 0.3f, 0.4f), Art.Cardboard, false);
            Art.Box("CrateB", go.transform, new Vector3(0.6f, 1.15f, -0.3f), new Vector3(0.6f, 0.3f, 0.4f), Art.Cardboard * 0.85f, false);
            return m;
        }

        /// <summary>Six offers: merchant-only gear first, then a little rare everyday gear at a markup.</summary>
        void RollOffers(System.Random rng)
        {
            List<Offer> pool = new List<Offer>();
            foreach (WeaponDef w in GameConfig.AllWeapons) if (w.tier == GameConfig.MerchantTier) pool.Add(new Offer { item = StoredItem.Of(w), price = w.price });
            foreach (ArmorDef a in GameConfig.AllArmors) if (a.tier == GameConfig.MerchantTier) pool.Add(new Offer { item = StoredItem.Of(a), price = a.price });
            foreach (ProductDef p in GameConfig.MerchantItems) pool.Add(new Offer { item = StoredItem.Of(p, 1), price = p.price });
            List<Offer> rare = new List<Offer>();
            foreach (WeaponDef w in GameConfig.AllWeapons) if (w.tier == 2 && w.price > 0) rare.Add(new Offer { item = StoredItem.Of(w), price = Mathf.RoundToInt(w.price * GameConfig.MerchantMarkup) });
            foreach (ArmorDef a in GameConfig.AllArmors) if (a.tier == 2 && a.price > 0) rare.Add(new Offer { item = StoredItem.Of(a), price = Mathf.RoundToInt(a.price * GameConfig.MerchantMarkup) });
            Shuffle(pool, rng);
            Shuffle(rare, rng);
            offers.Clear();
            for (int i = 0; i < pool.Count && offers.Count < GameConfig.MerchantOffers - 1; i++) offers.Add(pool[i]);
            for (int i = 0; i < rare.Count && offers.Count < GameConfig.MerchantOffers; i++) offers.Add(rare[i]);
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); T t = list[i]; list[i] = list[j]; list[j] = t; }
        }

        /// <summary>Host: a crew member buys offer i with their own money (their salary).</summary>
        public bool Buy(CrewMember c, int i)
        {
            if (c == null || i < 0 || i >= offers.Count || !InReach(c.transform.position)) return false;
            Offer o = offers[i];
            if (o.sold) { c.FlashError("Sold out"); Sfx.Play(SfxId.Error); return false; }
            if (c.money < o.price) { c.FlashError("Not enough money for " + o.item.Name + " ($" + o.price + ", you have $" + c.money + ")"); Sfx.Play(SfxId.Error); return false; }
            if (o.item.product != null && c.FreeItemSlot() < 0) { c.FlashError("Item slots full"); Sfx.Play(SfxId.Error); return false; }
            c.money -= o.price;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.AddSales(o.price);
            o.sold = true;
            StoredItem s = o.item;
            if (s.product != null)
            {
                int slot = c.FreeItemSlot();
                c.items[slot] = s.product;
                c.itemVariants[slot] = 1;
            }
            else if (s.weapon != null)
            {
                if (!c.weapons.Contains(s.weapon)) c.weapons.Add(s.weapon);
                c.weaponIndex = c.weapons.IndexOf(s.weapon);
                if (s.weapon.ammo != AmmoKind.None) c.AddAmmo(s.weapon.ammo, GameConfig.AmmoPerBox[(int)s.weapon.ammo]);
            }
            else if (s.armor != null)
            {
                if (c.armor != null) LootDrop.Spawn(gm != null ? gm.WorldRoot : transform.parent, c.transform.position + c.Facing, LootKind.Armor, null, c.armor, null);
                c.armor = s.armor;
            }
            c.RefreshEquipment();
            Sfx.Play(SfxId.Cash);
            GameManager.Post(c.DisplayName + " bought " + s.Name + " from the merchant for $" + o.price + ".");
            return true;
        }

        /// <summary>Host: the caravan drives off.</summary>
        public void Leave()
        {
            GameManager.Post("The merchant caravan packs up and drives off.");
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- LAN

        public void WriteSpawn(BinaryWriter w)
        {
            w.Write((byte)offers.Count);
            foreach (Offer o in offers) { o.item.Write(w); w.Write((ushort)Mathf.Clamp(o.price, 0, 65535)); }
        }

        public static MerchantCaravan ReadSpawn(BinaryReader r, Transform parent, Vector3 at)
        {
            MerchantCaravan m = Build(parent, at);
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) m.offers.Add(new Offer { item = StoredItem.Read(r), price = r.ReadUInt16() });
            return m;
        }

        public void WriteState(BinaryWriter w)
        {
            int mask = 0;
            for (int i = 0; i < offers.Count && i < 16; i++) if (offers[i].sold) mask |= 1 << i;
            w.Write((ushort)mask);
        }

        public void ReadState(BinaryReader r)
        {
            int mask = r.ReadUInt16();
            for (int i = 0; i < offers.Count && i < 16; i++) offers[i].sold = (mask & (1 << i)) != 0;
        }
    }
}
