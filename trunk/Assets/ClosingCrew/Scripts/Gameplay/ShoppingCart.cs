using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// "Collect Carts": push stray carts (E to grab) into the cart corral in the parking lot.
    /// </summary>
    public class ShoppingCart : MonoBehaviour
    {
        public static readonly List<ShoppingCart> All = new List<ShoppingCart>();
        public static Vector3 CorralPoint;
        public const float CorralRadius = 3f;
        static int parkedCount;

        public bool parked;
        public CrewMember pusher;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static void ResetStatics() { parkedCount = 0; }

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

        void Update()
        {
            if (pusher == null) return;
            if (!pusher.IsAlive) { pusher.ReleaseCart(); return; }
            Vector3 target = pusher.transform.position + pusher.Facing * 1.1f;
            target.y = 0f;
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(pusher.Facing, Vector3.up);
            if (Art.FlatDistance(transform.position, CorralPoint) <= CorralRadius)
            {
                CrewMember c = pusher;
                c.ReleaseCart();
                Park();
                GameManager.Post(c.DisplayName + " returned a cart to the corral.");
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
