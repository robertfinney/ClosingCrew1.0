using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// "Collect Carts": push stray carts (E to grab) into the cart corral in the parking lot.
    /// Carts also haul product boxes (GDD Procedures): a crew member who moves near a cart while carrying
    /// a product box puts the box on the cart. Pushing a loaded cart up to a shelf unloads the boxes onto
    /// the shelf's edge, one at a time. A loaded cart can't be returned to the corral.
    /// </summary>
    public class ShoppingCart : MonoBehaviour
    {
        public static readonly List<ShoppingCart> All = new List<ShoppingCart>();
        public static Vector3 CorralPoint;
        public const float CorralRadius = 3f;
        /// <summary>Boxes a cart holds: two side by side, two layers high.</summary>
        public const int Capacity = 4;
        /// <summary>How close a crew member carrying a box must be to the cart to load it.</summary>
        public const float LoadRadius = 1.6f;
        const float BoxScale = 0.65f;
        const float UnloadInterval = 0.25f;
        static int parkedCount;

        public bool parked;
        public CrewMember pusher;
        public readonly List<ProductBox> load = new List<ProductBox>();

        float unloadTimer;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static void ResetStatics() { parkedCount = 0; }

        public bool CanLoad { get { return !parked && load.Count < Capacity; } }

        public static ShoppingCart Spawn(Transform parent, Vector3 position)
        {
            GameObject go = Art.Empty("ShoppingCart", parent, position);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            Color metal = new Color(0.55f, 0.57f, 0.6f);
            Art.Box("Basket", go.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.6f, 0.45f, 0.9f), metal, false);
            Art.Box("Base", go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.05f, 0.85f), metal, false);
            Art.Box("Handle", go.transform, new Vector3(0f, 1.0f, -0.5f), new Vector3(0.6f, 0.06f, 0.06f), Art.DeepRed, false);
            return go.AddComponent<ShoppingCart>();
        }

        public void Grab(CrewMember crew)
        {
            if (parked) return;
            pusher = crew;
        }

        public void Release()
        {
            pusher = null;
        }

        /// <summary>Puts a product box in the basket. Returns false if the cart is full or parked.</summary>
        public bool Load(ProductBox box)
        {
            if (box == null || !CanLoad) return false;
            int i = load.Count;
            load.Add(box);
            // Two boxes per layer along the cart's length, the second layer on top of the first.
            Vector3 local = new Vector3(0f, 0.55f + (i / 2) * 0.6f * BoxScale, i % 2 == 0 ? -0.22f : 0.22f);
            box.LoadOnCart(this, local, BoxScale);
            return true;
        }

        /// <summary>Takes the top box off the cart (null when empty). The caller places it.</summary>
        public ProductBox Unload()
        {
            for (int i = load.Count - 1; i >= 0; i--)
            {
                ProductBox b = load[i];
                load.RemoveAt(i);
                if (b != null) return b;
            }
            return null;
        }

        void Update()
        {
            if (pusher == null) return;
            if (!pusher.IsAlive) { pusher.ReleaseCart(); return; }
            Vector3 target = pusher.transform.position + pusher.Facing * 1.1f;
            target.y = 0f;
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(pusher.Facing, Vector3.up);

            if (load.Count > 0) UnloadAtShelf();

            if (Art.FlatDistance(transform.position, CorralPoint) <= CorralRadius)
            {
                if (load.Count > 0)
                {
                    pusher.FlashError("Unload the cart's " + load.Count + (load.Count == 1 ? " box" : " boxes") + " at a shelf first");
                    return;
                }
                CrewMember c = pusher;
                c.ReleaseCart();
                Park();
                GameManager.Post(c.DisplayName + " returned a cart to the corral.");
            }
        }

        /// <summary>While the pusher stands at a shelf with room, move boxes from the cart onto its edge.</summary>
        void UnloadAtShelf()
        {
            unloadTimer -= Time.deltaTime;
            if (unloadTimer > 0f) return;
            for (int i = 0; i < ProductContainer.Containers.Count; i++)
            {
                ProductContainer c = ProductContainer.Containers[i];
                if (c == null || !c.CanStage) continue;
                if (Art.FlatDistance(c.Anchor, pusher.transform.position) > c.radius) continue;
                ProductBox b = Unload();
                if (b == null) return;
                c.Stage(b);
                unloadTimer = UnloadInterval;
                Sfx.Play(SfxId.Pickup, 0.6f);
                return;
            }
        }

        void Park()
        {
            parked = true;
            pusher = null;
            transform.position = CorralPoint + new Vector3(-1.2f + 0.8f * (parkedCount % 4), 0f, 0f);
            transform.rotation = Quaternion.identity;
            parkedCount++;
            Sfx.Play(SfxId.Complete, 0.6f);
        }
    }
}
