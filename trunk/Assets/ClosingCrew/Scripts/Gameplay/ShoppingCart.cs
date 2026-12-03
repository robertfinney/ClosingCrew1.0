using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// "Collect Carts": push stray carts (E to grab) into either cart corral in the parking lot.
    /// Carts also haul product boxes (GDD Procedures): a crew member who moves near a cart while carrying
    /// a product box puts the box on the cart. Pushing a loaded cart up to a shelf unloads the boxes onto
    /// the shelf's edge, one at a time. Flattened cardboard lands on the lower shelf of the closest cart, and
    /// pushing the cart to the baler hands it over. A loaded cart can't be returned to the corral.
    /// </summary>
    public class ShoppingCart : MonoBehaviour
    {
        public static readonly List<ShoppingCart> All = new List<ShoppingCart>();
        /// <summary>Every cart corral; a cart pushed within CorralRadius of any of them is parked there.</summary>
        public static readonly List<Vector3> Corrals = new List<Vector3>();
        static readonly List<int> corralParked = new List<int>();
        static readonly List<float> corralYaw = new List<float>();
        /// <summary>The first corral (the right-hand one on the map).</summary>
        public static Vector3 CorralPoint { get { return Corrals.Count > 0 ? Corrals[0] : Vector3.zero; } }
        public const float CorralRadius = 3f;
        /// <summary>Boxes a cart holds: two side by side, two layers high.</summary>
        public const int Capacity = 4;
        /// <summary>How close a crew member carrying a box must be to the cart to load it.</summary>
        public const float LoadRadius = 1.6f;
        const float BoxScale = 0.65f;
        /// <summary>Flattened cardboard sheets the lower shelf holds.</summary>
        public const int CardboardCapacity = 6;
        /// <summary>How far a flattened box, or a crew member carrying cardboard, reaches for a cart's lower shelf.</summary>
        public const float CardboardReach = 6f;
        const float CardboardScale = 0.5f;
        const float UnloadInterval = 0.25f;

        public bool parked;
        public CrewMember pusher;
        public readonly List<ProductBox> load = new List<ProductBox>();
        public readonly List<Cardboard> cardboard = new List<Cardboard>();

        float unloadTimer;

        // LAN client: the counts the host sends (the boxes and sheets themselves are replicated on their own).
        public int netLoad, netCardboard;
        public int LoadCount { get { return Net.Simulates ? load.Count : netLoad; } }
        public int CardboardCount { get { return Net.Simulates ? cardboard.Count : netCardboard; } }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static void ResetStatics()
        {
            for (int i = 0; i < corralParked.Count; i++) corralParked[i] = 0;
        }

        /// <param name="yaws">Each corral's yaw (its long side runs along its local z); null = 0 for all.</param>
        public static void SetCorrals(List<Vector3> corrals, List<float> yaws = null)
        {
            Corrals.Clear();
            Corrals.AddRange(corrals);
            corralParked.Clear();
            corralYaw.Clear();
            for (int i = 0; i < Corrals.Count; i++)
            {
                corralParked.Add(0);
                corralYaw.Add(yaws != null && i < yaws.Count ? yaws[i] : 0f);
            }
        }

        /// <summary>The corral within CorralRadius of a point, or -1.</summary>
        public static int CorralAt(Vector3 p)
        {
            for (int i = 0; i < Corrals.Count; i++)
                if (Art.FlatDistance(p, Corrals[i]) <= CorralRadius) return i;
            return -1;
        }

        public bool CanLoad { get { return !parked && load.Count < Capacity; } }
        public bool CanTakeCardboard { get { return !parked && cardboard.Count < CardboardCapacity; } }

        public static ShoppingCart Spawn(Transform parent, Vector3 position)
        {
            GameObject go = Art.Empty("ShoppingCart", parent, position);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            BuildBasket(go.transform);
            // The lower shelf: a wire rack the flattened cardboard rides on.
            Vector3 baseSize = new Vector3(0.5f, 0.05f, 0.85f);
            LotPropArt.Part("Base", go.transform, new Vector3(0f, 0.25f, 0f), baseSize, LotPropModels.WireGrid(baseSize, false), WireMat);
            // The handle bar sits flush behind the back wall: same width as the basket, top level with the back rim.
            Vector3 handleSize = new Vector3(BasketHalfWidth * 2f, HandleBar, HandleBar);
            LotPropArt.Part("Handle", go.transform, new Vector3(0f, BackRim - HandleBar * 0.5f, -BasketHalfLength - HandleBar * 0.5f),
                handleSize, LotPropModels.CartHandle(handleSize), WireMat);
            LotPropArt.Part("Frame", go.transform, Vector3.zero, LotPropModels.CartFrame(), WireMat);
            return go.AddComponent<ShoppingCart>();
        }

        /// <summary>Top of the basket floor: boxes in the first layer (Load slots 0 and 1, y 0.55) stand just above it.</summary>
        public const float FloorTop = 0.54f;
        /// <summary>Rim heights: the back (handle) wall is taller than the front and sides, so the ortho camera sees in.
        /// The sides match the front, so the front corners meet level and nothing pokes above the front rim.</summary>
        public const float BackRim = 1.0f, SideRim = 0.8f, FrontRim = 0.8f;
        /// <summary>Outer half-extents of the basket and the wall thickness. Every wall's outer face lies on this box.</summary>
        public const float BasketHalfWidth = 0.3f, BasketHalfLength = 0.48f, Wire = 0.03f;
        const float HandleBar = 0.06f;

        /// <summary>
        /// The open-top wire basket: a wire floor and four wire-grid walls (chrome bars, a red plastic top rail), the front
        /// lower than the back, so the boxes loaded in it show through the wires and over the rim from the game camera.
        /// Its parts are named Basket*. The walls butt-join: the front and back span the full width and the sides fit
        /// between them, so every outer face lies on the basket's outer box and the corners meet flush (no wall end
        /// poking past another). Each part draws exactly inside its own box (LotPropModels.WireGrid).
        /// </summary>
        static void BuildBasket(Transform cart)
        {
            const float floor = 0.04f;
            float width = BasketHalfWidth * 2f, inner = (BasketHalfLength - Wire) * 2f;
            float zWall = BasketHalfLength - Wire * 0.5f, xWall = BasketHalfWidth - Wire * 0.5f;
            Vector3 floorSize = new Vector3(width, floor, BasketHalfLength * 2f);
            LotPropArt.Part("BasketFloor", cart, new Vector3(0f, FloorTop - floor * 0.5f, 0f), floorSize, LotPropModels.WireGrid(floorSize, false), WireMat);
            Wall("BasketBack", cart, new Vector3(0f, 0f, -zWall), new Vector3(width, 0f, Wire), BackRim);
            Wall("BasketFront", cart, new Vector3(0f, 0f, zWall), new Vector3(width, 0f, Wire), FrontRim);
            Wall("BasketLeft", cart, new Vector3(-xWall, 0f, 0f), new Vector3(Wire, 0f, inner), SideRim);
            Wall("BasketRight", cart, new Vector3(xWall, 0f, 0f), new Vector3(Wire, 0f, inner), SideRim);
        }

        static void Wall(string name, Transform cart, Vector3 at, Vector3 size, float rim)
        {
            size.y = rim - FloorTop;
            at.y = FloorTop + size.y * 0.5f;
            LotPropArt.Part(name, cart, at, size, LotPropModels.WireGrid(size, true), WireMat);
        }

        static Material WireMat { get { return LotPropArt.AtlasOr(new Color(0.7f, 0.72f, 0.75f)); } }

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

        /// <summary>Lays a flattened cardboard sheet on the lower shelf. False if the shelf is full or the cart is parked.</summary>
        public bool LoadCardboard(Cardboard cb)
        {
            if (cb == null || !CanTakeCardboard) return false;
            int i = cardboard.Count;
            cardboard.Add(cb);
            cb.LoadOnCart(this, new Vector3(0f, 0.3f + i * 0.035f, 0f), CardboardScale);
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
            if (pusher == null || !Net.Simulates) return; // LAN client: the host moves carts
            if (!pusher.IsAlive) { pusher.ReleaseCart(); return; }
            Vector3 target = pusher.transform.position + pusher.Facing * 1.1f;
            target.y = 0f;
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(pusher.Facing, Vector3.up);

            if (load.Count > 0) UnloadAtShelf();
            if (cardboard.Count > 0) UnloadAtBaler();

            int corral = CorralAt(transform.position);
            if (corral >= 0)
            {
                if (load.Count > 0)
                {
                    pusher.FlashError("Unload the cart's " + load.Count + (load.Count == 1 ? " box" : " boxes") + " at a shelf first");
                    return;
                }
                if (cardboard.Count > 0)
                {
                    pusher.FlashError("Take the cart's cardboard (" + cardboard.Count + ") to the baler first");
                    return;
                }
                CrewMember c = pusher;
                c.ReleaseCart();
                Park(corral);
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

        /// <summary>At the baler, every cardboard sheet on the lower shelf goes into the baler at once.</summary>
        void UnloadAtBaler()
        {
            Baler baler = Baler.Instance;
            if (baler == null || Art.FlatDistance(baler.Anchor, pusher.transform.position) > baler.radius + 0.5f) return;
            Cardboard[] sheets = cardboard.ToArray();
            cardboard.Clear();
            int n = 0;
            for (int i = 0; i < sheets.Length; i++)
            {
                if (sheets[i] == null) continue;
                sheets[i].cart = null;
                sheets[i].enabled = false; // leaves the registry immediately
                Destroy(sheets[i].gameObject);
                n++;
            }
            if (n > 0) baler.Deposit(n);
        }

        void Park(int corral)
        {
            parked = true;
            pusher = null;
            int n = corralParked[corral];
            // Nested nose to tail down the corral's length, from the closed end toward the open end.
            Quaternion rot = Quaternion.Euler(0f, corralYaw[corral], 0f);
            transform.position = Corrals[corral] + rot * new Vector3(0f, 0f, 1.4f - 0.7f * (n % 5));
            transform.rotation = rot;
            corralParked[corral] = n + 1;
            Sfx.Play(SfxId.Complete, 0.6f);
        }
    }
}
