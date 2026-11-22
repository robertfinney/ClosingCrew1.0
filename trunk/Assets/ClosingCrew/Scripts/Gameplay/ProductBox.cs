using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    public enum BoxState { Loose, Carried, OnCart, StagedSealed, StagedOpen, StagedEmpty }

    /// <summary>
    /// Product box broken off a pallet. Picked up by walking into it, placed on a container's edge,
    /// opened by attacking it, unloaded, then flattened into cardboard by attacking it again.
    /// A carried box can also ride on a shopping cart, which unloads it onto a shelf's edge.
    /// </summary>
    public class ProductBox : Hittable
    {
        public static readonly List<ProductBox> Boxes = new List<ProductBox>();

        public BoxState state = BoxState.Loose;
        public ProductContainer container;
        public ShoppingCart cart;
        public int slotIndex;

        GameObject lid;
        GameObject body;
        bool flattened;

        protected override void OnEnable() { base.OnEnable(); Boxes.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Boxes.Remove(this); }

        public override bool Targetable { get { return !flattened && (state == BoxState.StagedSealed || state == BoxState.StagedEmpty); } }

        public static ProductBox Spawn(Transform parent, Vector3 position)
        {
            GameObject go = Art.Empty("ProductBox", parent, position);
            ProductBox b = go.AddComponent<ProductBox>();
            b.team = Team.Neutral;
            b.body = Art.TileBox("Body", go.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.7f, 0.6f, 0.7f), VoxelTile.Cardboard, Color.white);
            b.lid = Art.TileBox("Tape", go.transform, new Vector3(0f, 0.61f, 0f), new Vector3(0.12f, 0.02f, 0.72f), VoxelTile.PlasticWhite, new Color(0.9f, 0.82f, 0.6f));
            return b;
        }

        public void PickUp(Transform carryPoint)
        {
            state = BoxState.Carried;
            cart = null;
            transform.SetParent(carryPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        public void Drop(Transform worldParent, Vector3 position)
        {
            state = BoxState.Loose;
            cart = null;
            transform.SetParent(worldParent, true);
            transform.localScale = Vector3.one;
            position.y = 0f;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        public void PlaceOnContainer(ProductContainer c, Vector3 position)
        {
            container = c;
            cart = null;
            state = BoxState.StagedSealed;
            transform.SetParent(c.transform.parent, true);
            transform.localScale = Vector3.one;
            position.y = 0f;
            transform.position = position;
            transform.rotation = Quaternion.identity;
        }

        /// <summary>Rides in a cart's basket (scaled down to fit) until the cart unloads it at a shelf.</summary>
        public void LoadOnCart(ShoppingCart c, Vector3 localPosition, float scale)
        {
            cart = c;
            state = BoxState.OnCart;
            transform.SetParent(c.transform, false);
            transform.localPosition = localPosition;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * scale;
        }

        public void SetEmpty()
        {
            state = BoxState.StagedEmpty;
            if (body != null) body.GetComponent<Renderer>().sharedMaterial = Art.TileMat(VoxelTile.Cardboard, new Color(0.7f, 0.66f, 0.6f)); // emptied: darker cardboard
        }

        /// <summary>LAN client: shows the host's box state (an opened lid, an emptied box).</summary>
        public void ApplyNetState(BoxState s)
        {
            if (s == state) return;
            if ((s == BoxState.StagedOpen || s == BoxState.StagedEmpty) && lid != null) lid.transform.localScale = new Vector3(0.72f, 0.02f, 0.12f);
            if (s == BoxState.StagedEmpty) SetEmpty();
            else state = s;
        }

        public override void ReceiveHit(float damage, Team attackerTeam, CrewMember attacker)
        {
            if (attackerTeam != Team.Crew || flattened) return;
            if (state == BoxState.StagedSealed)
            {
                state = BoxState.StagedOpen;
                if (lid != null) lid.transform.localScale = new Vector3(0.72f, 0.02f, 0.12f);
                Sfx.Play(SfxId.Pickup, 0.5f);
            }
            else if (state == BoxState.StagedEmpty)
            {
                flattened = true;
                if (container != null) container.Unstage(this);
                Cardboard.Flatten(transform.parent, transform.position); // the closest cart's lower shelf, or the ground
                Sfx.Play(SfxId.Swing, 0.8f);
                Destroy(gameObject);
            }
        }
    }
}
