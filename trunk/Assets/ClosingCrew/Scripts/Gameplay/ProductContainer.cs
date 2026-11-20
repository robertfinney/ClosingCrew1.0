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
            stock = Mathf.Min(GameConfig.ContainerCapacity, stock + GameConfig.UnitsPerBox);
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
            product = null;
            if (stock <= 0 || products == null || products.Length == 0) return false;
            stock--;
            product = products[Random.Range(0, products.Length)];
            RefreshVisual();
            return true;
        }

        public void BuildStockVisuals(Vector3 shelfSize)
        {
            int n = GameConfig.ContainerCapacity;
            for (int i = 0; i < n; i++)
            {
                int row = i / (n / 2);
                int col = i % (n / 2);
                float along = -shelfSize.z * 0.5f + 0.5f + col * ((shelfSize.z - 1f) / (n / 2 - 1));
                Vector3 local = new Vector3(row == 0 ? -0.25f : 0.25f, shelfSize.y + 0.15f, along);
                ProductDef p = products[i % products.Length];
                GameObject g = Art.Box("Stock", transform, local, new Vector3(0.35f, 0.3f, 0.35f), p.color, false);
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

        void RefreshVisual()
        {
            for (int i = 0; i < stockVisuals.Count; i++)
                if (stockVisuals[i] != null) stockVisuals[i].SetActive(i < stock);
        }
    }
}
