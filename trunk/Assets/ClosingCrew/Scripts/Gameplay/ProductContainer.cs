using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A store shelf. Crew place carried product boxes on its edge, open them with an attack, then
    /// stand nearby to unload them. Two open boxes fill the container to max capacity.
    /// </summary>
    public class ProductContainer : TaskZone
    {
        public static readonly List<ProductContainer> Containers = new List<ProductContainer>();

        public string displayName;
        public ProductDef[] products;
        public int stock;
        public bool everFilled;
        public int unloadedUnits; // lifetime units unloaded (customers taking stock does not undo this)
        public Vector3[] stageSlots = new Vector3[2];
        [Tooltip("Direction the shelf (and its aisle) runs. Customers browse along it.")]
        public Vector3 aisleAxis = Vector3.forward;

        /// <summary>A spot in the aisle beside this shelf where a customer browses.</summary>
        public Vector3 BrowseSpot()
        {
            Vector3 side = Vector3.Cross(Vector3.up, aisleAxis).normalized;
            return Anchor + side * Random.Range(-0.5f, 0.5f) + aisleAxis.normalized * Random.Range(-2f, 2f);
        }
        public readonly List<ProductBox> staged = new List<ProductBox>();

        readonly List<GameObject> stockVisuals = new List<GameObject>();
        // Each stock slot's unit: its product and cosmetic variant (slots below `stock` hold units on the shelf).
        // Null until BuildStockVisuals; a shelf without them takes a random product as before.
        ProductDef[] unitProducts;
        byte[] unitVariants;
        SpriteRenderer[] stockSprites;
        Sprite[] shownSprites;

        /// <summary>The unit in a stock slot (0..ContainerCapacity-1), or false. Slots below <see cref="stock"/> are on the shelf.</summary>
        public bool UnitAt(int slot, out ProductDef product, out byte variant)
        {
            product = null;
            variant = ItemSprites.NoVariant;
            if (unitProducts == null || slot < 0 || slot >= unitProducts.Length) return false;
            product = unitProducts[slot];
            variant = unitVariants[slot];
            return product != null;
        }

        /// <summary>The stock slot's sprite card, or null when the shelf draws today's boxes.</summary>
        public SpriteRenderer StockSprite(int slot)
        {
            return stockSprites != null && slot >= 0 && slot < stockSprites.Length ? stockSprites[slot] : null;
        }

        protected override void OnEnable() { base.OnEnable(); Containers.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Containers.Remove(this); }

        public override bool IsAvailable { get { return stock < GameConfig.ContainerCapacity && FirstOpenBox() != null; } }

        public override string Label { get { return "Unload box into " + displayName; } }

        ProductBox FirstOpenBox()
        {
            for (int i = 0; i < staged.Count; i++)
                if (staged[i] != null && staged[i].state == BoxState.StagedOpen) return staged[i];
            return null;
        }

        public bool CanStage
        {
            get
            {
                if (staged.Count >= stageSlots.Length) return false;
                int pending = 0;
                for (int i = 0; i < staged.Count; i++)
                    if (staged[i] != null && staged[i].state != BoxState.StagedEmpty) pending++;
                // Based on lifetime units so every shelf receives exactly its share of the truck's boxes,
                // even if customers buy from a shelf before it is completely stocked.
                return unloadedUnits + (pending + 1) * GameConfig.UnitsPerBox <= GameConfig.ContainerCapacity;
            }
        }

        public void Stage(ProductBox box)
        {
            int slot = 0;
            for (int s = 0; s < stageSlots.Length; s++)
            {
                bool used = false;
                for (int i = 0; i < staged.Count; i++)
                    if (staged[i] != null && staged[i].slotIndex == s) used = true;
                if (!used) { slot = s; break; }
            }
            staged.Add(box);
            box.slotIndex = slot;
            box.PlaceOnContainer(this, transform.position + stageSlots[slot]);
        }

        public void Unstage(ProductBox box)
        {
            staged.Remove(box);
        }

        protected override void OnCompleted(CrewMember crew)
        {
            ProductBox box = FirstOpenBox();
            if (box != null) box.SetEmpty();
            int before = stock;
            stock = Mathf.Min(GameConfig.ContainerCapacity, stock + GameConfig.UnitsPerBox);
            for (int i = before; i < stock; i++) StockSlot(i); // the truck's units: each rolls its variant
            unloadedUnits += GameConfig.UnitsPerBox;
            if ((stock >= GameConfig.ContainerCapacity || unloadedUnits >= GameConfig.ContainerCapacity) && !everFilled)
            {
                everFilled = true;
                GameManager.Post(displayName + " is fully stocked!");
            }
            RefreshVisual();
        }

        public bool TakeUnit(out ProductDef product)
        {
            byte variant;
            return TakeUnit(out product, out variant);
        }

        /// <summary>Takes a random unit off the shelf, with its variant. The top slot's unit fills the gap it leaves.</summary>
        public bool TakeUnit(out ProductDef product, out byte variant)
        {
            product = null;
            variant = ItemSprites.NoVariant;
            if (stock <= 0 || products == null || products.Length == 0) return false;
            if (unitProducts == null || stock > unitProducts.Length)
            {
                stock--;
                product = products[Random.Range(0, products.Length)];
                variant = ItemSprites.RollVariant();
                RefreshVisual();
                return true;
            }
            int slot = Random.Range(0, stock);
            int top = stock - 1;
            product = unitProducts[slot] ?? products[slot % products.Length];
            variant = unitVariants[slot];
            unitProducts[slot] = unitProducts[top];
            unitVariants[slot] = unitVariants[top];
            stock--;
            RefreshVisual();
            return true;
        }

        /// <summary>Puts a fresh unit in a slot: the shelf's product for that place in the rows, with a rolled variant.</summary>
        void StockSlot(int slot)
        {
            if (unitProducts == null || slot < 0 || slot >= unitProducts.Length || products == null || products.Length == 0) return;
            unitProducts[slot] = products[slot % products.Length];
            unitVariants[slot] = ItemSprites.RollVariant();
        }

        public void BuildStockVisuals(Vector3 shelfSize)
        {
            int n = GameConfig.ContainerCapacity;
            unitProducts = new ProductDef[n];
            unitVariants = new byte[n];
            stockSprites = new SpriteRenderer[n];
            shownSprites = new Sprite[n];
            for (int i = 0; i < n; i++) StockSlot(i);
            for (int i = 0; i < n; i++)
            {
                int row = i / (n / 2);
                int col = i % (n / 2);
                float along = -shelfSize.z * 0.5f + 0.5f + col * ((shelfSize.z - 1f) / (n / 2 - 1));
                Vector3 local = new Vector3(row == 0 ? -0.25f : 0.25f, shelfSize.y + 0.15f, along);
                ProductDef p = products[i % products.Length];
                // The unit's world sprite (billboarded, standing on the shelf), or today's coloured box.
                Sprite s = ItemSprites.World(p, unitVariants[i]);
                GameObject g;
                if (s != null)
                {
                    local.y -= 0.15f; // the sprite's pivot is its bottom: stand it on the shelf top
                    stockSprites[i] = ItemSprites.Card("Stock", transform, local, s);
                    shownSprites[i] = s;
                    g = stockSprites[i].gameObject;
                }
                else g = Art.Box("Stock", transform, local, new Vector3(0.35f, 0.3f, 0.35f), p.color, false);
                stockVisuals.Add(g);
            }
            RefreshVisual();
        }

        /// <summary>LAN client: the host's stock (the shelf shows that many products).</summary>
        public void ApplyNet(int newStock, bool filled, int unloaded)
        {
            stock = newStock;
            everFilled = filled;
            unloadedUnits = unloaded;
            RefreshVisual();
        }

        /// <summary>Host: every unit on the shelf as one byte each (NetDefs product id &lt;&lt; 2 | variant).</summary>
        public int WriteNetUnits(byte[] into)
        {
            int n = unitProducts == null ? 0 : Mathf.Min(stock, Mathf.Min(unitProducts.Length, into.Length));
            for (int i = 0; i < n; i++) into[i] = (byte)((NetDefs.Product(unitProducts[i]) << 2) | (unitVariants[i] & 3));
            return n;
        }

        /// <summary>LAN client: the host's units (sent after ApplyNet's stock), so the shelf shows the same variants.</summary>
        public void ApplyNetUnits(byte[] units, int count)
        {
            if (unitProducts == null) return;
            bool changed = false;
            for (int i = 0; i < count && i < unitProducts.Length; i++)
            {
                ProductDef p = NetDefs.Product((byte)(units[i] >> 2));
                byte v = (byte)(units[i] & 3);
                if (p == null) continue;
                if (p != unitProducts[i] || v != unitVariants[i]) changed = true;
                unitProducts[i] = p;
                unitVariants[i] = v;
            }
            if (changed) RefreshVisual();
        }

        void RefreshVisual()
        {
            for (int i = 0; i < stockVisuals.Count; i++)
            {
                if (stockVisuals[i] == null) continue;
                bool on = i < stock;
                if (stockVisuals[i].activeSelf != on) stockVisuals[i].SetActive(on);
                if (!on || stockSprites == null || stockSprites[i] == null || unitProducts[i] == null) continue;
                Sprite s = ItemSprites.World(unitProducts[i], unitVariants[i]);
                if (s != null && s != shownSprites[i]) { stockSprites[i].sprite = s; shownSprites[i] = s; }
            }
        }
    }
}
