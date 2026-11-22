using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A flattened cardboard box. Picked up by walking into it; delivered to the baler.
    /// GDD Procedures: "The empty cardboard product box will immediately be loaded on the lower shelf of the
    /// closest product cart, or the nearby ground." Cardboard a crew member carries within 6 m of a cart also
    /// lands on its lower shelf. Cardboard on a cart stays there until the cart is pushed to the baler.
    /// </summary>
    public class Cardboard : MonoBehaviour
    {
        public static readonly List<Cardboard> All = new List<Cardboard>();

        /// <summary>The cart whose lower shelf this sheet rides on (null on the ground).</summary>
        public ShoppingCart cart;

        void OnEnable() { All.Add(this); }
        void OnDisable()
        {
            All.Remove(this);
            if (cart != null) { cart.cardboard.Remove(this); cart = null; }
        }

        /// <summary>
        /// Cardboard from a box flattened at <paramref name="boxPosition"/>: onto the lower shelf of the closest
        /// cart within <see cref="ShoppingCart.CardboardReach"/> that has room, otherwise onto the ground nearby.
        /// </summary>
        public static Cardboard Flatten(Transform parent, Vector3 boxPosition)
        {
            ShoppingCart best = null;
            float bestD = ShoppingCart.CardboardReach;
            for (int i = 0; i < ShoppingCart.All.Count; i++)
            {
                ShoppingCart c = ShoppingCart.All[i];
                if (c == null || !c.CanTakeCardboard) continue;
                float d = Art.FlatDistance(c.transform.position, boxPosition);
                if (d <= bestD) { bestD = d; best = c; }
            }
            Vector3 ground = boxPosition + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
            Cardboard cb = Spawn(parent, ground);
            if (best != null) best.LoadCardboard(cb);
            return cb;
        }

        /// <summary>Lies on a cart's lower shelf (scaled to fit) and rides with the cart.</summary>
        public void LoadOnCart(ShoppingCart c, Vector3 localPosition, float scale)
        {
            cart = c;
            transform.SetParent(c.transform, false);
            transform.localPosition = localPosition;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * scale;
        }

        public static Cardboard Spawn(Transform parent, Vector3 position)
        {
            position.y = 0f;
            GameObject go = Art.Empty("Cardboard", parent, position);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            Art.TileBox("Flat", go.transform, new Vector3(0f, 0.04f, 0f), new Vector3(1.0f, 0.06f, 0.8f), VoxelTile.Cardboard, Color.white);
            return go.AddComponent<Cardboard>();
        }
    }
}
